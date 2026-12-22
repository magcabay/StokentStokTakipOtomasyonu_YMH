using DepoStokTakip.Business.Pano;
using DepoStokTakip.UI.Ortak;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Son günlerin giriş / çıkış miktarları: yan yana sütunlar.</summary>
public class HareketGrafigi : YuzeyKontrolu
{
    private List<GunlukHareket> _veri = new();

    private int _gun = -1;   // farenin üzerinde durduğu gün

    public void Ayarla(List<GunlukHareket> veri) { _veri = veri; Invalidate(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var b = Gorunum.O(16);
        var gun = _veri.Count == 0 || e.X < b || e.X >= Width - b ? -1 : Math.Min(_veri.Count - 1, (int)((e.X - b) / ((Width - 2f * b) / _veri.Count)));
        if (gun != _gun) { _gun = gun; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _gun = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void Ciz(Graphics g, Rectangle alan)
    {
        var b = Gorunum.O(16);
        var baslikH = Gorunum.BolumBaslikFont.Height;
        var yaziH = Gorunum.KartEtiketFont.Height;
        Yaz(g, $"Son {_veri.Count} günün hareketi", Gorunum.BolumBaslikFont, Gorunum.Metin,
            new Rectangle(b, b / 2, alan.Width - 2 * b, baslikH));

        // Açıklama (sağ üst)
        var x = alan.Right - b - Gorunum.O(160);
        foreach (var (ad, renk) in new[] { ("Giriş", Gorunum.GirisRengi), ("Çıkış", Gorunum.CikisRengi) })
        {
            using var f = new SolidBrush(renk);
            g.FillEllipse(f, x, b / 2 + (baslikH - Gorunum.O(10)) / 2, Gorunum.O(10), Gorunum.O(10));
            Yaz(g, ad, Gorunum.KartEtiketFont, Gorunum.Ikincil, new Rectangle(x + Gorunum.O(14), b / 2, Gorunum.O(60), baslikH));
            x += Gorunum.O(80);
        }

        if (_veri.Count == 0) return;
        var ust = b / 2 + baslikH + b;
        var alt = alan.Bottom - yaziH - b / 2;
        if (alt - ust < 20) return;
        var enBuyuk = Math.Max(1m, _veri.Max(v => Math.Max(v.Giris, v.Cikis)));
        var dilim = (alan.Width - 2f * b) / _veri.Count;
        var sutun = Math.Max(3f, dilim * 0.28f);

        using var cizgi = new Pen(Gorunum.Cizgi);
        for (var i = 0; i <= 3; i++) { var y = alt - (alt - ust) * i / 3; g.DrawLine(cizgi, b, y, alan.Right - b, y); }

        for (var i = 0; i < _veri.Count; i++)
        {
            var orta = b + dilim * i + dilim / 2;
            if (i == _gun)
                using (var vurgu = new SolidBrush(Color.FromArgb(24, Gorunum.GirisRengi))) g.FillRectangle(vurgu, b + dilim * i, ust, dilim, alt - ust);
            Sutun(g, orta - sutun - 1, sutun, _veri[i].Giris, enBuyuk, ust, alt, Gorunum.GirisRengi);
            Sutun(g, orta + 1, sutun, _veri[i].Cikis, enBuyuk, ust, alt, Gorunum.CikisRengi);
            if (i % 2 == (_veri.Count - 1) % 2)
                Yaz(g, _veri[i].Gun.ToString("dd.MM"), Gorunum.KartEtiketFont, Gorunum.Ikincil,
                    new Rectangle((int)(orta - dilim), alt + 2, (int)(dilim * 2), yaziH), TextFormatFlags.HorizontalCenter);
        }
        if (_veri.All(v => v.Giris == 0 && v.Cikis == 0))
            Yaz(g, "Bu günlerde stok hareketi olmadı", Gorunum.AltBaslikFont, Gorunum.Pasif, new Rectangle(b, ust, alan.Width - 2 * b, alt - ust), TextFormatFlags.HorizontalCenter);
        else if (_gun >= 0 && _gun < _veri.Count) Balon(g, alan, b + dilim * _gun + dilim / 2, ust, _veri[_gun]);
    }

    /// <summary>Üzerine gelinen günün tam değerleri.</summary>
    private static void Balon(Graphics g, Rectangle alan, float orta, int ust, GunlukHareket v)
    {
        var metin = $"{v.Gun:dd MMMM}   giriş {v.Giris:N0} kg · çıkış {v.Cikis:N0} kg";
        var en = TextRenderer.MeasureText(g, metin, Gorunum.KartEtiketFont).Width + Gorunum.O(16);
        var kutu = new Rectangle((int)Math.Clamp(orta - en / 2f, Gorunum.O(8), Math.Max(Gorunum.O(8), alan.Right - en - Gorunum.O(8))), ust, en, Gorunum.O(28));
        using (var yol = Gorunum.Yuvarlak(kutu, Gorunum.O(6))) using (var zemin = new SolidBrush(Color.FromArgb(17, 24, 39))) g.FillPath(zemin, yol);
        Yaz(g, metin, Gorunum.KartEtiketFont, Color.White, kutu, TextFormatFlags.HorizontalCenter);
    }

    private static void Sutun(Graphics g, float x, float genislik, decimal deger, decimal enBuyuk, int ust, int alt, Color renk)
    {
        if (deger <= 0) return;
        var h = Math.Max(3f, (float)(deger / enBuyuk) * (alt - ust));
        using var f = new SolidBrush(renk);
        using var yol = Gorunum.Yuvarlak(Rectangle.Round(new RectangleF(x, alt - h, genislik, h)), Math.Min(Gorunum.O(3), (int)(genislik / 2)));
        g.FillPath(f, yol);
    }
}

/// <summary>Elyaf gruplarına göre stok miktarı: yatay çubuklar.</summary>
public class KategoriGrafigi : YuzeyKontrolu
{
    private List<KategoriDegeri> _veri = new();

    public void Ayarla(List<KategoriDegeri> veri) { _veri = veri; Invalidate(); }

    protected override void Ciz(Graphics g, Rectangle alan)
    {
        var b = Gorunum.O(16);
        var baslikH = Gorunum.BolumBaslikFont.Height;
        var yaziH = Gorunum.KartEtiketFont.Height;
        Yaz(g, "Elyaf grubuna göre stok", Gorunum.BolumBaslikFont, Gorunum.Metin,
            new Rectangle(b, b / 2, alan.Width - 2 * b, baslikH));
        if (_veri.Count == 0) return;

        var ust = b / 2 + baslikH + b / 2;
        var satir = Math.Min((alan.Bottom - b / 2 - ust) / _veri.Count, yaziH + Gorunum.O(18));
        var enBuyuk = Math.Max(1m, _veri.Max(v => v.Deger));
        var genislik = alan.Width - 2 * b;
        for (var i = 0; i < _veri.Count; i++)
        {
            var y = ust + satir * i;
            Yaz(g, _veri[i].Kategori, Gorunum.KartEtiketFont, Gorunum.Metin, new Rectangle(b, y, genislik * 2 / 3, yaziH));
            Yaz(g, $"{_veri[i].Deger:N0} kg", Gorunum.KartEtiketFont, Gorunum.Ikincil, new Rectangle(b, y, genislik, yaziH), TextFormatFlags.Right);
            var cubukY = y + yaziH + 1;
            var kalin = Math.Max(3, Math.Min(Gorunum.O(7), satir - yaziH - 3));
            using var iz = new SolidBrush(Gorunum.Cizgi);
            using var dolu = new SolidBrush(Gorunum.GirisRengi);
            using (var yol = Gorunum.Yuvarlak(new Rectangle(b, cubukY, genislik, kalin), kalin / 2)) g.FillPath(iz, yol);
            var uzunluk = Math.Max(kalin, (int)(genislik * (double)(_veri[i].Deger / enBuyuk)));
            using (var yol = Gorunum.Yuvarlak(new Rectangle(b, cubukY, uzunluk, kalin), kalin / 2)) g.FillPath(dolu, yol);
        }
    }
}
