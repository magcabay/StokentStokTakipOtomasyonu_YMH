using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Pano;

/// <summary>Yapılacak bir iş; Sayfa, işin yapılacağı ekranın anahtarıdır.</summary>
public record Gorev(string Tur, string Aciklama, string Sayfa);

/// <summary>Bir birimin iş listesini üreten kaynak. Yeni iş türü için bundan türetmek yeterli (çok biçimlilik).</summary>
public abstract class GorevKaynagi(Birim birim)
{
    public Birim Birim => birim;
    public abstract Task<IEnumerable<Gorev>> UretAsync(DepoDbContext db, StokHareketServisi stok, CancellationToken ct);
}

public class ToplamaGorevleri() : GorevKaynagi(Birim.ToplamaPaketleme)
{
    public override async Task<IEnumerable<Gorev>> UretAsync(DepoDbContext db, StokHareketServisi stok, CancellationToken ct) =>
        (await new SatisSiparisServisi(db, stok).AcikSiparislerAsync(ct)).Select(s => new Gorev("Toplama", $"{s.SiparisNo} · {s.Cari?.Unvan}", "cikis"));
}

public class IkmalGorevleri() : GorevKaynagi(Birim.Depolama)
{
    public override async Task<IEnumerable<Gorev>> UretAsync(DepoDbContext db, StokHareketServisi stok, CancellationToken ct) =>
        (await new IkmalServisi(db, stok).OnerilerAsync()).Select(g => new Gorev("İkmal", $"{g.Kaynak} → {g.Hedef} · {g.Iplik}", "paket"));
}

public class KabulGorevleri() : GorevKaynagi(Birim.MalKabul)
{
    public override async Task<IEnumerable<Gorev>> UretAsync(DepoDbContext db, StokHareketServisi stok, CancellationToken ct) =>
        (await new AsnKabulServisi(db, stok).BekleyenlerAsync()).Select(s => new Gorev("Mal kabul", $"{s.SevkiyatNo} · {s.Cari?.Unvan}", "giris"));
}

public class SevkiyatGorevleri() : GorevKaynagi(Birim.Sevkiyat)
{
    public override async Task<IEnumerable<Gorev>> UretAsync(DepoDbContext db, StokHareketServisi stok, CancellationToken ct) =>
        (await db.Sevkiyatlar.AsNoTracking().Include(s => s.Cari)
            .Where(s => s.Yon == SevkiyatYonu.Giden && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal).ToListAsync(ct))
        .Select(s => new Gorev("Sevkiyat", $"{s.SevkiyatNo} · {s.Cari?.Unvan}", "sevkiyat"));
}

public class KaliteGorevleri() : GorevKaynagi(Birim.KaliteSayim)
{
    public override async Task<IEnumerable<Gorev>> UretAsync(DepoDbContext db, StokHareketServisi stok, CancellationToken ct) =>
        (await db.StokKayitlari.Where(k => k.Miktar > 0 && k.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Iade)
            .Select(k => new { k.Urun!.Ad, k.Goz!.Kod }).ToListAsync(ct))
        .Select(k => new Gorev("Kalite", $"{k.Kod} · {k.Ad}", "depo"));
}

/// <summary>Panodaki "Görevlerim": herkes yalnız kendi biriminin işini görür, birimi olmayan personel hepsini.</summary>
public class GorevServisi(DepoDbContext db)
{
    private static readonly GorevKaynagi[] Kaynaklar =
        [new ToplamaGorevleri(), new IkmalGorevleri(), new KabulGorevleri(), new SevkiyatGorevleri(), new KaliteGorevleri()];

    public async Task<List<Gorev>> ListeAsync(Birim? birim, CancellationToken ct = default)
    {
        var stok = new StokHareketServisi(db);
        var secilen = Kaynaklar.Where(k => k.Birim == birim).ToArray();
        var liste = new List<Gorev>();
        foreach (var k in secilen.Length > 0 ? secilen : Kaynaklar) liste.AddRange(await k.UretAsync(db, stok, ct));
        return liste;
    }
}
