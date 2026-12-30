using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Kullanicilar;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.Entities.Lokasyon;
using DepoStokTakip.Entities.Siparisler;
using DepoStokTakip.Entities.Sayim;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Lokasyon;

public record DepoOzeti(int Id, string Kod, string Ad, string Tur, string Il, string Mudur, int Goz, decimal Doluluk, decimal StokKg,
    decimal StokDegeri, int KritikUrun, int AcikSiparis, int AktifSevkiyat, int Personel);

public record BirimOzeti(Birim Birim, string Ad, string Sef, int Kisi, string Isler);

public record PersonelSatiri(int Id, string Birim, string AdSoyad, string Gorev, string KullaniciAdi, int Islem30Gun, DateTime? SonGiris);

public record YeniDepo(string Kod, string Ad, int Tur, string Il, string CografiBolge, int KoridorSayisi, int Raf, int Kat, int Goz);

/// <summary>Şirket geneli depo yönetimi ve depo içi organizasyon. Süzgeçsiz bağlamla çalışır.</summary>
public class DepoYonetimServisi(DepoDbContext db)
{
    public static readonly string[] Turler = ["Ana dağıtım merkezi", "Bölge deposu", "Fabrika yanı depo", "Liman antreposu"];

    public static DepoBinasi Olustur(int tur) => tur switch
    {
        0 => new AnaDagitimMerkezi(),
        2 => new FabrikaDeposu(),
        3 => new LimanAntreposu(),
        _ => new BolgeDeposu()
    };

    /// <summary>Hesaplar veritabanında gruplanır; stok kayıtlarının tamamı belleğe alınmaz.</summary>
    public async Task<List<DepoOzeti>> OzetlerAsync(CancellationToken ct = default)
    {
        var depolar = await db.DepoBinalari.AsNoTracking().Where(d => d.AktifMi).OrderBy(d => d.Id).ToListAsync(ct);
        var gozler = await db.Gozler.IgnoreQueryFilters().GroupBy(g => g.Raf!.Bolge!.DepoBinasiId)
            .Select(g => new { Depo = g.Key, Adet = g.Count() }).ToDictionaryAsync(x => x.Depo, x => x.Adet, ct);
        var dolu = await db.StokKayitlari.IgnoreQueryFilters().Where(s => s.Miktar > 0)
            .Select(s => new { Depo = s.Goz!.Raf!.Bolge!.DepoBinasiId, s.GozId }).Distinct()
            .GroupBy(x => x.Depo).Select(g => new { Depo = g.Key, Adet = g.Count() }).ToDictionaryAsync(x => x.Depo, x => x.Adet, ct);
        var stok = await db.StokKayitlari.IgnoreQueryFilters().Where(s => s.Miktar > 0)
            .GroupBy(s => new { Depo = s.Goz!.Raf!.Bolge!.DepoBinasiId, s.UrunId })
            .Select(g => new { g.Key.Depo, g.Key.UrunId, Kg = g.Sum(s => s.Miktar) }).ToListAsync(ct);
        var urunler = await db.Urunler.AsNoTracking().Where(u => u.AktifMi).Select(u => new { u.Id, u.BirimFiyat, u.MinStok }).ToListAsync(ct);
        var fiyat = urunler.ToDictionary(u => u.Id, u => u.BirimFiyat);
        var siparis = await db.Siparisler.IgnoreQueryFilters().OfType<SatisSiparisi>()
            .Where(s => s.DepoId != null && s.Durum != SiparisDurumu.Tamamlandi && s.Durum != SiparisDurumu.Iptal)
            .GroupBy(s => s.DepoId!.Value).Select(g => new { Depo = g.Key, Adet = g.Count() }).ToDictionaryAsync(x => x.Depo, x => x.Adet, ct);
        var sevkiyat = await db.Sevkiyatlar.IgnoreQueryFilters()
            .Where(s => s.DepoId != null && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal)
            .GroupBy(s => s.DepoId!.Value).Select(g => new { Depo = g.Key, Adet = g.Count() }).ToDictionaryAsync(x => x.Depo, x => x.Adet, ct);
        var personel = await db.Kullanicilar.AsNoTracking().Where(k => k.AktifMi && k.DepoId != null)
            .Select(k => new { Depo = k.DepoId!.Value, k.AdSoyad, k.Rol }).ToListAsync(ct);

        return depolar.Select(d =>
        {
            var kendi = stok.Where(s => s.Depo == d.Id).ToDictionary(s => s.UrunId, s => s.Kg);
            var toplamGoz = gozler.GetValueOrDefault(d.Id);
            return new DepoOzeti(d.Id, d.Kod, d.Ad, d.TurAdi, d.Il,
                personel.FirstOrDefault(p => p.Depo == d.Id && p.Rol == KullaniciRolu.DepoSorumlusu)?.AdSoyad ?? "—",
                toplamGoz, toplamGoz == 0 ? 0 : Math.Round(dolu.GetValueOrDefault(d.Id) * 100m / toplamGoz, 1),
                kendi.Values.Sum(), kendi.Sum(x => x.Value * fiyat.GetValueOrDefault(x.Key)),
                kendi.Count == 0 ? 0 : urunler.Count(u => u.MinStok > 0 && kendi.GetValueOrDefault(u.Id) < u.MinStok),
                siparis.GetValueOrDefault(d.Id), sevkiyat.GetValueOrDefault(d.Id), personel.Count(p => p.Depo == d.Id));
        }).ToList();
    }

    /// <summary>Yeni tesis: stok alanı, mal kabul ve iade bölgeleri, rampalar ve göz kodları otomatik oluşur.</summary>
    public async Task<Sonuc> EkleAsync(YeniDepo y, CancellationToken ct = default)
    {
        var kod = y.Kod.Trim().ToUpperInvariant();
        if (kod.Length is < 2 or > 6) return Sonuc.Hata("Depo kodu 2-6 karakter olmalı.");
        if (string.IsNullOrWhiteSpace(y.Ad) || string.IsNullOrWhiteSpace(y.Il)) return Sonuc.Hata("Depo adı ve il gerekli.");
        if (y.KoridorSayisi is < 1 or > 12 || y.Raf is < 1 or > 20 || y.Kat is < 1 or > 6 || y.Goz is < 1 or > 10)
            return Sonuc.Hata("Koridor 1-12, raf 1-20, kat 1-6, göz 1-10 aralığında olmalı.");
        // İl bilinmezse depo haritada yanlış yerde durur, mesafeler de yanlış çıkar
        if (Lojistik.HaritaServisi.SehirBul(y.Il) is not { } il) return Sonuc.Hata($"\"{y.Il.Trim()}\" ili bulunamadı. İl adını yazın, örneğin Elazığ.");
        if (await db.DepoBinalari.AnyAsync(d => d.Kod == kod, ct)) return Sonuc.Hata($"{kod} kodlu depo zaten var.");

        var depo = Kur(y with { Kod = kod, Il = il });
        var konum = Lojistik.HaritaServisi.Konum(il)!;
        depo.Enlem = konum[0];
        depo.Boylam = konum[1];
        db.DepoBinalari.Add(depo);
        new LogServisi(db).Ekle(null, "Depo eklendi", $"{kod} · {depo.Ad}");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{depo.Ad} eklendi: {depo.Bolgeler.Sum(b => b.Raflar.Sum(r => r.Gozler.Count))} göz, {depo.Rampalar.Count} rampa.");
    }

    /// <summary>Deponun kimlik bilgileri. Kod ve tür göz kodlarına ve kayıt yapısına bağlı olduğu için değişmez.</summary>
    public async Task<Sonuc> GuncelleAsync(int id, string ad, string il, string cografiBolge, string? adres, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(il)) return Sonuc.Hata("Depo adı ve il gerekli.");
        var depo = await db.DepoBinalari.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (depo is null) return Sonuc.Hata("Depo bulunamadı.");
        if (depo.Il != il.Trim() || depo.Enlem == 0)
        {
            if (Lojistik.HaritaServisi.SehirBul(il) is not { } sehir) return Sonuc.Hata($"\"{il.Trim()}\" ili bulunamadı. İl adını yazın, örneğin Elazığ.");
            il = sehir;
            var konum = Lojistik.HaritaServisi.Konum(sehir)!;
            depo.Enlem = konum[0];
            depo.Boylam = konum[1];
        }
        depo.Ad = ad.Trim(); depo.Il = il.Trim(); depo.CografiBolge = cografiBolge;
        depo.Adres = string.IsNullOrWhiteSpace(adres) ? null : adres.Trim();
        new LogServisi(db).Ekle(null, "Depo güncellendi", $"{depo.Kod} · {depo.Ad}");
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{depo.Ad} güncellendi.");
    }

    public static DepoBinasi Kur(YeniDepo y)
    {
        var depo = Olustur(y.Tur);
        depo.Kod = y.Kod; depo.Ad = y.Ad.Trim(); depo.Il = y.Il.Trim(); depo.CografiBolge = y.CografiBolge;
        depo.GozOnEki = y.Kod + "-";
        depo.GenislikM = 60; depo.UzunlukM = 10 + y.KoridorSayisi * 6;

        var normal = new Bolge { DepoBinasi = depo, Kod = "N", Ad = "İplik Stok Alanı", Tip = BolgeTipi.Normal };
        var kabul = new Bolge { DepoBinasi = depo, Kod = "K", Ad = "Mal Kabul ve Kondisyon", Tip = BolgeTipi.MalKabul };
        var iade = new Bolge { DepoBinasi = depo, Kod = "I", Ad = "İade / 2. Kalite", Tip = BolgeTipi.Iade };
        var koridorlar = Enumerable.Range(0, y.KoridorSayisi).Select(i => ((char)('A' + i)).ToString()).ToList();
        normal.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(normal, new(koridorlar, y.Raf, y.Kat, y.Goz, GozOnEki: depo.GozOnEki)));
        var alt = 4m + y.KoridorSayisi * 5.5m;
        kabul.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(kabul, new(["MK"], 1, 1, 4, BaslangicY: alt, GozOnEki: depo.GozOnEki)));
        iade.Raflar.AddRange(DepoYerlesimOlusturucu.RaflariOlustur(iade, new(["IA"], 1, 2, 4, BaslangicX: 10m, BaslangicY: alt, GozOnEki: depo.GozOnEki)));
        depo.Bolgeler.AddRange([normal, kabul, iade]);
        depo.Rampalar.AddRange([
            new Rampa { Kod = "R1", Yon = RampaYonu.Gelen }, new Rampa { Kod = "R2", Yon = RampaYonu.HerIkisi }, new Rampa { Kod = "R3", Yon = RampaYonu.Giden }]);
        return depo;
    }

    /// <summary>Deponun birimleri: şefi, kişi sayısı ve bekleyen işi. Bağlam bu depoya süzülmüş olmalıdır.</summary>
    public async Task<List<BirimOzeti>> BirimlerAsync(int depoId, CancellationToken ct = default)
    {
        var kisiler = await db.Kullanicilar.AsNoTracking().Where(k => k.AktifMi && k.DepoId == depoId).ToListAsync(ct);
        var beklenen = await db.Sevkiyatlar.CountAsync(s => s.Yon == SevkiyatYonu.Gelen && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal, ct);
        var giden = await db.Sevkiyatlar.CountAsync(s => s.Yon == SevkiyatYonu.Giden && s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal, ct);
        var siparis = await db.Siparisler.OfType<SatisSiparisi>().CountAsync(s => s.Durum != SiparisDurumu.Tamamlandi && s.Durum != SiparisDurumu.Iptal, ct);
        var dolu = await db.StokKayitlari.CountAsync(s => s.Miktar > 0, ct);
        var karantina = await db.StokKayitlari.CountAsync(s => s.Miktar > 0 && s.Goz!.Raf!.Bolge!.Tip == BolgeTipi.Iade, ct);
        var sayim = await db.SayimOturumlari.CountAsync(s => s.Durum == SayimDurumu.Acik, ct);

        return Enum.GetValues<Birim>().Select(b =>
        {
            var ekip = kisiler.Where(k => k.Birim == b).ToList();
            var sef = ekip.FirstOrDefault(k => k.Rol is KullaniciRolu.BirimSefi or KullaniciRolu.DepoSorumlusu);
            var isler = b switch
            {
                Birim.MalKabul => $"{beklenen} gelen sevkiyat bekleniyor",
                Birim.Depolama => $"{dolu} dolu stok gözü",
                Birim.ToplamaPaketleme => $"{siparis} açık sipariş",
                Birim.Sevkiyat => $"{giden} giden sevkiyat",
                Birim.KaliteSayim => $"{karantina} karantina kaydı · {sayim} açık sayım",
                _ => $"{kisiler.Count} kişilik depo"
            };
            return new BirimOzeti(b, YetkiProfili.BirimAdi(b), sef?.AdSoyad ?? "— atanmadı", ekip.Count, isler);
        }).ToList();
    }

    public async Task<List<PersonelSatiri>> PersonelAsync(int depoId, Birim? birim = null, CancellationToken ct = default)
    {
        var sinir = DateTime.UtcNow.AddDays(-30);
        var islem = await db.StokHareketleri.Where(h => h.Tarih >= sinir && h.KullaniciId != null)
            .GroupBy(h => h.KullaniciId!.Value).Select(g => new { g.Key, Adet = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Adet, ct);
        var kisiler = await db.Kullanicilar.AsNoTracking()
            .Where(k => k.AktifMi && k.DepoId == depoId && (birim == null || k.Birim == birim))
            .OrderBy(k => k.Birim).ThenBy(k => k.Rol == KullaniciRolu.Operator).ThenBy(k => k.AdSoyad).ToListAsync(ct);
        return kisiler.Select(k => new PersonelSatiri(k.Id, YetkiProfili.BirimAdi(k.Birim), k.AdSoyad, YetkiProfili.RolAdi(k.Rol),
            k.KullaniciAdi, islem.GetValueOrDefault(k.Id), k.SonGirisTarihi)).ToList();
    }

    /// <summary>Genel merkez her depoya her görevden, depo müdürü yalnız kendi deposuna şef ve personel ekler.</summary>
    public async Task<Sonuc> PersonelEkleAsync(Kullanici yapan, int depoId, string kullaniciAdi, string adSoyad, string sifre,
        KullaniciRolu rol, Birim birim, CancellationToken ct = default)
    {
        var profil = YetkiProfili.Icin(yapan);
        if (!profil.PersonelEkler || (!profil.TumDepolar && yapan.DepoId != depoId)) return Sonuc.Hata("Bu depoya personel ekleme yetkiniz yok.");
        if (rol == KullaniciRolu.Yonetici) return Sonuc.Hata("Bu görevde kullanıcı açma yetkiniz yok.");
        if (await GorevEngeliAsync(yapan, depoId, rol, birim, 0, ct) is { } engel) return Sonuc.Hata(engel);
        if (string.IsNullOrWhiteSpace(adSoyad)) return Sonuc.Hata("Ad soyad gerekli.");
        var sonuc = await new GirisServisi(db).KullaniciOlusturAsync(kullaniciAdi, adSoyad.Trim(), sifre, rol, ct);
        if (!sonuc.Basarili) return Sonuc.Hata(sonuc.Mesaj);
        sonuc.Veri!.DepoId = depoId;
        sonuc.Veri.Birim = rol == KullaniciRolu.DepoSorumlusu ? Birim.Genel : birim;
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{adSoyad} eklendi.");
    }

    /// <summary>Bu görev bu birime verilebilir mi? Ekleme, düzenleme ve geri alma aynı kuralı kullanır.</summary>
    public async Task<string?> GorevEngeliAsync(Kullanici yapan, int? depoId, KullaniciRolu rol, Birim birim, int kisiId, CancellationToken ct = default)
    {
        if (!YetkiProfili.Icin(yapan).TumDepolar && rol is KullaniciRolu.Yonetici or KullaniciRolu.DepoSorumlusu)
            return "Bu görevi verme yetkiniz yok.";
        if (rol != KullaniciRolu.BirimSefi) return null;
        if (birim == Birim.Genel) return "Birim şefi için birim seçin.";
        return await db.Kullanicilar.AnyAsync(k => k.AktifMi && k.Id != kisiId && k.DepoId == depoId && k.Birim == birim && k.Rol == rol, ct)
            ? "Bu birimin zaten bir şefi var." : null;
    }

    /// <summary>Kişi kendi kaydını değiştiremez; müdür yalnız kendi deposundaki şef ve personeli yönetir.</summary>
    public static string? YetkiEngeli(Kullanici yapan, Kullanici hedef)
    {
        var profil = YetkiProfili.Icin(yapan);
        if (hedef.Id == yapan.Id) return "Kendi kaydınızda bu işlemi yapamazsınız.";
        if (!profil.PersonelEkler || (!profil.TumDepolar
                && (hedef.DepoId != yapan.DepoId || hedef.Rol is KullaniciRolu.Yonetici or KullaniciRolu.DepoSorumlusu)))
            return "Bu kişinin kaydını değiştirme yetkiniz yok.";
        return null;
    }

    /// <summary>Yanlış girilen personel bilgisini düzeltir. Yeni şifre boşsa eskisi kalır.</summary>
    public async Task<Sonuc> PersonelGuncelleAsync(Kullanici yapan, int kisiId, string kullaniciAdi, string adSoyad, string yeniSifre,
        KullaniciRolu rol, Birim birim, CancellationToken ct = default)
    {
        var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.Id == kisiId && x.AktifMi, ct);
        if (k is null) return Sonuc.Hata("Personel bulunamadı.");
        if (YetkiEngeli(yapan, k) is { } yetki) return Sonuc.Hata(yetki);
        if (k.Rol != rol && (rol == KullaniciRolu.Yonetici || k.Rol == KullaniciRolu.Yonetici)) return Sonuc.Hata("Yönetici görevi buradan değiştirilemez.");
        if (await GorevEngeliAsync(yapan, k.DepoId, rol, birim, k.Id, ct) is { } engel) return Sonuc.Hata(engel);
        kullaniciAdi = kullaniciAdi.Trim().ToLower();
        if (string.IsNullOrWhiteSpace(adSoyad)) return Sonuc.Hata("Ad soyad gerekli.");
        if (kullaniciAdi.Length < 3) return Sonuc.Hata("Kullanıcı adı en az 3 karakter olmalı.");
        if (yeniSifre.Length is > 0 and < 6) return Sonuc.Hata("Şifre en az 6 karakter olmalı.");
        if (await db.Kullanicilar.AnyAsync(x => x.Id != k.Id && x.KullaniciAdi == kullaniciAdi, ct)) return Sonuc.Hata("Bu kullanıcı adı zaten kullanılıyor.");

        k.AdSoyad = adSoyad.Trim();
        k.KullaniciAdi = kullaniciAdi;
        k.Rol = rol;
        k.Birim = rol == KullaniciRolu.DepoSorumlusu ? Birim.Genel : birim;
        if (yeniSifre.Length > 0) (k.SifreOzeti, k.SifreTuzu) = SifreServisi.Ozetle(yeniSifre);
        k.GuncellemeTarihi = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Sonuc.Tamam($"{k.AdSoyad} güncellendi.");
    }
}
