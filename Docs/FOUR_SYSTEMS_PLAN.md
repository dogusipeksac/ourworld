# Dört Sistem — Uygulama Planı

Sıra: ortak araç temeli → tamir + yıkama → modifiye/dyno/garaj/yarış → park → çiftlik.
Her adım kendi başına derlenir, EditMode testi ve bot oyunu ile doğrulanır. Mevcut araç, iş ve ekranlar korunur.

## 0. Ortak araç temeli (`Scripts/Automotive`, `Resources/Automotive/AutomotiveConfig.json`)
- `AutomotiveCatalog`: araç, parça, onarım, arıza, tedarikçi ve atölye verisi JSON'dan okunur.
- `VehicleRecord`: araç başına 13 parça durumu, kir maskesi, arızalar, kilometre, servis geçmişi, parça seviyeleri, ayar ve kayıtlı kurulumlar.
- Eski `vehicleCare*` ve `car*` kayıt alanları etkin aracın canlı aynası olarak kalır; araç değişince eski kayda yazılır, yenisinden okunur. İlk açılışta sahip olunan her araca mevcut değerler aktarılır.
- `VehiclePerformanceCalculator`: tek hesap, hem `SedanVehicleController` hem dyno hem sınıf puanı bunu kullanır. Stok değerler bugünkü sürüşle aynıdır.

## 1. Tamir atölyesi ve oto yıkama
- Kendi aracın için Bay 3 (142, 0, 32), mevcut servis kompleksinin yanında. Adımlar `AutoServiceLiveActionRunner` ile oynanır.
- Teşhis cihazı gizli arızaları mekanik seviyesine göre bulur. Onarımlar parça, süre, ücret ve geçmiş kaydı üretir.
- Kir, gövde üzerinde hücre hücre tutulur. Elle, tazyikli, tünel (124, 0, -14.5) ve detaylı yıkama yalnız temas ettiği yeri temizler.
- Atölye ve yıkama işletmesi satın alınır: müşteri, stok, personel, fiyat, 4 kademe, günlük gelir-gider.

## 2. Modifiye, dyno, garaj ve yarış
- Motor, şanzıman, çekiş, süspansiyon, lastik, fren, aero parçaları (Stok, Stage 1-3, Pro) fiziği değiştirir.
- Satın almadan önce önizleme; ölçülen değerlerden dyno eğrisi; kayıtlı kurulumlar; sınıf puanı ve yarış kısıtları.
- Jant çapı/genişliği ve lastik genişliği tutunma, ağırlık ve direksiyon tepkisini değiştirir. Direksiyon, vites kolu ve ibreli gösterge sürücü kamerasından görünür.
- Yarış kuralları `AutomotiveConfig.json > events` içinde: puan aralığı, çekiş, lastik, en yüksek parça seviyesi, yasak parça.
- Garaj kapasitesi, araç karşılaştırma ve satış mevcut galeri üzerinden yürür.

## 3. Park
- Park yerleri mevcut dünyada (AVM, B1 kapalı otopark, sokaklar, konut) ve (76, 0, 115) boş parselde eğitim alanı.
- Saf hesap olan `ParkingEvaluator` 0-100 puan verir. Sensör, geri görüş ve kuşbakışı kamera ayarlanabilir.
- Destekli park aracı gerçekten sürer (yol planı + takip), ışınlamaz. Ücret, ceza, abonelik, vale.

## 4. Çiftlik ve hayvancılık
- Boş arazi: tarlalar x 215..335, z 218..330; çiftlik avlusu x 112..160, z 225..332, z=340 yoluna bağlı.
- Hücre hücre işlenen toprak, 23 ürün, 8 büyüme evresi, sürülebilir traktör ve takılabilir ekipman.
- Tek tek izlenen hayvanlar, binalar, sera, depo, işçi, dinamik pazar, sözleşme. Uzaktayken saatlik simülasyon.
- Mevcut Çamtepe bahçesi ve paneli korunur.

## Doğrulama
EditMode testleri, her sistem için bot oyunu, ekran görüntüsü incelemesi, kaydet-yükle turu, mevcut testlerin yeniden koşulması.

Bot modları: `ownbay`, `autobusiness`, `tuning`, `parking`, `parkhard`, `parkrules`, `agro`, `agrodrive`, `farmstaff`, `tunnelwash`. Test sınıfları: `AutomotiveTests`, `ParkingTests`, `AgroTests`.
