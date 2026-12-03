using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Stok;

public record TransferSatiri(int Id, string No, string Yon, string Kaynak, string Hedef, string Iplik, decimal Kg, string Durum, DateTime Tarih,
    TransferDurumu DurumKodu, int KaynakDepoId, int HedefDepoId, string Siradaki);

public record KaynakAdayi(int DepoId, string Il, decimal Kg, int Km);

public record DengeOnerisi(int KaynakDepoId, string Kaynak, int HedefDepoId, string Hedef, int UrunId, string Iplik,
    decimal HedefStok, decimal Asgari, decimal Kg, int MesafeKm);

/// <summary>Depolar arası transfer: istek → sevk (kaynaktan düşer) → teslim alma (hedefe girer). Fazla/eksik dengeleme önerisi.</summary>
public class DepoTransferServisi(DepoDbContext db)
{
    public async Task<List<TransferSatiri>> ListeAsync(int depoId, CancellationToken ct = default)
    {
        var depolar = await db.DepoBinalari.AsNoTracking().ToDictionaryAsync(d => d.Id, d => d.Il, ct);
        var liste = await db.DepoTransferleri.AsNoTracking().Include(t => t.Urun)
            .Where(t => t.KaynakDepoId == depoId || t.HedefDepoId == depoId).OrderBy(t => t.Durum).ThenByDescending(t => t.Id).ToListAsync(ct);
        return liste.Select(t => new TransferSatiri(t.Id, t.No, t.HedefDepoId == depoId ? "Gelecek" : "Gidecek",
            depolar.GetValueOrDefault(t.KaynakDepoId, "?"), depolar.GetValueOrDefault(t.HedefDepoId, "?"), t.Urun!.Ad, t.Miktar,
            t.Durum switch { TransferDurumu.Istendi => "İstendi", TransferDurumu.Yolda => "Yolda", TransferDurumu.Tamamlandi => "Tamamlandı", _ => "Reddedildi" },
            t.OlusturmaTarihi.ToLocalTime(), t.Durum, t.KaynakDepoId, t.HedefDepoId,
            t.Durum switch
            {
                TransferDurumu.Istendi => $"{depolar.GetValueOrDefault(t.KaynakDepoId, "?")} sevk edecek",
                TransferDurumu.Yolda => $"{depolar.GetValueOrDefault(t.HedefDepoId, "?")} teslim alacak",
                _ => "—"
            })).ToList();
    }

    /// <summary>Bu ipliği gönderebilecek depolar: kullanılabilir stoğu olanlar, hedefe yakından uzağa.</summary>
    public async Task<List<KaynakAdayi>> KaynakAdaylariAsync(int urunId, int hedefDepoId, CancellationToken ct = default)
    {
        var depolar = await db.DepoBinalari.AsNoTracking().Where(d => d.AktifMi).ToDictionaryAsync(d => d.Id, ct);
        if (!depolar.TryGetValue(hedefDepoId, out var hedef)) return [];
        var stok = await db.StokKayitlari.IgnoreQueryFilters()
            .Where(s => s.UrunId == urunId && s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Normal && !s.Goz.Kilitli)
            .GroupBy(s => s.Goz!.Raf!.Bolge!.DepoBinasiId)
            .Select(g => new { Depo = g.Key, Kg = g.Sum(s => s.Miktar - s.RezerveMiktar) }).ToListAsync(ct);
        return stok.Where(x => x.Kg >= 1 && x.Depo != hedefDepoId && depolar.ContainsKey(x.Depo))
            .Select(x => new KaynakAdayi(x.Depo, depolar[x.Depo].Il, x.Kg, (int)Mesafe.Km(depolar[x.Depo].Enlem, depolar[x.Depo].Boylam, hedef.Enlem, hedef.Boylam)))
            .OrderBy(a => a.Km).ToList();
    }

    /// <summary>Genel merkez için tek adım: istek, sevk ve teslim alma birlikte; biri başarısızsa hiçbiri olmaz.</summary>
    public async Task<Sonuc> HemenAktarAsync(int kaynakDepoId, int hedefDepoId, int urunId, decimal kg, int? kullaniciId, CancellationToken ct = default)
    {
        if (db.AktifDepoId is not null) return Sonuc.Hata("Tek adımda aktarmayı yalnız genel merkez yapar.");
        await using var tx = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var sonuc = await IsteAsync(kaynakDepoId, hedefDepoId, urunId, kg, kullaniciId, ct);
        if (!sonuc.Basarili) return sonuc;
        var id = await db.DepoTransferleri.Where(t => t.KaynakDepoId == kaynakDepoId && t.HedefDepoId == hedefDepoId && t.UrunId == urunId)
            .OrderByDescending(t => t.Id).Select(t => t.Id).FirstAsync(ct);
        sonuc = await SevkEtAsync(id, kullaniciId, ct);
        if (!sonuc.Basarili) { db.ChangeTracker.Clear(); return sonuc; }
        db.ChangeTracker.Clear();
        sonuc = await TeslimAlAsync(id, kullaniciId, ct);
        if (!sonuc.Basarili) { db.ChangeTracker.Clear(); return sonuc; }
        if (tx is not null) await tx.CommitAsync(ct);
        return Sonuc.Tamam($"{kg:#,##0.##} kg aktarıldı: kaynaktan düştü, hedef depoya girdi.");
    }

    public async Task<Sonuc> IsteAsync(int kaynakDepoId, int hedefDepoId, int urunId, decimal kg, int? kullaniciId, CancellationToken ct = default)
    {
        if (kaynakDepoId == hedefDepoId) return Sonuc.Hata("Kaynak ve hedef depo aynı olamaz.");
        if (kg <= 0) return Sonuc.Hata("Miktar sıfırdan büyük olmalı.");
        var mevcut = await db.StokKayitlari.IgnoreQueryFilters()
            .Where(s => s.UrunId == urunId && s.Goz!.Raf!.Bolge!.DepoBinasiId == kaynakDepoId && s.Goz.Raf.Bolge.Tip == BolgeTipi.Normal)
            .SumAsync(s => s.Miktar - s.RezerveMiktar, ct);
        if (mevcut < kg) return Sonuc.Hata($"Kaynak depoda kullanılabilir {mevcut:#,##0.##} kg var.");
        var t = new DepoTransferi { No = NumaraUretici.Uret("DT"), KaynakDepoId = kaynakDepoId, HedefDepoId = hedefDepoId, UrunId = urunId, Miktar = kg, IsteyenId = kullaniciId };
        db.DepoTransferleri.Add(t);
        new LogServisi(db).Ekle(kullaniciId, "Depo transferi istendi", $"{t.No} · {kg:#,##0.##} kg");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"Transfer isteği {t.No} açıldı; kaynak depo sevk edecek.");
    }

    /// <summary>Kaynak depoda lot lot toplanır; yetmezse hiçbir şey düşülmez.</summary>
    public Task<Sonuc> SevkEtAsync(int id, int? kullaniciId, CancellationToken ct = default) =>
        YuruAsync(id, t => t.KaynakDepoId, t => t.SevkEdilebilir, "Yalnız istek durumundaki transfer sevk edilir.", async t =>
        {
            var kayitlar = await db.StokKayitlari.AsNoTracking()
                .Where(s => s.UrunId == t.UrunId && s.Miktar > s.RezerveMiktar && !s.Goz!.Kilitli && s.Goz.Raf!.Bolge!.Tip == BolgeTipi.Normal)
                .OrderBy(s => s.LotNo).ThenBy(s => s.GozId).ToListAsync(ct);
            if (kayitlar.Sum(s => s.KullanilabilirMiktar) < t.Miktar) return Sonuc.Hata("Kaynak depoda yeterli kullanılabilir stok yok.");
            var kalan = t.Miktar;
            var stok = new StokHareketServisi(db);
            foreach (var k in kayitlar)
            {
                if (kalan <= 0) break;
                var kg = Math.Min(kalan, k.KullanilabilirMiktar);
                var s = await stok.UygulaAsync(new DepoSevkHareketi { UrunId = k.UrunId, KaynakGozId = k.GozId, LotNo = k.LotNo, Skt = k.Skt, Miktar = kg, BelgeNo = t.No, KullaniciId = kullaniciId }, ct);
                if (!s.Basarili) return Sonuc.Hata(s.Mesaj);
                kalan -= kg;
            }
            t.SevkEt();
            return Sonuc.Tamam($"{t.No} sevk edildi.");
        }, ct);

    /// <summary>Sevk edilen lotlar hedef depoda boş gözlere girer.</summary>
    public Task<Sonuc> TeslimAlAsync(int id, int? kullaniciId, CancellationToken ct = default) =>
        YuruAsync(id, t => t.HedefDepoId, t => t.TeslimAlinabilir, "Yalnız yoldaki transfer teslim alınır.", async t =>
        {
            var gelenler = await db.StokHareketleri.IgnoreQueryFilters().AsNoTracking().OfType<DepoSevkHareketi>().Where(h => h.BelgeNo == t.No).ToListAsync(ct);
            var bos = await db.Gozler.Where(g => g.AktifMi && !g.Kilitli && g.Raf!.Bolge!.Tip == BolgeTipi.Normal
                    && !db.StokKayitlari.Any(s => s.GozId == g.Id && s.Miktar > 0)).OrderBy(g => g.Kod).Take(gelenler.Count).Select(g => g.Id).ToListAsync(ct);
            if (bos.Count < gelenler.Count) return Sonuc.Hata("Hedef depoda yeterli boş göz yok.");
            var stok = new StokHareketServisi(db);
            for (var i = 0; i < gelenler.Count; i++)
            {
                var h = gelenler[i];
                var s = await stok.UygulaAsync(new DepoKabulHareketi { UrunId = h.UrunId, HedefGozId = bos[i], LotNo = h.LotNo, Skt = h.Skt, Miktar = h.Miktar, BelgeNo = t.No, KullaniciId = kullaniciId }, ct);
                if (!s.Basarili) return Sonuc.Hata(s.Mesaj);
            }
            t.TeslimAl();
            return Sonuc.Tamam($"{t.No} teslim alındı ({gelenler.Count} göze yerleştirildi).");
        }, ct);

    public async Task<Sonuc> ReddetAsync(int id, CancellationToken ct = default)
    {
        var t = await db.DepoTransferleri.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is not { SevkEdilebilir: true }) return Sonuc.Hata("Yalnız istek durumundaki transfer reddedilir.");
        t.Reddet();
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{t.No} reddedildi.");
    }

    /// <summary>İşlemi ilgili deponun süzgeciyle ve tek veritabanı işlemi içinde yürütür.</summary>
    private async Task<Sonuc> YuruAsync(int id, Func<DepoTransferi, int> depo, Func<DepoTransferi, bool> uygun, string hata,
        Func<DepoTransferi, Task<Sonuc>> islem, CancellationToken ct)
    {
        var t = await db.DepoTransferleri.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null || !uygun(t)) return Sonuc.Hata(hata);
        if (db.AktifDepoId is { } aktif && aktif != depo(t)) return Sonuc.Hata("Bu adımı ilgili depo yapar; üstten o depoyu seçin.");
        var eski = db.AktifDepoId;
        db.AktifDepoId = depo(t);
        await using var tx = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            var sonuc = await islem(t);
            if (!sonuc.Basarili) { db.ChangeTracker.Clear(); return sonuc; }   // işlem onaylanmadan kapanır
            if (db.Entry(t).State == EntityState.Detached) db.Update(t);
            await db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return sonuc;
        }
        finally { db.AktifDepoId = eski; }
    }

    /// <summary>Asgarinin altındaki her depo-ürün için, fazlası olan en yakın depodan transfer önerir.</summary>
    public async Task<List<DengeOnerisi>> OnerilerAsync(int? hedefDepoId = null, CancellationToken ct = default)
    {
        var depolar = await db.DepoBinalari.AsNoTracking().ToDictionaryAsync(d => d.Id, ct);
        var urunler = await db.Urunler.AsNoTracking().Where(u => u.AktifMi && u.MinStok > 0).ToListAsync(ct);
        var stok = (await db.StokKayitlari.IgnoreQueryFilters().Where(s => s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Normal)
                .GroupBy(s => new { Depo = s.Goz!.Raf!.Bolge!.DepoBinasiId, s.UrunId })
                .Select(g => new { g.Key.Depo, g.Key.UrunId, Kg = g.Sum(s => s.Miktar - s.RezerveMiktar) }).ToListAsync(ct))
            .ToDictionary(x => (x.Depo, x.UrunId), x => x.Kg);
        var yolda = await db.DepoTransferleri.AsNoTracking().Where(t => t.Durum == TransferDurumu.Istendi || t.Durum == TransferDurumu.Yolda).ToListAsync(ct);

        var sonuc = new List<DengeOnerisi>();
        foreach (var u in urunler)
            foreach (var h in depolar.Values.Where(d => hedefDepoId is null || d.Id == hedefDepoId))
            {
                var var_ = stok.GetValueOrDefault((h.Id, u.Id)) + yolda.Where(t => t.HedefDepoId == h.Id && t.UrunId == u.Id).Sum(t => t.Miktar);
                if (!stok.ContainsKey((h.Id, u.Id)) || var_ >= u.MinStok) continue;
                var kaynak = depolar.Values.Where(d => d.Id != h.Id && stok.GetValueOrDefault((d.Id, u.Id)) > u.MinStok * 1.3m)
                    .OrderBy(d => Mesafe.Km(d.Enlem, d.Boylam, h.Enlem, h.Boylam)).FirstOrDefault();
                if (kaynak is null) continue;
                var kg = Math.Round(Math.Min(u.MinStok * 1.15m - var_, stok[(kaynak.Id, u.Id)] - u.MinStok * 1.15m));
                if (kg <= 0) continue;
                stok[(kaynak.Id, u.Id)] -= kg;   // aynı fazlalık iki depoya önerilmesin
                sonuc.Add(new DengeOnerisi(kaynak.Id, kaynak.Il, h.Id, h.Il, u.Id, u.Ad, Math.Round(var_), u.MinStok, kg,
                    (int)Mesafe.Km(kaynak.Enlem, kaynak.Boylam, h.Enlem, h.Boylam)));
            }
        return sonuc.OrderBy(o => o.HedefStok / o.Asgari).ToList();
    }
}