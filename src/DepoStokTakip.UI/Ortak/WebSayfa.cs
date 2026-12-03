using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace DepoStokTakip.UI.Ortak;

/// <summary>Gömülü HTML sayfasını veriyle birlikte WebView2'de açar (3D depo ve harita).</summary>
public static class WebSayfa
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private const string Sunucu = "depo-takip.example";

    public static async Task GosterAsync<T>(WebView2 web, string kaynak, T veri, string arama = "")
    {
        // Varsayılan JSON kodlayıcı < > & karakterlerini kaçırdığı için script içine güvenle gömülür
        await using var akis = typeof(WebSayfa).Assembly.GetManifestResourceStream(kaynak)!;
        var html = (await new StreamReader(akis).ReadToEndAsync())
            .Replace("/*VERI*/[]", JsonSerializer.Serialize(veri, Json))
            .Replace("/*ARA*/\"\"", JsonSerializer.Serialize(arama));
        var klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "depoStokTakip", "web");
        var sayfalar = Path.Combine(klasor, "sayfalar");
        Directory.CreateDirectory(sayfalar);
        await File.WriteAllTextAsync(Path.Combine(sayfalar, kaynak), html);
        if (web.CoreWebView2 is null)
        {
            await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, klasor));
            web.CoreWebView2!.SetVirtualHostNameToFolderMapping(Sunucu, sayfalar, CoreWebView2HostResourceAccessKind.Allow);
        }
        // Sayfa sanal bir adresten açılır: harita sunucusu (OpenStreetMap) kaynak adresi olmayan istekleri reddeder
        web.CoreWebView2!.Navigate($"https://{Sunucu}/{kaynak}?t={Environment.TickCount64}");
    }
}
