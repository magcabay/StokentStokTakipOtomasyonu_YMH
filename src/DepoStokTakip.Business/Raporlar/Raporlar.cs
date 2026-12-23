using System.Data;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Raporlar;

/// <summary>Tüm raporların ortak tabanı. Yeni rapor eklemek için bundan türetmek yeterli.</summary>
public abstract class Rapor
{
    public abstract string Ad { get; }
    public abstract string Aciklama { get; }
    public abstract Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default);

    protected static DataTable Tablo(params (string Ad, Type Tip)[] sutunlar)
    {
        var t = new DataTable();
        foreach (var (ad, tip) in sutunlar) t.Columns.Add(ad, tip);
        return t;
    }
}

public class StokDurumRaporu : Rapor
{
    public override string Ad => "Stok durumu";
    public override string Aciklama => "Ürün bazında miktar, minimum seviye ve stok değeri.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var t = Tablo(("Kod", typeof(string)), ("İplik", typeof(string)), ("Elyaf grubu", typeof(string)),
            ("Stok (kg)", typeof(decimal)), ("Bobin", typeof(decimal)), ("Minimum (kg)", typeof(decimal)), ("Değer (₺)", typeof(decimal)), ("Durum", typeof(string)));
        foreach (var s in await new StokSorguServisi(db).ListeAsync(ct))
            t.Rows.Add(s.Sku, s.Ad, s.Kategori, s.Miktar, (decimal)(s.Iplik?.BobinSayisi(s.Miktar) ?? 0), s.MinStok, s.Deger,
                s.Durum switch { StokDurumu.Tukendi => "Tükendi", StokDurumu.Kritik => "Kritik", StokDurumu.Azaliyor => "Azalıyor", _ => "Normal" });
        return t;
    }
}

public class HareketRaporu : Rapor
{
    public override string Ad => "Hareket dökümü";
    public override string Aciklama => "Son 30 günün tüm stok hareketleri.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var baslangic = DateTime.UtcNow.AddDays(-30);
        var hareketler = await db.StokHareketleri.AsNoTracking().Include(h => h.Urun)
            .Where(h => h.Tarih >= baslangic).OrderByDescending(h => h.Tarih).ToListAsync(ct);
        var t = Tablo(("Tarih", typeof(DateTime)), ("Hareket no", typeof(string)), ("İşlem", typeof(string)),
            ("Ürün", typeof(string)), ("Miktar", typeof(decimal)));
        foreach (var h in hareketler)
            t.Rows.Add(h.Tarih.ToLocalTime(), h.HareketNo, Stok.HareketTurAdi.Bul(h.Tur), h.Urun?.Ad, h.Miktar);
        return t;
    }
}

public class EnCokCikanRaporu : Rapor
{
    public override string Ad => "En çok çıkanlar";
    public override string Aciklama => "Son 30 günde kg olarak en çok sevk edilen iplikler.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var baslangic = DateTime.UtcNow.AddDays(-30);
        var cikislar = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().Include(h => h.Urun)
            .Where(h => h.Tarih >= baslangic).ToListAsync(ct);
        var t = Tablo(("Sıra", typeof(decimal)), ("İplik", typeof(string)), ("Çıkan (kg)", typeof(decimal)), ("Sevk sayısı", typeof(decimal)));
        var sira = 0;
        foreach (var g in cikislar.GroupBy(h => h.UrunId).OrderByDescending(g => g.Sum(h => h.Miktar)))
            t.Rows.Add((decimal)++sira, g.First().Urun!.Ad, g.Sum(h => h.Miktar), (decimal)g.Count());
        return t;
    }
}

/// <summary>Her lotun hangi gözde kaç kg olduğunu döker; sayım ve kalite takibinde kullanılır.</summary>
public class LotRaporu : Rapor
{
    public override string Ad => "Lot ve göz dökümü";
    public override string Aciklama => "Depodaki her lotun yeri ve ağırlığı.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var kayitlar = await db.StokKayitlari.AsNoTracking().Include(s => s.Urun).Include(s => s.Goz)
            .Where(s => s.Miktar > 0).ToListAsync(ct);
        var t = Tablo(("İplik", typeof(string)), ("Lot", typeof(string)), ("Göz", typeof(string)), ("Kg", typeof(decimal)));
        foreach (var s in kayitlar.OrderBy(s => s.Urun!.Ad).ThenBy(s => s.LotNo).ThenBy(s => s.Goz!.Kod))
            t.Rows.Add(s.Urun!.Ad, s.LotNo, s.Goz!.Kod, s.Miktar);
        return t;
    }
}

/// <summary>Son 30 günde kim kaç hareket yaptı, kaç kg işledi.</summary>
public class OperatorRaporu : Rapor
{
    public override string Ad => "Operatör performansı";
    public override string Aciklama => "Son 30 günde kullanıcı bazında hareket sayısı ve işlenen kg.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var baslangic = DateTime.UtcNow.AddDays(-30);
        var hareketler = await db.StokHareketleri.AsNoTracking().Where(h => h.Tarih >= baslangic).ToListAsync(ct);
        var adlar = await db.Kullanicilar.AsNoTracking().ToDictionaryAsync(k => k.Id, k => k.AdSoyad, ct);
        var t = Tablo(("Kullanıcı", typeof(string)), ("Giriş", typeof(decimal)), ("Çıkış", typeof(decimal)),
            ("Diğer", typeof(decimal)), ("İşlenen kg", typeof(decimal)), ("Ort. toplama süresi (dk)", typeof(decimal)),
            ("Hatalı okutma", typeof(decimal)), ("Hata oranı (%)", typeof(decimal)));
        var hatalar = (await db.IslemLoglari.AsNoTracking().Where(l => l.Islem == "Hatalı okutma" && l.Tarih >= baslangic).ToListAsync(ct))
            .GroupBy(l => l.KullaniciId ?? 0).ToDictionary(g => g.Key, g => g.Count());
        foreach (var g in hareketler.GroupBy(h => h.KullaniciId))
        {
            // Toplama süresi: aynı siparişte ilk ve son çıkış okutması arası
            var sureler = g.OfType<CikisHareketi>().Where(h => h.SiparisId != null).GroupBy(h => h.SiparisId)
                .Where(s => s.Count() > 1).Select(s => (s.Max(h => h.Tarih) - s.Min(h => h.Tarih)).TotalMinutes).ToList();
            var hata = hatalar.GetValueOrDefault(g.Key ?? 0);
            t.Rows.Add(g.Key is { } id && adlar.TryGetValue(id, out var ad) ? ad : "-",
                (decimal)g.Count(h => h.Tur == HareketTuru.Giris), (decimal)g.Count(h => h.Tur == HareketTuru.Cikis),
                (decimal)g.Count(h => h.Tur is not (HareketTuru.Giris or HareketTuru.Cikis)), g.Sum(h => h.Miktar),
                sureler.Count == 0 ? 0m : Math.Round((decimal)sureler.Average(), 1), (decimal)hata, Math.Round(100m * hata / (hata + g.Count()), 1));
        }
        return t;
    }
}

/// <summary>Tamamlanan sevkiyatlarda planlanan varışa uyum (1 saat tolerans).</summary>
public class TeslimatRaporu : Rapor
{
    public override string Ad => "Zamanında teslim";
    public override string Aciklama => "Taşıyıcı bazında tamamlanan sevkiyatların zamanında varış oranı.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var bitenler = await db.Sevkiyatlar.AsNoTracking().Include(s => s.TasimaAraci)
            .Where(s => s.GercekVaris != null).ToListAsync(ct);
        var t = Tablo(("Taşıyıcı", typeof(string)), ("Sevkiyat", typeof(decimal)), ("Zamanında", typeof(decimal)),
            ("Oran (%)", typeof(decimal)), ("Ort. gecikme (saat)", typeof(decimal)));
        foreach (var g in bitenler.GroupBy(s => s.TasimaAraci!.TasiyiciFirma).OrderBy(g => g.Key))
        {
            var zamaninda = g.Count(s => s.GercekVaris <= s.PlanlananVaris.AddHours(1));
            t.Rows.Add(g.Key, (decimal)g.Count(), (decimal)zamaninda, Math.Round(100m * zamaninda / g.Count(), 1),
                Math.Round((decimal)g.Average(s => Math.Max(0, (s.GercekVaris!.Value - s.PlanlananVaris).TotalHours)), 1));
        }
        return t;
    }
}

/// <summary>Çıkış değerine göre: ilk %80 A, sonraki %15 B, kalanı C sınıfı.</summary>
public class AbcRaporu : Rapor
{
    public override string Ad => "ABC analizi";
    public override string Aciklama => "Son 30 günde en çok ciro yapan ürünler (A en önemli).";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var baslangic = DateTime.UtcNow.AddDays(-30);
        var cikislar = await db.StokHareketleri.AsNoTracking().OfType<CikisHareketi>().Include(h => h.Urun)
            .Where(h => h.Tarih >= baslangic).ToListAsync(ct);
        var urunler = cikislar.GroupBy(h => h.UrunId)
            .Select(g => (g.First().Urun!.Ad, Miktar: g.Sum(h => h.Miktar), Deger: g.Sum(h => h.Miktar * h.Urun!.BirimFiyat)))
            .OrderByDescending(u => u.Deger).ToList();

        var t = Tablo(("Sınıf", typeof(string)), ("Ürün", typeof(string)), ("Çıkan miktar", typeof(decimal)),
            ("Çıkış değeri (₺)", typeof(decimal)), ("Pay (%)", typeof(decimal)));
        var toplam = urunler.Sum(u => u.Deger);
        decimal birikim = 0;
        foreach (var u in urunler)
        {
            t.Rows.Add(Sinif(toplam == 0 ? 1 : birikim / toplam), u.Ad, u.Miktar, u.Deger,
                toplam == 0 ? 0 : Math.Round(100 * u.Deger / toplam, 1));
            birikim += u.Deger;
        }
        return t;
    }

    /// <summary>Üründen ÖNCEKİ birikimli paya göre sınıf.</summary>
    public static string Sinif(decimal oncekiPay) => oncekiPay < 0.80m ? "A" : oncekiPay < 0.95m ? "B" : "C";
}

/// <summary>Dönem sonu envanteri: açılış + giriş − çıkış ± transfer, fire, iade, sayım farkı = kapanış.</summary>
public class DonemRaporu(string ad, DateTime baslangic, DateTime bitis) : Rapor
{
    public override string Ad => ad;
    public override string Aciklama => $"{baslangic.ToLocalTime():dd.MM.yyyy} – {bitis.ToLocalTime():dd.MM.yyyy} arası iplik bazında envanter hareketi (kg ve ₺).";

    public static IEnumerable<DonemRaporu> Hazir(DateTime simdi)
    {
        var ay = new DateTime(simdi.Year, simdi.Month, 1, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();
        var yil = new DateTime(simdi.Year, 1, 1, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();
        var son = DateTime.UtcNow;
        return [new("Aylık envanter (bu ay)", ay, son), new("Aylık envanter (geçen ay)", ay.ToLocalTime().AddMonths(-1).ToUniversalTime(), ay),
            new("Yıllık envanter (bu yıl)", yil, son), new("Yıllık envanter (son 12 ay)", son.AddYears(-1), son)];
    }

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var t = Tablo(("Kod", typeof(string)), ("İplik", typeof(string)), ("Açılış", typeof(decimal)), ("Giriş", typeof(decimal)),
            ("Satış çıkışı", typeof(decimal)), ("Depo transferi", typeof(decimal)), ("Fire / iade", typeof(decimal)), ("Sayım farkı", typeof(decimal)),
            ("Kapanış", typeof(decimal)), ("Kapanış değeri (₺)", typeof(decimal)), ("Sayım farkı (₺)", typeof(decimal)));
        foreach (var s in await HesaplaAsync(db, baslangic, bitis, ct))
            t.Rows.Add(s.Sku, s.UrunAdi, s.Acilis, s.Giris, s.SatisCikisi, s.Transfer, s.FireIade, s.SayimFarki, s.Kapanis,
                s.Kapanis * s.BirimFiyat, s.SayimFarki * s.BirimFiyat);
        return t;
    }

    /// <summary>Dönem envanteri satırları; dönem kapanışı da arşive bunu yazar.</summary>
    public static async Task<List<DonemKapanisSatiri>> HesaplaAsync(DepoDbContext db, DateTime baslangic, DateTime bitis, CancellationToken ct = default)
    {
        var sonuc = new List<DonemKapanisSatiri>();
        var urunler = await db.Urunler.AsNoTracking().OrderBy(u => u.Sku).ToListAsync(ct);
        var stok = await db.StokKayitlari.GroupBy(s => s.UrunId).Select(g => new { g.Key, Kg = g.Sum(s => s.Miktar) }).ToDictionaryAsync(x => x.Key, x => x.Kg, ct);
        // Milyonlarca harekette satırları belleğe çekmemek için toplamlar veritabanında alınır (ürün × tür × dönem içi/sonrası)
        var toplamlar = (await db.StokHareketleri.AsNoTracking().Where(h => h.Tarih >= baslangic)
                .GroupBy(h => new { h.UrunId, Tur = EF.Property<int>(h, "HareketTuru"), Sonra = h.Tarih >= bitis })
                .Select(g => new { g.Key.UrunId, g.Key.Tur, g.Key.Sonra, Miktar = g.Sum(h => h.Miktar) }).ToListAsync(ct))
            .Select(x => (x.UrunId, Tur: (HareketTuru)x.Tur, x.Sonra, Net: HareketYonu.Of((HareketTuru)x.Tur) * x.Miktar)).ToList();
        var sayimlar = (await db.StokHareketleri.AsNoTracking().OfType<SayimDuzeltmeHareketi>().Where(h => h.Tarih >= baslangic)
                .GroupBy(h => new { h.UrunId, Sonra = h.Tarih >= bitis })
                .Select(g => new { g.Key.UrunId, g.Key.Sonra, Fark = g.Sum(h => h.SayilanMiktar - h.SistemMiktari) }).ToListAsync(ct))
            .Select(x => (x.UrunId, Tur: HareketTuru.SayimDuzeltme, x.Sonra, Net: x.Fark));
        var ozet = toplamlar.Concat(sayimlar).ToLookup(x => x.UrunId);

        foreach (var u in urunler)
        {
            var kendi = ozet[u.Id].ToList();
            var donem = kendi.Where(x => !x.Sonra).ToList();
            decimal Net(params HareketTuru[] turler) => donem.Where(x => turler.Contains(x.Tur)).Sum(x => x.Net);
            var kapanis = stok.GetValueOrDefault(u.Id) - kendi.Where(x => x.Sonra).Sum(x => x.Net);
            var acilis = kapanis - donem.Sum(x => x.Net);
            if (acilis == 0 && kapanis == 0 && donem.Count == 0) continue;
            sonuc.Add(new DonemKapanisSatiri
            {
                UrunId = u.Id, Sku = u.Sku, UrunAdi = u.Ad, Acilis = acilis,
                Giris = Net(HareketTuru.Giris, HareketTuru.Iade),
                SatisCikisi = -Net(HareketTuru.Cikis),
                Transfer = Net(HareketTuru.DepoSevk, HareketTuru.DepoKabul),
                FireIade = Net(HareketTuru.Fire, HareketTuru.TedarikciIade),
                SayimFarki = Net(HareketTuru.SayimDuzeltme),
                Kapanis = kapanis, BirimFiyat = u.BirimFiyat
            });
        }
        return sonuc;
    }
}

/// <summary>Kapatılmış dönemin arşivden okunan envanteri: sonradan girilen hareketlerden etkilenmez.</summary>
public class DonemArsivRaporu(DonemKapanisi kapanis) : Rapor
{
    public override string Ad => $"Arşiv: {kapanis.Ad} kapanışı";
    public override string Aciklama => $"{kapanis.Ad} dönemi {kapanis.OlusturmaTarihi.ToLocalTime():dd.MM.yyyy HH:mm} tarihinde kapatıldı; değerler arşivden.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var t = Tablo(("Kod", typeof(string)), ("İplik", typeof(string)), ("Açılış", typeof(decimal)), ("Giriş", typeof(decimal)),
            ("Satış çıkışı", typeof(decimal)), ("Depo transferi", typeof(decimal)), ("Fire / iade", typeof(decimal)), ("Sayım farkı", typeof(decimal)),
            ("Kapanış", typeof(decimal)), ("Kapanış değeri (₺)", typeof(decimal)));
        var satirlar = await db.DonemKapanisSatirlari.AsNoTracking().Where(s => s.DonemKapanisiId == kapanis.Id).OrderBy(s => s.Sku).ToListAsync(ct);
        foreach (var s in satirlar)
            t.Rows.Add(s.Sku, s.UrunAdi, s.Acilis, s.Giris, s.SatisCikisi, s.Transfer, s.FireIade, s.SayimFarki, s.Kapanis, s.Kapanis * s.BirimFiyat);
        return t;
    }
}

public class SayimDogrulukRaporu : Rapor
{
    public override string Ad => "Sayım doğruluğu";
    public override string Aciklama => "Tamamlanan sayımlar: sayılan satır, tam tutan satır, doğruluk oranı ve fark.";

    public override async Task<DataTable> UretAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var t = Tablo(("Sayım", typeof(string)), ("Tür", typeof(string)), ("Tarih", typeof(DateTime)), ("Sayılan satır", typeof(int)),
            ("Tutan satır", typeof(int)), ("Doğruluk %", typeof(decimal)), ("Net fark (kg)", typeof(decimal)));
        var liste = await db.SayimOturumlari.AsNoTracking().Include(o => o.Satirlar)
            .Where(o => o.Durum == Entities.Sayim.SayimDurumu.Tamamlandi).OrderByDescending(o => o.Id).ToListAsync(ct);
        foreach (var o in liste)
        {
            var s = o.Satirlar.Where(x => x.SayilanMiktar != null).ToList();
            if (s.Count == 0) continue;
            var tutan = s.Count(x => x.Fark == 0);
            t.Rows.Add(o.SayimNo, o.Tip switch { Entities.Sayim.SayimTipi.Tam => "Yıllık", Entities.Sayim.SayimTipi.Aylik => "Aylık", _ => "Koridor" },
                (o.Bitis ?? o.Baslangic).ToLocalTime(), s.Count, tutan, Math.Round(tutan * 100m / s.Count, 1), s.Sum(x => x.Fark ?? 0));
        }
        return t;
    }
}