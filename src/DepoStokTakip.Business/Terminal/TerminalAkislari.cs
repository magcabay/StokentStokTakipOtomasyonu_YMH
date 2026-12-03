using System.Globalization;
using DepoStokTakip.Business.Ortak;
using DepoStokTakip.Business.Siparisler;
using DepoStokTakip.Business.Stok;
using DepoStokTakip.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.Business.Terminal;

/// <summary>
/// El terminali iş akışlarının soyut tabanı: ekranda tek talimat, tek giriş kutusu.
/// Her akış okutulan metni kendi adımına göre yorumlar (çok biçimlilik + durum makinesi).
/// </summary>
public abstract class TerminalAkisi
{
    public abstract string Ad { get; }
    public string Talimat { get; protected set; } = "";
    public virtual Task BaslatAsync(DepoDbContext db, CancellationToken ct = default) => Task.CompletedTask;
    public abstract Task<Sonuc> OkutAsync(DepoDbContext db, string girdi, CancellationToken ct = default);
    /// <summary>Barkod okuyucu yokken denemek için: şu adımda beklenen örnek girdi.</summary>
    public abstract Task<string> OrnekAsync(DepoDbContext db, CancellationToken ct = default);

    protected static bool Sayi(string s, out decimal kg) =>
        decimal.TryParse(s.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out kg);
}

/// <summary>Açık siparişi göz göz toplatır: göz barkodu → iplik barkodu → sonraki adım; sonunda stoktan düşer.</summary>
public class ToplamaAkisi(int? kullaniciId) : TerminalAkisi
{
    private List<SiparisToplamaSatiri> _adimlar = new();
    private int _siparisId, _sira;
    private bool _gozTamam;

    public override string Ad => "Toplama";

    private static SatisSiparisServisi Servis(DepoDbContext db) => new(db, new StokHareketServisi(db));

    public override async Task BaslatAsync(DepoDbContext db, CancellationToken ct = default)
    {
        _adimlar = new(); _sira = 0; _gozTamam = false;
        foreach (var s in await Servis(db).AcikSiparislerAsync(ct))
        {
            var plan = await Servis(db).ToplamaListesiAsync(s.Id, ct);
            if (!plan.Basarili || plan.Veri!.Adimlar.Count == 0) continue;
            _siparisId = s.Id;
            _adimlar = plan.Veri.Adimlar;
            Yaz();
            return;
        }
        Talimat = "Toplanacak sipariş yok.";
    }

    public override async Task<string> OrnekAsync(DepoDbContext db, CancellationToken ct = default)
    {
        if (_sira >= _adimlar.Count) return "";
        var a = _adimlar[_sira];
        return !_gozTamam ? a.GozKodu : await db.Urunler.Where(u => u.Id == a.UrunId).Select(u => u.Barkod).FirstAsync(ct);
    }

    private void Yaz()
    {
        var a = _adimlar[_sira];
        Talimat = $"Adım {_sira + 1}/{_adimlar.Count}\n{a.GozKodu} gözüne git\n{a.UrunAdi}\nLot {a.LotNo} · {a.Miktar:#,##0.##} kg\n" +
                  (_gozTamam ? "→ İplik barkodunu okut" : "→ Göz barkodunu okut");
    }

    public override async Task<Sonuc> OkutAsync(DepoDbContext db, string girdi, CancellationToken ct = default)
    {
        if (_sira >= _adimlar.Count) return Sonuc.Hata("Aktif toplama adımı yok.");
        var a = _adimlar[_sira];
        var kod = girdi.Trim().ToUpperInvariant();
        if (!_gozTamam)
        {
            if (!await db.Gozler.AnyAsync(g => g.Id == a.GozId && (g.Kod == kod || g.Barkod == kod), ct))
                return Sonuc.Hata($"Yanlış göz! {a.GozKodu} okutulmalı.");
            _gozTamam = true; Yaz();
            return Sonuc.Tamam("Göz doğru.");
        }
        if ((await new StokSorguServisi(db).BarkodlaBulAsync(kod, ct))?.Id != a.UrunId) return Sonuc.Hata("Yanlış iplik!");
        _gozTamam = false;
        if (++_sira < _adimlar.Count) { Yaz(); return Sonuc.Tamam("İplik doğru."); }
        var sonuc = await Servis(db).ToplamayiOnaylaAsync(_siparisId, kullaniciId, ct);
        Talimat = sonuc.Mesaj;
        return sonuc;
    }
}

/// <summary>Mal kabul: iplik barkodu → kg → lot; uygun göz otomatik seçilir.</summary>
public class KabulAkisi : TerminalAkisi
{
    private readonly int? _kullaniciId;
    private int _urunId;
    private decimal _kg;

    public KabulAkisi(int? kullaniciId) { _kullaniciId = kullaniciId; Talimat = "Gelen ipliğin barkodunu okut"; }

    public override string Ad => "Mal kabul";

    public override async Task<string> OrnekAsync(DepoDbContext db, CancellationToken ct = default) =>
        _urunId == 0 ? await db.Urunler.Where(u => u.AktifMi && !u.SogukZincir).OrderBy(u => Guid.NewGuid()).Select(u => u.Barkod).FirstAsync(ct)
        : _kg == 0 ? "250" : $"T{DateTime.Now:yy}-{DateTime.Now:HHmm}";

    public override async Task<Sonuc> OkutAsync(DepoDbContext db, string girdi, CancellationToken ct = default)
    {
        if (_urunId == 0)
        {
            var u = await new StokSorguServisi(db).BarkodlaBulAsync(girdi, ct);
            if (u is null) return Sonuc.Hata("Barkod bulunamadı.");
            _urunId = u.Id; Talimat = $"{u.Ad}\n→ Net ağırlığı (kg) yaz";
            return Sonuc.Tamam();
        }
        if (_kg == 0)
        {
            if (!Sayi(girdi, out var kg) || kg <= 0) return Sonuc.Hata("Geçerli bir kg değeri yaz.");
            _kg = kg; Talimat = $"{kg:#,##0.##} kg\n→ Lot numarasını okut / yaz";
            return Sonuc.Tamam();
        }
        var urun = await db.Urunler.FirstAsync(u => u.Id == _urunId, ct);
        var sonuc = await new MalKabulServisi(db, new StokHareketServisi(db), new AyniUrunYaninaStratejisi(db))
            .KabulEtAsync(urun, _kg, _kullaniciId, girdi.Trim().ToUpperInvariant(), ct: ct);
        if (!sonuc.Basarili) return Sonuc.Hata(sonuc.Mesaj);
        Talimat = "Yerleştir: " + string.Join(", ", sonuc.Veri!.Select(p => $"{p.GozKodu} ({p.Miktar:#,##0.##} kg)")) + "\n\nSıradaki ipliğin barkodunu okut";
        _urunId = 0; _kg = 0;
        return Sonuc.Tamam(sonuc.Mesaj);
    }
}

/// <summary>Açık sayım oturumunu terminalden saydırır: göz barkodu → sayılan kg.</summary>
public class SayimAkisi(int? kullaniciId) : TerminalAkisi
{
    private int _satirId;

    public override string Ad => "Sayım";

    public override async Task<string> OrnekAsync(DepoDbContext db, CancellationToken ct = default)
    {
        var o = await new SayimServisi(db, new StokHareketServisi(db)).AcikOturumAsync(ct);
        if (o is null) return "";
        return _satirId == 0 ? o.Satirlar.Where(s => s.Sayilacak).Select(s => s.Goz!.Kod).Order().FirstOrDefault() ?? ""
            : o.Satirlar.First(s => s.Id == _satirId).SistemMiktari.ToString("0.##");
    }

    public override async Task BaslatAsync(DepoDbContext db, CancellationToken ct = default)
    {
        _satirId = 0;
        var o = await new SayimServisi(db, new StokHareketServisi(db)).AcikOturumAsync(ct);
        var kalan = o?.Satirlar.Count(s => s.Sayilacak) ?? 0;
        Talimat = o is null ? "Açık sayım yok.\nSayım ekranından başlatın." : kalan == 0 ? "Tüm satırlar sayıldı.\nSayım ekranından farkları uygulayın."
            : $"{kalan} satır kaldı. Sıradaki: {o.Satirlar.Where(s => s.Sayilacak).Min(s => s.Goz!.Kod)}\n→ Göz barkodunu okut";
    }

    public override async Task<Sonuc> OkutAsync(DepoDbContext db, string girdi, CancellationToken ct = default)
    {
        var servis = new SayimServisi(db, new StokHareketServisi(db));
        var o = await servis.AcikOturumAsync(ct);
        if (o is null) return Sonuc.Hata("Açık sayım yok.");
        if (_satirId == 0)
        {
            var kod = girdi.Trim().ToUpperInvariant();
            var s = o.Satirlar.FirstOrDefault(x => x.Sayilacak && (x.Goz!.Kod == kod || x.Goz.Barkod == kod));
            if (s is null) return Sonuc.Hata("Bu gözde sayılacak satır yok.");
            _satirId = s.Id; Talimat = $"{s.Goz!.Kod}\n{s.Urun!.Ad}\nLot {s.LotNo}\n→ Sayılan kg yaz";
            return Sonuc.Tamam();
        }
        if (!Sayi(girdi, out var kg)) return Sonuc.Hata("Geçerli bir kg değeri yaz.");
        var sonuc = await servis.SayAsync(_satirId, kg, kullaniciId, ct);
        if (sonuc.Basarili) await BaslatAsync(db, ct);
        return sonuc;
    }
}
