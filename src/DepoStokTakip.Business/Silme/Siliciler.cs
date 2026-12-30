using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Silme;

// Kartlar bütün depolarda ortaktır: denetimler depo süzgecini kaldırarak (IgnoreQueryFilters) her depoya bakar.

public class UrunSilici(DepoDbContext db) : KayitSilici<Urun>(db)
{
    protected override string Ad(Urun u) => $"{u.Sku} · {u.Ad}";

    protected override async Task<string?> EngelAsync(Urun u, CancellationToken ct)
    {
        var stok = await Db.StokKayitlari.IgnoreQueryFilters().Where(s => s.UrunId == u.Id).SumAsync(s => s.Miktar, ct);
        if (stok > 0) return $"{u.Sku} için depolarda {stok:#,##0.##} kg stok var. Önce stoğu çıkın, sonra silin.";
        if (await Db.SiparisKalemleri.IgnoreQueryFilters().AnyAsync(k => k.UrunId == u.Id
                && k.Siparis!.Durum != SiparisDurumu.Tamamlandi && k.Siparis.Durum != SiparisDurumu.Iptal, ct))
            return $"{u.Sku} açık bir siparişte. Önce siparişi tamamlayın veya iptal edin.";
        if (await Db.SevkiyatKalemleri.IgnoreQueryFilters().AnyAsync(k => k.UrunId == u.Id
                && k.Sevkiyat!.Durum != SevkiyatDurumu.Tamamlandi && k.Sevkiyat.Durum != SevkiyatDurumu.Iptal, ct))
            return $"{u.Sku} devam eden bir sevkiyatta.";
        return await Db.DepoTransferleri.AnyAsync(t => t.UrunId == u.Id
                && (t.Durum == TransferDurumu.Istendi || t.Durum == TransferDurumu.Yolda), ct)
            ? $"{u.Sku} devam eden bir depo transferinde." : null;
    }

    protected override async Task<bool> KullanildiMiAsync(Urun u, CancellationToken ct) =>
        await Db.StokHareketleri.IgnoreQueryFilters().AnyAsync(h => h.UrunId == u.Id, ct)
        || await Db.StokKayitlari.IgnoreQueryFilters().AnyAsync(s => s.UrunId == u.Id, ct)
        || await Db.SiparisKalemleri.IgnoreQueryFilters().AnyAsync(k => k.UrunId == u.Id, ct)
        || await Db.SevkiyatKalemleri.IgnoreQueryFilters().AnyAsync(k => k.UrunId == u.Id, ct)
        || await Db.SayimSatirlari.IgnoreQueryFilters().AnyAsync(s => s.UrunId == u.Id, ct)
        || await Db.DonemKapanisSatirlari.IgnoreQueryFilters().AnyAsync(s => s.UrunId == u.Id, ct)
        || await Db.DepoTransferleri.AnyAsync(t => t.UrunId == u.Id, ct);
}

public class CariSilici(DepoDbContext db) : KayitSilici<Cari>(db)
{
    protected override string Ad(Cari c) => $"{c.Kod} · {c.Unvan}";

    protected override async Task<string?> EngelAsync(Cari c, CancellationToken ct)
    {
        if (await Db.Siparisler.IgnoreQueryFilters().AnyAsync(s => s.CariId == c.Id
                && s.Durum != SiparisDurumu.Tamamlandi && s.Durum != SiparisDurumu.Iptal, ct))
            return $"{c.Unvan} için açık sipariş var. Önce siparişi tamamlayın veya iptal edin.";
        return await Db.Sevkiyatlar.IgnoreQueryFilters().AnyAsync(s => s.CariId == c.Id
                && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal, ct)
            ? $"{c.Unvan} için devam eden sevkiyat var." : null;
    }

    protected override async Task<bool> KullanildiMiAsync(Cari c, CancellationToken ct) =>
        await Db.Siparisler.IgnoreQueryFilters().AnyAsync(s => s.CariId == c.Id, ct)
        || await Db.Sevkiyatlar.IgnoreQueryFilters().AnyAsync(s => s.CariId == c.Id, ct)
        || await Db.StokHareketleri.IgnoreQueryFilters().OfType<GirisHareketi>().AnyAsync(h => h.TedarikciId == c.Id, ct)
        || await Db.StokHareketleri.IgnoreQueryFilters().OfType<TedarikciIadeHareketi>().AnyAsync(h => h.TedarikciId == c.Id, ct)
        || await Db.StokHareketleri.IgnoreQueryFilters().OfType<CikisHareketi>().AnyAsync(h => h.MusteriId == c.Id, ct)
        || await Db.StokHareketleri.IgnoreQueryFilters().OfType<IadeHareketi>().AnyAsync(h => h.MusteriId == c.Id, ct);
}

public class AracSilici(DepoDbContext db) : KayitSilici<TasimaAraci>(db)
{
    protected override string Ad(TasimaAraci a) => $"{a.Tanim} · {a.TasiyiciFirma}";

    protected override async Task<string?> EngelAsync(TasimaAraci a, CancellationToken ct) =>
        await Db.Sevkiyatlar.IgnoreQueryFilters().AnyAsync(s => s.TasimaAraciId == a.Id
            && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal, ct)
            ? $"{a.Tanim} devam eden bir sevkiyatta." : null;

    protected override Task<bool> KullanildiMiAsync(TasimaAraci a, CancellationToken ct) =>
        Db.Sevkiyatlar.IgnoreQueryFilters().AnyAsync(s => s.TasimaAraciId == a.Id, ct);
}

/// <summary>İşten ayrılan kişi giriş yapamaz ve listelerden çıkar; yaptığı işlemlerde adı görünmeye devam eder.</summary>
public class PersonelSilici(DepoDbContext db, Kullanici yapan) : KayitSilici<Kullanici>(db)
{
    protected override string Ad(Kullanici k) => $"{k.AdSoyad} ({k.KullaniciAdi})";
    protected override string PasifAciklamasi =>
        "İşlem geçmişi olduğu için işten ayrıldı olarak işaretlenecek: programa giremez, listede görünmez, eski işlemleri korunur.";
    protected override string PasifSonucu => "işten ayrıldı olarak işaretlendi";

    protected override IQueryable<Kullanici> Kapsam =>
        YetkiProfili.Icin(yapan).TumDepolar ? Db.Kullanicilar : Db.Kullanicilar.Where(k => k.DepoId == yapan.DepoId);

    protected override Task<string?> EngelAsync(Kullanici k, CancellationToken ct) =>
        Task.FromResult(DepoYonetimServisi.YetkiEngeli(yapan, k));

    protected override async Task<bool> KullanildiMiAsync(Kullanici k, CancellationToken ct) =>
        k.SonGirisTarihi is not null
        || await Db.IslemLoglari.AnyAsync(l => l.KullaniciId == k.Id, ct)
        || await Db.DegisiklikKayitlari.AnyAsync(d => d.KullaniciId == k.Id, ct)
        || await Db.StokHareketleri.IgnoreQueryFilters().AnyAsync(h => h.KullaniciId == k.Id, ct)
        || await Db.SevkiyatDurumKayitlari.AnyAsync(s => s.KullaniciId == k.Id, ct)
        || await Db.SayimSatirlari.IgnoreQueryFilters().AnyAsync(s => s.SayanKullaniciId == k.Id, ct)
        || await Db.DonemKapanislari.IgnoreQueryFilters().AnyAsync(d => d.KapatanKullaniciId == k.Id, ct)
        || await Db.DepoTransferleri.AnyAsync(t => t.IsteyenId == k.Id, ct);

    protected override async Task<string?> GeriAlmaEngeliAsync(Kullanici k, CancellationToken ct) =>
        DepoYonetimServisi.YetkiEngeli(yapan, k)
        ?? await new DepoYonetimServisi(Db).GorevEngeliAsync(yapan, k.DepoId, k.Rol, k.Birim, k.Id, ct);
}

public class DepoSilici(DepoDbContext db) : KayitSilici<DepoBinasi>(db)
{
    protected override string Ad(DepoBinasi d) => $"{d.Kod} · {d.Ad}";
    protected override string PasifAciklamasi => "Geçmiş kaydı olduğu için depo kapatılacak; listelerden çıkar, eski işlemleri korunur.";
    protected override string PasifSonucu => "kapatıldı";

    protected override async Task<string?> EngelAsync(DepoBinasi d, CancellationToken ct)
    {
        if (await Db.DepoBinalari.CountAsync(x => x.AktifMi, ct) <= 1) return "Son açık depo kapatılamaz.";
        if (await Db.StokKayitlari.IgnoreQueryFilters().AnyAsync(s => s.Miktar > 0 && s.Goz!.Raf!.Bolge!.DepoBinasiId == d.Id, ct))
            return $"{d.Ad} içinde stok var. Önce malı başka depoya aktarın.";
        if (await Db.Siparisler.IgnoreQueryFilters().AnyAsync(s => s.DepoId == d.Id
                && s.Durum != SiparisDurumu.Tamamlandi && s.Durum != SiparisDurumu.Iptal, ct)) return $"{d.Ad} için açık sipariş var.";
        if (await Db.Sevkiyatlar.IgnoreQueryFilters().AnyAsync(s => s.DepoId == d.Id
                && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal, ct)) return $"{d.Ad} için devam eden sevkiyat var.";
        if (await Db.DepoTransferleri.AnyAsync(t => (t.KaynakDepoId == d.Id || t.HedefDepoId == d.Id)
                && (t.Durum == TransferDurumu.Istendi || t.Durum == TransferDurumu.Yolda), ct)) return $"{d.Ad} için devam eden transfer var.";
        var kisi = await Db.Kullanicilar.CountAsync(k => k.AktifMi && k.DepoId == d.Id, ct);
        return kisi > 0 ? $"{d.Ad} içinde {kisi} personel kayıtlı. Önce personel kayıtlarını kaldırın." : null;
    }

    protected override async Task<bool> KullanildiMiAsync(DepoBinasi d, CancellationToken ct) =>
        await Db.StokHareketleri.IgnoreQueryFilters().AnyAsync(h => h.DepoId == d.Id, ct)
        || await Db.StokKayitlari.IgnoreQueryFilters().AnyAsync(s => s.Goz!.Raf!.Bolge!.DepoBinasiId == d.Id, ct)
        || await Db.Siparisler.IgnoreQueryFilters().AnyAsync(s => s.DepoId == d.Id, ct)
        || await Db.Sevkiyatlar.IgnoreQueryFilters().AnyAsync(s => s.DepoId == d.Id, ct)
        || await Db.SayimOturumlari.IgnoreQueryFilters().AnyAsync(s => s.DepoId == d.Id, ct)
        || await Db.DonemKapanislari.IgnoreQueryFilters().AnyAsync(s => s.DepoId == d.Id, ct)
        || await Db.DepoTransferleri.AnyAsync(t => t.KaynakDepoId == d.Id || t.HedefDepoId == d.Id, ct)
        || await Db.Kullanicilar.AnyAsync(k => k.DepoId == d.Id, ct);

    /// <summary>Bölge, raf, göz, rampa ve rampa kameraları veritabanında depoyla birlikte silinir; forklift kameraları bağımsızdır.</summary>
    protected override async Task KaldirAsync(DepoBinasi d, CancellationToken ct)
    {
        Db.Kameralar.RemoveRange(await Db.Kameralar.IgnoreQueryFilters().OfType<ForkliftKamerasi>().Where(k => k.DepoId == d.Id).ToListAsync(ct));
        Db.DepoBinalari.Remove(d);
    }
}
