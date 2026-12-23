# Stokent (depoStokTakip)

Depo takip ve yönetim otomasyonu — YMH219 Nesne Tabanlı Programlama dersi projesi.
Konu: iplik deposu. Demo firma **Yumak İplik Depoculuk A.Ş.** (gerçek bir firma değildir), 25 depo.

**Teknolojiler:** C# · .NET 8 WinForms · DevExpress 26.1 (WXI teması) · PostgreSQL 17 (EF Core 8 + Npgsql) ·
WebView2 + three.js (3D depo, saha) · ML.NET (stok tahmini) · yerel asistan / isteğe bağlı Google Gemini · xUnit

## Öne çıkan özellikler
- **Depo işleri:** mal kabul (ASN, eksik/fazla/hasarlı, cross-dock, kondisyon / ticari ağırlık), yerleştirme önerisi,
  sipariş ve dalga toplama, stok rezervasyonu, paketleme (palet, brüt ağırlık, hacim), sevkiyat, ikmal, transfer, iade ve kalite kararı
- **İplik:** numara, harman, eğirme, bobin/koli; stok kg, lot zorunlu; toplamada tek lot (abraj) tercihi,
  boya partisi devamlılığı, lot seçim stratejileri (FEFO / FIFO / en yakın göz / az kalanı bitir)
- **Çoklu depo:** 25 depo ve depo türleri, depo seçici, depolar arası transfer, siparişe depo önerisi, role göre menü ve görevler
- **Satın alma ve izlenebilirlik:** tahminden sipariş önerisi, onay, kısmi teslim; lot künyesi, geri çağırma listesi, karantina, SSCC palet etiketi
- **Lojistik:** tır / gemi / uçak ile gelen-giden sevkiyat, ETA ve gecikme, rampa randevu takvimi (gün/hafta), harita (benzetim konum), e-İrsaliye UBL-TR XML
- **Sayım ve dönem:** aylık döngüsel (ABC) ve yıllık tam sayım, kör sayım, ikinci sayım ve onay; dönem raporu, dönem kapatma arşivi
- **Tahmin:** ML.NET SSA (güven bandı, Holt-Winters yedek), tükenme tarihi, yoldaki sevkiyatlar, taşıma türü önerisi
- **El terminali simülatörü:** telefon boyutunda ayrı pencereler, barkod okutma, hata sesi; işlemler 3D'ye anında yansır
- **3D ve simülasyon:** gölgeli gerçekçi sahne, tır yanaşması ve forkliftle yükleme-boşaltma, raflar doluluğa göre renkli, gezinti modu, sanal personel/forklift, rota algoritmaları karşılaştırması, 1x/5x/20x hız
- **Kameralar:** rampa/forklift görünümleri, plaka okuyup tırı rampaya alma, 3D saha animasyonu (donanım yoksa benzetim)
- **Asistan:** sohbet ekranı; araç fonksiyonlarıyla (salt okur, SQL yazmaz) lot, stok riski, doluluk, sevkiyat soruları; internet gerektirmeyen yerel dil modeli, isteğe bağlı Gemini
- **Güvenlik ve iz:** rol/yetki profilleri, işlem logu, alan bazında değişiklik geçmişi, eşzamanlı değişiklik koruması (PostgreSQL `xmin`)
- **Raporlar:** en çok çıkanlar, operatör performansı, stok yaşlandırma, devir hızı, tedarikçi performansı, sipariş karşılama, sayım doğruluğu, dönem envanteri (₺ değeri yalnız raporlarda)

Proje raporu: [PDF](Rapor-Dosyasi/Stokent-Proje-Raporu.pdf) ([indir](https://github.com/magcabay/StokentStokTakipOtomasyonu_YMH/raw/main/Rapor-Dosyasi/Stokent-Proje-Raporu.pdf)) · [Word](Rapor-Dosyasi/Stokent-Proje-Raporu.docx)

## Nesne tabanlı programlama kavramları
| Kavram | Örnek |
|---|---|
| Kalıtım (TPH) | `Urun` → `IplikUrunu`; `TasimaAraci` → tır/gemi/uçak; `DepoBinasi`, `Kamera` türleri |
| Soyut sınıf | `Sayfa`, `KartSayfasi`, `TerminalAkisi`, `UyariKaynagi`, `TasimaAraci` |
| Arayüz / Strateji | `IToplamaRotasi`, `LotSecimStratejisi`, depo seçimi, `ITahminModeli`, `IAsistanAraci`, `ISurumlu`, `IDenetlenir` |
| Çok biçimlilik | Taşıma aracına göre varış hesabı, rota / lot / tahmin algoritmalarının aynı arayüzle değişmesi |
| Kapsülleme | Stok miktarı yalnız `StokHareketServisi` üzerinden değişir |
| Generic | `Repository<T>`, `Sonuc<T>` |
| Olay (event) | Kritik stok, dolu göz, geciken sevkiyat → uyarılar ve 3D güncelleme |

## Proje yapısı
```
src/DepoStokTakip.Entities    Varlık sınıfları (ürün/iplik, göz, stok hareketi, sevkiyat, depo, kamera…)
src/DepoStokTakip.DataAccess  EF Core + PostgreSQL, Repository, migration'lar, depo süzgeci, değişiklik izi
src/DepoStokTakip.Business    İş kuralları: Stok, Siparisler, Lojistik, Lokasyon, Terminal, Simulasyon,
                              Tahmin, Asistan, Kameralar, Kalite, Guvenlik, Raporlar, Pano, Ortak
src/DepoStokTakip.UI          DevExpress WinForms arayüzü (Sayfalar, el terminali, gömülü 3D/harita sayfaları)
tools/DepoStokTakip.DbKurulum Veritabanını kuran ve örnek veri (25 depo, 1 yıllık hareket) ekleyen araç
tests/DepoStokTakip.Tests     Birim testleri (xUnit, EF InMemory) — 107 test
```

## Windows'ta kurulum ve çalıştırma
Gerekenler: Git, .NET 8 SDK, PostgreSQL 17. DevExpress paketleri nuget.org'dan gelir, ayrı kurulum gerekmez
(deneme sürümü; derlemede DX1000 uyarısı normaldir).

```powershell
git clone https://github.com/magcabay/StokentStokTakipOtomasyonu_YMH.git
cd StokentStokTakipOtomasyonu_YMH
setx DEPOSTOKTAKIP_DB "Host=localhost;Port=5432;Database=depostoktakip;Username=postgres;Password=<şifre>"
```
Yeni bir terminal açıp:
```powershell
dotnet tool restore
dotnet run --project tools/DepoStokTakip.DbKurulum               # tablolar + örnek veri
dotnet run --project tools/DepoStokTakip.DbKurulum -- --sifirla  # baştan kur
dotnet run --project tools/DepoStokTakip.DbKurulum -- --tarihleri-guncelle  # örnek veriyi bugüne taşır
dotnet test
dotnet run --project src/DepoStokTakip.UI
```
Bağlantı ayarı önce uygulama klasöründeki `baglanti.txt` dosyasından, yoksa `DEPOSTOKTAKIP_DB` ortam değişkeninden okunur.
`baglanti.txt` ve şifreler Git'e gönderilmez.

Örnek kullanıcılar: `admin / admin123`, `sorumlu / sorumlu123`, `operator / operator123`
(depo personeli ve şefler `tools/DepoStokTakip.DbKurulum/SirketVerisi.cs` içinde).

### Çift tıklanacak sürüm
```powershell
dotnet publish src/DepoStokTakip.UI -c Release -r win-x64 --self-contained true -o yayin
```
`yayin\DepoStokTakip.exe` .NET kurulu olmayan bilgisayarda da açılır. `yayin\veritabani-sunucu.txt` varsa
uygulama PostgreSQL sunucusunu kendisi başlatır ve kapanışta durdurur (servis olarak kurulmamış PostgreSQL için).

### Kurulum dosyası (setup)
`tools/Kurulum/hazirla.ps1`, `yayin` klasörü hazırken uygulamayı, PostgreSQL 17'yi ve örnek veriyi tek dosyada toplar:
`cikti/Stokent-Kurulum.exe`. Hazır dosya: [kurulum/Stokent-Kurulum.exe](kurulum/Stokent-Kurulum.exe) (Git LFS). Hedef bilgisayarda .NET ya da PostgreSQL gerekmez; yönetici izni istemez.
3D ekranlar ve harita internet bağlantısı ister.

### Asistan (isteğe bağlı)
Varsayılan olarak yerel asistan çalışır. Gemini kullanmak için `GEMINI_API_KEY` (isteğe bağlı `GEMINI_MODEL`)
ortam değişkeni tanımlanır; anahtar Git'e girmez.

## Durum
- ✅ Faz 1 · temel modüller, çoklu depo, sayım, dönem kapanışı, raporlar
- ✅ Faz 2 · el terminali, 3D depo, rampa takvimi, harita, tahmin
- ✅ Faz 3 · ML.NET tahmin, asistan araçları, simülasyon, gezinti modu, kameralar
- Bilinçli olarak kapsam dışı: gerçek GİB/entegratör bağlantısı, RFID, ERP entegrasyonu, faturalama, gerçek plaka tanıma
