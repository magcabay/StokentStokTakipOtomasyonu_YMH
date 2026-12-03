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

## Aylık / yıllık sayım (kullanıcı istedi, 3 Ara; öneri sunuldu, onay bekliyor)
- Plan: aylık döngüsel sayım (A her ay, B 3 ayda, C yılda), yıllık tam sayım; terminalde kör sayım; fark eşiğinde ikinci sayım ve sorumlu onayı
- Dönem sonu raporu: açılış + giriş - çıkış ± fire/iade/sayım farkı = kapanış (kg ve ₺), doğruluk oranı, imzalı tutanak, PDF/Excel; dönem kapatma arşivi

## Çoklu depo (kullanıcı istedi)
- Depo tanımı + yeni depo ekle; bölgeler depoya bağlı; stok/pano/3D'de depo seçimi; depolar arası transfer sevkiyatı

## Kamera (kullanıcı istedi; Faz 2 sonrası)
- Rampa/tır ve forklift kameraları: webcam / IP kamera bağlanabilen yapı; donanım olmadığı için plaka ve forklift takibi benzetim

## PROJE SONU HATIRLATMASI
- Her şey bitince kullanıcıya hatırlat: her şeyin çalıştığını kontrol etsin (deneme listesi ver)

## Faz 2 (Faz 1'den sonra denetlenecek)
- El terminali ayrı telefon boyutunda pencere, birden fazla açılabilmeli
- Rampa takvimi gün/hafta görünümü, harita listeleri (bugün gelecek / yolda / geciken)
- Terminal işlemi 3D'ye anında yansımalı; tahmin ekranında yoldaki sevkiyatlar
