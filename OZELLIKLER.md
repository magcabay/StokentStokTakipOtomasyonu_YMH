# depoStokTakip — Depo Takip ve Yönetim Otomasyonu · Özellik Planı (Taslak)

> Teknoloji: C# / .NET 8 WinForms + DevExpress · PostgreSQL 17 (EF Core + Npgsql) · 3D: WebView2 + three.js · Yapay zeka: Claude API
> Durum: **taslak — kodlamaya başlamadan önce onaylanacak**

---

## 0. Araştırma Özeti
İncelenenler: Logo WMS, SAP EWM, Oracle WMS, Infor WMS, Zoho Inventory, Odoo Inventory, inFlow, Sortly, Fishbowl; ayrıca kullanıcı yorumları (Capterra, G2) ve depo yazılımı arayüz tasarımı yazıları.

**Bulgular**
1. **Ortak çekirdek:** mal kabul → yerleştirme → stok → toplama → paketleme → sevkiyat → sayım. Hepsi barkodla ve gerçek zamanlı stokla çalışıyor.
2. **Logo WMS (yerli):** sipariş bazlı mal kabul, mal kabulde **paletleme**, paletli işlemler, **iade**, **fire/sarf** fişleri öne çıkıyor.
3. **Büyük WMS'ler (SAP, Infor, IBM):** gelen sevkiyat **önceden bildirilir (ASN / e-irsaliye)**, **rampa randevusu** ASN'e bağlanır; frigo araç sadece belirli rampalara, gelen/giden ayrı rampalara verilebilir.
4. **Stok rotasyonu:** FIFO / **FEFO** (son kullanma tarihi önce çıkar) toplama kuralları standart.
5. **İkmal (replenishment):** toplama gözü azalınca üst raftaki yedek stoktan otomatik ikmal görevi oluşur.
6. **Kullanıcıların en büyük şikayeti:** programlar ya *çok basit* ya da *çok karmaşık*. Özellik vardır ama **ulaşmak zordur**, kullanıcı Excel'e/kağıda geri döner. Zoho'nun bile "raf/göz takibi yok" diye eleştirildiği görülüyor.
7. **Arayüz tasarımı:** depo yazılımında öncelik "güzellik" değil **hız ve hatasızlık**; her ekran tek bir işe/karara odaklanmalı; rol bazlı panolar; durum renkleri tutarlı olmalı.

**Sonuç:** Özellik listemiz büyük WMS'lerle yarışacak kadar geniş; asıl farkı **arayüzün sadeliği** yaratacak (bkz. Bölüm 5).

---

## 1. Modüller

### 1.1 Temel (Faz 1 — olmazsa olmaz)
| Modül | İçerik |
|---|---|
| **Giriş & Yetki** | Kullanıcılar, roller (Yönetici, Depo Sorumlusu, Operatör), şifre hash, işlem logu (kim, ne zaman, ne yaptı) |
| **Ana Ekran (Dashboard)** | **Role göre farklı pano** (yönetici: değer, doluluk, tahminler · depo sorumlusu: bugün gelen/giden araçlar, bekleyen görevler · operatör: sadece kendi görevleri). Kartlara tıklayınca ilgili listeye gider. |
| **Ürün Kartları** | SKU, barkod, ad, kategori, birim, boyut/ağırlık, min–max stok seviyesi, fotoğraf, lot / son kullanma tarihi takibi (aç/kapa) |
| **Depo Yapısı (Lokasyon)** | Hiyerarşi: **Depo → Bölge → Koridor → Raf → Kat → Göz**. Her gözün kapasitesi ve barkodu olur. Bu yapı 3D görünümün de kaynağıdır. |
| **Cari Kartlar** | Tedarikçiler ve müşteriler |
| **Mal Kabul (Giriş)** | Satın alma siparişine veya **ASN'e (önceden bildirilmiş sevkiyat / e-irsaliye)** bağlı giriş, beklenen vs. gelen miktar karşılaştırması (eksik/fazla/hasarlı), lot/SKT girişi, **paletleme ve palet etiketi (LPN)**, **yerleştirme önerisi** (uygun boş göz) |
| **Sipariş & Toplama (Çıkış)** | Satış siparişi, **toplama listesi**, birden çok siparişi gruplama (dalga/wave toplama), **FIFO / FEFO kuralı**, stok rezervasyonu |
| **Paketleme & Sevk** | Toplanan ürünlerin kontrolü (barkodla doğrulama), koli/palet oluşturma, ağırlık/hacim, sevk irsaliyesi, araca yükleme |
| **İkmal** | Toplama gözü minimumun altına inince yedek gözden ikmal görevi otomatik oluşur |
| **İade** | Müşteri iadesi kabul, kalite kontrol kararı (stoğa al / hasarlı / imha), tedarikçiye iade |
| **Fire / Hurda** | Hasarlı, bozulan, SKT'si geçen ürünlerin nedeniyle birlikte stoktan düşülmesi |
| **Transfer** | Gözler ve depolar arası taşıma |
| **Sayım** | Tam sayım ve periyodik (döngüsel) sayım, fark raporu, stok düzeltme |
| **Stok Hareketleri** | Her giriş/çıkış/transfer kalıcı bir hareket kaydı olarak tutulur (silinmez, iz sürülebilir) |
| **Uyarılar** | Kritik stok, son kullanma yaklaşan ürünler, dolu göz |
| **Raporlar** | DevExpress Reports: stok durumu, hareket dökümü, ABC analizi, en çok çıkan ürünler, **operatör performansı** (toplama süresi, hata oranı), **zamanında teslim oranı** (taşıyıcı bazında); Excel/PDF dışa aktarma, **barkod etiketi yazdırma** |
| *(ops.)* **Cross-docking** | Gelen mal rafa konmadan doğrudan giden araca aktarılır |

### 1.2 Lojistik & Sevkiyat Planlama — Tır / Gemi / Uçak (Faz 1–2)
Malın depoya **ne zaman, neyle, nereden** geleceği ve ne zaman çıkacağı planlanır.

**Taşıma türleri** (her biri ayrı sınıf, ortak `TasimaAraci` tabanından türer):
| Tür | Özellikler |
|---|---|
| **Tır** | Plaka, dorse tipi (13.6 m tenteli / frigo), palet kapasitesi (~33), sürücü, karayolu süresi |
| **Gemi / Vapur** | Gemi adı, sefer no, konteyner (20' / 40' / reefer), kalkış–varış limanı, **gümrük** aşaması, liman bekleme süresi |
| **Uçak** | Uçuş no, AWB (konşimento) no, hava kargo; hızlı ama pahalı, ağırlık/hacim sınırı |
| *(ops.)* Tren, Kurye | Aynı yapıya kolayca eklenir |

**Sevkiyat yaşam döngüsü (gelen mal):**
`Planlandı → Yüklendi → Yolda → Limanda / Gümrükte → Depo Kapısında → Rampada → Boşaltıldı → Mal Kabul → Yerleştirildi`
- Her sevkiyatta: **tahmini varış (ETA)**, gerçek varış, gecikme, içerdiği ürünler/miktarlar, belgeler
- Gecikme girilince ETA güncellenir → stok tahminleri otomatik yeniden hesaplanır
- **Giden sevkiyat:** müşteri siparişinden toplanan mallar → yükleme planı → hangi araç, hangi rampa, ne zaman çıkar

**Rampa (dock) randevu takvimi:**
- DevExpress **Scheduler** ile: hangi rampaya, hangi saat aralığında hangi tır/konteyner yanaşacak
- Çakışma kontrolü (aynı rampaya aynı saatte iki araç verilemez)
- Rampa kısıtları: frigo araç sadece soğuk rampalara; gelen ve giden için ayrı rampalar
- Randevu ASN'e bağlanır: araç gelmeden mal kabul ekibi ve boş gözler hazırlanır
- Gelen ve giden araçlar farklı renklerde; günlük/haftalık görünüm

**Harita ve takip:**
- DevExpress **Map** kontrolü üzerinde araçların rotası ve (simüle edilen) anlık konumu
- Liste ekranı: "Bugün gelecekler / Yoldakiler / Gecikenler"

**3D entegrasyonu:** depo modelinde rampalar/kapılar; simülasyonda tır yanaşır, boşaltılır, paletler raflara taşınır.

### 1.3 Stok Tahmini & Tükenme Öngörüsü (Faz 2–3)
"**Bu ürün şu tarihte biter, şu tarihte sipariş vermelisin**" kısmı.
- Geçmiş stok hareketlerinden günlük tüketim serisi çıkarılır
- Tahmin yöntemleri (karşılaştırmalı):
  - Hareketli ortalama (basit, açıklanabilir)
  - Üstel düzeltme (Holt-Winters, mevsimsellik/trend)
  - **ML.NET zaman serisi (SSA)** — internetsiz, uygulama içinde çalışan makine öğrenmesi modeli, güven aralığıyla
- Hesaplananlar:
  - **Tahmini tükenme tarihi** (yoldaki sevkiyatlar ETA'larıyla hesaba katılarak)
  - **Yeniden sipariş noktası** = günlük ortalama tüketim × tedarik süresi + emniyet stoğu
  - **Önerilen sipariş tarihi ve miktarı**, hatta **önerilen taşıma türü** (örn. "Gemiyle yetişmez, uçakla getir")
- Ekran: ürün başına grafik — geçmiş tüketim + tahmin bandı + yolda olan sevkiyatların varış noktaları
- Uyarı örneği: *"Gemi MSC-417 3 gün gecikti → 'Vida M8' 14 Ocak'ta tükenecek, 2 gün stoksuz kalınacak."*
- Yapay zeka asistanı bu tahminleri kullanarak açıklar ve önerir

> Not: Talep tahmini için gerçekçi veri gerekir. Projeye **1 yıllık sahte (seed) hareket verisi üreten** bir modül ekleyeceğiz (mevsimsellik ve rastgele dalgalanmalarla), böylece grafikler ve tahminler anlamlı görünür.

### 1.4 El Terminali Simülatörü (Faz 2)
Gerçek depolarda operatörler Zebra benzeri el terminalleriyle çalışır. Biz bunu **ayrı, dikey, telefon boyutunda bir pencere** olarak simüle edeceğiz:
- Cihaz görünümlü çerçeve, büyük butonlar, küçük ekran düzeni
- Barkod okutma: barkod alanına yazma / klavye-wedge mantığı (gerçek USB barkod okuyucu takılırsa o da çalışır), ayrıca "rastgele okut" test butonu
- Ekranlar: **Giriş → Ana Menü → Mal Kabul · Yerleştirme · Toplama · Transfer · Sayım · Ürün/Göz Sorgu**
- Akış örneği (toplama): "Göz A-03-02-1'e git" → göz barkodunu okut → ürün barkodunu okut → miktarı onayla → sonraki göz
- Hatalı okutmada uyarı + titreşim/ses efekti
- Birden fazla terminal penceresi aynı anda açılabilir (birden çok operatör)
- *(Opsiyonel bonus)* Aynı ekranlar telefondan web sayfası olarak açılır, telefon kamerasıyla barkod okunur

### 1.5 3D Depo Görünümü (Faz 2)
WinForms içinde **WebView2** kontrolü, içinde **three.js** ile çizilen 3D sahne:
- Tanımlı depo yapısından **otomatik üretilen** 3D raflar (koridorlar, raf katları, gözler)
- Gözler doluluğa göre renklenir (boş / yarı dolu / dolu / kritik)
- Göze tıklayınca içindeki ürünler, miktarlar, lot bilgisi açılır
- Ürün ara → bulunduğu gözler 3D'de yanıp söner, kamera oraya uçar
- Kamera modları: yukarıdan plan görünümü, serbest döndürme
- **Gezinti modu (yürüme simülasyonu):** birinci şahıs kamera, WASD + fare ile depoda yürüme
- Isı haritası: en çok hareket gören gözler

### 1.6 Simülasyon (Faz 3)
- Rastgele sipariş üretimi, sanal operatörler/forkliftler 3D'de koridorlarda hareket eder
- **Rota algoritmaları karşılaştırması:** sırayla toplama vs. S-şekli vs. en yakın komşu → toplam yürüme mesafesi/süre grafiği
- Zaman hızlandırma (1x, 5x, 20x)
- El terminalinde yapılan gerçek işlem anında 3D'de görünür (göz rengi değişir)

### 1.7 Yapay Zeka Asistanı (Faz 3)
Ana ekranda yan panel olarak chat:
- Doğal dil soru: *"Kritik stokta hangi ürünler var?"*, *"Geçen ay en çok çıkan 5 ürün?"*, *"A koridorunun doluluğu ne?"*
- Güvenli tasarım: Model veritabanına doğrudan SQL yazmaz; bizim yazdığımız **araç fonksiyonlarını** (StokSorgula, KritikStoklar, HareketOzeti, UrunBul…) çağırır. Sadece okuma yapar.
- 3D entegrasyonu: *"X ürünü nerede?"* → cevap + 3D'de konumu gösterme
- Öneriler: sipariş edilmesi gereken ürünler, yerleşim iyileştirme (çok çıkan ürünü kapıya yakın göze al)
- API anahtarı yoksa basit kural tabanlı yedek mod

---

## 2. Mimari (NTP için önemli kısım)

```
DepoOtomasyonu.sln
├── Depo.Entities      → Varlık sınıfları (Urun, Goz, StokHareket…)
├── Depo.DataAccess    → EF Core DbContext, Repository'ler (PostgreSQL)
├── Depo.Business      → İş kuralları, servisler, stratejiler
├── Depo.Forecast      → Stok tahmini (hareketli ort., Holt-Winters, ML.NET SSA)
├── Depo.Seed          → 1 yıllık örnek veri üretici
├── Depo.AI            → Chatbot servisi, araç fonksiyonları
├── Depo.UI            → DevExpress WinForms formları, el terminali, 3D host
│   └── wwwroot/3d     → three.js sahnesi (HTML/JS)
└── Depo.Tests         → Birim testleri (iş kuralları)
```

### Kullanılacak NTP kavramları
| Kavram | Projedeki karşılığı |
|---|---|
| Kalıtım | `BaseEntity` (Id, OlusturmaTarihi…) → tüm varlıklar; `StokHareket` → `GirisHareketi`, `CikisHareketi`, `TransferHareketi` |
| Soyut sınıf | `TasimaAraci` → `Tir`, `Gemi`, `Ucak` (her biri kendi süre/maliyet/kapasite hesabını yapar); `TerminalEkrani` (el terminali ekranlarının ortak tabanı) |
| Arayüz (interface) | `IRepository<T>`, `IYerlestirmeStratejisi`, `IToplamaRotasi`, `ITahminModeli`, `IAsistanAraci` |
| Çok biçimlilik | `arac.TahminiVarisHesapla()` tır/gemi/uçak için farklı çalışır; farklı rota, yerleştirme ve tahmin algoritmaları aynı arayüzle değiştirilebilir (Strategy deseni) |
| Kapsülleme | Stok miktarı doğrudan değiştirilemez, sadece hareket servisiyle değişir |
| Generic | `Repository<T>`, `Sonuc<T>` |
| Olaylar (event) | `KritikStokaDustu`, `GozDoldu`, `SevkiyatGecikti` → bildirim, tahminin yeniden hesaplanması ve 3D güncelleme |
| Tasarım desenleri | Repository, Strategy, Factory (hareket ve taşıma aracı oluşturma), Observer (olaylar), State (sevkiyat durumları) |

---

## 3. Fazlar

| Faz | Kapsam | Sonuç |
|---|---|---|
| **1** | Temel modüller + PostgreSQL + raporlar + gelen/giden sevkiyatlar (tır/gemi/uçak, ETA, durumlar) | Teslim edilebilir, eksiksiz bir otomasyon |
| **2** | El terminali + 3D görünüm + rampa takvimi + harita + basit stok tahmini (tükenme tarihi) | Projeyi öne çıkaran kısım |
| **3** | Yapay zeka asistanı + ML.NET tahmin + simülasyon + gezinti modu | "Vay" etkisi |

Her faz sonunda çalışan bir sürüm olur; zaman yetmezse elde yine teslim edilebilir bir proje kalır.

---

## 4. Riskler ve çözümler
| Risk | Çözüm |
|---|---|
| UTM'deki Windows'ta GPU hızlandırma yok → 3D yavaş olabilir | 3D sahne HTML olduğu için Mac'te tarayıcıda tam hızda geliştirip test ederiz; VM'de sahne sade tutulur (göz sayısı sınırı, düşük detay) |
| DevExpress deneme lisansı 30 gün | Lisansı Faz 1 başlarken açmak; okulda lisans varsa onu kullanmak |
| DevExpress paketleri için özel NuGet adresi gerekir | DevExpress hesabından alınacak feed adresi projeye eklenecek |
| Claude API ücretli | Az token kullanan tasarım + kural tabanlı yedek mod |
| PostgreSQL Mac'te çalışıyor, uygulama VM'de | VM, Mac'teki veritabanına ağ üzerinden bağlanır (bağlantı ayarı yapılandırma dosyasında) |

---

## 5. Arayüz İlkeleri — Basit, Kullanışlı, Şık

### Genel görünüm
- **DevExpress WXI teması** (Windows 11 görünümü). **Varsayılan: açık tema.** Kullanıcı üst çubuktaki düğmeyle koyu moda geçebilir; tercih kullanıcı bazında kaydedilir. Veri girişi yoğun ekranlarda *Compact* varyant.
- **Ekranı verimli kullanma:** pencere tam ekran açılır, içerik genişliğe göre yayılır (sabit küçük kutular yok); sol menü daraltılabilir (sadece ikonlar); liste ekranlarında detay paneli sağda açılır, yeni pencere açılmaz; 1366×768'den 4K'ya kadar düzgün ölçeklenir (DPI uyumlu).
- **Fluent Design Form + sol tarafta Accordion menü** (hamburger). Kalabalık Ribbon menü **kullanılmayacak**.
- Üst çubuk: **genel arama** (Ctrl+K: ürün, göz, sevkiyat, cari tek kutudan), bildirim zili, kullanıcı
- Tek renk paleti, bol boşluk, tutarlı ikonlar (DevExpress SVG ikonları)

### Kurallar
1. **Bir ekran = bir iş.** Ekranda o işe gerekmeyen hiçbir şey olmaz.
2. **En sık işler en fazla 3 tıklama** (mal kabul, ürün bul, stok sorgula).
3. **Kademeli gösterim:** Formlarda yalnızca gerekli alanlar görünür; nadir kullanılanlar "Gelişmiş" bölümünde katlanmış durur. (Hem "çok basit" hem "çok karmaşık" şikayetinin çözümü.)
4. **Tutarlı durum renkleri:** yeşil = normal, sarı = dikkat, kırmızı = kritik, mavi = yolda/beklemede, gri = pasif. Her yerde (liste, kart, 3D, terminal) aynı anlamda.
5. **Listeler sade açılır:** varsayılan 5–7 sütun; kullanıcı isterse sütun ekler, gruplar, filtreler (DevExpress Grid). Görünüm kullanıcı bazında kaydedilir.
6. **Boş durumlar yol gösterir:** "Henüz ürün yok → [Ürün Ekle] [Excel'den Aktar]".
7. **Klavye ve barkod öncelikli:** imleç hep barkod alanında başlar, Enter ile ilerlenir, kısayollar menülerde yazılıdır.
8. **Geri alınabilirlik ve onay:** silme yerine "pasife al"; kritik işlemlerde kısa onay; her işlemden sonra küçük bildirim (toast).
9. **El terminali:** büyük dokunma alanları, ekranda tek bir talimat ("A-03-02-1'e git"), sesli/renkli doğru-yanlış geri bildirimi.
10. **Yükleme hissi:** uzun işlemlerde iskelet ekran / ilerleme göstergesi; arayüz donmaz (async).

### Ana ekran taslağı
```
┌──────────┬──────────────────────────────────────────────────────┐
│ ☰ DEPO   │  🔍 Ürün, göz, sevkiyat ara… (Ctrl+K)        🔔 3  👤 │
│──────────│──────────────────────────────────────────────────────│
│ 🏠 Pano  │  Günaydın · Bugün 4 araç geliyor, 2 araç çıkıyor      │
│ 📦 Stok  │                                                      │
│ 📥 Giriş │  ┌────────┐ ┌────────┐ ┌────────┐ ┌────────┐        │
│ 📤 Çıkış │  │Kritik  │ │Doluluk │ │Yoldaki │ │Bekleyen│        │
│ 🚚 Sevk. │  │ 12 ürün│ │  %78   │ │ 6 araç │ │ 9 görev│        │
│ 🧊 3D    │  └────────┘ └────────┘ └────────┘ └────────┘        │
│ 📈 Tahmin│  ┌─ Bugünün rampa takvimi ─┐ ┌─ Yakında tükenecek ─┐ │
│ 📊 Rapor │  │ 09:00 R1 🚛 Tır  Gelen   │ │ Vida M8   · 4 gün   │ │
│ 🤖 Asist.│  │ 11:30 R3 🚢 Kont. Gelen  │ │ Koli 40x30· 6 gün   │ │
│ ⚙ Ayar  │  │ 14:00 R2 🚛 Tır  Giden   │ │ Bant 48mm · 9 gün   │ │
│          │  └──────────────────────────┘ └─────────────────────┘ │
└──────────┴──────────────────────────────────────────────────────┘
```
