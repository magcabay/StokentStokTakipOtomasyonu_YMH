using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Gömülü HTML sayfasını veriyle birlikte WebView2'de açar (3D depo ve harita).</summary>
public static class WebSayfa
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private const string Sunucu = "depo-takip.example";

    private const string KoyuStil = """
        body{color:#ebebee!important;background:#202024}
        #yan,button,#ara,.yuzen,#hata{background:#2c2c30!important;color:#ebebee!important;border-color:#424248!important}
        button.secili{background:#2563eb!important;border-color:#2563eb!important;color:#fff!important}
        #detay{background:#26262a!important} #detay,#liste,.satir{border-color:#424248!important}
        .satir:hover,.satir.secili{background:#33415c!important} .satir small{color:#a0a6b0!important} .cubuk{background:#424248!important}
        #harita{background:#202024!important} .leaflet-tile{filter:invert(1) hue-rotate(180deg) brightness(.92) contrast(.9)}
        .leaflet-bar a,.leaflet-control-attribution{background:#2c2c30!important;color:#ebebee!important}

        """;

    /// <summary>Her tarayıcının gösterdiği sayfa; tarayıcı kapanınca kendiliğinden bırakılır.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WebView2, string> _acikSayfa = new();

    /// <summary>Sanal adresin isteklerini diske yazmadan, bellekten ve gömülü kaynaktan karşılar.</summary>
    private static void Cevapla(WebView2 web, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var ad = new Uri(e.Request.Uri).AbsolutePath.TrimStart('/');
        var html = ad.EndsWith(".html");
        Stream? govde = html
            ? _acikSayfa.TryGetValue(web, out var sayfa) ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(sayfa)) : null
            : typeof(WebSayfa).Assembly.GetManifestResourceStream(ad);
        if (govde is not null && ad.EndsWith(".svg"))   // ikonların renk yer tutucusu; sayfa rengi maske ile verir
            using (var okuyucu = new StreamReader(govde)) govde = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(okuyucu.ReadToEnd().Replace("{r}", "#000")));
        var tur = Path.GetExtension(ad) switch { ".html" => "text/html", ".css" => "text/css", ".svg" => "image/svg+xml", _ => "text/javascript" };
        e.Response = web.CoreWebView2.Environment.CreateWebResourceResponse(govde, govde is null ? 404 : 200, govde is null ? "Yok" : "OK",
            $"Content-Type: {tur}; charset=utf-8");
    }

    /// <summary>Her tarayıcıya son bildirilen uyku düzeyi (0 tam, 1 yavaş, 2 durur).</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WebView2, object> _uyku = new();
    private static System.Windows.Forms.Timer? _nobetci;

    /// <summary>
    /// Açılan sayfalar geri dönülünce hazır olsun diye bellekte kalır; ama görünmeyen 3D sahne çizilmez,
    /// başka programa geçilince de yavaşlar. Böylece ekran kartı boşa çalışmaz.
    /// </summary>
    private static void UykuDuzenle()
    {
        var baskaProgramda = Form.ActiveForm is null;
        foreach (var (web, _) in _acikSayfa.ToList())
        {
            if (web.IsDisposed || web.CoreWebView2 is null) continue;
            var form = web.FindForm();
            var duzey = form is null || !web.Visible || form.WindowState == FormWindowState.Minimized ? 2 : baskaProgramda ? 1 : 0;
            if (_uyku.TryGetValue(web, out var son) && (int)son == duzey) continue;
            _uyku.AddOrUpdate(web, duzey);
            _ = web.CoreWebView2.ExecuteScriptAsync($"window.uyku && uyku({duzey})");
        }
    }

    private const string TemaIsareti = "/*TEMA*/";
    private static readonly string VeriKlasoru = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "depoStokTakip", "web");
    private static Task<CoreWebView2Environment>? _ortam;
    private static readonly object Kaynaklar = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WebView2, object> _dinlenen = new();

    /// <summary>Sayfadaki "ekranı aç" tıklamalarını dinler; yalnız kendi sanal adresimizden gelen iletiler işlenir.</summary>
    public static void GitDinle(WebView2 web, Action<string> git) => MesajDinle(web, m =>
    {
        if (m.TryGetProperty("git", out var hedef) && hedef.GetString() is { Length: > 0 } h) git(h);
    });

    public static void MesajDinle(WebView2 web, Action<JsonElement> isle) => web.WebMessageReceived += (_, e) =>
    {
        if (!e.Source.StartsWith($"https://{Sunucu}/")) return;
        using var belge = JsonDocument.Parse(e.WebMessageAsJson);
        // Tarayıcının olay işleyicisi içinde sayfa değiştirmek kilitlenmeye yol açabilir; iş olay döngüsüne bırakılır
        var mesaj = belge.RootElement.Clone();
        web.BeginInvoke(() => isle(mesaj));
    };

    /// <summary>Sayfa açıksa yeniden yüklemeden verisini yeniler (window.guncelle), değilse açar.</summary>
    public static async Task GosterVeyaGuncelleAsync<T>(WebView2 web, string kaynak, T veri)
    {
        if (web.CoreWebView2 is not null && _acikSayfa.TryGetValue(web, out _)
            && await web.CoreWebView2.ExecuteScriptAsync($"typeof guncelle === 'function' && (guncelle({JsonYaz(veri)}), true)") == "true") return;
        await GosterAsync(web, kaynak, veri);
    }

    public static string JsonYaz<T>(T veri) => JsonSerializer.Serialize(veri, Json);

    public static async Task GosterAsync<T>(WebView2 web, string kaynak, T veri, string arama = "", object? depolar = null)
    {
        // Varsayılan JSON kodlayıcı < > & karakterlerini kaçırdığı için script içine güvenle gömülür
        await using var akis = typeof(WebSayfa).Assembly.GetManifestResourceStream(kaynak)!;
        var html = (await new StreamReader(akis).ReadToEndAsync())
            .Replace("/*VERI*/[]", JsonSerializer.Serialize(veri, Json))
            .Replace("/*ARA*/\"\"", JsonSerializer.Serialize(arama))
            .Replace("/*DEPOLAR*/[]", JsonSerializer.Serialize(depolar ?? Array.Empty<object>(), Json));
        if (html.Contains(TemaIsareti)) html = html.Replace(TemaIsareti, Gorunum.KoyuMu ? "koyu" : "acik");   // sayfa kendi temasını bilir
        else if (Gorunum.KoyuMu) html = html.Replace("</style>", KoyuStil + "</style>").Replace("0xe9eef6", "0x202024");
        if (web.CoreWebView2 is null)
        {
            web.DefaultBackgroundColor = Gorunum.SayfaZemin;   // açılırken beyaz parlamasın
            // Sayfa açılırken ikinci bir yenileme gelebilir: hepsi aynı ortamı bekler, dinleyici bir kez bağlanır
            await web.EnsureCoreWebView2Async(await (_ortam ??= CoreWebView2Environment.CreateAsync(null, VeriKlasoru)));
        }
        if (_dinlenen.TryAdd(web, Kaynaklar))
        {
            web.CoreWebView2!.AddWebResourceRequestedFilter($"https://{Sunucu}/*", CoreWebView2WebResourceContext.All);
            web.CoreWebView2.WebResourceRequested += (_, e) => Cevapla(web, e);
            web.CoreWebView2.NavigationCompleted += (_, _) => { _uyku.Remove(web); UykuDuzenle(); };
        }
        _acikSayfa.Remove(web);
        _acikSayfa.Add(web, html);
        if (_nobetci is null)
        {
            _nobetci = new System.Windows.Forms.Timer { Interval = 400, Enabled = true };
            _nobetci.Tick += (_, _) => UykuDuzenle();
        }
        // Sayfa sanal bir adresten açılır: harita sunucusu (OpenStreetMap) kaynak adresi olmayan istekleri reddeder
        web.CoreWebView2!.Navigate($"https://{Sunucu}/{kaynak}?t={Environment.TickCount64}");
    }
}
