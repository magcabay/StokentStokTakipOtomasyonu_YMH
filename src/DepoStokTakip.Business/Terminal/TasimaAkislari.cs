using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Terminal;

/// <summary>Gözden göze mal taşıyan akışların ortak adımları: göz bulma ve transfer hareketi.</summary>
public abstract class TasimaAkisi(int? kullaniciId) : TerminalAkisi
{
    protected Goz? Kaynak;
    protected StokKaydi? Kayit;

    protected static Task<Goz?> GozBulAsync(DepoDbContext db, string girdi, CancellationToken ct)
    {
        var kod = girdi.Trim().ToUpperInvariant();
        return db.Gozler.AsNoTracking().FirstOrDefaultAsync(g => g.Kod == kod || g.Barkod == kod, ct);
    }

    protected static Task<string?> DoluGozAsync(DepoDbContext db, CancellationToken ct) =>
        db.StokKayitlari.Where(s => s.Miktar > s.RezerveMiktar && !s.Goz!.Kilitli && s.Goz.Raf!.Bolge!.Tip == BolgeTipi.Normal)
            .OrderBy(s => Guid.NewGuid()).Select(s => (string?)s.Goz!.Kod).FirstOrDefaultAsync(ct);

    protected async Task<Sonuc> TasiAsync(DepoDbContext db, Goz hedef, decimal kg, CancellationToken ct)
    {
        if (hedef.Id == Kaynak!.Id) return Sonuc.Hata("Hedef göz kaynakla aynı olamaz.");
        var s = await new StokHareketServisi(db).UygulaAsync(new TransferHareketi
        {
            UrunId = Kayit!.UrunId, LotNo = Kayit.LotNo, Skt = Kayit.Skt, Miktar = kg,
            KaynakGozId = Kaynak.Id, HedefGozId = hedef.Id, KullaniciId = kullaniciId
        }, ct);
        return s.Basarili ? Sonuc.Tamam($"{kg:#,##0.##} kg {Kaynak.Kod} → {hedef.Kod} taşındı.") : Sonuc.Hata(s.Mesaj);
    }
}

/// <summary>Serbest transfer: kaynak göz → iplik → kg → hedef göz.</summary>
public class TransferAkisi : TasimaAkisi
{
    private decimal _kg;
    private const string Ilk = "→ Kaynak göz barkodunu okut";

    public TransferAkisi(int? kullaniciId) : base(kullaniciId) => Talimat = Ilk;
    public override string Ad => "Transfer";

    public override async Task<Sonuc> OkutAsync(DepoDbContext db, string girdi, CancellationToken ct = default)
    {
        if (Kaynak is null)
        {
            var g = await GozBulAsync(db, girdi, ct);
            if (g is null || !await db.StokKayitlari.AnyAsync(s => s.GozId == g.Id && s.Miktar > 0, ct)) return Sonuc.Hata("Bu gözde mal yok.");
            Kaynak = g; Talimat = $"{g.Kod}\n→ Taşınacak ipliğin barkodunu okut";
            return Sonuc.Tamam();
        }
        if (Kayit is null)
        {
            var u = await new StokSorguServisi(db).BarkodlaBulAsync(girdi, ct);
            var k = u is null ? null : await db.StokKayitlari.AsNoTracking().FirstOrDefaultAsync(s => s.GozId == Kaynak.Id && s.UrunId == u.Id && s.Miktar > 0, ct);
            if (k is null) return Sonuc.Hata($"Bu iplik {Kaynak.Kod} gözünde yok.");
            Kayit = k; Talimat = $"{u!.Ad}\nLot {k.LotNo} · {k.KullanilabilirMiktar:#,##0.##} kg taşınabilir\n→ Miktarı (kg) yaz";
            return Sonuc.Tamam();
        }
        if (_kg == 0)
        {
            if (!Sayi(girdi, out var kg) || kg <= 0 || kg > Kayit.KullanilabilirMiktar) return Sonuc.Hata($"1 ile {Kayit.KullanilabilirMiktar:#,##0.##} arasında kg yaz.");
            _kg = kg; Talimat = $"{kg:#,##0.##} kg\n→ Hedef göz barkodunu okut";
            return Sonuc.Tamam();
        }
        var hedef = await GozBulAsync(db, girdi, ct);
        if (hedef is null) return Sonuc.Hata("Hedef göz bulunamadı.");
        var sonuc = await TasiAsync(db, hedef, _kg, ct);
        if (sonuc.Basarili) { Kaynak = null; Kayit = null; _kg = 0; Talimat = Ilk; }
        return sonuc;
    }

    public override async Task<string> OrnekAsync(DepoDbContext db, CancellationToken ct = default)
    {
        if (Kaynak is null) return await DoluGozAsync(db, ct) ?? "";
        if (Kayit is null)
            return await db.StokKayitlari.Where(s => s.GozId == Kaynak.Id && s.Miktar > 0).Select(s => s.Urun!.Barkod).FirstOrDefaultAsync(ct) ?? "";
        if (_kg == 0) return Math.Floor(Math.Min(50, Kayit.KullanilabilirMiktar)).ToString("0");
        return await db.Gozler.Where(g => g.AktifMi && !g.Kilitli && g.Raf!.Bolge!.Tip == BolgeTipi.Normal && !db.StokKayitlari.Any(s => s.GozId == g.Id && s.Miktar > 0))
            .OrderBy(g => g.Kod).Select(g => g.Kod).FirstOrDefaultAsync(ct) ?? "";
    }
}

/// <summary>Yerleştirme: paletin durduğu göz okutulur, sistem boş göz önerir, hedef okutulunca palet taşınır.</summary>
public class YerlestirmeAkisi : TasimaAkisi
{
    private string _onerilen = "";
    private const string Ilk = "→ Paletin durduğu göz barkodunu okut";

    public YerlestirmeAkisi(int? kullaniciId) : base(kullaniciId) => Talimat = Ilk;
    public override string Ad => "Yerleştirme";

    public override async Task<Sonuc> OkutAsync(DepoDbContext db, string girdi, CancellationToken ct = default)
    {
        var g = await GozBulAsync(db, girdi, ct);
        if (g is null) return Sonuc.Hata("Göz bulunamadı.");
        if (Kaynak is null)
        {
            var k = await db.StokKayitlari.AsNoTracking().Include(s => s.Urun)
                .FirstOrDefaultAsync(s => s.GozId == g.Id && s.Miktar > s.RezerveMiktar, ct);
            if (k is null) return Sonuc.Hata("Bu gözde taşınacak mal yok.");
            var oneri = await new IlkBosGozStratejisi(db).OnerAsync(k.Urun!, k.KullanilabilirMiktar, ct);
            if (oneri is null) return Sonuc.Hata("Uygun boş göz yok.");
            Kaynak = g; Kayit = k; _onerilen = oneri.Kod;
            Talimat = $"{k.Urun!.Ad}\nLot {k.LotNo} · {k.KullanilabilirMiktar:#,##0.##} kg\nÖnerilen göz: {_onerilen}\n→ Hedef göz barkodunu okut";
            return Sonuc.Tamam();
        }
        var sonuc = await TasiAsync(db, g, Kayit!.KullanilabilirMiktar, ct);
        if (sonuc.Basarili) { Kaynak = null; Kayit = null; Talimat = Ilk; }
        return sonuc;
    }

    public override async Task<string> OrnekAsync(DepoDbContext db, CancellationToken ct = default) =>
        Kaynak is null ? await DoluGozAsync(db, ct) ?? "" : _onerilen;
}

/// <summary>Sorgu: iplik barkodu hangi gözlerde olduğunu, göz barkodu içinde ne olduğunu gösterir.</summary>
public class SorguAkisi : TerminalAkisi
{
    public SorguAkisi() => Talimat = "→ İplik veya göz barkodu okut";
    public override string Ad => "Ürün / göz sorgu";

    public override async Task<Sonuc> OkutAsync(DepoDbContext db, string girdi, CancellationToken ct = default)
    {
        var kod = girdi.Trim().ToUpperInvariant();
        var goz = await db.Gozler.AsNoTracking().FirstOrDefaultAsync(g => g.Kod == kod || g.Barkod == kod, ct);
        if (goz is not null)
        {
            var icerik = await db.StokKayitlari.AsNoTracking().Where(s => s.GozId == goz.Id && s.Miktar > 0)
                .Select(s => new { s.Urun!.Ad, s.LotNo, s.Miktar }).ToListAsync(ct);
            Talimat = $"Göz {goz.Kod}\n" + (icerik.Count == 0 ? "Boş" : string.Join("\n", icerik.Select(i => $"{i.Ad}\n  lot {i.LotNo} · {i.Miktar:#,##0.##} kg")));
            return Sonuc.Tamam();
        }
        var urun = await new StokSorguServisi(db).BarkodlaBulAsync(girdi, ct);
        if (urun is null) return Sonuc.Hata("Barkod bulunamadı.");
        var dagilim = await new StokSorguServisi(db).GozDagilimiAsync(urun.Id, ct);
        Talimat = $"{urun.Ad}\nToplam {dagilim.Sum(d => d.Miktar):#,##0.##} kg\n" +
                  string.Join("\n", dagilim.Take(8).Select(d => $"{d.GozKodu} · {d.LotNo} · {d.Miktar:#,##0.##} kg"));
        return Sonuc.Tamam();
    }

    public override async Task<string> OrnekAsync(DepoDbContext db, CancellationToken ct = default) =>
        await db.Urunler.Where(u => u.AktifMi).OrderBy(u => Guid.NewGuid()).Select(u => u.Barkod).FirstOrDefaultAsync(ct) ?? "";
}
