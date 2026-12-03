using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Lokasyon;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Stok;
using Microsoft.EntityFrameworkCore;

/// <summary>Büyük şirket örnek verisi: ana depoya ek 24 tesis, birim organizasyonu ve bir yıllık hareket.</summary>
public static class SirketVerisi
{
    /// <summary>Örnek personelin ortak giriş şifresi (yalnız gösterim verisi).</summary>
    private const string OrnekSifre = "demo123";

    private static readonly (string Kod, string Il, string Bolge, int Tur, double Enlem, double Boylam)[] Tesisler =
    [
        ("IST", "İstanbul", "Marmara", 0, 41.01, 28.97), ("GEM", "Gemlik", "Marmara", 3, 40.43, 29.15), ("TKR", "Tekirdağ", "Marmara", 2, 40.98, 27.51),
        ("KOC", "Kocaeli", "Marmara", 1, 40.77, 29.94), ("IZM", "İzmir", "Ege", 3, 38.42, 27.14), ("DNZ", "Denizli", "Ege", 2, 37.78, 29.09),
        ("USK", "Uşak", "Ege", 2, 38.68, 29.41), ("MNS", "Manisa", "Ege", 1, 38.61, 27.43), ("ANK", "Ankara", "İç Anadolu", 0, 39.93, 32.86),
        ("KYS", "Kayseri", "İç Anadolu", 2, 38.73, 35.48), ("KNY", "Konya", "İç Anadolu", 1, 37.87, 32.49), ("ESK", "Eskişehir", "İç Anadolu", 1, 39.78, 30.52),
        ("ADN", "Adana", "Akdeniz", 2, 37.00, 35.32), ("MRS", "Mersin", "Akdeniz", 3, 36.81, 34.64), ("ANT", "Antalya", "Akdeniz", 1, 36.90, 30.70),
        ("KMR", "Kahramanmaraş", "Akdeniz", 2, 37.58, 36.93), ("GZT", "Gaziantep", "Güneydoğu Anadolu", 0, 37.06, 37.38),
        ("MLT", "Malatya", "Doğu Anadolu", 2, 38.35, 38.31), ("DYB", "Diyarbakır", "Güneydoğu Anadolu", 1, 37.91, 40.24),
        ("SFA", "Şanlıurfa", "Güneydoğu Anadolu", 1, 37.16, 38.80), ("SMS", "Samsun", "Karadeniz", 3, 41.29, 36.33),
        ("TRB", "Trabzon", "Karadeniz", 1, 41.00, 39.72), ("TKT", "Tokat", "Karadeniz", 2, 40.31, 36.55), ("ERZ", "Erzurum", "Doğu Anadolu", 1, 39.90, 41.27)
    ];

    private static readonly string[] Adlar = ["Ayşe", "Mehmet", "Elif", "Mustafa", "Zeynep", "Ahmet", "Merve", "Emre", "Selin", "Burak", "Derya", "Hakan", "Seda", "Oğuz", "Gizem", "Serkan"];
    private static readonly string[] Soyadlar = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Aydın", "Öztürk", "Arslan", "Doğan", "Kılıç", "Aslan", "Koç", "Kurt", "Özkan", "Şimşek", "Polat"];

    public static async Task EkleAsync(DepoDbContext db)
    {
        await AnaDepoyuTamamlaAsync(db);
        await TesisleriEkleAsync(db);
        await RampaVeTransferEkleAsync(db);
    }

    private static async Task TesisleriEkleAsync(DepoDbContext db)
    {
        if (await db.DepoBinalari.CountAsync() > 1) return;
        Console.WriteLine($"Şirket verisi ekleniyor ({Tesisler.Length} tesis)...");

        var rnd = new Random(7);
        var urunler = await db.Urunler.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
        var tedarikciler = await db.Tedarikciler.AsNoTracking().OrderBy(t => t.Id).ToListAsync();
        var musteriler = await db.Musteriler.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
        var sifre = SifreServisi.Ozetle(OrnekSifre);
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        for (var i = 0; i < Tesisler.Length; i++)
        {
            var t = Tesisler[i];
            var buyuk = t.Tur == 0;
            var depo = DepoYonetimServisi.Kur(new YeniDepo(t.Kod, $"Yumak İplik {t.Il} {(t.Tur == 3 ? "Antreposu" : "Deposu")}", t.Tur, t.Il, t.Bolge,
                buyuk ? 10 : 4 + rnd.Next(4), buyuk ? 8 : 4 + rnd.Next(3), buyuk ? 4 : 3, 3));
            depo.Enlem = t.Enlem; depo.Boylam = t.Boylam;
            db.DepoBinalari.Add(depo);
            db.ChangeTracker.DetectChanges();
            await db.SaveChangesAsync();

            var personel = Organizasyon(depo, sifre, rnd);
            db.Kullanicilar.AddRange(personel);
            db.ChangeTracker.DetectChanges();
            await db.SaveChangesAsync();

            // ---- Stok ve bir yıllık hareket ----
            var gozler = depo.Bolgeler.First(b => b.Tip == BolgeTipi.Normal).Raflar.SelectMany(r => r.Gozler).OrderBy(_ => rnd.Next()).ToList();
            var sira = 0;
            var n = 0;
            var olcek = buyuk ? 1.4m : 0.8m + (decimal)rnd.NextDouble() * 0.4m;
            foreach (var u in urunler)
            {
                var toplam = Math.Round((rnd.NextDouble() < 0.12 ? u.MinStok * 0.6m : (u.MinStok + (u.MaxStok - u.MinStok) * (decimal)rnd.NextDouble() * 0.5m) * olcek));
                var kalan = toplam;
                var lot = $"P26-{u.Id:00}{i:00}";
                int? ilkGoz = null;
                while (kalan > 0 && sira < gozler.Count)
                {
                    var goz = gozler[sira++];
                    var kg = Math.Min(kalan, 450);
                    ilkGoz ??= goz.Id;
                    var kayit = new StokKaydi { UrunId = u.Id, GozId = goz.Id, LotNo = lot };
                    kayit.Ekle(kg);
                    db.StokKayitlari.Add(kayit);
                    kalan -= kg;
                }
                if (ilkGoz is null) continue;

                var taban = (double)u.MinStok / 30;
                for (var ay = 11; ay >= 0; ay--)
                {
                    var ayBasi = DateTime.UtcNow.Date.AddDays(-30 * (ay + 1));
                    var cikan = 0m;
                    for (var g = 1; g < 30; g += 2)
                    {
                        var tarih = ayBasi.AddDays(g).AddHours(9 + rnd.Next(8));
                        var kg = Math.Round((decimal)(taban * (0.6 + rnd.NextDouble() * 0.8) * (1 + 0.3 * Math.Sin(tarih.DayOfYear / 58.0))) * olcek);
                        if (kg <= 0) continue;
                        cikan += kg;
                        db.StokHareketleri.Add(new CikisHareketi { HareketNo = $"C{t.Kod}-{n++:00000}", DepoId = depo.Id, UrunId = u.Id, Miktar = kg, KaynakGozId = ilkGoz.Value,
                            LotNo = lot, Tarih = tarih, KullaniciId = personel[rnd.Next(personel.Count)].Id, MusteriId = musteriler[rnd.Next(musteriler.Count)].Id });
                    }
                    if (cikan > 0)
                        db.StokHareketleri.Add(new GirisHareketi { HareketNo = $"G{t.Kod}-{n++:00000}", DepoId = depo.Id, UrunId = u.Id, Miktar = cikan, HedefGozId = ilkGoz.Value,
                            LotNo = lot, Tarih = ayBasi.AddHours(8), KullaniciId = personel[rnd.Next(personel.Count)].Id, TedarikciId = tedarikciler[rnd.Next(tedarikciler.Count)].Id });
                }
            }

            // ---- Açık siparişler, sevkiyatlar ----
            for (var s = 0; s < 3 + rnd.Next(4); s++)
            {
                var siparis = new SatisSiparisi { SiparisNo = $"SS-{t.Kod}-{s + 1:000}", DepoId = depo.Id, CariId = musteriler[rnd.Next(musteriler.Count)].Id,
                    Oncelik = (SiparisOnceligi)new[] { 1, 2, 3 }[rnd.Next(3)], Durum = SiparisDurumu.Onaylandi, Tarih = DateTime.UtcNow.AddDays(-s), IstenenTarih = DateTime.UtcNow.AddDays(1 + rnd.Next(6)) };
                for (var k = 0; k < 2 + rnd.Next(2); k++)
                {
                    var u = urunler[rnd.Next(urunler.Count)];
                    siparis.Kalemler.Add(new SiparisKalemi { UrunId = u.Id, Miktar = 60 + rnd.Next(20) * 10, BirimFiyat = u.BirimFiyat });
                }
                db.Siparisler.Add(siparis);
            }
            for (var s = 0; s < 1 + rnd.Next(3); s++)
            {
                var ted = tedarikciler[rnd.Next(tedarikciler.Count)];
                var arac = new Tir { TasiyiciFirma = "Hızlı Lojistik", Plaka = $"{10 + rnd.Next(70)} {t.Kod} {100 + rnd.Next(800)}", SoforAdi = "Demo Sürücü" };
                var cikis = DateTime.UtcNow.AddHours(-rnd.Next(2, 20));
                var varis = arac.TahminiVarisHesapla(cikis, 600);
                var sevkiyat = new Sevkiyat { SevkiyatNo = $"SVK-{t.Kod}-{s + 1:00}", DepoId = depo.Id, Yon = SevkiyatYonu.Gelen, TasimaAraci = arac, CariId = ted.Id,
                    CikisNoktasi = ted.Sehir ?? "Bursa", VarisNoktasi = depo.Ad, MesafeKm = 600, PlanlananCikis = cikis, PlanlananVaris = varis, TahminiVaris = varis };
                var u = urunler[rnd.Next(urunler.Count)];
                sevkiyat.Kalemler.Add(new SevkiyatKalemi { UrunId = u.Id, BeklenenMiktar = 500 + rnd.Next(20) * 100 });
                sevkiyat.DurumDegistir(SevkiyatDurumu.Yuklendi, cikis);
                sevkiyat.DurumDegistir(SevkiyatDurumu.Yolda, cikis.AddMinutes(30));
                db.Sevkiyatlar.Add(sevkiyat);
            }
            db.ChangeTracker.DetectChanges();
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            Console.WriteLine($"  {t.Kod} {t.Il}: {gozler.Count} stok gözü, {n} hareket");
        }
        db.ChangeTracker.AutoDetectChangesEnabled = true;
    }

    /// <summary>Yeni tesislerin rampa takvimi boş kalmasın; birkaç depolar arası transfer de örnek olsun.</summary>
    private static async Task RampaVeTransferEkleAsync(DepoDbContext db)
    {
        db.ChangeTracker.Clear();
        var depolar = await db.DepoBinalari.AsNoTracking().OrderBy(d => d.Id).ToListAsync();
        var randevulu = await db.RampaRandevulari.Select(r => r.Rampa!.DepoBinasiId).Distinct().ToListAsync();
        foreach (var d in depolar.Where(d => !randevulu.Contains(d.Id)))
        {
            var rampalar = await db.Rampalar.Where(r => r.DepoBinasiId == d.Id).OrderBy(r => r.Kod).ToListAsync();
            var sevkiyatlar = await db.Sevkiyatlar.Where(s => s.DepoId == d.Id).OrderBy(s => s.Id).Take(rampalar.Count).ToListAsync();
            var servis = new DepoStokTakip.Business.Lojistik.RampaRandevuServisi(db);
            for (var i = 0; i < sevkiyatlar.Count; i++)
            {
                var bas = DateTime.Today.AddHours(9 + i * 3).ToUniversalTime();
                await servis.OlusturAsync(rampalar[i].Id, sevkiyatlar[i].Id, bas, bas.AddHours(1.5));
            }
        }

        if (await db.DepoTransferleri.AnyAsync()) return;
        var oneriler = (await new DepoTransferServisi(db).OnerilerAsync()).Take(6).ToList();
        var n = 0;
        foreach (var o in oneriler)
        {
            var servis = new DepoTransferServisi(db);
            if (!(await servis.IsteAsync(o.KaynakDepoId, o.HedefDepoId, o.UrunId, o.Kg, null)).Basarili) continue;
            var id = await db.DepoTransferleri.OrderByDescending(t => t.Id).Select(t => t.Id).FirstAsync();
            if (n++ % 2 == 0) await servis.SevkEtAsync(id, null);   // yarısı yolda görünsün
        }
        Console.WriteLine($"Örnek transferler: {n}");
    }

    /// <summary>Müdür, beş birim şefi ve her birimde personel.</summary>
    private static List<Kullanici> Organizasyon(DepoBinasi depo, (string Ozet, string Tuz) sifre, Random rnd)
    {
        var liste = new List<Kullanici>();
        var kod = depo.Kod.ToLowerInvariant().Replace('ı', 'i');
        Kullanici K(string ad, KullaniciRolu rol, Birim birim) => new()
        {
            KullaniciAdi = ad, AdSoyad = $"{Adlar[rnd.Next(Adlar.Length)]} {Soyadlar[rnd.Next(Soyadlar.Length)]}",
            Rol = rol, Birim = birim, DepoId = depo.Id, SifreOzeti = sifre.Ozet, SifreTuzu = sifre.Tuz
        };
        liste.Add(K($"{kod}.mudur", KullaniciRolu.DepoSorumlusu, Birim.Genel));
        foreach (var (birim, kisa) in new[] { (Birim.MalKabul, "kabul"), (Birim.Depolama, "depolama"), (Birim.ToplamaPaketleme, "toplama"), (Birim.Sevkiyat, "sevkiyat"), (Birim.KaliteSayim, "kalite") })
        {
            liste.Add(K($"{kod}.{kisa}.sef", KullaniciRolu.BirimSefi, birim));
            for (var p = 1; p <= 1 + rnd.Next(3); p++) liste.Add(K($"{kod}.{kisa}{p}", KullaniciRolu.Operator, birim));
        }
        return liste;
    }

    /// <summary>İlk kurulan Bursa deposu: konum bilgisi, eski kayıtların depoya bağlanması ve kadrosu.</summary>
    private static async Task AnaDepoyuTamamlaAsync(DepoDbContext db)
    {
        var ana = await db.DepoBinalari.OrderBy(d => d.Id).FirstAsync();
        if (ana.Il.Length > 0) return;
        ana.Il = "Bursa"; ana.CografiBolge = "Marmara"; ana.Enlem = 40.26; ana.Boylam = 29.02;
        await db.SaveChangesAsync();
        await db.StokHareketleri.Where(x => x.DepoId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.DepoId, ana.Id));
        await db.Siparisler.Where(x => x.DepoId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.DepoId, ana.Id));
        await db.Sevkiyatlar.Where(x => x.DepoId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.DepoId, ana.Id));
        await db.SayimOturumlari.Where(x => x.DepoId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.DepoId, ana.Id));
        await db.Kullanicilar.Where(k => k.KullaniciAdi == "sorumlu" || k.KullaniciAdi == "operator")
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.DepoId, ana.Id));

        ana.GozOnEki = "";
        var kadro = Organizasyon(ana, SifreServisi.Ozetle(OrnekSifre), new Random(11)).Where(k => k.Rol != KullaniciRolu.DepoSorumlusu).ToList();
        db.Kullanicilar.AddRange(kadro);
        await db.SaveChangesAsync();
    }
}
