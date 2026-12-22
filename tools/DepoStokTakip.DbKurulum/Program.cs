using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Cariler;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using DepoStokTakip.Entities.Urunler;
using Microsoft.EntityFrameworkCore;

// Kullanım:
//   dotnet run --project tools/DepoStokTakip.DbKurulum            → tabloları oluştur/güncelle, boşsa örnek veri ekle
//   dotnet run --project tools/DepoStokTakip.DbKurulum -- --sifirla → veritabanını silip baştan kur
//   dotnet run --project tools/DepoStokTakip.DbKurulum -- --tarihleri-guncelle → örnek verinin tarihlerini bugüne taşı

var sifirla = args.Contains("--sifirla");
await using var db = DbBaglanti.Olustur();
db.DenetimAcik = false;   // örnek veri işlem izine yazılmaz

Console.WriteLine($"Veritabanı: {db.Database.GetDbConnection().Database}");
if (sifirla)
{
    Console.WriteLine("Veritabanı siliniyor...");
    await db.Database.EnsureDeletedAsync();
}

Console.WriteLine("Tablolar oluşturuluyor / güncelleniyor...");
await db.Database.MigrateAsync();

// Windows VM'deki uygulamanın kullandığı "depo_app" rolü varsa yetkilerini (yeniden) ver.
// Veritabanı --sifirla ile silinince yetkiler de silinir.
await db.Database.ExecuteSqlRawAsync("""
    DO $$ BEGIN
      IF EXISTS (SELECT FROM pg_roles WHERE rolname = 'depo_app') THEN
        EXECUTE format('GRANT CONNECT ON DATABASE %I TO depo_app', current_database());
        GRANT USAGE ON SCHEMA public TO depo_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO depo_app;
        GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO depo_app;
        ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO depo_app;
        ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO depo_app;
      END IF;
    END $$;
    """);

if (await db.Kullanicilar.AnyAsync())
{
    await OrnekSiparisleriEkleAsync(db);
    await OrnekToplamaEkleAsync(db);
    await OrnekIkmalEkleAsync(db);
    await OrnekAsnEkleAsync(db);
    await SirketVerisi.EkleAsync(db);
    if (args.Contains("--tarihleri-guncelle")) await TarihKaydirma.CalistirAsync(db);
    Console.WriteLine("Veri zaten var, örnek veri eklenmedi. Baştan kurmak için: -- --sifirla");
    return;
}

Console.WriteLine("Örnek veri ekleniyor...");
var rnd = new Random(42);

// ---------- Kullanıcılar ----------
var giris = new GirisServisi(db);
await giris.KullaniciOlusturAsync("admin", "Sistem Yöneticisi", "admin123", KullaniciRolu.Yonetici);
await giris.KullaniciOlusturAsync("sorumlu", "Depo Sorumlusu", "sorumlu123", KullaniciRolu.DepoSorumlusu);
await giris.KullaniciOlusturAsync("operator", "Depo Operatörü", "operator123", KullaniciRolu.Operator);

// ---------- Depo yerleşimi ----------
var bina = new AnaDagitimMerkezi { Kod = "BRS1", Ad = DepoStokTakip.Business.Ortak.Firma.KisaAd + " Bursa Deposu", Adres = DepoStokTakip.Business.Ortak.Firma.Adres, GenislikM = 60, UzunlukM = 40 };
var normal = new Bolge { DepoBinasi = bina, Kod = "N", Ad = "İplik Stok Alanı", Tip = BolgeTipi.Normal };
var kabul = new Bolge { DepoBinasi = bina, Kod = "K", Ad = "Mal Kabul ve Kondisyon", Tip = BolgeTipi.MalKabul };
var iade = new Bolge { DepoBinasi = bina, Kod = "I", Ad = "İade / 2. Kalite", Tip = BolgeTipi.Iade };

normal.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(normal,
    new(["A", "B", "C", "D"], KoridorBasinaRaf: 4, KatSayisi: 3, KattakiGozSayisi: 3)));
kabul.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(kabul,
    new(["K"], KoridorBasinaRaf: 1, KatSayisi: 1, KattakiGozSayisi: 4, BaslangicX: 2m, BaslangicY: 28m)));
iade.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(iade,
    new(["I"], KoridorBasinaRaf: 1, KatSayisi: 2, KattakiGozSayisi: 4, BaslangicX: 10m, BaslangicY: 28m)));
bina.Bolgeler.AddRange([normal, kabul, iade]);

bina.Rampalar.AddRange([
    new Rampa { Kod = "R1", Yon = RampaYonu.Gelen },
    new Rampa { Kod = "R2", Yon = RampaYonu.Gelen },
    new Rampa { Kod = "R3", Yon = RampaYonu.HerIkisi },
    new Rampa { Kod = "R4", Yon = RampaYonu.Giden },
    new Rampa { Kod = "R5", Yon = RampaYonu.HerIkisi },
]);
db.DepoBinalari.Add(bina);
await db.SaveChangesAsync();

// ---------- Elyaf grupları ve iplikler ----------
var kat = new Dictionary<string, Kategori>();
foreach (var ad in new[] { "Pamuk", "Polyester", "Viskon ve Modal", "Karışım", "Elastan", "Akrilik ve Yün" })
    kat[ad] = new Kategori { Ad = ad };
db.Kategoriler.AddRange(kat.Values);
await db.SaveChangesAsync();

IplikUrunu I(string sku, string grup, NumaraSistemi sistem, string numara, string harman, EgirmeTipi egirme,
             KullanimAlani alan, decimal fiyat, decimal min, decimal max, string renk = "Ham", decimal bobin = 1.89m)
{
    var iplik = new IplikUrunu
    {
        Sku = sku, Barkod = "869" + rnd.NextInt64(1_000_000_000, 9_999_999_999), KategoriId = kat[grup].Id,
        NumaraSistemi = sistem, Numara = numara, Harman = harman, EgirmeTipi = egirme, KullanimAlani = alan, Renk = renk,
        BobinKg = bobin, KolidekiBobin = 12, BirimFiyat = fiyat, MinStok = min, MaxStok = max,
        // 1 kg ipliğin koli içinde kapladığı yaklaşık hacim
        EnCm = 17, BoyCm = 17, YukseklikCm = 16, AgirlikKg = 1
    };
    iplik.Ad = $"{iplik.NumaraMetni} {harman} {iplik.EgirmeAdi}" + (renk == "Ham" ? "" : $" {renk}");
    return iplik;
}

var urunler = new List<IplikUrunu>
{
    I("PA-3001-P", "Pamuk", NumaraSistemi.Ne, "30/1", "%100 Pamuk", EgirmeTipi.RingPenye, KullanimAlani.Orme, 165, 1500, 7000),
    I("PA-2001-K", "Pamuk", NumaraSistemi.Ne, "20/1", "%100 Pamuk", EgirmeTipi.RingKarde, KullanimAlani.Dokuma, 140, 1200, 6000),
    I("PA-4001-KP", "Pamuk", NumaraSistemi.Ne, "40/1", "%100 Pamuk", EgirmeTipi.Kompakt, KullanimAlani.Orme, 195, 800, 4000),
    I("PA-1001-OE", "Pamuk", NumaraSistemi.Ne, "10/1", "%100 Pamuk", EgirmeTipi.OpenEnd, KullanimAlani.Dokuma, 105, 1000, 5000, bobin: 2.5m),
    I("PA-3001-SY", "Pamuk", NumaraSistemi.Ne, "30/1", "%100 Pamuk", EgirmeTipi.RingPenye, KullanimAlani.Orme, 230, 500, 2500, "Siyah"),
    I("PE-15048", "Polyester", NumaraSistemi.Denye, "150/48", "%100 Polyester", EgirmeTipi.Filament, KullanimAlani.OrmeVeDokuma, 78, 1500, 7000, bobin: 5m),
    I("PE-7536", "Polyester", NumaraSistemi.Denye, "75/36", "%100 Polyester", EgirmeTipi.Filament, KullanimAlani.Dokuma, 92, 800, 4000, bobin: 4m),
    I("VI-3001", "Viskon ve Modal", NumaraSistemi.Ne, "30/1", "%100 Viskon", EgirmeTipi.Vortex, KullanimAlani.Orme, 150, 900, 4500),
    I("MO-4001", "Viskon ve Modal", NumaraSistemi.Ne, "40/1", "%100 Modal", EgirmeTipi.Kompakt, KullanimAlani.Orme, 240, 400, 2000),
    I("KR-PP3001", "Karışım", NumaraSistemi.Ne, "30/1", "%65 Polyester %35 Pamuk", EgirmeTipi.RingKarde, KullanimAlani.OrmeVeDokuma, 128, 1000, 5000),
    I("KR-PV2001", "Karışım", NumaraSistemi.Ne, "20/1", "%50 Pamuk %50 Viskon", EgirmeTipi.OpenEnd, KullanimAlani.Dokuma, 122, 600, 3000),
    I("EL-40D", "Elastan", NumaraSistemi.Denye, "40", "%100 Elastan", EgirmeTipi.Filament, KullanimAlani.Orme, 420, 200, 900, bobin: 0.5m),
    I("AK-2802", "Akrilik ve Yün", NumaraSistemi.Nm, "28/2", "%100 Akrilik", EgirmeTipi.RingKarde, KullanimAlani.Orme, 135, 500, 2500, "Lacivert"),
    I("YN-4802", "Akrilik ve Yün", NumaraSistemi.Nm, "48/2", "%50 Yün %50 Akrilik", EgirmeTipi.RingPenye, KullanimAlani.Dokuma, 385, 300, 1500, "Gri melanj"),
};
db.Urunler.AddRange(urunler);

// ---------- Cariler ----------
var tedarikciler = new List<Tedarikci>
{
    new() { Kod = "T001", Unvan = "Maraş Pamuk İplik A.Ş.", Sehir = "Kahramanmaraş", OrtalamaTedarikSuresiGun = 4 },
    new() { Kod = "T002", Unvan = "Antep Sentetik İplik Ltd.", Sehir = "Gaziantep", OrtalamaTedarikSuresiGun = 3 },
    new() { Kod = "T003", Unvan = "Gujarat Spinning Mills", Sehir = "Ahmedabad", Ulke = "Hindistan", OrtalamaTedarikSuresiGun = 28 },
    new() { Kod = "T004", Unvan = "Uşak Open-End İplik", Sehir = "Uşak", OrtalamaTedarikSuresiGun = 2 },
    new() { Kod = "T005", Unvan = "Rhein Elastic Fasern GmbH", Sehir = "Köln", Ulke = "Almanya", OrtalamaTedarikSuresiGun = 6 },
};
var musteriler = new List<Musteri>
{
    new() { Kod = "M001", Unvan = "Uludağ Örme Kumaş", Sehir = "Bursa" },
    new() { Kod = "M002", Unvan = "Pamukkale Havlu Dokuma", Sehir = "Denizli" },
    new() { Kod = "M003", Unvan = "Merter Triko Sanayi", Sehir = "İstanbul" },
};
db.Cariler.AddRange(tedarikciler);
db.Cariler.AddRange(musteriler);
await db.SaveChangesAsync();

// ---------- Başlangıç stoğu (servis üzerinden, kurallara uyarak) ----------
var stok = new StokHareketServisi(db);
var malKabul = new MalKabulServisi(db, stok, new AyniUrunYaninaStratejisi(db));
var admin = await db.Kullanicilar.FirstAsync(k => k.KullaniciAdi == "admin");
var bugun = DateOnly.FromDateTime(DateTime.Today);

foreach (var urun in urunler)
{
    // Bazı ürünler kritik seviyenin altında başlasın ki uyarılar görünsün
    var hedef = rnd.NextDouble() < 0.25 ? urun.MinStok * 0.6m : urun.MinStok + (urun.MaxStok - urun.MinStok) * (decimal)rnd.NextDouble() * 0.6m;
    var partiSayisi = urun.LotTakibi ? 2 : 1;
    for (var p = 0; p < partiSayisi; p++)
    {
        var miktar = Math.Round(hedef / partiSayisi);
        if (miktar <= 0) continue;

        var sonuc = await malKabul.KabulEtAsync(urun, miktar, admin.Id,
            lotNo: urun.LotTakibi ? $"P{DateTime.Today:yy}-{urun.Id:00}{p + 1:00}" : "",
            skt: urun.SktTakibi ? bugun.AddDays(urun.SogukZincir ? 5 + p * 4 : 120 + p * 60) : null,
            tedarikciId: tedarikciler[rnd.Next(tedarikciler.Count)].Id,
            aciklama: "Açılış stoğu");
        if (!sonuc.Basarili || sonuc.Mesaj.Contains("bulunamadı")) Console.WriteLine($"  ! {urun.Ad}: {sonuc.Mesaj}");
    }
}

// ---------- Son 30 günün hareket geçmişi (tükenme tahmini boş kalmasın) ----------
// Her ürün için 31 gün önce ek bir giriş, sonra her gün dalgalanan çıkışlar. Bugünkü stok değişmez.
foreach (var urun in urunler)
{
    var kayit = await db.StokKayitlari.Where(s => s.UrunId == urun.Id && s.Miktar > 0).OrderBy(s => s.Id).FirstOrDefaultAsync();
    if (kayit is null) continue;

    var gunlukOrtalama = Math.Max(1m, Math.Round(urun.MaxStok / (decimal)rnd.Next(40, 120)));
    var gunluk = Enumerable.Range(0, 30)
        .Select(g => Math.Max(0m, Math.Round(gunlukOrtalama * (decimal)(0.5 + rnd.NextDouble()) * (g % 7 >= 5 ? 0.4m : 1m))))
        .ToArray();
    var ek = gunluk.Sum();
    if (ek <= 0) continue;

    await stok.UygulaAsync(new GirisHareketi
    {
        UrunId = urun.Id, Miktar = ek, HedefGozId = kayit.GozId, LotNo = kayit.LotNo, Skt = kayit.Skt,
        Tarih = DateTime.UtcNow.AddDays(-31), KullaniciId = admin.Id, Aciklama = "Geçmiş veri"
    });
    for (var g = 0; g < 30; g++)
    {
        if (gunluk[g] <= 0) continue;
        await stok.UygulaAsync(new CikisHareketi
        {
            UrunId = urun.Id, Miktar = gunluk[g], KaynakGozId = kayit.GozId, LotNo = kayit.LotNo,
            Tarih = DateTime.UtcNow.AddDays(-30 + g).Date.AddHours(9 + rnd.Next(0, 8)),
            MusteriId = musteriler[rnd.Next(musteriler.Count)].Id, KullaniciId = admin.Id, Aciklama = "Geçmiş veri"
        });
    }
}

// Açılış stoğu geçmişte girilmiş sayılır; son iki haftada da düzenli giriş ve çıkış görünsün
var acilisTarihi = DateTime.UtcNow.AddDays(-45);
await db.StokHareketleri.Where(h => h.Aciklama == "Açılış stoğu").ExecuteUpdateAsync(s => s.SetProperty(h => h.Tarih, acilisTarihi));
for (var gun = 13; gun >= 1; gun -= 2)
{
    var urun = urunler[rnd.Next(urunler.Count)];
    var kayit = await db.StokKayitlari.Where(s => s.UrunId == urun.Id && s.Miktar > 0).FirstAsync();
    var kg = rnd.Next(150, 600);
    var tarih = DateTime.UtcNow.AddDays(-gun).Date.AddHours(10);
    await stok.UygulaAsync(new GirisHareketi { UrunId = urun.Id, Miktar = kg, HedefGozId = kayit.GozId, LotNo = kayit.LotNo, Tarih = tarih, KullaniciId = admin.Id });
    await stok.UygulaAsync(new CikisHareketi { UrunId = urun.Id, Miktar = kg, KaynakGozId = kayit.GozId, LotNo = kayit.LotNo, Tarih = tarih.AddHours(5), KullaniciId = admin.Id });
}

// Bir yıllık geçmiş: her ayın girişi o ayın çıkışlarına eşittir, bugünkü stok değişmez
var gecmis = new List<StokHareket>();
foreach (var urun in urunler)
{
    var kayit = await db.StokKayitlari.Where(s => s.UrunId == urun.Id && s.Miktar > 0).FirstAsync();
    var taban = (double)urun.MinStok / 28;
    for (var ay = 10; ay >= 0; ay--)
    {
        var ayBasi = DateTime.UtcNow.Date.AddDays(-75 - ay * 30);
        var toplam = 0m;
        for (var g = 1; g < 30; g++)
        {
            var tarih = ayBasi.AddDays(g).AddHours(9 + rnd.Next(8));
            if (tarih.DayOfWeek == DayOfWeek.Sunday) continue;
            var mevsim = 1 + 0.35 * Math.Sin(tarih.DayOfYear / 365.0 * 2 * Math.PI) + (tarih.DayOfWeek == DayOfWeek.Saturday ? -0.5 : 0);
            var kg = Math.Round((decimal)(taban * mevsim * (0.6 + rnd.NextDouble() * 0.8)));
            if (kg <= 0) continue;
            toplam += kg;
            gecmis.Add(new CikisHareketi { HareketNo = $"CKS-H{gecmis.Count:000000}", UrunId = urun.Id, Miktar = kg,
                KaynakGozId = kayit.GozId, LotNo = kayit.LotNo, Tarih = tarih, KullaniciId = 1 + rnd.Next(3), MusteriId = musteriler[rnd.Next(musteriler.Count)].Id });
        }
        if (toplam > 0)
            gecmis.Add(new GirisHareketi { HareketNo = $"GRS-H{gecmis.Count:000000}", UrunId = urun.Id, Miktar = toplam,
                HedefGozId = kayit.GozId, LotNo = kayit.LotNo, Tarih = ayBasi.AddHours(8), KullaniciId = 1 + rnd.Next(3) });
    }
}
db.StokHareketleri.AddRange(gecmis);

// Operatör raporu için son hareketler üç kullanıcıya dağıtılır
await db.SaveChangesAsync();
await db.StokHareketleri.Where(h => h.Id % 3 == 1).ExecuteUpdateAsync(s => s.SetProperty(h => h.KullaniciId, 2));
await db.StokHareketleri.Where(h => h.Id % 3 == 2).ExecuteUpdateAsync(s => s.SetProperty(h => h.KullaniciId, 3));

// Tamamlanmış eski sevkiyatlar (zamanında teslim raporu için)
string[] tasiyicilar = ["Hızlı Lojistik", "Güneydoğu Nakliyat", "Marmara Kargo"];
for (var i = 1; i <= 18; i++)
{
    var planlanan = DateTime.UtcNow.AddDays(-i * 6);
    var eski = new Sevkiyat
    {
        SevkiyatNo = $"SVK-E{i:000}", Yon = SevkiyatYonu.Gelen, CariId = tedarikciler[i % 5].Id,
        TasimaAraci = new Tir { TasiyiciFirma = tasiyicilar[i % 3], Plaka = $"16 DEM {100 + i}", SoforAdi = "Demo Sürücü", DorseTipi = DorseTipi.Kapali },
        CikisNoktasi = tedarikciler[i % 5].Sehir ?? "", VarisNoktasi = "Yumak İplik Bursa Deposu", MesafeKm = 700,
        PlanlananCikis = planlanan.AddHours(-14), PlanlananVaris = planlanan, TahminiVaris = planlanan
    };
    var varis = planlanan.AddHours(rnd.Next(100) < 70 + (i % 3) * 8 ? -0.5 : rnd.Next(3, 20));
    foreach (var (durum, saat) in new[] { (SevkiyatDurumu.Yuklendi, -14d), (SevkiyatDurumu.Yolda, -13d), (SevkiyatDurumu.DepoKapisinda, 0d), (SevkiyatDurumu.Rampada, 0.5), (SevkiyatDurumu.Bosaltildi, 2d), (SevkiyatDurumu.Tamamlandi, 3d) })
        eski.DurumDegistir(durum, varis.AddHours(saat));
    db.Sevkiyatlar.Add(eski);
}
await db.SaveChangesAsync();

// ---------- Sevkiyatlar: tır, gemi, uçak ----------
var simdi = DateTime.UtcNow;
var tir = new Tir { TasiyiciFirma = "Hızlı Lojistik", Plaka = "46 ABC 482", SoforAdi = "Mehmet Kaya", DorseTipi = DorseTipi.Tenteli };
var tir2 = new Tir { TasiyiciFirma = "Güneydoğu Nakliyat", Plaka = "27 SZT 107", SoforAdi = "Ali Demir", DorseTipi = DorseTipi.Kapali };
var gemi = new Gemi
{
    TasiyiciFirma = "MSC", GemiAdi = "MSC AURORA", SeferNo = "417W", KonteynerNo = "MSCU 482913-7",
    KonteynerTipi = KonteynerTipi.Kirklik, KalkisLimani = "Mundra", VarisLimani = "Gemlik",
    GumrukDurumu = GumrukDurumu.Bekliyor
};
var ucak = new Ucak
{
    TasiyiciFirma = "Turkish Cargo", UcusNo = "TK6224", AwbNo = "235-48213377",
    KalkisHavalimani = "Köln/Bonn (CGN)", VarisHavalimani = "İstanbul (IST)", KargoKapasitesiKg = 2000
};
var giden = new Tir { TasiyiciFirma = "Hızlı Lojistik", Plaka = "20 HLJ 913", SoforAdi = "Hasan Yılmaz", DorseTipi = DorseTipi.Kapali };
db.TasimaAraclari.AddRange(tir, tir2, gemi, ucak, giden);
await db.SaveChangesAsync();

Sevkiyat S(string no, SevkiyatYonu yon, TasimaAraci arac, Cari cari, string cikis, string varis, decimal km, DateTime planCikis)
{
    var planVaris = arac.TahminiVarisHesapla(planCikis, km);
    return new Sevkiyat
    {
        SevkiyatNo = no, Yon = yon, TasimaAraci = arac, Cari = cari, CikisNoktasi = cikis, VarisNoktasi = varis,
        MesafeKm = km, PlanlananCikis = planCikis, PlanlananVaris = planVaris, TahminiVaris = planVaris,
        AsnNo = yon == SevkiyatYonu.Gelen ? "ASN-" + no[4..] : null
    };
}

IplikUrunu Bul(string sku) => urunler.First(u => u.Sku == sku);

var s1 = S("SVK-0001", SevkiyatYonu.Gelen, tir, tedarikciler[0], "Kahramanmaraş", "Yumak İplik Bursa Deposu", 900, simdi.AddHours(-12));
s1.Kalemler.AddRange([new() { Urun = Bul("PA-3001-P"), BeklenenMiktar = 4000 }, new() { Urun = Bul("PA-2001-K"), BeklenenMiktar = 2500 }]);
s1.DurumDegistir(SevkiyatDurumu.Yuklendi, simdi.AddHours(-12));
s1.DurumDegistir(SevkiyatDurumu.Yolda, simdi.AddHours(-11));

var s2 = S("SVK-0002", SevkiyatYonu.Gelen, gemi, tedarikciler[2], "Ahmedabad", "Yumak İplik Bursa Deposu", 8_500, simdi.AddDays(-12));
s2.Kalemler.Add(new() { Urun = Bul("PA-4001-KP"), BeklenenMiktar = 9000 });
s2.DurumDegistir(SevkiyatDurumu.Yuklendi, simdi.AddDays(-12));
s2.DurumDegistir(SevkiyatDurumu.Yolda, simdi.AddDays(-11));
s2.GecikmeBildir(TimeSpan.FromDays(3), "Süveyş Kanalı'nda bekleme");

var s3 = S("SVK-0003", SevkiyatYonu.Gelen, ucak, tedarikciler[4], "Köln", "Yumak İplik Bursa Deposu", 2_050, simdi.AddHours(2));
s3.Kalemler.Add(new() { Urun = Bul("EL-40D"), BeklenenMiktar = 600 });

var s4 = S("SVK-0004", SevkiyatYonu.Gelen, tir2, tedarikciler[1], "Gaziantep", "Yumak İplik Bursa Deposu", 1_050, simdi.AddHours(-10));
s4.Kalemler.AddRange([new() { Urun = Bul("PE-15048"), BeklenenMiktar = 5000 }, new() { Urun = Bul("PE-7536"), BeklenenMiktar = 2000 }]);

var s5 = S("SVK-0005", SevkiyatYonu.Giden, giden, musteriler[1], "Yumak İplik Bursa Deposu", "Denizli", 430, simdi.AddHours(5));
s5.Kalemler.AddRange([new() { Urun = Bul("PA-2001-K"), BeklenenMiktar = 800 }, new() { Urun = Bul("PA-1001-OE"), BeklenenMiktar = 600 }]);

db.Sevkiyatlar.AddRange(s1, s2, s3, s4, s5);
await db.SaveChangesAsync();

// ---------- Rampa randevuları ----------
var rampa = new RampaRandevuServisi(db);
var r = await db.Rampalar.ToDictionaryAsync(x => x.Kod);
async Task Randevu(string rampaKod, Sevkiyat s, DateTime bas, double saat)
{
    var sonuc = await rampa.OlusturAsync(r[rampaKod].Id, s.Id, bas, bas.AddHours(saat));
    Console.WriteLine($"  Randevu {rampaKod} {s.SevkiyatNo}: {(sonuc.Basarili ? "tamam" : sonuc.Mesaj)}");
}
// Sunumda pano ve takvim dolu görünsün diye randevular bugünün çalışma saatlerine verilir
DateTime Saat(double s) => DateTime.Today.AddHours(s).ToUniversalTime();
await Randevu("R1", s1, Saat(9), 2);
await Randevu("R5", s4, Saat(11), 1.5);
await Randevu("R2", s3, Saat(13.5), 1.5);
await Randevu("R4", s5, Saat(16), 2);

// ---------- Özet ----------
Console.WriteLine();
Console.WriteLine($"Kullanıcı: {await db.Kullanicilar.CountAsync()}  (admin / admin123)");
Console.WriteLine($"Göz: {await db.Gozler.CountAsync()}  Rampa: {await db.Rampalar.CountAsync()}");
Console.WriteLine($"Ürün: {await db.Urunler.CountAsync()}  Cari: {await db.Cariler.CountAsync()}");
Console.WriteLine($"Stok hareketi: {await db.StokHareketleri.CountAsync()}  Dolu göz: {await db.StokKayitlari.CountAsync(s => s.Miktar > 0)}");
Console.WriteLine($"Sevkiyat: {await db.Sevkiyatlar.CountAsync()}  Randevu: {await db.RampaRandevulari.CountAsync()}");

var kritik = await db.Urunler
    .Select(u => new { u.Ad, u.MinStok, Toplam = db.StokKayitlari.Where(s => s.UrunId == u.Id).Sum(s => s.Miktar) })
    .Where(x => x.Toplam < x.MinStok).ToListAsync();
Console.WriteLine($"Kritik stokta: {kritik.Count} ürün → {string.Join(", ", kritik.Select(k => k.Ad))}");

var pano = new DepoStokTakip.Business.Pano.PanoServisi(db);
var ozet = await pano.OzetAsync();
Console.WriteLine($"Pano: doluluk %{ozet.DolulukYuzdesi}, yolda {ozet.YoldakiAracSayisi}, bugün gelen {ozet.BugunGelenAracSayisi} / giden {ozet.BugunGidenAracSayisi}, stok değeri {ozet.ToplamStokDegeri:N0} TL");
foreach (var t in await pano.YakindaTukenecekAsync(5))
    Console.WriteLine($"  Tükenecek: {t.UrunAdi} — stok {t.Stok}, günlük {t.GunlukTuketim}, {(t.KalanGun?.ToString() ?? "?")} gün");
foreach (var rs in await pano.BugunkuRampalarAsync())
    Console.WriteLine($"  Rampa {rs.RampaKodu} {rs.Baslangic:HH:mm} UTC {rs.TasimaTuru} {rs.AracTanimi} {rs.Yon} {rs.Durum}");
await OrnekSiparisleriEkleAsync(db);
await OrnekToplamaEkleAsync(db);
await OrnekIkmalEkleAsync(db);
await OrnekAsnEkleAsync(db);
await SirketVerisi.EkleAsync(db);
Console.WriteLine("Kurulum tamam.");

// Paketleme ekranı boş açılmasın diye en düşük öncelikli örnek sipariş toplanmış hale getirilir
static async Task OrnekToplamaEkleAsync(DepoDbContext db)
{
    if (await db.StokHareketleri.OfType<CikisHareketi>().AnyAsync(h => h.SiparisId != null)) return;
    var siparis = await db.Siparisler.OfType<SatisSiparisi>().FirstOrDefaultAsync(s => s.SiparisNo == "SS-0005");
    if (siparis is null) return;
    var servis = new DepoStokTakip.Business.Siparisler.SatisSiparisServisi(db, new DepoStokTakip.Business.Stok.StokHareketServisi(db));
    var sonuc = await servis.ToplamayiOnaylaAsync(siparis.Id, null);
    Console.WriteLine($"Örnek toplama ({siparis.SiparisNo}): {sonuc.Mesaj}");
}

// İkmal ekranında görev görünsün diye iki ipliğin toplama gözündeki malı boş bir üst göze kaldırılır
static async Task OrnekIkmalEkleAsync(DepoDbContext db)
{
    const string aciklama = "Üst rafa kaldırma";
    if (await db.StokHareketleri.OfType<TransferHareketi>().AnyAsync(h => h.Aciklama == aciklama)) return;
    var stok = new DepoStokTakip.Business.Stok.StokHareketServisi(db);
    var bos = await db.Gozler.Where(g => g.Tip == GozTipi.Yedek && !g.Kilitli && g.Raf!.Bolge!.Tip == BolgeTipi.Normal
        && !db.StokKayitlari.Any(s => s.GozId == g.Id && s.Miktar > 0)).OrderBy(g => g.Kod).ToListAsync();
    var asagida = await db.StokKayitlari.AsNoTracking().Where(s => s.Miktar > 0 && s.Goz!.Tip == GozTipi.Toplama
        && s.Goz.Raf!.Bolge!.Tip == BolgeTipi.Normal).ToListAsync();
    var sira = 0;
    foreach (var grup in asagida.GroupBy(s => s.UrunId).OrderBy(g => g.Count()).Take(2))
        foreach (var s in grup)
        {
            if (sira >= bos.Count) return;
            await stok.UygulaAsync(new TransferHareketi
            {
                HareketNo = $"IKM-{sira + 1:000}", UrunId = s.UrunId, LotNo = s.LotNo, Miktar = s.Miktar,
                KaynakGozId = s.GozId, HedefGozId = bos[sira++].Id, Aciklama = aciklama
            });
        }
    Console.WriteLine($"Örnek ikmal durumu hazırlandı ({sira} hareket).");
}

// Mal kabul ekranında seçilebilecek, depo kapısında bekleyen bir gelen sevkiyat
static async Task OrnekAsnEkleAsync(DepoDbContext db)
{
    if (await db.Sevkiyatlar.AnyAsync(s => s.SevkiyatNo == "SVK-ASN-1")) return;
    var arac = await db.TasimaAraclari.OfType<DepoStokTakip.Entities.Lojistik.Tir>().FirstAsync();
    var tedarikci = await db.Tedarikciler.OrderBy(t => t.Kod).FirstAsync();
    var urunler = await db.Urunler.OrderBy(u => u.Sku).Take(3).ToListAsync();
    var s = new DepoStokTakip.Entities.Lojistik.Sevkiyat
    {
        SevkiyatNo = "SVK-ASN-1", AsnNo = "ASN-2026-0451", Yon = DepoStokTakip.Entities.Lojistik.SevkiyatYonu.Gelen,
        TasimaAraciId = arac.Id, CariId = tedarikci.Id, CikisNoktasi = "Kahramanmaraş", VarisNoktasi = "Yumak İplik Bursa Deposu", MesafeKm = 980,
        PlanlananCikis = DateTime.UtcNow.AddDays(-2), PlanlananVaris = DateTime.UtcNow, TahminiVaris = DateTime.UtcNow
    };
    var kg = 400m;
    foreach (var u in urunler) s.Kalemler.Add(new DepoStokTakip.Entities.Lojistik.SevkiyatKalemi { UrunId = u.Id, BeklenenMiktar = kg -= 60 });
    foreach (var d in new[] { DepoStokTakip.Entities.Lojistik.SevkiyatDurumu.Yuklendi, DepoStokTakip.Entities.Lojistik.SevkiyatDurumu.Yolda,
                 DepoStokTakip.Entities.Lojistik.SevkiyatDurumu.DepoKapisinda })
        s.DurumDegistir(d, DateTime.UtcNow);
    db.Sevkiyatlar.Add(s);
    await db.SaveChangesAsync();
    Console.WriteLine("Örnek ASN eklendi (SVK-ASN-1).");
}

static async Task OrnekSiparisleriEkleAsync(DepoDbContext db)
{
    if (await db.Siparisler.OfType<SatisSiparisi>().AnyAsync()) return;
    var musteriler = await db.Musteriler.OrderBy(m => m.Kod).ToListAsync();
    var urunler = await db.Urunler.Where(u => db.StokKayitlari.Any(s => s.UrunId == u.Id && s.Miktar > 20))
        .OrderBy(u => u.Id).ToListAsync();
    if (musteriler.Count == 0 || urunler.Count < 6) return;

    var oncelikler = new[] { SiparisOnceligi.Acil, SiparisOnceligi.Yuksek, SiparisOnceligi.Normal, SiparisOnceligi.Normal, SiparisOnceligi.Dusuk };
    for (var i = 0; i < oncelikler.Length; i++)
    {
        var siparis = new SatisSiparisi
        {
            SiparisNo = $"SS-{i + 1:0000}", CariId = musteriler[i % musteriler.Count].Id, Oncelik = oncelikler[i],
            Durum = SiparisDurumu.Onaylandi, Tarih = DateTime.UtcNow.AddDays(-i), IstenenTarih = DateTime.UtcNow.AddDays(i + 1)
        };
        for (var k = 0; k < 2 + i % 3; k++)
        {
            var urun = urunler[(i * 3 + k) % urunler.Count];
            siparis.Kalemler.Add(new SiparisKalemi { UrunId = urun.Id, Miktar = 120 + k * 90 + i * 40, BirimFiyat = urun.BirimFiyat });
        }
        db.Siparisler.Add(siparis);
    }
    await db.SaveChangesAsync();
    Console.WriteLine("Örnek satış siparişleri eklendi.");
}
