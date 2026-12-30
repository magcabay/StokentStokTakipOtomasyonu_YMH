using DepoStokTakip.Business.Lojistik;
using DepoStokTakip.DataAccess;
using DepoStokTakip.Entities.Lojistik;
using DepoStokTakip.UI.Ortak;
using DevExpress.XtraEditors;
using Microsoft.EntityFrameworkCore;

namespace DepoStokTakip.UI.Sayfalar;

/// <summary>Günlük ve haftalık rampa takvimi: her satır bir rampa, bloklar randevular. Çakışma ve yön kuralı serviste.</summary>
public class RampaSayfasi : Sayfa
{
    private readonly DateEdit _gun = new() { EditValue = DateTime.Today };
    private readonly ComboBoxEdit _rampa = Giris.Liste(), _sevkiyat = Giris.Liste();
    private readonly TimeSpanEdit _saat = new() { EditValue = TimeSpan.FromHours(9) };
    private readonly SpinEdit _sure = Giris.Sayi(12);
    private readonly Cizelge _cizelge = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _durum;
    private readonly ComboBoxEdit _gorunum = Giris.Liste([new Secenek(false, "Günlük görünüm"), new Secenek(true, "Haftalık görünüm")]);
    private bool Haftalik => Giris.Deger<bool>(_gorunum);

    public override string Baslik => "Rampa takvimi";

    public RampaSayfasi()
    {
        _durum = Etiket("Mavi: gelen · turuncu: giden · iptal için randevuya tıklayın", Gorunum.AltBaslikFont, Gorunum.Ikincil);
        var baslik = Arayuz.Panel(DockStyle.Top, 58);
        baslik.Controls.Add(_durum);
        baslik.Controls.Add(Etiket(Baslik, Gorunum.BaslikFont));
        _sure.Value = 2;
        _saat.Properties.DisplayFormat.FormatString = _saat.Properties.EditFormat.FormatString = "hh\\:mm";
        _gun.EditValueChanged += async (_, _) => await YenileAsync();
        _gorunum.SelectedIndexChanged += async (_, _) => await YenileAsync();
        var form = Giris.Form(DockStyle.Right, 300, ("Görünüm", _gorunum), ("Gün", _gun), ("Rampa", _rampa), ("Sevkiyat", _sevkiyat), ("Başlangıç saati", _saat), ("Süre (saat)", _sure),
            ("", Arayuz.Birincil(Arayuz.Dugme("Randevu ver", 200, async (_, _) => await VerAsync()))),
            ("", Arayuz.Dugme("Seçili randevuyu iptal et", 200, async (_, _) => await IptalAsync())));
        Controls.Add(new KartPanel("Randevular (rampa × zaman)", _cizelge));
        Controls.Add(form);
        Controls.Add(baslik);
    }

    private DateTime Gun => _gun.DateTime.Date;

    public override async Task YenileAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var rampalar = await db.Rampalar.AsNoTracking().Where(r => r.AktifMi).OrderBy(r => r.Kod).ToListAsync();
            Giris.Doldur(_rampa, rampalar.Select(r => new Secenek(r.Id, $"{r.Kod} ({(r.Yon.ToString() == "HerIkisi" ? "gelen/giden" : r.Yon.ToString().ToLower())})")));
            var sevkiyatlar = await db.Sevkiyatlar.AsNoTracking().Include(s => s.TasimaAraci).Include(s => s.Cari)
                .Where(s => s.Durum != SevkiyatDurumu.Tamamlandi && s.Durum != SevkiyatDurumu.Iptal).OrderBy(s => s.SevkiyatNo).ToListAsync();
            Giris.Doldur(_sevkiyat, sevkiyatlar.Select(s => new Secenek(s.Id, $"{s.SevkiyatNo} · {s.Cari?.Unvan}")));
            var ilk = Haftalik ? Gun.AddDays(-(((int)Gun.DayOfWeek + 6) % 7)) : Gun;   // hafta pazartesi başlar
            var bas = ilk.ToUniversalTime();
            var son = bas.AddDays(Haftalik ? 7 : 1);
            var randevular = await db.RampaRandevulari.AsNoTracking().Include(r => r.Sevkiyat).ThenInclude(s => s!.TasimaAraci)
                .Where(r => r.AktifMi && r.Baslangic < son && r.Bitis > bas).ToListAsync();
            _cizelge.Ayarla(ilk, Haftalik, rampalar.Select(r => (r.Id, r.Kod)).ToList(), randevular);
        }
        catch (Exception ex) { _durum.Text = ex.GetBaseException().Message; }
    }

    private async Task VerAsync()
    {
        try
        {
            await using var db = DbBaglanti.Olustur();
            var bas = DateTime.SpecifyKind(Gun + _saat.TimeSpan, DateTimeKind.Local);
            var sonuc = await new RampaRandevuServisi(db).OlusturAsync(Giris.Deger<int>(_rampa), Giris.Deger<int>(_sevkiyat), bas, bas.AddHours((double)_sure.Value));
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            _durum.Text = sonuc.Mesaj;
            await YenileAsync();
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private async Task IptalAsync()
    {
        if (_cizelge.Secili is not { } r) { Arayuz.Hata(this, "Önce takvimde bir randevuya tıklayın."); return; }
        if (!Arayuz.Onay(this, $"{r.Baslangic.ToLocalTime():dd.MM.yyyy HH:mm} · {r.Sevkiyat?.SevkiyatNo} randevusu iptal edilsin mi?")) return;
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await new RampaRandevuServisi(db).IptalAsync(r.Id);
            if (!sonuc.Basarili) { Arayuz.Hata(this, sonuc.Mesaj); return; }
            await YenileAsync();
            _durum.Text = sonuc.Mesaj;
        }
        catch (Exception ex) { Arayuz.Hata(this, ex.GetBaseException().Message); }
    }

    private sealed class Cizelge : Control
    {
        private const int IlkSaat = 6, SonSaat = 24;
        private DateTime _gun = DateTime.Today;
        private bool _hafta;
        private List<(int Id, string Kod)> _rampalar = new();
        private List<RampaRandevusu> _randevular = new();

        private readonly List<(Rectangle Kutu, RampaRandevusu Randevu)> _kutular = new();

        /// <summary>Takvimde tıklanan randevu.</summary>
        public RampaRandevusu? Secili { get; private set; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Secili = _kutular.FirstOrDefault(k => k.Kutu.Contains(e.Location)).Randevu;
            Invalidate();
        }

        /// <summary>Kutunun yerini tıklama için saklar, seçiliyse çerçeve çizer.</summary>
        private void Isaretle(Graphics g, Rectangle kutu, RampaRandevusu r)
        {
            _kutular.Add((kutu, r));
            if (r.Id != Secili?.Id) return;
            using var kalem = new Pen(Gorunum.Metin, Gorunum.O(3));
            g.DrawRectangle(kalem, kutu);
        }

        public Cizelge() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        public void Ayarla(DateTime gun, bool hafta, List<(int, string)> rampalar, List<RampaRandevusu> randevular)
        { _gun = gun; _hafta = hafta; _rampalar = rampalar; _randevular = randevular; Secili = null; Invalidate(); }

        /// <summary>Sütunlar günler; hücrede o günün randevuları saat sırasıyla alt alta.</summary>
        private void HaftaCiz(Graphics g, Pen cizgi, int sol, int ust, int satir)
        {
            var gunEn = (Width - sol - Gorunum.O(8)) / 7f;
            for (var d = 0; d <= 7; d++)
            {
                var x = sol + d * gunEn;
                g.DrawLine(cizgi, x, ust, x, ust + satir * _rampalar.Count);
                if (d < 7) TextRenderer.DrawText(g, _gun.AddDays(d).ToString("ddd dd.MM"), Gorunum.KartEtiketFont, new Rectangle((int)x, 0, (int)gunEn, ust),
                    _gun.AddDays(d) == DateTime.Today ? Gorunum.Yolda : Gorunum.Ikincil, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            for (var i = 0; i < _rampalar.Count; i++)
            {
                var y = ust + i * satir;
                g.DrawLine(cizgi, 0, y, Width, y);
                TextRenderer.DrawText(g, _rampalar[i].Kod, Gorunum.BolumBaslikFont, new Rectangle(0, y, sol, satir), Gorunum.Metin,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                for (var d = 0; d < 7; d++)
                {
                    var gun = _gun.AddDays(d);
                    var liste = _randevular.Where(r => r.RampaId == _rampalar[i].Id && r.Baslangic.ToLocalTime().Date == gun).OrderBy(r => r.Baslangic).ToList();
                    if (liste.Count == 0) continue;
                    var h = Math.Min(Gorunum.O(26), (satir - 6) / liste.Count);
                    for (var n = 0; n < liste.Count; n++)
                    {
                        var kutu = Rectangle.Round(new RectangleF(sol + d * gunEn + 3, y + 3 + n * h, gunEn - 6, h - 2));
                        using var f = new SolidBrush(liste[n].Sevkiyat?.Yon == SevkiyatYonu.Giden ? Gorunum.CikisRengi : Gorunum.GirisRengi);
                        g.FillRectangle(f, kutu);
                        Isaretle(g, kutu, liste[n]);
                        TextRenderer.DrawText(g, $"{liste[n].Baslangic.ToLocalTime():HH:mm} {liste[n].Sevkiyat?.SevkiyatNo.Replace("SVK-", "#")}", Gorunum.KartEtiketFont, kutu,
                            Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Gorunum.KartZemin);
            _kutular.Clear();
            if (_rampalar.Count == 0) return;
            int sol = Gorunum.O(50), ust = Gorunum.O(28), satir = Math.Min(Gorunum.O(78), (Height - ust) / _rampalar.Count);
            var saatEn = (Width - sol - Gorunum.O(8)) / (float)(SonSaat - IlkSaat);
            using var cizgi = new Pen(Gorunum.Cizgi);
            if (_hafta) { HaftaCiz(g, cizgi, sol, ust, satir); return; }
            for (var s = IlkSaat; s <= SonSaat; s += 2)
            {
                var x = sol + (s - IlkSaat) * saatEn;
                g.DrawLine(cizgi, x, ust, x, ust + satir * _rampalar.Count);
                TextRenderer.DrawText(g, $"{s:00}", Gorunum.KartEtiketFont, new Point((int)x - Gorunum.O(10), 2), Gorunum.Ikincil);
            }
            for (var i = 0; i < _rampalar.Count; i++)
            {
                var y = ust + i * satir;
                g.DrawLine(cizgi, 0, y, Width, y);
                TextRenderer.DrawText(g, _rampalar[i].Kod, Gorunum.BolumBaslikFont, new Rectangle(0, y, sol, satir), Gorunum.Metin,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                foreach (var r in _randevular.Where(r => r.RampaId == _rampalar[i].Id))
                {
                    var b = Math.Max(IlkSaat, (r.Baslangic.ToLocalTime() - _gun).TotalHours);
                    var s = Math.Min(SonSaat, (r.Bitis.ToLocalTime() - _gun).TotalHours);
                    if (s <= b) continue;
                    var kutu = Rectangle.Round(new RectangleF(sol + (float)(b - IlkSaat) * saatEn, y + 5, (float)(s - b) * saatEn - 2, satir - 10));
                    using var yol = Gorunum.Yuvarlak(kutu, Gorunum.O(6));
                    using var f = new SolidBrush(r.Sevkiyat?.Yon == SevkiyatYonu.Giden ? Gorunum.CikisRengi : Gorunum.GirisRengi);
                    g.FillPath(f, yol);
                    Isaretle(g, kutu, r);
                    TextRenderer.DrawText(g, $"{r.Sevkiyat?.SevkiyatNo.Replace("SVK-", "#")}\n{r.Baslangic.ToLocalTime():HH:mm}", Gorunum.KartEtiketFont, kutu,
                        Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }
}
