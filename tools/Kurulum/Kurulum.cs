// Stokent kurulum programı.
// Windows'la gelen .NET Framework derleyicisiyle derlenir (hazirla.ps1); hedef bilgisayarda hiçbir ön kurulum gerekmez.
// Uygulama, PostgreSQL ve örnek veri bu exe'nin sonuna eklenmiş zip paketindedir.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Stokent Kurulumu")]
[assembly: AssemblyProduct("Stokent")]
[assembly: AssemblyVersion("1.0.0.0")]

/// <summary>Exe'nin sonundaki zip paketini ayrı bir dosyaymış gibi okutur.</summary>
class AltAkis : Stream
{
    readonly Stream _k; readonly long _bas, _boy; long _kon;
    public AltAkis(Stream k, long bas, long boy) { _k = k; _bas = bas; _boy = boy; }
    public override bool CanRead { get { return true; } }
    public override bool CanSeek { get { return true; } }
    public override bool CanWrite { get { return false; } }
    public override long Length { get { return _boy; } }
    public override long Position { get { return _kon; } set { _kon = value; } }
    public override int Read(byte[] b, int o, int n)
    {
        n = (int)Math.Min(n, _boy - _kon); if (n <= 0) return 0;
        _k.Position = _bas + _kon; n = _k.Read(b, o, n); _kon += n; return n;
    }
    public override long Seek(long o, SeekOrigin s) { _kon = s == SeekOrigin.Begin ? o : s == SeekOrigin.Current ? _kon + o : _boy + o; return _kon; }
    public override void Flush() { }
    public override void SetLength(long v) { throw new NotSupportedException(); }
    public override void Write(byte[] b, int o, int n) { throw new NotSupportedException(); }
    protected override void Dispose(bool d) { if (d) _k.Dispose(); base.Dispose(d); }
}

class Kurucu
{
    public const string Ad = "Stokent", Isaret = "kurulum-bilgisi.txt", Imza = "DSTKUR01";
    const string KayitYolu = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Stokent";
    static readonly string[] Parcalar = { "uygulama", "pgsql", "veri" };
    readonly string _hedef; readonly Action<int, string> _bildir;
    string _sifre; int _kapi;
    public Kurucu(string hedef, Action<int, string> bildir) { _hedef = hedef; _bildir = bildir; }

    public static string Kendisi { get { return Assembly.GetExecutingAssembly().Location; } }

    static long PaketBoyu(Stream f)
    {
        if (f.Length < 16) return 0;
        var son = new byte[16]; f.Position = f.Length - 16; f.Read(son, 0, 16);
        return Encoding.ASCII.GetString(son, 8, 8) == Imza ? BitConverter.ToInt64(son, 0) : 0;
    }

    /// <summary>Klasör uygun değilse nedenini döndürür. İçinde başka dosyalar olan bir klasöre kurulmaz.</summary>
    public static string Denetle(string hedef)
    {
        if (string.IsNullOrWhiteSpace(hedef) || !Path.IsPathRooted(hedef)) return "Geçerli bir klasör yazın.";
        if (hedef.Any(c => c > 127)) return "Klasör yolunda Türkçe karakter olmasın (veritabanı sunucusu desteklemiyor).";
        if (File.Exists(Path.Combine(hedef, Isaret))) return "Program bu klasörde zaten kurulu. Önce kaldırın veya başka klasör seçin.";
        if (Directory.Exists(hedef) && Directory.EnumerateFileSystemEntries(hedef).Any()) return "Klasör boş değil. Boş ya da yeni bir klasör seçin.";
        try { if (new DriveInfo(Path.GetPathRoot(hedef)).AvailableFreeSpace < 1200L << 20) return "Bu sürücüde en az 1,2 GB boş yer gerekiyor."; } catch { return "Sürücü bulunamadı."; }
        return null;
    }

    public void Kur()
    {
        var hata = Denetle(_hedef); if (hata != null) throw new InvalidOperationException(hata);
        try
        {
            Directory.CreateDirectory(_hedef);
            File.WriteAllText(Yol(Isaret), Ad + " · " + DateTime.Now);
            Ac(); VeritabaniKur(); Kisayollar();
            _bildir(100, "Kurulum tamamlandı.");
        }
        catch { try { Durdur(); Temizle(_hedef); } catch { } throw; }
    }

    string Yol(params string[] p) { return Path.Combine(new[] { _hedef }.Concat(p).ToArray()); }

    void Ac()
    {
        using (var f = File.OpenRead(Kendisi))
        {
            var boy = PaketBoyu(f); if (boy == 0) throw new InvalidDataException("Kurulum paketi eksik; dosyayı yeniden indirin.");
            var bas = f.Length - 16 - boy;
            using (var k = File.Create(Yol("Kaldir.exe"))) { f.Position = 0; var t = new byte[bas]; f.Read(t, 0, t.Length); k.Write(t, 0, t.Length); }
            using (var zip = new ZipArchive(new AltAkis(File.OpenRead(Kendisi), bas, boy)))
            {
                long toplam = zip.Entries.Sum(e => e.Length), acilan = 0; var kok = Path.GetFullPath(_hedef).TrimEnd('\\') + "\\";
                foreach (var e in zip.Entries)
                {
                    var y = Path.GetFullPath(Path.Combine(_hedef, e.FullName)); if (!y.StartsWith(kok, StringComparison.OrdinalIgnoreCase)) continue;
                    if (e.Name == "") { Directory.CreateDirectory(y); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(y)); e.ExtractToFile(y, true); acilan += e.Length;
                    _bildir((int)(acilan * 70 / toplam), "Dosyalar kopyalanıyor: " + e.Name);
                }
            }
        }
    }

    void VeritabaniKur()
    {
        _bildir(72, "Veritabanı hazırlanıyor...");
        var b = new byte[18]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
        _sifre = Convert.ToBase64String(b).Replace('+', 'x').Replace('/', 'y'); _kapi = BosKapi();
        var gecici = Yol("sifre.tmp"); File.WriteAllText(gecici, _sifre);
        try { Calistir("initdb", "-D \"" + Yol("veri") + "\" -U postgres -A scram-sha-256 -E UTF8 --locale=C --locale-provider=builtin --builtin-locale=C.UTF-8 --pwfile=\"" + gecici + "\""); }
        finally { File.Delete(gecici); }
        File.AppendAllText(Yol("veri", "postgresql.conf"), "\nport = " + _kapi + "\nlisten_addresses = 'localhost'\n");
        _bildir(80, "Veritabanı sunucusu başlatılıyor...");
        Calistir("pg_ctl", "start -D \"" + Yol("veri") + "\" -l \"" + Yol("veri-sunucu.log") + "\" -w -t 60");
        _bildir(86, "Örnek veriler yükleniyor...");
        var bag = "-h localhost -p " + _kapi + " -U postgres -w ";
        Calistir("createdb", bag + "depoiplik");
        Calistir("pg_restore", bag + "--no-owner --exit-on-error -d depoiplik \"" + Yol("ornek-veri.dump") + "\"");
        File.WriteAllText(Yol("uygulama", "baglanti.txt"), "Host=localhost;Port=" + _kapi + ";Database=depoiplik;Username=postgres;Password=" + _sifre);
        File.WriteAllText(Yol("uygulama", "veritabani-sunucu.txt"), Yol("pgsql", "bin", "pg_ctl.exe") + "\r\n" + Yol("veri"));
        _bildir(94, "Veritabanı kapatılıyor (program açılınca kendisi başlatır)...");
        Durdur();
    }

    static int BosKapi()
    {
        for (var k = 5439; k < 5500; k++) { var d = new TcpListener(IPAddress.Loopback, k); try { d.Start(); d.Stop(); return k; } catch (SocketException) { } }
        throw new InvalidOperationException("Boş bağlantı noktası bulunamadı.");
    }

    void Durdur() { if (File.Exists(Yol("veri", "postmaster.pid"))) Calistir("pg_ctl", "stop -D \"" + Yol("veri") + "\" -m fast -w -t 30"); }

    void Calistir(string arac, string p)
    {
        var bilgi = new ProcessStartInfo(Yol("pgsql", "bin", arac + ".exe"), p) { UseShellExecute = false, CreateNoWindow = true };
        bilgi.EnvironmentVariables["PGPASSWORD"] = _sifre ?? "";
        // Sunucuyu başlatan komutun çıktısı yönlendirilmez: arka planda kalan sunucu çıktıyı açık tutar ve kurulum bekler
        var oku = arac != "pg_ctl"; bilgi.RedirectStandardError = oku;
        using (var i = Process.Start(bilgi))
        {
            var h = oku ? i.StandardError.ReadToEnd() : ""; i.WaitForExit();
            if (i.ExitCode != 0) throw new InvalidOperationException(arac + " çalışmadı (kod " + i.ExitCode + "). " + h.Trim());
        }
    }

    static string Masaustu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Ad + ".lnk"); } }
    static string Baslat { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Ad + ".lnk"); } }

    void Kisayollar()
    {
        _bildir(97, "Kısayollar oluşturuluyor...");
        dynamic kabuk = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach (var y in new[] { Masaustu, Baslat })
        {
            dynamic k = kabuk.CreateShortcut(y); k.TargetPath = Yol("uygulama", "DepoStokTakip.exe"); k.WorkingDirectory = Yol("uygulama"); k.Description = Ad; k.Save();
        }
        using (var a = Registry.CurrentUser.CreateSubKey(KayitYolu))
        {
            a.SetValue("DisplayName", Ad); a.SetValue("DisplayVersion", "1.0"); a.SetValue("Publisher", "Miraç Özcan AĞCABAY"); a.SetValue("InstallLocation", _hedef);
            a.SetValue("DisplayIcon", Yol("uygulama", "DepoStokTakip.exe")); a.SetValue("UninstallString", "\"" + Yol("Kaldir.exe") + "\" /kaldir"); a.SetValue("NoModify", 1); a.SetValue("NoRepair", 1);
        }
    }

    public static void Kaldir(string hedef)
    {
        if (!File.Exists(Path.Combine(hedef, Isaret))) throw new InvalidOperationException("Bu klasörde kurulum bulunamadı: " + hedef);
        if (Process.GetProcessesByName("DepoStokTakip").Any(p => { try { return p.MainModule.FileName.StartsWith(hedef, StringComparison.OrdinalIgnoreCase); } catch { return false; } }))
            throw new InvalidOperationException("Program açık. Önce programı kapatın.");
        new Kurucu(hedef, (a, b) => { }).Durdur();
        foreach (var y in new[] { Masaustu, Baslat }) if (File.Exists(y)) File.Delete(y);
        Registry.CurrentUser.DeleteSubKeyTree(KayitYolu, false);
        Temizle(hedef);
    }

    /// <summary>Yalnız kurulumun koyduğu parçaları siler; klasörde başka dosya varsa klasör kalır.</summary>
    static void Temizle(string hedef)
    {
        foreach (var p in Parcalar) { var y = Path.Combine(hedef, p); if (Directory.Exists(y)) Directory.Delete(y, true); }
        foreach (var d in new[] { "ornek-veri.dump", "veri-sunucu.log", "sifre.tmp", Isaret }) File.Delete(Path.Combine(hedef, d));
        // Çalışan Kaldir.exe kendini silemez: kapandıktan sonra komut satırı siler (klasör boşsa o da gider)
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Path.Combine(hedef, "Kaldir.exe") + "\" & rmdir \"" + hedef + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
    }
}

class Sihirbaz : Form
{
    static readonly Color Mavi = Color.FromArgb(37, 99, 235), Koyu = Color.FromArgb(17, 24, 39);
    readonly Label _baslik = new Label(), _metin = new Label(), _durum = new Label();
    readonly TextBox _yol = new TextBox { Text = @"C:\Stokent" }; readonly Button _gozat = new Button { Text = "Gözat..." };
    readonly ProgressBar _cubuk = new ProgressBar(); readonly CheckBox _ac = new CheckBox { Text = "Programı şimdi aç", Checked = true };
    readonly Button _ileri = new Button(), _geri = new Button { Text = "< Geri" }, _iptal = new Button { Text = "Vazgeç" };
    int _adim; bool _calisiyor;

    public Sihirbaz()
    {
        Text = "Stokent Kurulumu"; Font = new Font("Segoe UI", 9.75f); AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(640, 410); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.White;
        Icon = Icon.ExtractAssociatedIcon(Kurucu.Kendisi);
        var sol = new Panel { Dock = DockStyle.Left, Width = 170, BackColor = Koyu };
        using (var ik = new Icon(Icon, 48, 48)) sol.Controls.Add(new PictureBox { Image = ik.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(55, 60, 60, 60) });
        sol.Controls.Add(new Label { Text = "Stokent", ForeColor = Color.White, Font = new Font("Segoe UI", 11, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, 130, 170, 28) });
        sol.Controls.Add(new Label { Text = "Sürüm 1.0", ForeColor = Color.Silver, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, 158, 170, 22) });
        var alt = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.FromArgb(243, 244, 246) };
        _baslik.Font = new Font("Segoe UI", 15, FontStyle.Bold); _baslik.Bounds = new Rectangle(195, 26, 425, 36); _metin.Bounds = new Rectangle(197, 72, 420, 150);
        _yol.Bounds = new Rectangle(199, 232, 315, 26); _gozat.Bounds = new Rectangle(522, 230, 96, 30); _cubuk.Bounds = new Rectangle(199, 232, 418, 22); _durum.Bounds = new Rectangle(197, 262, 420, 60); _durum.ForeColor = Color.DimGray; _ac.Bounds = new Rectangle(199, 232, 300, 28);
        _geri.Bounds = new Rectangle(300, 13, 96, 32); _ileri.Bounds = new Rectangle(402, 13, 110, 32); _iptal.Bounds = new Rectangle(524, 13, 96, 32);
        _ileri.BackColor = Mavi; _ileri.ForeColor = Color.White; _ileri.FlatStyle = FlatStyle.Flat; _ileri.FlatAppearance.BorderSize = 0;
        alt.Controls.AddRange(new Control[] { _geri, _ileri, _iptal });
        Controls.AddRange(new Control[] { _baslik, _metin, _yol, _gozat, _cubuk, _durum, _ac, sol, alt }); AcceptButton = _ileri;
        _gozat.Click += delegate { using (var p = new FolderBrowserDialog()) if (p.ShowDialog(this) == DialogResult.OK) _yol.Text = Path.Combine(p.SelectedPath, "Stokent"); };
        _geri.Click += delegate { Goster(0); }; _iptal.Click += delegate { Close(); }; _ileri.Click += async delegate { await IleriAsync(); };
        FormClosing += (s, e) => { if (_calisiyor) e.Cancel = true; };
        Goster(0);
    }

    void Goster(int adim)
    {
        _adim = adim; _yol.Visible = _gozat.Visible = adim == 1; _cubuk.Visible = adim == 2; _durum.Visible = adim == 1 || adim == 2; _ac.Visible = adim == 3;
        _geri.Visible = adim == 1; _iptal.Visible = adim < 2; _ileri.Visible = adim != 2; _durum.Text = adim == 1 ? "Gereken boş yer: 1,2 GB" : ""; _durum.ForeColor = Color.DimGray;
        _baslik.Text = new[] { "Kuruluma hoş geldiniz", "Kurulum klasörü", "Kuruluyor", "Kurulum tamamlandı" }[adim];
        _metin.Height = (int)((adim == 0 ? 260 : adim == 3 ? 175 : 150) * DeviceDpi / 96f); _ac.Top = _metin.Bottom + 8;
        _ileri.Text = new[] { "İleri >", "Kur", "", "Bitir" }[adim];
        _metin.Text = new[] {
            "Bu sihirbaz Stokent depo takip ve yönetim programını bilgisayarınıza kurar.\n\nKurulumla birlikte gelenler:\n  •  Uygulama (.NET 10 içinde, ayrıca kurulmaz)\n  •  PostgreSQL 17 veritabanı sunucusu\n  •  25 depoluk örnek veri\n\nYönetici izni gerekmez.",
            "Programın kurulacağı klasörü seçin. Klasör yeni ya da boş olmalıdır.\n\nHazırsanız \"Kur\" düğmesine basın.",
            "Dosyalar kopyalanıyor ve veritabanı hazırlanıyor. Bu işlem birkaç dakika sürebilir; pencereyi kapatmayın.",
            "Program kuruldu. Masaüstündeki \"Stokent\" kısayolundan açabilirsiniz.\n\nÖrnek giriş:  admin  /  admin123\n\nKaldırmak için: Ayarlar > Uygulamalar > Stokent" }[adim];
    }

    async Task IleriAsync()
    {
        if (_adim == 0) { Goster(1); return; }
        if (_adim == 3) { if (_ac.Checked) Process.Start(new ProcessStartInfo(Path.Combine(_yol.Text, "uygulama", "DepoStokTakip.exe")) { WorkingDirectory = Path.Combine(_yol.Text, "uygulama") }); Close(); return; }
        var hedef = _yol.Text = _yol.Text.Trim().TrimEnd('\\'); var hata = Kurucu.Denetle(hedef);
        if (hata != null) { _durum.Text = hata; _durum.ForeColor = Color.Firebrick; return; }
        Goster(2); _calisiyor = true; var son = -1;
        try
        {
            await Task.Run(() => new Kurucu(hedef, (y, m) => { if (y == son && y < 70) return; son = y; BeginInvoke((Action)(() => { _cubuk.Value = Math.Min(100, y); _durum.Text = m; })); }).Kur());
            _calisiyor = false; Goster(3);
        }
        catch (Exception ex) { _calisiyor = false; Goster(1); _durum.Text = "Kurulum yapılamadı: " + ex.GetBaseException().Message; _durum.ForeColor = Color.Firebrick; }
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        var klasor = a.Where(x => x.StartsWith("/klasor=")).Select(x => x.Substring(8)).FirstOrDefault(); var sessiz = a.Contains("/sessiz");
        try
        {
            if (a.Contains("/kaldir"))
            {
                var h = Path.GetDirectoryName(Kurucu.Kendisi);
                if (!sessiz && MessageBox.Show("Stokent ve bu kurulumdaki veritabanı silinecek. Kayıtlar geri getirilemez.\n\nDevam edilsin mi?", Kurucu.Ad, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return 1;
                Kurucu.Kaldir(h); if (!sessiz) MessageBox.Show("Program kaldırıldı.", Kurucu.Ad); return 0;
            }
            if (sessiz && klasor != null) { new Kurucu(klasor, (y, m) => { }).Kur(); return 0; }
        }
        catch (Exception ex) { if (sessiz) File.WriteAllText(Path.Combine(Path.GetTempPath(), "depo-kurulum-hata.txt"), ex.ToString()); else MessageBox.Show(ex.GetBaseException().Message, Kurucu.Ad, MessageBoxButtons.OK, MessageBoxIcon.Error); return 2; }
        Application.Run(new Sihirbaz()); return 0;
    }
}
