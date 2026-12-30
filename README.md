<p align="center"><img src="docs/gorseller/kapak.png" alt="Stokent: Deponuz, tek ekranda. İplik depoları için mal kabulden sevkiyata depo yönetimi."></p>

<h3 align="center">Hangi iplik, hangi partiden, hangi rafta? Stokent bilir.</h3>

<p align="center">
  <a href="https://github.com/magcabay/StokentStokTakipOtomasyonu_YMH/raw/main/kurulum/Stokent-Kurulum.exe"><b>Windows için indir</b></a> ·
  <a href="#tanıtım">Tanıtım</a> ·
  <a href="#mimari">Mimari</a> ·
  <a href="#nesne-tabanlı-programlama">OOP</a> ·
  <a href="#kurulum">Kurulum</a> ·
  <a href="Rapor-Dosyasi/Stokent-Proje-Raporu.pdf">Proje raporu</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 10">
  <img src="https://img.shields.io/badge/C%23-12-239120" alt="C# 12">
  <img src="https://img.shields.io/badge/DevExpress-WinForms%2026.1-FF7200" alt="DevExpress WinForms 26.1">
  <img src="https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white" alt="PostgreSQL 17">
  <img src="https://img.shields.io/badge/birim%20testi-124-2E7D32" alt="124 birim testi">
</p>

---

## Tanıtım

Aynı iplik farklı boya partilerinden geldiğinde kumaşta ton farkı oluşabilir. Stokent bu yüzden yalnızca kaç kilo iplik olduğunu değil, her partinin nereden geldiğini, hangi rafta durduğunu ve kime gittiğini de izler.

### Deponun içinde gezinin

Raflar ve paletler stok kayıtlarından üç boyutlu çizilir, forklift ve personel hareketleri canlandırılır. Bir göze tıklayın, içindeki ipliği görün. El terminalinde yapılan işlem sahneye anında yansır.

<p align="center"><img src="docs/gorseller/depo-3d.jpg" alt="Rafları, tırları ve forkliftleri gösteren 3D depo"></p>

### Sorun, asistan yanıtlasın

"Hangi iplikler bitmek üzere?" ya da "P26-0101 lotu nerede?" diye yazmanız yeterli. Asistan varsayılan hâliyle internet olmadan çalışır, verileriniz bilgisayarınızdan çıkmaz.

<p align="center"><img src="docs/gorseller/asistan.jpg" alt="Türkçe soruları yanıtlayan depo asistanı"></p>

### Stok bitmeden haberiniz olsun

Geçmiş çıkışlardan her ipliğin kaç gün yeteceği hesaplanır. Yoldaki sevkiyatlar hesaba katılır, ne kadar ve en geç ne zaman sipariş vermeniz gerektiği önerilir.

<p align="center"><img src="docs/gorseller/stok-tahmini.jpg" alt="Kalan süreyi ve sipariş önerisini gösteren stok tahmini"></p>

### Personelin elinde, adım adım

El terminali hangi göze gidileceğini ve neyin okutulacağını söyler. Yanlış barkod okutulursa uyarır.

<p align="center"><img src="docs/gorseller/el-terminali.png" alt="El terminalinde ana menü, toplama ve ürün sorgusu"></p>

### Bütün süreç aynı uygulamada

| Stok ve lotlar | Sipariş ve toplama |
|:---:|:---:|
| <img src="docs/gorseller/stok.jpg" alt="Stok ekranı"> | <img src="docs/gorseller/siparis-toplama.jpg" alt="Sipariş ve toplama ekranı"> |
| **Lot izleme ve geri çağırma** | **Raporlar** |
| <img src="docs/gorseller/lot-izleme.jpg" alt="Lot izleme ekranı"> | <img src="docs/gorseller/raporlar.jpg" alt="Raporlar ekranı"> |
| **Sevkiyat haritası** | **3D saha** |
| <img src="docs/gorseller/harita.jpg" alt="Sevkiyat haritası"> | <img src="docs/gorseller/saha-3d.jpg" alt="Tırların rampaya yanaştığı 3D saha"> |

| Alan | Neler yapılabiliyor |
|---|---|
| **Depo** | Mal kabul, yerleştirme önerisi, ikmal, depolar arası transfer, iade ve karantina |
| **Sipariş ve sevkiyat** | Dalga toplama, stok rezervasyonu, paketleme, tır / gemi / uçak takibi, rampa takvimi |
| **Satın alma ve sayım** | Sipariş önerisi ve onay, kısmi teslim, aylık ve yıllık sayım, dönem kapatma |
| **Çıktılar** | Excel, PDF, sevk irsaliyesi, toplama fişi, barkodlu koli ve palet etiketi |
| **Güvenlik** | Role göre ekranlar, işlem kayıtları, alan bazında değişiklik geçmişi |

Gece vardiyası için koyu tema da hazır:

<p align="center"><img src="docs/gorseller/pano-koyu.jpg" alt="Koyu temada ana ekran"></p>

---

# Teknik bilgiler

Proje, **YMH219 Nesne Tabanlı Programlama** dersi kapsamında geliştirildi. Örnek verideki **Yumak İplik Depoculuk A.Ş.** ve 25 deposu kurgusaldır.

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
| C# 12 ve .NET 10 | Uygulamanın tamamı |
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

### Sınıf diyagramı: ürün, stok ve stok hareketleri

<p align="center"><img src="docs/gorseller/sinif-diyagrami.jpg" alt="Ürün, stok ve stok hareketleri sınıf diyagramı" width="760"></p>

Bütün diyagramlar (use-case, sınıf, activity, sequence, ER) [proje raporundadır](Rapor-Dosyasi/Stokent-Proje-Raporu.pdf).

## Yapay zekâ

- **Stok tahmini:** ML.NET'in SSA zaman serisi modeli kullanılır. Holt-Winters, üstel düzeltme ve hareketli ortalama da seçilebilir.
- **Depo asistanı:** Sorunun niyetini projede yazılan yerel bir dil modeli (TF-IDF ve kosinüs benzerliği) bulur. İsteğe bağlı olarak Google Gemini bağlanabilir; bu durumda sorular Google'a gönderilir.
- **Güvenli erişim:** Asistan veritabanına SQL yazamaz, yalnızca bilgi okuyan hazır fonksiyonları çağırır.

## Kurulum

### Hazır kurulum dosyası

Uygulamayı denemenin en kolay yolu [Stokent-Kurulum.exe](https://github.com/magcabay/StokentStokTakipOtomasyonu_YMH/raw/main/kurulum/Stokent-Kurulum.exe) dosyasıdır. Uygulamayı, PostgreSQL'i ve örnek veriyi birlikte kurar; .NET kurulu olması ya da yönetici izni gerekmez.

### Kaynak koddan çalıştırma

**Gerekenler:** Windows, .NET 10 SDK (ya da ".NET masaüstü geliştirme" iş yüküyle Visual Studio), PostgreSQL 17, Git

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
