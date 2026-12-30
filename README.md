<div align="center">

# Stokent

**İplik depoları için depo takip ve yönetim otomasyonu**

Mal kabulden sevkiyata bütün depo sürecini tek uygulamada yöneten, 3D depo görünümü, stok tahmini ve yapay zekâ destekli asistanı olan masaüstü uygulaması.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-12-239120)
![DevExpress](https://img.shields.io/badge/DevExpress-WinForms%2026.1-FF7200)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white)
![Testler](https://img.shields.io/badge/birim%20testi-107-2E7D32)

[Ekranlar](#ekranlar) · [Özellikler](#özellikler) · [Mimari](#mimari) · [OOP](#nesne-tabanlı-programlama) · [Kurulum](#kurulum) · [Proje raporu (PDF)](Rapor-Dosyasi/Stokent-Proje-Raporu.pdf)

<img src="docs/gorseller/pano.jpg" alt="Stokent ana ekranı: kritik stok, doluluk, giriş ve çıkış grafiği" width="900">

</div>

## Proje hakkında

İplik deposunda stok yalnızca "kaç kilo var" sorusundan ibaret değildir. Aynı iplik farklı boya partilerinden (lot) geldiğinde kumaşta ton farkı (abraj) oluşabilir. Bu yüzden her partinin nereden geldiği, hangi gözde durduğu ve kime gönderildiği bilinmelidir.

Stokent bu ihtiyaca göre tasarlandı: stok kilogramla tutulur, lot zorunludur ve sipariş toplanırken mümkünse tek lot tercih edilir. Uygulama birden çok depoyu destekler ve her kullanıcıya rolüne uygun ekranları gösterir.

Proje, **YMH219 Nesne Tabanlı Programlama** dersi kapsamında geliştirildi. Örnek verideki **Yumak İplik Depoculuk A.Ş.** ve 25 deposu kurgusaldır.

## Ekranlar

| Stok ve lotlar | Sipariş ve toplama |
|:---:|:---:|
| <img src="docs/gorseller/stok.jpg" alt="Stok ekranı"> | <img src="docs/gorseller/siparis-toplama.jpg" alt="Sipariş ve toplama ekranı"> |
| **3D depo** | **3D saha** |
| <img src="docs/gorseller/depo-3d.jpg" alt="Rafları ve forkliftleri gösteren 3D depo"> | <img src="docs/gorseller/saha-3d.jpg" alt="Tırların rampaya yanaştığı 3D saha"> |
| **Stok tahmini** | **Depo asistanı** |
| <img src="docs/gorseller/stok-tahmini.jpg" alt="Stok tahmini ekranı"> | <img src="docs/gorseller/asistan.jpg" alt="Depo asistanı sohbet ekranı"> |
| **Sevkiyat haritası** | **Koyu tema** |
| <img src="docs/gorseller/harita.jpg" alt="Sevkiyat haritası"> | <img src="docs/gorseller/pano-koyu.jpg" alt="Koyu temada pano"> |

<details>
<summary><b>Daha fazla ekran: lot izleme, raporlar ve el terminali</b></summary>
<br>

| Lot izleme ve geri çağırma | Raporlar |
|:---:|:---:|
| <img src="docs/gorseller/lot-izleme.jpg" alt="Lot izleme ekranı"> | <img src="docs/gorseller/raporlar.jpg" alt="Raporlar ekranı"> |

**El terminali**

<p align="center">
  <img src="docs/gorseller/terminal-menu.jpg" alt="El terminali ana menüsü" width="240">
  <img src="docs/gorseller/terminal-toplama.jpg" alt="El terminalinde toplama adımı" width="240">
  <img src="docs/gorseller/terminal-sorgu.jpg" alt="El terminalinde ürün sorgusu" width="240">
</p>

</details>

## Özellikler

| Alan | Neler yapılabiliyor |
|---|---|
| **Depo işlemleri** | Mal kabul (eksik, fazla, hasarlı), yerleştirme önerisi, ikmal, depo içi ve depolar arası transfer, iade ve karantina |
| **Sipariş ve sevkiyat** | Tekli ve dalga toplama, stok rezervasyonu, paketleme, tır / gemi / uçak sevkiyatı, gecikme takibi, rampa takvimi |
| **Lot izlenebilirliği** | Lot künyesi, geri çağırma listesi, boya partisi devamlılığı, FEFO / FIFO / en yakın göz / az kalanı bitir stratejileri |
| **Satın alma** | Tahmine dayalı sipariş önerisi, onay, kısmi teslim, tedarikçi performansı |
| **Sayım ve dönem** | Aylık döngüsel ve yıllık tam sayım, kör sayım, ikinci sayım ve onay, dönem kapatma |
| **El terminali** | Barkod okutarak mal kabul, yerleştirme, toplama, transfer ve sayım (telefon boyutunda ayrı pencere) |
| **3D ve izleme** | Doluluğa göre renklenen raflar, gezinti modu, saha ve kamera görünümü, sevkiyat haritası |
| **Raporlama** | Stok yaşlandırma, devir hızı, ABC analizi, operatör performansı; Excel, PDF, irsaliye ve barkodlu etiket |
| **Güvenlik** | Rol bazlı ekranlar, işlem kayıtları, alan bazında değişiklik geçmişi, eşzamanlı değişiklik koruması |

### Yapay zekâ nerede kullanılıyor?

- **Stok tahmini:** ML.NET'in SSA zaman serisi modeli geçmiş çıkışlardan gelecek tüketimi tahmin eder. Holt-Winters, üstel düzeltme ve hareketli ortalama da seçilebilir.
- **Depo asistanı:** "P26-0101 lotu nerede?" gibi Türkçe soruları yanıtlar. Sorunun niyetini projede yazılan yerel bir dil modeli (TF-IDF ve kosinüs benzerliği) bulur, internet gerekmez. İstenirse Google Gemini bağlanabilir.
- **Güvenli erişim:** Asistan veritabanına SQL yazamaz, yalnızca bilgi okuyan hazır fonksiyonları çağırır.

## Mimari

Uygulama dört katmandan oluşur. Arayüz yalnızca servisleri çağırır; iş kuralları arayüzden bağımsızdır ve bu sayede tek başına test edilebilir.

<p align="center"><img src="docs/gorseller/mimari.jpg" alt="Katmanlı mimari" width="760"></p>

```text
src/
├── DepoStokTakip.Entities      Varlıklar: ürün, stok hareketi, sipariş, sevkiyat, depo
├── DepoStokTakip.DataAccess    EF Core, PostgreSQL, repository, migration'lar
├── DepoStokTakip.Business      İş kuralları: stok, sipariş, lojistik, tahmin, asistan, raporlar
└── DepoStokTakip.UI            DevExpress WinForms arayüzü
tests/DepoStokTakip.Tests       Birim testleri (xUnit)
tools/DepoStokTakip.DbKurulum   Veritabanını ve örnek veriyi kuran araç
```

### Kullanılan teknolojiler

| Teknoloji | Kullanım amacı |
|---|---|
| C# 12 ve .NET 8 | Uygulamanın tamamı |
| DevExpress WinForms | Ana pencere, tablolar, veri girişi, baskı ve temalar |
| PostgreSQL 17 ve EF Core 8 | Veri saklama ve erişim |
| ML.NET | Stok tahmini (SSA zaman serisi modeli) |
| WebView2 ve three.js | Pano, sohbet, harita ve 3D sahneler |
| xUnit | Birim testleri |

### DevExpress bileşenleri

| Bileşen | Kullanıldığı yer |
|---|---|
| `FluentDesignForm` | Ana pencere ve üst çubuk |
| `GridControl`, `GridView` | Bütün listeler: sıralama, süzme, renkli durumlar, Excel'e aktarma |
| `TextEdit`, `SpinEdit`, `ComboBoxEdit`, `DateEdit` | Veri girişi |
| `SimpleButton`, `SearchControl` | İşlem düğmeleri ve arama |
| `XtraTabControl`, `SplitContainerControl` | Sekmeler ve bölünmüş ekranlar |
| `XtraPrinting` | Baskı önizleme, PDF, fişler ve barkodlu etiketler |
| `AlertControl`, `XtraMessageBox` | Bildirimler ve onay pencereleri |

## Nesne tabanlı programlama

| Kavram | Projedeki örnek |
|---|---|
| **Kalıtım** | `GirisHareketi`, `CikisHareketi` ve `TransferHareketi`, [`StokHareket`](src/DepoStokTakip.Entities/Stok/StokHareket.cs) sınıfından; `IplikUrunu`, `Urun` sınıfından türer |
| **Soyut sınıf** | `StokHareket`, `TasimaAraci`, `DepoBinasi`, [`Sayfa`](src/DepoStokTakip.UI/Sayfalar/Sayfa.cs) |
| **Çok biçimlilik** | Her hareket türü stoğu nasıl etkilediğini `StokEtkileri()` metoduyla kendisi belirler |
| **Kapsülleme** | [`StokKaydi`](src/DepoStokTakip.Entities/Stok/StokKaydi.cs) miktarı dışarıdan değiştirilemez, yalnızca kuralları denetleyen metotlarla değişir |
| **Arayüz ve strateji** | [`IToplamaRotasi`](src/DepoStokTakip.Business/Simulasyon/ToplamaRotalari.cs), `ITahminModeli`, `IAsistan` |
| **Generic** | [`Repository<T>`](src/DepoStokTakip.DataAccess/Repositories/Repository.cs), `Sonuc<T>` |
| **Olay (event)** | Sayfalar arası geçiş, depo değişimi ve bildirimler |

<details>
<summary><b>Sınıf diyagramı: ürün, stok ve stok hareketleri</b></summary>
<br>
<p align="center"><img src="docs/gorseller/sinif-diyagrami.jpg" alt="Ürün, stok ve stok hareketleri sınıf diyagramı" width="760"></p>
</details>

Bütün diyagramlar (use-case, sınıf, activity, sequence, ER) [proje raporundadır](Rapor-Dosyasi/Stokent-Proje-Raporu.pdf).

## Kurulum

### Hazır kurulum dosyası

Uygulamayı denemenin en kolay yolu [Stokent-Kurulum.exe](https://github.com/magcabay/StokentStokTakipOtomasyonu_YMH/raw/main/kurulum/Stokent-Kurulum.exe) dosyasıdır. Uygulamayı, PostgreSQL'i ve örnek veriyi birlikte kurar; .NET kurulu olması ya da yönetici izni gerekmez.

### Kaynak koddan çalıştırma

**Gerekenler:** Windows, .NET 8 SDK (ya da ".NET masaüstü geliştirme" iş yüküyle Visual Studio), PostgreSQL 17, Git

**1. Projeyi indirin**

```powershell
git clone https://github.com/magcabay/StokentStokTakipOtomasyonu_YMH.git
cd StokentStokTakipOtomasyonu_YMH
```

**2. Veritabanı bağlantısını tanımlayın**, ardından yeni bir terminal açın

```powershell
setx DEPOSTOKTAKIP_DB "Host=localhost;Port=5432;Database=depostoktakip;Username=postgres;Password=<şifre>"
```

**3. Tabloları ve örnek veriyi oluşturun**

```powershell
dotnet tool restore
dotnet run --project tools/DepoStokTakip.DbKurulum
```

**4. Uygulamayı başlatın**

```powershell
dotnet run --project src/DepoStokTakip.UI
```

Visual Studio kullanıyorsanız `DepoStokTakip.sln` dosyasını açın, `DepoStokTakip.UI` projesini başlangıç projesi yapın ve `F5`'e basın.

### Örnek kullanıcılar

| Rol | Kullanıcı adı | Şifre |
|---|---|---|
| Genel merkez yöneticisi | `admin` | `admin123` |
| Depo müdürü | `sorumlu` | `sorumlu123` |
| Depo personeli | `operator` | `operator123` |

<details>
<summary><b>Ek komutlar ve ayarlar</b></summary>

| İşlem | Komut |
|---|---|
| Testleri çalıştırma | `dotnet test` |
| Veritabanını baştan kurma (**mevcut veriyi siler**) | `dotnet run --project tools/DepoStokTakip.DbKurulum -- --sifirla` |
| Örnek verinin tarihlerini bugüne taşıma | `dotnet run --project tools/DepoStokTakip.DbKurulum -- --tarihleri-guncelle` |
| Tek klasörde yayınlama | `dotnet publish src/DepoStokTakip.UI -c Release -r win-x64 --self-contained true -o yayin` |

- Bağlantı bilgisi önce uygulama klasöründeki `baglanti.txt` dosyasından, yoksa `DEPOSTOKTAKIP_DB` ortam değişkeninden okunur.
- Gemini kullanmak için `GEMINI_API_KEY` ortam değişkeni tanımlanır; `GEMINI_MODEL` isteğe bağlıdır.
- DevExpress paketleri nuget.org'dan iner. Deneme sürümü olduğu için derlemede DX1000 / DX1001 uyarıları görülmesi normaldir.
- 3D ekranlar ve harita internet bağlantısı ister.

</details>

## Kapsam ve sınırlar

Kamera görüntüsü, plaka okuma ve araç konumları donanım bağlı olmadığında **benzetimdir**. e-İrsaliye UBL-TR biçiminde üretilir ancak GİB'e gönderilmez. RFID, ERP bağlantısı ve faturalama projenin kapsamı dışındadır.

## Belgeler

- Proje raporu: [PDF](Rapor-Dosyasi/Stokent-Proje-Raporu.pdf) · [Word](Rapor-Dosyasi/Stokent-Proje-Raporu.docx)
