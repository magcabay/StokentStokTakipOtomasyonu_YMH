# depoStokTakip

Depo takip ve yönetim otomasyonu — YMH219 Nesne Tabanlı Programlama dersi projesi.

**Teknolojiler:** C# · .NET 8 WinForms · DevExpress · PostgreSQL 17 (EF Core) · three.js (3D depo görünümü) · Claude API (yapay zeka asistanı)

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

## Durum
- ✅ Faz 1 · altyapı: katmanlı mimari, veritabanı, stok/mal kabul/toplama/rampa servisleri, 21 test
- ⏳ Faz 1 · arayüz: DevExpress WinForms ekranları (DevExpress NuGet adresi bekleniyor)
