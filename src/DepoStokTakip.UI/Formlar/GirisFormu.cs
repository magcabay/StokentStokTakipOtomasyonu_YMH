using DepoStokTakip.Business.Guvenlik;
using DepoStokTakip.DataAccess;
using DepoStokTakip.UI.Ortak;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace DepoStokTakip.UI.Formlar;

/// <summary>Sade giriş ekranı: iki alan, bir buton. Enter ile giriş yapılır.</summary>
public class GirisFormu : XtraForm
{
    private readonly TextEdit _kullanici = new();
    private readonly TextEdit _sifre = new();
    private readonly SimpleButton _girisButonu = new();
    private readonly LabelControl _hata = new();

    public GirisFormu()
    {
        Text = "depoStokTakip · Giriş";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        ClientSize = new Size(420, 470);
        IconOptions.SvgImage = Gorunum.Ikon(Gorunum.Ikonlar.Stok);
        KeyPreview = true;

        var icerik = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(48, 40, 48, 32),
            ColumnCount = 1,
            RowCount = 9,
            BackColor = Color.Transparent
        };
        icerik.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var logo = new PictureEdit
        {
            Properties = { ShowMenu = false, SizeMode = DevExpress.XtraEditors.Controls.PictureSizeMode.Zoom },
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            BackColor = Color.Transparent,
            Size = new Size(56, 56),
            Anchor = AnchorStyles.None,
            SvgImage = Gorunum.Ikon(Gorunum.Ikonlar.Stok),
            SvgImageSize = new Size(56, 56)
        };
        logo.Properties.Appearance.BackColor = Color.Transparent;

        var baslik = Etiket("depoStokTakip", Gorunum.BaslikFont);
        var alt = Etiket("Depo takip ve yönetim sistemi", Gorunum.AltBaslikFont);
        alt.Appearance.ForeColor = DXSkinColors.ForeColors.DisabledText;

        Alan(_kullanici, "Kullanıcı adı");
        Alan(_sifre, "Şifre");
        _sifre.Properties.UseSystemPasswordChar = true;

        _hata.Appearance.ForeColor = Gorunum.Kritik;
        _hata.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        _hata.AutoSizeMode = LabelAutoSizeMode.None;
        _hata.Dock = DockStyle.Fill;
        _hata.Text = "";

        _girisButonu.Text = "Giriş yap";
        _girisButonu.Dock = DockStyle.Fill;
        _girisButonu.Height = 38;
        _girisButonu.Appearance.BackColor = DXSkinColors.FillColors.Primary;
        _girisButonu.Appearance.Font = new Font("Segoe UI Semibold", 10f);
        _girisButonu.Click += async (_, _) => await GirisYapAsync();

        var ipucu = Etiket("Örnek: admin / admin123", Gorunum.KartEtiketFont);
        ipucu.Appearance.ForeColor = DXSkinColors.ForeColors.DisabledText;

        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));  // logo
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));  // başlık
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));  // alt başlık
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // kullanıcı
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // şifre
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));  // hata
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));  // buton
        icerik.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));  // ipucu

        icerik.Controls.Add(logo, 0, 0);
        icerik.Controls.Add(baslik, 0, 1);
        icerik.Controls.Add(alt, 0, 2);
        icerik.Controls.Add(_kullanici, 0, 3);
        icerik.Controls.Add(_sifre, 0, 4);
        icerik.Controls.Add(_hata, 0, 5);
        icerik.Controls.Add(_girisButonu, 0, 6);
        icerik.Controls.Add(ipucu, 0, 8);
        Controls.Add(icerik);

        AcceptButton = null; // Enter'ı kendimiz yönetiyoruz (async)
        KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await GirisYapAsync(); }
            if (e.KeyCode == Keys.Escape) Close();
        };
        _kullanici.EditValueChanged += (_, _) => _hata.Text = "";
        _sifre.EditValueChanged += (_, _) => _hata.Text = "";
        Shown += (_, _) => _kullanici.Focus();
    }

    private static LabelControl Etiket(string metin, Font font)
    {
        var l = new LabelControl
        {
            Text = metin,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        l.Appearance.Font = font;
        l.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        l.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        return l;
    }

    private static void Alan(TextEdit kutu, string ipucu)
    {
        kutu.Dock = DockStyle.Fill;
        kutu.Margin = new Padding(0, 6, 0, 6);
        kutu.Properties.NullValuePrompt = ipucu;
        kutu.Properties.Appearance.Font = new Font("Segoe UI", 11f);
        kutu.Properties.AutoHeight = false;
        kutu.Height = 36;
    }

    private bool _calisiyor;

    private async Task GirisYapAsync()
    {
        if (_calisiyor) return;
        _calisiyor = true;
        _girisButonu.Enabled = false;
        _girisButonu.Text = "Giriş yapılıyor…";
        try
        {
            await using var db = DbBaglanti.Olustur();
            var sonuc = await new GirisServisi(db).GirisYapAsync(_kullanici.Text, _sifre.Text);
            if (!sonuc.Basarili)
            {
                _hata.Text = sonuc.Mesaj;
                _sifre.Text = "";
                _sifre.Focus();
                return;
            }
            Oturum.Baslat(sonuc.Veri!);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) when (ex is Npgsql.NpgsqlException or System.Net.Sockets.SocketException or TimeoutException
                                   || ex.GetBaseException() is Npgsql.NpgsqlException or System.Net.Sockets.SocketException)
        {
            _hata.Text = "Veritabanına bağlanılamadı. Mac açık ve PostgreSQL çalışıyor mu?";
        }
        finally
        {
            _calisiyor = false;
            if (!IsDisposed)
            {
                _girisButonu.Enabled = true;
                _girisButonu.Text = "Giriş yap";
            }
        }
    }
}
