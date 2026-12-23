using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Ortak;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace DepoStokTakip.Business.Stok;

public class KritikStokEventArgs(int urunId, string urunAdi, decimal toplamStok, decimal minStok) : EventArgs
{
    public int UrunId { get; } = urunId;
    public string UrunAdi { get; } = urunAdi;
    public decimal ToplamStok { get; } = toplamStok;
    public decimal MinStok { get; } = minStok;
}

/// <summary>
/// Stoğu değiştirmenin TEK yolu. Her hareket türünü (giriş, çıkış, transfer, sayım, fire, iade)
/// aynı şekilde uygular: hareketin kendi StokEtkileri() listesini gözlere işler.
/// Yeni bir hareket türü eklemek için bu sınıfı değiştirmek gerekmez (Açık/Kapalı ilkesi).
/// </summary>
public class StokHareketServisi(DepoDbContext db)
{
    /// <summary>Bir ürünün toplam stoğu minimumun altına indiğinde tetiklenir (Observer deseni).</summary>
    public event EventHandler<KritikStokEventArgs>? KritikStokaDustu;

    /// <summary>Herhangi bir ekran veya terminal stoğu değiştirdiğinde etkilenen gözleri duyurur (3D görünüm dinler).</summary>
    public static event Action<IReadOnlyList<int>>? GozlerDegisti;

    private static string Onek(HareketTuru tur) => tur switch
    {
        HareketTuru.Giris => "GRS",
        HareketTuru.Cikis => "CKS",
        HareketTuru.Transfer => "TRF",
        HareketTuru.SayimDuzeltme => "SYM",
        HareketTuru.Fire => "FIR",
        HareketTuru.Iade => "IAD",
        HareketTuru.TedarikciIade => "TIA",
        HareketTuru.DepoSevk => "DSV",
        HareketTuru.DepoKabul => "DKB",
        _ => "HRK"
    };

    public async Task<Sonuc<StokHareket>> UygulaAsync(StokHareket hareket, CancellationToken ct = default)
    {
        var dogrulama = await DogrulaAsync(hareket, ct);
        if (!dogrulama.Basarili) return Sonuc<StokHareket>.Hata(dogrulama.Mesaj);

        await using IDbContextTransaction? tx = db.Database.IsRelational() && db.Database.CurrentTransaction is null   // dıştaki işlemin parçası olabilir
            ? await db.Database.BeginTransactionAsync(ct)
            : null;
        try
        {
            if (string.IsNullOrEmpty(hareket.HareketNo)) hareket.HareketNo = NumaraUretici.Uret(Onek(hareket.Tur));
            if (hareket.Tarih.Kind != DateTimeKind.Utc) hareket.Tarih = hareket.Tarih.ToUniversalTime();

            foreach (var etki in hareket.StokEtkileri())
            {
                if (etki.Degisim == 0) continue;
                var kayit = await KayitGetirVeyaOlusturAsync(hareket, etki.GozId, ct);
                if (etki.Degisim > 0) { kayit.Ekle(etki.Degisim); continue; }
                var azalan = -etki.Degisim;
                if (hareket is CikisHareketi cikis)
                {
                    // Sipariş kendi ayırdığını kullanır; başka siparişe ayrılmış mala dokunamaz
                    if (cikis.SiparisId is { } siparisId) await RezervasyonuKullanAsync(kayit, siparisId, azalan, ct);
                    if (azalan > kayit.KullanilabilirMiktar && azalan <= kayit.Miktar)
                        throw new YetersizStokException(kayit.UrunId, kayit.GozId, kayit.KullanilabilirMiktar, azalan);
                }
                kayit.Dus(azalan);
                await RezervasyonlariEsitleAsync(kayit, ct);
            }

            db.StokHareketleri.Add(hareket);
            db.IslemLoglari.Add(new IslemLogu
            {
                KullaniciId = hareket.KullaniciId,
                Islem = $"Stok hareketi: {HareketTurAdi.Bul(hareket.Tur)}",
                Detay = $"{hareket.HareketNo} · ürün {hareket.UrunId} · {hareket.Miktar}"
            });
            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
        }
        catch (YetersizStokException ex)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return Sonuc<StokHareket>.Hata(ex.Message);
        }
        catch (EszamanliDegisiklikException ex)
        {
            // Aynı gözden aynı anda iki kişi düştü: ikinci işlem reddedilir, stok eksiye düşmez
            if (tx is not null) await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return Sonuc<StokHareket>.Hata(ex.Message);
        }

        await KritikStokKontrolAsync(hareket.UrunId, ct);
        GozlerDegisti?.Invoke(hareket.StokEtkileri().Select(e => e.GozId).Distinct().ToList());
        return Sonuc<StokHareket>.Tamam(hareket, $"{hareket.HareketNo} kaydedildi.");
    }

    private async Task<Sonuc> DogrulaAsync(StokHareket h, CancellationToken ct)
    {
        if (h.Miktar <= 0 && h is not SayimDuzeltmeHareketi) return Sonuc.Hata("Miktar sıfırdan büyük olmalı.");
        var tarih = h.Tarih.Kind == DateTimeKind.Utc ? h.Tarih : h.Tarih.ToUniversalTime();
        if (await DonemKapanisServisi.KilitTarihiAsync(db, h.DepoId ?? db.AktifDepoId, ct) is { } kilit && tarih < kilit)
            return Sonuc.Hata($"{kilit.ToLocalTime():dd.MM.yyyy} öncesi kapatılmış dönemdir; geriye dönük hareket girilemez.");

        var urun = await db.Urunler.FirstOrDefaultAsync(u => u.Id == h.UrunId, ct);
        if (urun is null || !urun.AktifMi) return Sonuc.Hata("Ürün bulunamadı veya pasif.");
        if (urun.LotTakibi && string.IsNullOrWhiteSpace(h.LotNo)) return Sonuc.Hata($"'{urun.Ad}' için lot numarası gerekli.");
        if (urun.SktTakibi && h.Skt is null && h is GirisHareketi or IadeHareketi)
            return Sonuc.Hata($"'{urun.Ad}' için son kullanma tarihi gerekli.");

        foreach (var etki in h.StokEtkileri())
        {
            var goz = await db.Gozler.Include(g => g.Raf).ThenInclude(r => r!.Bolge)
                .FirstOrDefaultAsync(g => g.Id == etki.GozId, ct);
            if (goz is null || !goz.AktifMi) return Sonuc.Hata("Göz bulunamadı.");
            if (goz.Kilitli) return Sonuc.Hata($"{goz.Kod} gözü kilitli.");
            if (etki.Degisim > 0 && urun.SogukZincir && goz.Raf?.Bolge?.Tip != Entities.Lokasyon.BolgeTipi.Soguk)
                return Sonuc.Hata($"'{urun.Ad}' soğuk zincir ürünü; sadece soğuk bölgeye konabilir.");
        }

        if (h is TransferHareketi t && t.KaynakGozId == t.HedefGozId)
            return Sonuc.Hata("Kaynak ve hedef göz aynı olamaz.");

        return Sonuc.Tamam();
    }

    private async Task<StokKaydi> KayitGetirVeyaOlusturAsync(StokHareket h, int gozId, CancellationToken ct)
    {
        var lot = h.LotNo ?? "";
        var kayit = db.StokKayitlari.Local.FirstOrDefault(s => s.UrunId == h.UrunId && s.GozId == gozId && s.LotNo == lot)
                    ?? await db.StokKayitlari.FirstOrDefaultAsync(s => s.UrunId == h.UrunId && s.GozId == gozId && s.LotNo == lot, ct);
        if (kayit is not null) return kayit;

        kayit = new StokKaydi { UrunId = h.UrunId, GozId = gozId, LotNo = lot, Skt = h.Skt };
        db.StokKayitlari.Add(kayit);
        return kayit;
    }

    private Task<List<StokRezervasyonu>> RezervasyonlarAsync(StokKaydi k, CancellationToken ct) =>
        db.StokRezervasyonlari.Where(r => r.UrunId == k.UrunId && r.GozId == k.GozId && r.LotNo == k.LotNo).OrderBy(r => r.Id).ToListAsync(ct);

    private async Task RezervasyonuKullanAsync(StokKaydi kayit, int siparisId, decimal miktar, CancellationToken ct)
    {
        foreach (var r in (await RezervasyonlarAsync(kayit, ct)).Where(r => r.SiparisId == siparisId && r.Miktar > 0))
        {
            var pay = Math.Min(miktar, r.Miktar);
            if (pay <= 0) break;
            kayit.RezervasyonuBirak(pay);
            r.Miktar -= pay;
            miktar -= pay;
            if (r.Miktar == 0) db.StokRezervasyonlari.Remove(r);
        }
    }

    /// <summary>Fire, sayım veya transfer ayrılmış malı da götürdüyse rezervasyon kayıtları (en yeniden başlayarak) kısılır.</summary>
    private async Task RezervasyonlariEsitleAsync(StokKaydi kayit, CancellationToken ct)
    {
        var liste = (await RezervasyonlarAsync(kayit, ct)).Where(r => db.Entry(r).State != EntityState.Deleted).ToList();
        var fazla = liste.Sum(r => r.Miktar) - kayit.RezerveMiktar;
        for (var i = liste.Count - 1; i >= 0 && fazla > 0; i--)
        {
            var pay = Math.Min(fazla, liste[i].Miktar);
            liste[i].Miktar -= pay;
            fazla -= pay;
            if (liste[i].Miktar == 0) db.StokRezervasyonlari.Remove(liste[i]);
        }
    }

    public Task<decimal> ToplamStokAsync(int urunId, CancellationToken ct = default) =>
        db.StokKayitlari.Where(s => s.UrunId == urunId).SumAsync(s => s.Miktar, ct);

    private async Task KritikStokKontrolAsync(int urunId, CancellationToken ct)
    {
        var urun = await db.Urunler.AsNoTracking().FirstAsync(u => u.Id == urunId, ct);
        var toplam = await ToplamStokAsync(urunId, ct);
        if (urun.MinStok > 0 && toplam < urun.MinStok)
        {
            KritikStokaDustu?.Invoke(this, new KritikStokEventArgs(urun.Id, urun.Ad, toplam, urun.MinStok));
            BildirimMerkezi.Yayinla(this, $"Kritik stok: {urun.Ad} · {toplam:#,##0.##} / min {urun.MinStok:#,##0.##}");
        }
    }
}
