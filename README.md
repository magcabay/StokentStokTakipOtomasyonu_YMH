# depoStokTakip

Depo takip ve yönetim otomasyonu — YMH219 Nesne Tabanlı Programlama dersi projesi.

**Teknolojiler:** C# · .NET 8 WinForms · DevExpress 26.1 · PostgreSQL 17 (EF Core) · three.js (3D depo görünümü) · Claude API (yapay zeka asistanı)

## Öne çıkan özellikler
- Mal kabul, yerleştirme, toplama, paketleme, sevkiyat, transfer, sayım, iade
- Tır / gemi / uçak ile gelen-giden sevkiyat takibi, rampa randevu takvimi
- Stok tükenme tahmini ve sipariş önerisi
- El terminali simülatörü (barkodla işlem)
- 3D depo görünümü ve depoda gezinti modu
- Yapay zeka destekli depo asistanı

Ayrıntılı özellik planı: [OZELLIKLER.md](OZELLIKLER.md)

## Proje yapısı
```
src/DepoStokTakip.Entities    Varlık sınıfları (ürün, göz, stok hareketleri, tır/gemi/uçak, sevkiyat…)
src/DepoStokTakip.DataAccess  EF Core + PostgreSQL, Repository, migration'lar
src/DepoStokTakip.Business    İş kuralları: stok hareketleri, mal kabul, yerleştirme, FEFO toplama, rampa randevusu
src/DepoStokTakip.UI          DevExpress WinForms arayüzü (giriş, ana ekran, pano)
tools/DepoStokTakip.DbKurulum Veritabanını kuran ve örnek veri ekleyen araç
tests/DepoStokTakip.Tests     Birim testleri
```

## Çalıştırma (Mac / geliştirme)
```bash
brew services start postgresql@17
createdb depostoktakip
dotnet tool restore
dotnet run --project tools/DepoStokTakip.DbKurulum             # tabloları kur + örnek veri
dotnet run --project tools/DepoStokTakip.DbKurulum -- --sifirla # baştan kur
dotnet test
```
Örnek kullanıcılar: `admin / admin123`, `sorumlu / sorumlu123`, `operator / operator123`

Bağlantı ayarı: `DEPOSTOKTAKIP_DB` ortam değişkeni veya uygulama klasöründe `baglanti.txt` (Git'e gönderilmez).

## Windows'ta (UTM sanal makinesi) çalıştırma
Arayüz Mac'te derlenir, Windows'ta çalışır. Veritabanı Mac'te kalır; VM ona `192.168.64.1` adresinden bağlanır.
```bash
dotnet publish src/DepoStokTakip.UI -c Release -r win-arm64 --self-contained true -o cikti/win-arm64
```
1. UTM penceresinin üstündeki klasör simgesi (Shared Folder) → `cikti/win-arm64` klasörünü seç.
2. Windows'ta Dosya Gezgini → paylaşılan sürücü → klasörü masaüstüne kopyala.
3. `DepoStokTakip.exe`'ye çift tıkla.

`baglanti.txt` (VM'in veritabanı kullanıcısı ve şifresi) `src/DepoStokTakip.UI/` içinde durur, derlemede çıktıya kopyalanır ve Git'e gönderilmez.

## Durum
- ✅ Faz 1 · altyapı: katmanlı mimari, veritabanı, stok/mal kabul/toplama/rampa servisleri, 21 test
- ✅ Faz 1 · arayüz iskeleti: giriş ekranı, ana pencere (sol menü, Ctrl+K arama, açık/koyu tema), pano
- ⏳ Faz 1 · ekranlar: stok, mal kabul, sipariş/toplama, sevkiyat
