# CLAUDE.md — depoStokTakip (uygulama adı: Stokent)

YMH219 Nesne Tabanlı Programlama dersi projesi: depo takip ve yönetim otomasyonu.
Kullanıcıyla **Türkçe** konuş. Kodda Türkçe isimler kullanılıyor (sınıf, metot, değişken); bu düzeni koru.

## Konu: İplik deposu
- Demo firma: Yumak İplik Depoculuk A.Ş. (`Business/Ortak/Firma.cs`; gerçek değil).
- `IplikUrunu : Urun` (TPH): numara, harman, eğirme, bobin/koli; stok kg, lot zorunlu.
- Toplamada tek lot tercih edilir (abraj); İade bölgesi = karantina, oradan toplanmaz.
- Asistan: `YerelAsistan` / `GeminiAsistan` (`GEMINI_API_KEY` ortam değişkeni, isteğe bağlı `GEMINI_MODEL`). Anahtar Git'e girmez.
- Bu PC'de örnek veritabanı adı `depoiplik`. PostgreSQL servis değil (`D:\PostgreSQL\17`, veri `D:\depo-veritabani`); uygulama `yayin\veritabani-sunucu.txt` varsa sunucuyu kendisi başlatır (`VeritabaniSunucusu`).
- El terminali akışları `Business/Terminal` (`TerminalAkisi` soyut sınıfı); kart ekranları `KartSayfasi` soyut sınıfından türer.
- Toplama rotası/dalga: `Business/Simulasyon` (`IToplamaRotasi` stratejileri). Paketleme: `Siparisler/PaketlemeServisi`; ikmal: `Stok/IkmalServisi`. Harita konumları benzetimdir (GPS yok).
- Gömülü HTML sayfaları (3D, harita) `Ortak/WebSayfa` ile sanal adresten açılır (OpenStreetMap kaynak adresi ister).
- Stok rezervasyonu `Stok/RezervasyonServisi`; ASN/hasarlı/cross-dock kabul `Stok/AsnKabulServisi`; uyarılar `Ortak/UyariServisi` (`UyariKaynagi` soyut sınıfı).
- Çoklu depo: `DepoBinasi` türleri (TPH), `DbBaglanti.AktifDepoId` + EF global süzgeci; roller `Guvenlik/YetkiProfili`; örnek 25 depo `tools/DepoStokTakip.DbKurulum/SirketVerisi.cs` (personel şifresi orada).
- Bu PC'de .NET D:\dotnet'te: çift tıklanacak sürüm `dotnet publish src/DepoStokTakip.UI -c Release -r win-x64 --self-contained true -o yayin` (masaüstü kısayolu bunu açar).
- Depolar arası transfer `Stok/DepoTransferServisi`; siparişe depo önerisi `Siparisler/DepoSecimi` (strateji); aylık/yıllık sayım `Stok/SayimServisi.PlanBaslatAsync`; dönem raporu `Raporlar.DonemRaporu`.
- Kameralar `Business/Kameralar/KameraServisi` (`Kamera` TPH; `KameraGorunumu` alt sınıfları); donanım yoksa görüntü ve plaka okuma benzetimdir.
- Ekranlarda stok değeri (₺) gösterilmez (kullanıcı istemedi); yalnız raporlarda.
- Tahmin: ML.NET SSA (`Tahmin/MlNetSsaModeli`), Holt-Winters yedek. Asistan araçları `Asistan/AsistanAraclari.cs` (`IAsistanAraci`); Gemini function calling ile çağırır. Rastgele sipariş: `SimulasyonServisi.RastgeleSiparislerAsync`.
- Satın alma `Siparisler/SatinAlmaServisi`; lot künyesi `Kalite/LotIzlemeServisi`; palet etiketi `Lojistik/Sscc`; yedek `DataAccess/VeritabaniYedegi` (pg_dump). Yerel asistanın dil modeli `NiyetModeli` (ML.NET).
- Pano ve sohbet `wwwroot/pano.html`, `sohbet.html` (ortak `arayuz.css`); 3D sahneler `depo3b.html` ve `saha.html`, ortak modeller `modeller.js`. Sayfalar `WebSayfa` ile bellekten sunulur. Panodaki görevler `Pano/GorevServisi` (`GorevKaynagi` soyut sınıfı).
- Örnek verinin tarihleri eskiyince: DbKurulum `--tarihleri-guncelle`.
- Uygulama adı `Business/Ortak/Uygulama.cs` (Stokent; Yumak yalnız demo firma). Kurulum dosyası: `tools/Kurulum/hazirla.ps1` → `cikti/Stokent-Kurulum.exe` (uygulama + PostgreSQL + örnek veri). Bağlantı sırası: uygulama klasöründeki `baglanti.txt`, sonra `DEPOSTOKTAKIP_DB`.
- Dönem kapanışı `Stok/DonemKapanisServisi` (arşiv `DonemKapanisi`, kilit `StokHareketServisi` doğrulamasında). İlerleme: `ILERLEME.md`.
- Lot seçimi `Stok/LotSecimStratejileri` (FEFO/FIFO/en yakın/az kalanı bitir; `LotSecimStratejisi.Secili`); boya partisi devamı `ToplamaPlanlayici.LotKurali`. Eşzamanlılık `ISurumlu` → xmin (`EszamanliDegisiklikException`). İşlem izi `IDenetlenir` → `DegisiklikKayitlari` (DbContext.Denetim.cs; kurulumda `DenetimAcik=false`). Sağ tık eylemleri `Ortak/SatirEylemleri`; süzgeçli geçiş `SayfayaGit("stok","kritik")`.

## Teknoloji
- C# · .NET 8 · WinForms + DevExpress 26.1.6 (nuget.org paketleri, kurulum gerekmez)
- PostgreSQL 17 + EF Core 8 (Npgsql). **Hoca bir veritabanını yasakladı, hangisi olduğu belirsiz; PostgreSQL'de kal.**
- Katmanlar: `Entities` → `DataAccess` → `Business` → `UI`; `tools/DbKurulum` (migration + örnek veri), `tests` (xUnit, EF InMemory)
- Ayrıntılı özellik planı ve fazlar: `OZELLIKLER.md` (UI ilkeleri bölüm 5)

## Kurallar
- OOP ders projesi: kalıtım (TPH), soyut sınıf, çok biçimlilik, kapsülleme, arayüz/strateji, olay (event), generic repository bilinçli olarak gösteriliyor. Yeni kodda da bu çizgiyi sürdür.
- İş kuralı `Business` katmanında; UI yalnızca servis çağırır.
- `baglanti.txt` ve şifreler **asla** Git'e girmez (gitignore'da). Şifreleri sohbete yazma.
- Commit mesajları Türkçe. Çalışma dalı: `faz1/temel-altyapi`. `main`'e izinsiz push yok.
- DevExpress lisansı: deneme sürümü (DX1000/DX1001 uyarıları normal). Crack/keygen kullanma, önerme.

## Arayüz
- Tema: WXI; açık = "DefaultSkinPalette" (varsayılan; "Freshness" diye palet yok, koyudan dönmez), koyu = "Darkness". `Ortak/Gorunum.cs` her şeyi yönetir. Tema değişince sayfalar yeniden kurulur.
- İkonlar: `src/DepoStokTakip.UI/Ikonlar/*.svg` (kendi setimiz, gömülü kaynak). `{r}` yer tutucusu tema rengine çevrilir.
  DevExpress.Images paketinde SVG ikon **yok**; `ImageResourceCache` kullanma.
- Ana pencere: `FluentDesignForm` + kendi çizdiğimiz koyu sol menü (`Ortak/KoyuMenu.cs`) + başlık çubuğu (arama Ctrl+K, tema, kullanıcı, çıkış). Ribbon yok.
- Sayfalar `Sayfalar/Sayfa` soyut sınıfından türer.

## Windows PC'de geliştirme (Claude burada kodu yazıp uygulamayı kendisi çalıştırabilir)
Bir kez kurulum (PowerShell):
```powershell
winget install Git.Git Microsoft.DotNet.SDK.8 PostgreSQL.PostgreSQL.17
git clone https://github.com/magcabay/stokent-stok-takip-otomasyonu_ymh.git
cd stokent-stok-takip-otomasyonu_ymh; git checkout faz1/temel-altyapi
# PostgreSQL kurulumunda belirlenen postgres şifresiyle (şifreyi sohbete yazma):
setx DEPOSTOKTAKIP_DB "Host=localhost;Port=5432;Database=depostoktakip;Username=postgres;Password=<şifre>"
```
Yeni terminal açıp:
```powershell
dotnet tool restore
dotnet run --project tools/DepoStokTakip.DbKurulum      # tablolar + örnek veri (--sifirla ile baştan)
dotnet test
dotnet run --project src/DepoStokTakip.UI               # uygulama
```
Örnek kullanıcılar: `admin/admin123`, `sorumlu/sorumlu123`, `operator/operator123`.

## Mac'te geliştirme
Mac'te derlenir (EnableWindowsTargeting) ama çalışmaz; UTM'deki Windows ARM VM'de denenir
(`dotnet publish ... -r win-arm64`). VM ↔ Mac paylaşılan klasörde 50 MB üstü dosya kopyalanamaz.
