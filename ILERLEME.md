# İlerleme (kaldığımız yer)

Kural: Faz 1 %100 → rapor → Faz 2. Her parça bitince yerel commit; push onayla.

## Faz 1 eksikleri
(İşlem logu ve bildirim altyapısı hazır: Business/Ortak/LogVeBildirim.cs; ekranları yok.)
- [x] Stok rezervasyonu (sipariş ekranında ayır / bırak)
- [x] Mal kabul: ASN'e bağlı beklenen/gelen/hasarlı, sevkiyatı kapatma, cross-docking
- [x] Satış siparişi oluşturma / iptal; dalga toplama (çoklu sipariş onayı)
- [x] Sevkiyat ve taşıma aracı oluşturma; siparişten giden sevkiyat (araca yükleme); özel gecikme süresi
- [x] Paketleme: palet sayısı, brüt ağırlık, hacim
- [x] Transfer ekranı
- [x] İade kalite kararı: stoğa al / tedarikçiye iade / imha
- [x] Depo yapısı ekranı (göz kilitle, koridor ekle, göz etiketi)
- [x] Ürün fotoğrafı
- [x] Uyarılar (kritik stok, SKT, dolu göz, geciken) + olayların arayüze bağlanması
- [x] İşlem logu ekranı
- [x] Raporlar: en çok çıkanlar, operatör toplama süresi / hatalı okutma
- [x] Pano: operatör görevleri

## Ayrıca
- [x] Koyu / açık tema (açık palet adı düzeltildi, sayfalar yeniden kuruluyor, 3D/harita koyu)

## Aylık / yıllık sayım (3 Ara)
- [x] Aylık döngüsel (A 30 gün, B 90, C 365) ve yıllık tam sayım; kör sayım; büyük farkta ikinci sayım ve sorumlu onayı
- [x] Dönem envanter raporları (açılış → kapanış, kg ve ₺), sayım doğruluğu raporu
- [x] Dönem kapatma / arşiv (4 Ara)

## Çoklu depo (kullanıcı istedi)
- [x] 25 depo, depo türleri, depo seçici, yeni depo ekle, birim şefleri/personel, role göre menü ve görevler (3 Ara)
- [x] Depolar arası transfer, siparişe depo önerisi/atama, stok dengeleme; tüm depolara rampa randevusu (3 Ara)
- [ ] Veri ölçeği büyütme (şu an ~9 bin göz, ~70 bin hareket, 16 iplik)
- Hedef: büyük şirket ölçeği, onlarca depo ve büyük veri (3-5 değil). Ölçek ve kapsam tartışılıyor.

## Kamera (kullanıcı istedi; Faz 2 sonrası)
- [x] Kameralar ekranı: rampa/forklift kameraları (benzetim, bilgisayar kamerası, IP anlık görüntü); plaka okuyup tırı rampaya alma (benzetim)
- [ ] Denenmedi: gerçek webcam / IP kamera. RTSP yok.

## PROJE SONU HATIRLATMASI
- Her şey bitince kullanıcıya hatırlat: her şeyin çalıştığını kontrol etsin (deneme listesi ver)

## Faz 2 (3 Ara denetlendi)
- [x] El terminali ayrı telefon boyutunda pencere (birden fazla), giriş + ana menü, yerleştirme / transfer / sorgu akışları, örnek okut, hata sesi ve titreme
- [x] Rampa takvimi gün/hafta görünümü; harita listeleri (tümü / bugün / yolda / geciken)
- [x] Terminal işlemi 3D'ye anında yansıyor; tahmin ekranında geçmiş tüketim, güven bandı, yoldaki sevkiyatlar, taşıma önerisi, stoksuz kalma uyarısı
- [ ] (isteğe bağlı, yapılmadı) Telefondan web terminali / kamera ile barkod
- Sıradaki: Faz 3 (ML.NET SSA, asistan, simülasyon eksikleri)

## Kullanım düzeltmeleri (3 Ara)
- [x] Transfer tek ekran: iplik / nereden / nereye / kg, merkez için "Hemen aktar", seçili satırda "sıradaki adım" düğmesi (uygulamada denendi)
- [x] Stok değeri (₺) ekranlardan kaldırıldı, raporlarda duruyor; mesaj düğmeleri Türkçe
- [x] Yönetici ile tüm düğme taraması: çökme yok
- [ ] Yarın: diğer rollerle (sorumlu, operatör, müdür, şefler) tarama; depo içi transferde hedef gözü listeden seçme

## Burada kaldık (4 Ara)
- Rol taraması: sorumlu ve operatör bitti; izm.mudur terminal ekranında kesildi. Çökme / şüpheli mesaj yok, çıkan kutular doğrulama uyarıları.
- Kalan: izm.mudur (terminal sonrası), izm.kabul/depolama/toplama/sevkiyat/kalite şefleri, izm.toplama1
- Sonra: depo içi transferde hedef gözü listeden seçme, gerçek webcam/IP kamera denemesi, Faz 3
- Proje sonunda kullanıcıya her şeyi kontrol ettir. DevExpress denemesi 20 Ocak 2027'de bitiyor (açılıştaki deneme penceresi normal).

## Kararlar (4 Ara, sıradaki oturum)
1. Sol menü sadeleşecek: Pano, Stok, Mal kabul, Sipariş ve sevkiyat, İzleme, Raporlar, Yönetim; alt ekranlar sekme, asistan ve el terminali üst çubukta düğme
2. Yarım rol taraması + depo içi transferde hedef gözü listeden seçme
3. Kameralar: gerçek cihaz / plaka tanıma yapılmayacak; demo için depoları gösteren basit 3D animasyonlu görünüm
4. Faz 3; Gemini asistan en sona (şimdilik demo veriden çalışması yeterli, öncelik değil)

## 4 Ara (akşam) yapılanlar
- [x] Açılış ~2 sn: veritabanı arka planda, kapanışta durdurulur, tek kopya, ReadyToRun
- [x] Sol menü: Pano, Stok, Depo, Mal kabul, Sipariş ve sevkiyat, İzleme, Raporlar, Yönetim + Araçlar (Asistan, El terminali) + Bugün kartı; alt ekranlar açılır liste ve sekme
- [x] Depo içi transferde hedef göz listeden
- [x] Rol taraması tamam (9 rol + yönetici): çökme yok
- [x] Kameralar > 3D saha: tırlar kapıdan girer, rampaya yanaşır, forklift boşaltır (benzetim)
- Not: Claude uygulamayı kendi kısıtlı oturumundan açınca 3D sayfaları ERR_ACCESS_DENIED verebilir; normal açılışta sorun yok
- [x] ML.NET SSA tahmin modeli (güven aralığı; yerel kütüphane yoksa Holt-Winters)
- [x] Rota ekranında rastgele sipariş üretimi (simülasyon)
- [x] Asistan araç fonksiyonları (`IAsistanAraci` / `AsistanAraci`): lot, bozuk iplik, en çok çıkanlar, koridor doluluğu, yerleşim önerisi, stok riski, sevkiyat, sipariş, iplik konumu. Yerel mod sözcükle araç seçer; Gemini function calling ile aynı araçları çağırır (salt okur, SQL yok)
- [x] Faz 3 simülasyon maddeleri denetlendi: 3D personel/forklift, 1x/5x/20x hız, rota karşılaştırma, gezinti modu mevcut
- [x] Dönem kapatma arşivi: Raporlar → "Dönemi kapat" (yönetici/müdür). Ay sonu envanteri `DonemKapanisi` tablosuna yazılır, arşiv raporu olarak listelenir; kapalı döneme geriye dönük hareket girilemez. depoiplik veritabanında hiçbir ay kapatılmadı (demo bozulmasın)
- Tüm fazlar bitti. Kalan: Gemini gerçek anahtarla denenmedi; kullanıcı kontrol listesi

## Sektör karşılaştırması (4 Ara gece)
Genel WMS listeleri (barkod/el terminali, adres yönetimi, lot izleme, FIFO/FEFO, dalga/rota toplama, ikmal,
çapraz sevk, rampa takvimi, döngüsel sayım, personel performansı, raporlama) ve tekstil/iplik özel ihtiyaçlarla karşılaştırıldı.
- [x] Zaten vardı: yukarıdakilerin hepsi + 3D, kamera/plaka benzetimi, tahmin, çoklu depo, rol yetkileri, dönem kapanışı
- [x] Eklendi: kondisyon / ticari ağırlık (mal kabulde nem %), e-İrsaliye UBL-TR XML (GİB gönderimi entegratörde), Excel/CSV'den iplik içe aktarma
- [x] Rampa doluysa ilk boş saati öneriyor; depo içi taşımada hedef boşsa açık mesaj
- [x] Tam tarama (admin, sorumlu, operatör; tüm düğmeler): 65 ekran turu, çökme yok
- [x] Arayüz: Depo menüsüne ayrı ikon; siparişte ₺ yerine toplam kg; dar tablolarda yatay kaydırma giderildi; stok yanında kg sütunu, iplikte SKT gizli; paketleme durum rozeti; tahminde tek ondalık; mal kabul formu ekrana sığıyor
- Bilinçli olarak yapılmadı: gerçek GİB/entegratör bağlantısı, RFID, ERP entegrasyonu, faturalama (depo projesinin dışı)

## Büyük veri ölçümü (4 Ara gece)
2,1 milyon hareket, 25 depo (geçici `depoiplik_buyuk`, ölçümden sonra silindi). Tüm depolar görünümü:
- Tahmin 3,3 sn → 0,9 sn (çıkışlar veritabanında saatlik toplanıyor)
- Yıllık dönem raporu 2,8 sn → 0,45 sn (ürün × tür toplamı SQL'de; `HareketYonu`)
- Diğer ekranlar < 0,6 sn; tek depo görünümünde hepsi < 0,2 sn

## Gemini + ChatGPT ortak listesi (4–5 Ara)
İki asistanla tartışılan önerilerin ortak olanları uygulandı (Gantt, görev kuyruğu, canlı sınıf diyagramı bilinçli olarak atlandı):
- [x] Lot seçim stratejileri (Strategy): `LotSecimStratejisi` → FEFO, FIFO, En yakın göz, Az kalanı bitir. Sipariş ekranında seçici + "Stratejileri karşılaştır" (göz/lot sayısı, uzaklık)
- [x] Boya partisi devamlılığı: müşteri bu iplikten daha önce hangi lotu aldıysa önce o lot; yetmezse önce o bitirilir ve uyarılır; karışım kaçınılmazsa en az lot (büyük lotlar önce)
- [x] Eşzamanlı işlem koruması: `ISurumlu` (StokKaydi, Siparis) PostgreSQL `xmin` ile; aynı satırı iki kişi değiştirirse ikincisi Türkçe mesajla reddedilir (`EszamanliDegisiklikException`), gerçek veritabanında denendi
- [x] Ayrıntılı işlem izi: `IDenetlenir` varlıklarda (ürün, cari, kullanıcı, sipariş, sevkiyat, depo) her alanın eski → yeni değeri `DegisiklikKayitlari` tablosuna kendiliğinden yazılır; şifre alanları yazılmaz. Uyarılar → "Değişiklik geçmişi" sekmesi, kartlarda "Geçmiş" düğmesi
- [x] Panodan süzülmüş ekrana gitme: Kritik stok kartı → stokta yalnız kritikler; tükenecek ürün → tahminde o ürün; Ctrl+K araması → ilgili ürün/sevkiyat seçili gelir (`Sayfa.SuzgecUygula`)
- [x] Satır içi hızlı eylemler (`SatirEylemleri`, sağ tık): siparişte onayla/ayır/karşılaştır/geçmiş/iptal ve işaretlilere toplu stok ayırma; stokta tahmin/kart/transfer/geçmiş (Enter → tahmin); sevkiyatta durum ilerletme, e-İrsaliye, geçmiş; kartlarda geçmiş/pasife al
- [x] 76 test geçiyor; tarama (admin) hatasız

## 21–23 Aralık: eksik kapatma, yeni arayüz, gerçekçi 3D
Güncel depo yönetim sistemlerinin özellik listeleriyle yeniden karşılaştırıldı.
- [x] Satın alma: stok tahmininden öneri → tedarikçiye taslak sipariş → onay → sevkiyat → mal kabul (kısmi teslim işlenir)
- [x] Lot izleme ve geri çağırma: lotun nereden geldiği, nerede olduğu, kime gittiği; tek düğmeyle karantina
- [x] SSCC palet etiketi, stok yaşlandırma / devir hızı / tedarikçi performansı / sipariş karşılama raporları, veritabanı yedeği (Ayarlar)
- [x] Asistan: yerel dil modeli (internet gerekmez), balonlu sohbet ekranı, konuşma hafızası, cevaptan ekrana ve 3D'ye geçiş
- [x] Pano yeniden: hızlı işlemler, göstergeler, giriş/çıkış grafiği, tükenecekler, rampa takvimi; personelde "Görevlerim"
- [x] Arayüz: düz tablo başlıkları, sekme şeridi yalnız menü daraltılınca, Türkçe sayı biçimi, koyu tema düzeltmeleri
- [x] 3D depo ve Kameralar > 3D saha baştan yazıldı: gölge/ışık, tır yanaşması, forkliftle yükleme-boşaltma, bariyer ve plaka okuma, yürüyen personel (benzetim)
- [x] Örnek veri tarih aracı: `dotnet run --project tools/DepoStokTakip.DbKurulum -- --tarihleri-guncelle`
- [x] Kontrol (veritabanı kopyasında): yönetici, müdür, operatör ve 5 birim şefi ekranları hatasız; satın alma → karantina döngüsü, 12 rapor ve yedek alma denendi; 107 test geçiyor
- Denenmedi: Gemini gerçek anahtarla, yazıcıdan çıktı, gerçek kamera
- [x] Kasma düzeltildi: görünmeyen 3D sayfa artık çizilmiyor (önceden arkada çalışmaya devam ediyordu), 30 kare sınırı, tümleşik ekran kartında temas gölgesi kapalı; ekran kartı yükü 3D açıkken ~%30, diğer ekranlarda ~%0

## 23 Aralık: logo ve çıktı kontrolü
- [x] Exe, kısayol ve görev çubuğu simgesi: `src/DepoStokTakip.UI/logo.ico`
- [x] 16 rapor (PDF + Excel), bütün fiş/liste/etiket önizlemeleri açık ve koyu temada üretildi; SSCC barkodu, kâğıda sığmayan sütunlar ve kesilen adlar düzeltildi (`Baski.BelgeOlustur`)
- [x] Panodaki bütün düğmeler, sohbetten ekrana/3D'ye geçiş, daraltılmış menü ve 8 rol denendi
- Not: DevExpress deneme sürümü her PDF'in altına kırmızı İngilizce uyarı basar; lisansla kalkar

## 23 Aralık: ad, kurulum dosyası, rapor
- [x] Uygulama adı **Stokent** (`Business/Ortak/Uygulama.cs`); Yumak İplik yalnız demo firma
- [x] Kurulum sihirbazı `tools/Kurulum` → `cikti/Stokent-Kurulum.exe`; bu bilgisayarda sessiz ve sihirbazla kuruldu, açıldı, kaldırıldı
- [x] Rapor PDF/baskılarında raporun açıklaması ve satır sayısı da yazıyor
- [x] Proje raporu (Word + PDF) hazırlandı; öğrenci numarası içerdiği için Git'e eklenmedi
- Denenmedi: başka bir bilgisayarda kurulum, yazıcı, gerçek barkod okuyucu ve kamera, Gemini anahtarı
