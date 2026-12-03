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

var sifirla = args.Contains("--sifirla");
await using var db = DbBaglanti.Olustur();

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
var bina = new DepoBinasi { Kod = "IST1", Ad = "İstanbul Ana Depo", Adres = "Tuzla OSB", GenislikM = 60, UzunlukM = 40 };
var normal = new Bolge { DepoBinasi = bina, Kod = "N", Ad = "Genel Depolama", Tip = BolgeTipi.Normal };
var soguk = new Bolge { DepoBinasi = bina, Kod = "S", Ad = "Soğuk Oda", Tip = BolgeTipi.Soguk };
var kabul = new Bolge { DepoBinasi = bina, Kod = "K", Ad = "Mal Kabul Alanı", Tip = BolgeTipi.MalKabul };
var iade = new Bolge { DepoBinasi = bina, Kod = "I", Ad = "İade Alanı", Tip = BolgeTipi.Iade };

normal.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(normal,
    new(["A", "B", "C", "D"], KoridorBasinaRaf: 6, KatSayisi: 4, KattakiGozSayisi: 3)));
soguk.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(soguk,
    new(["S"], KoridorBasinaRaf: 3, KatSayisi: 3, KattakiGozSayisi: 3, BaslangicX: 40m, BaslangicY: 4m)));
kabul.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(kabul,
    new(["K"], KoridorBasinaRaf: 1, KatSayisi: 1, KattakiGozSayisi: 4, BaslangicX: 2m, BaslangicY: 36m)));
iade.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(iade,
    new(["I"], KoridorBasinaRaf: 1, KatSayisi: 1, KattakiGozSayisi: 2, BaslangicX: 10m, BaslangicY: 36m)));
bina.Bolgeler.AddRange([normal, soguk, kabul, iade]);

bina.Rampalar.AddRange([
    new Rampa { Kod = "R1", Yon = RampaYonu.Gelen },
    new Rampa { Kod = "R2", Yon = RampaYonu.Gelen },
    new Rampa { Kod = "R3", Yon = RampaYonu.HerIkisi },
    new Rampa { Kod = "R4", Yon = RampaYonu.Giden },
    new Rampa { Kod = "R5", Yon = RampaYonu.HerIkisi, SogukRampa = true },
]);
db.DepoBinalari.Add(bina);
await db.SaveChangesAsync();

// ---------- Kategoriler ve ürünler ----------
var kat = new Dictionary<string, Kategori>();
foreach (var ad in new[] { "Bağlantı Elemanları", "Ambalaj", "Elektrik", "Gıda", "Temizlik", "Kırtasiye" })
    kat[ad] = new Kategori { Ad = ad };
db.Kategoriler.AddRange(kat.Values);
await db.SaveChangesAsync();

Urun U(string sku, string ad, string kategori, Birim birim, decimal fiyat, decimal en, decimal boy, decimal yuk,
       decimal kg, decimal min, decimal max, bool lot = false, bool skt = false, bool sogukZ = false) => new()
{
    Sku = sku, Barkod = "869" + rnd.NextInt64(1_000_000_000, 9_999_999_999), Ad = ad, KategoriId = kat[kategori].Id,
    Birim = birim, BirimFiyat = fiyat, EnCm = en, BoyCm = boy, YukseklikCm = yuk, AgirlikKg = kg,
    MinStok = min, MaxStok = max, LotTakibi = lot, SktTakibi = skt, SogukZincir = sogukZ
};

var urunler = new List<Urun>
{
    U("VID-M8", "Vida M8 (100'lü kutu)", "Bağlantı Elemanları", Birim.Kutu, 85, 12, 8, 5, 0.9m, 200, 2000),
    U("VID-M6", "Vida M6 (100'lü kutu)", "Bağlantı Elemanları", Birim.Kutu, 65, 12, 8, 5, 0.7m, 150, 1500),
    U("SOM-M8", "Somun M8 (200'lü kutu)", "Bağlantı Elemanları", Birim.Kutu, 55, 10, 8, 5, 0.8m, 100, 1200),
    U("DUB-10", "Dübel 10 mm (50'li)", "Bağlantı Elemanları", Birim.Kutu, 40, 10, 6, 4, 0.2m, 100, 1000),
    U("KOL-4030", "Koli 40x30x30", "Ambalaj", Birim.Adet, 12, 40, 30, 2, 0.4m, 500, 5000),
    U("KOL-6040", "Koli 60x40x40", "Ambalaj", Birim.Adet, 18, 60, 40, 2, 0.7m, 300, 3000),
    U("BNT-48", "Koli bandı 48 mm", "Ambalaj", Birim.Adet, 22, 10, 10, 5, 0.15m, 400, 4000),
    U("STR-500", "Streç film 500 mm", "Ambalaj", Birim.Adet, 145, 50, 10, 10, 2.5m, 60, 600),
    U("KBL-NYA25", "NYA kablo 2,5 mm² (100 m)", "Elektrik", Birim.Adet, 950, 30, 30, 10, 3.2m, 40, 400),
    U("PRZ-3LU", "Üçlü priz", "Elektrik", Birim.Adet, 120, 25, 8, 5, 0.3m, 80, 800),
    U("LED-9W", "LED ampul 9W", "Elektrik", Birim.Adet, 45, 6, 6, 12, 0.08m, 200, 2000),
    U("SIG-16A", "Sigorta 16A", "Elektrik", Birim.Adet, 95, 2, 8, 9, 0.12m, 100, 1000),
    U("SUT-1L", "Süt 1 L", "Gıda", Birim.Adet, 38, 7, 7, 20, 1.05m, 300, 3000, lot: true, skt: true, sogukZ: true),
    U("YOG-1KG", "Yoğurt 1 kg", "Gıda", Birim.Adet, 62, 12, 12, 10, 1.05m, 200, 2000, lot: true, skt: true, sogukZ: true),
    U("MAK-500", "Makarna 500 g", "Gıda", Birim.Adet, 24, 20, 8, 4, 0.5m, 500, 5000, lot: true, skt: true),
    U("PIR-1KG", "Pirinç 1 kg", "Gıda", Birim.Adet, 58, 20, 12, 6, 1m, 300, 3000, lot: true, skt: true),
    U("DET-5L", "Yüzey temizleyici 5 L", "Temizlik", Birim.Adet, 110, 20, 15, 30, 5.3m, 100, 1000, lot: true),
    U("ELD-L", "İş eldiveni (L)", "Temizlik", Birim.Adet, 35, 25, 12, 3, 0.1m, 200, 2000),
    U("A4-500", "A4 fotokopi kağıdı (500'lü)", "Kırtasiye", Birim.Koli, 175, 30, 21, 5, 2.4m, 150, 1500),
    U("KLM-MAV", "Tükenmez kalem mavi (50'li)", "Kırtasiye", Birim.Kutu, 140, 16, 10, 4, 0.4m, 50, 500),
};
db.Urunler.AddRange(urunler);

// ---------- Cariler ----------
var tedarikciler = new List<Tedarikci>
{
    new() { Kod = "T001", Unvan = "Anadolu Bağlantı Elemanları A.Ş.", Sehir = "Bursa", OrtalamaTedarikSuresiGun = 3 },
    new() { Kod = "T002", Unvan = "Ege Ambalaj San. Ltd.", Sehir = "İzmir", OrtalamaTedarikSuresiGun = 4 },
    new() { Kod = "T003", Unvan = "Shenzhen Lighting Co.", Sehir = "Shenzhen", Ulke = "Çin", OrtalamaTedarikSuresiGun = 35 },
    new() { Kod = "T004", Unvan = "Trakya Süt Ürünleri", Sehir = "Tekirdağ", OrtalamaTedarikSuresiGun = 1 },
    new() { Kod = "T005", Unvan = "Rhein Elektrotechnik GmbH", Sehir = "Köln", Ulke = "Almanya", OrtalamaTedarikSuresiGun = 6 },
};
var musteriler = new List<Musteri>
{
    new() { Kod = "M001", Unvan = "Yapı Market Kadıköy", Sehir = "İstanbul" },
    new() { Kod = "M002", Unvan = "Başkent İnşaat Malzemeleri", Sehir = "Ankara" },
    new() { Kod = "M003", Unvan = "Marmara Süpermarketler", Sehir = "Kocaeli" },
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
    var hedef = rnd.NextDouble() < 0.2 ? urun.MinStok * 0.6m : urun.MinStok + (urun.MaxStok - urun.MinStok) * (decimal)rnd.NextDouble() * 0.6m;
    var partiSayisi = urun.LotTakibi ? 2 : 1;
    for (var p = 0; p < partiSayisi; p++)
    {
        var miktar = Math.Round(hedef / partiSayisi);
        if (miktar <= 0) continue;

        var sonuc = await malKabul.KabulEtAsync(urun, miktar, admin.Id,
            lotNo: urun.LotTakibi ? $"L{DateTime.Today:yyMM}{p + 1:00}" : "",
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

// ---------- Sevkiyatlar: tır, gemi, uçak ----------
var simdi = DateTime.UtcNow;
var tir = new Tir { TasiyiciFirma = "Hızlı Lojistik", Plaka = "16 ABC 482", SoforAdi = "Mehmet Kaya", DorseTipi = DorseTipi.Tenteli };
var frigo = new Tir { TasiyiciFirma = "Soğuk Zincir Taşımacılık", Plaka = "59 SZT 107", SoforAdi = "Ali Demir", DorseTipi = DorseTipi.Frigo, PaletKapasitesi = 26 };
var gemi = new Gemi
{
    TasiyiciFirma = "MSC", GemiAdi = "MSC AURORA", SeferNo = "417W", KonteynerNo = "MSCU 482913-7",
    KonteynerTipi = KonteynerTipi.Kirklik, KalkisLimani = "Shenzhen (Yantian)", VarisLimani = "Ambarlı",
    GumrukDurumu = GumrukDurumu.Bekliyor
};
var ucak = new Ucak
{
    TasiyiciFirma = "Turkish Cargo", UcusNo = "TK6224", AwbNo = "235-48213377",
    KalkisHavalimani = "Köln/Bonn (CGN)", VarisHavalimani = "İstanbul (IST)", KargoKapasitesiKg = 2000
};
var giden = new Tir { TasiyiciFirma = "Hızlı Lojistik", Plaka = "34 HLJ 913", SoforAdi = "Hasan Yılmaz", DorseTipi = DorseTipi.Kapali };
db.TasimaAraclari.AddRange(tir, frigo, gemi, ucak, giden);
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

Urun Bul(string sku) => urunler.First(u => u.Sku == sku);

var s1 = S("SVK-0001", SevkiyatYonu.Gelen, tir, tedarikciler[0], "Bursa", "İstanbul Ana Depo", 155, simdi.AddHours(-3));
s1.Kalemler.AddRange([new() { Urun = Bul("VID-M8"), BeklenenMiktar = 800 }, new() { Urun = Bul("SOM-M8"), BeklenenMiktar = 400 }]);
s1.DurumDegistir(SevkiyatDurumu.Yuklendi, simdi.AddHours(-3));
s1.DurumDegistir(SevkiyatDurumu.Yolda, simdi.AddHours(-2.5));

var s2 = S("SVK-0002", SevkiyatYonu.Gelen, gemi, tedarikciler[2], "Shenzhen", "İstanbul Ana Depo", 16_500, simdi.AddDays(-20));
s2.Kalemler.Add(new() { Urun = Bul("LED-9W"), BeklenenMiktar = 5000 });
s2.DurumDegistir(SevkiyatDurumu.Yuklendi, simdi.AddDays(-20));
s2.DurumDegistir(SevkiyatDurumu.Yolda, simdi.AddDays(-19));
s2.GecikmeBildir(TimeSpan.FromDays(3), "Süveyş Kanalı'nda bekleme");

var s3 = S("SVK-0003", SevkiyatYonu.Gelen, ucak, tedarikciler[4], "Köln", "İstanbul Ana Depo", 2_050, simdi.AddHours(2));
s3.Kalemler.Add(new() { Urun = Bul("SIG-16A"), BeklenenMiktar = 600 });

var s4 = S("SVK-0004", SevkiyatYonu.Gelen, frigo, tedarikciler[3], "Tekirdağ", "İstanbul Ana Depo", 135, simdi.AddHours(1));
s4.Kalemler.AddRange([new() { Urun = Bul("SUT-1L"), BeklenenMiktar = 1200 }, new() { Urun = Bul("YOG-1KG"), BeklenenMiktar = 600 }]);

var s5 = S("SVK-0005", SevkiyatYonu.Giden, giden, musteriler[1], "İstanbul Ana Depo", "Ankara", 450, simdi.AddHours(5));
s5.Kalemler.AddRange([new() { Urun = Bul("KBL-NYA25"), BeklenenMiktar = 20 }, new() { Urun = Bul("PRZ-3LU"), BeklenenMiktar = 150 }]);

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
await Randevu("R1", s1, s1.TahminiVaris, 1.5);
await Randevu("R5", s4, s4.TahminiVaris, 1);
await Randevu("R2", s3, s3.TahminiVaris, 1);
await Randevu("R4", s5, s5.PlanlananCikis.AddHours(-1.5), 1.5);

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
Console.WriteLine("Kurulum tamam.");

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
            siparis.Kalemler.Add(new SiparisKalemi { UrunId = urun.Id, Miktar = 5 + k * 4 + i, BirimFiyat = urun.BirimFiyat });
        }
        db.Siparisler.Add(siparis);
    }
    await db.SaveChangesAsync();
    Console.WriteLine("Örnek satış siparişleri eklendi.");
}
