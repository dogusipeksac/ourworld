# GRIDROAM – Dünya performans raporu

> `scripts/blender/worldkit/world_docs.py` ile üretilir; metin `audit/perf_head.md` içindedir.

## Önemli: bunlar cihaz sonucu değildir

Bütün sayılar **Unity editöründe, Apple M5 bilgisayarda, batchmode** ile ölçüldü. Telefon FPS'i, ısınma, pil ve %1 düşük FPS **ölçülmedi**. 60 FPS ve 30 FPS hedeflerinin tuttuğu ancak gerçek cihazda söylenebilir. Sayılar yalnızca önce/sonra karşılaştırması için kullanılmalı.

## Gerçekçilik turu (son ölçüm)

Aynı 30 kamera, saat 14.00, 1600×900; "önce" 1.3.7 sürümüdür. Editör ölçüsüdür, telefon ölçüsü değildir.

| Ölçü (30 görünümün ortalaması) | Önce | Sonra | Fark |
|---|---:|---:|---:|
| Üçgen | 653.752 | 637.514 | −2% |
| Köşe | 890.917 | 896.742 | +1% |
| Çizim süresi (ms, CPU) | 2,60 | 2,40 | −8% |
| SetPass | 117 | 117 | +0% |
| Görünen renderer | 1.091 | 1.066 | −2% |
| Görünen malzeme | 215 | 210 | −2% |
| Gölge düşüren | 113 | 113 | +0% |
| Grafik sürücüsü belleği (MB) | 475 | 470 | −1% |
| Toplam ayrılan bellek (MB) | 835 | 833 | −0% |

Üçgeni en çok artan görünümler: `19_service` +5% (çizim 1.66 → 1.37 ms), `26_pasakoy_marina` +4% (çizim 0.82 → 0.78 ms), `20_farm_yard` +3% (çizim 1.32 → 1.19 ms).

| Ölçü | Önce | Sonra | Fark |
|---|---:|---:|---:|
| Android AAB (bayt) | 165.427.072 | 164.839.387 | −%0,4 (sınır +%10) |
| Sıkıştırılmamış varlıklar (MB) | 170,2 | 171,5 | +%0,8 |
| Boşta kare başına bellek ayırma (KB) | 56,5 | 56,6 | gürültü içinde |

- AAB, bütün yeni modeller içindeyken alındı. Ardından yalnız `WorldKit.shader` içinde bir satır ve bir editör botu değişti.
- Botta kare süresi 60 FPS'e sabitli olduğu için FPS karşılaştırması yapılamadı. iOS paketi bu tur için derlenmedi.
- En büyük 50 varlık: `scripts/blender/worldkit/audit/build_top50.txt`. En büyüğü harita resmi (5,3 MB). `Nat_Islet.fbx` (1,6 MB) ileride küçültülebilir.

## Gerçekçilik turu 2 (24 Aralık 2026)

Aynı 12 kamera, saat 14.00, 1600×900; "önce" birinci turun sonudur. Tek koşu, editör ölçüsü.

| Ölçü (12 görünümün ortalaması) | Önce | Sonra | Fark |
|---|---:|---:|---:|
| Üçgen | 584.250 | 596.506 | +2% |
| Köşe | 877.997 | 896.877 | +2% |
| Çizim süresi (ms, CPU) | 2,23 | 2,02 | artış görülmedi; fark ölçüm oynaması olabilir |
| SetPass | 104 | 92 | −11% |
| Gölge düşüren | 116 | 104 | −11% |

Üçgeni en çok artan görünüm: Hz. Osman Camii, +%11. Android AAB 167.969.421 bayt (1.3.7'ye göre +%1,5). Karakter gölgelendiricisinin GPU maliyeti ölçülmedi.

## Kapsamlı Görsel Kalite Yükseltmesi – Tur 3 (26 Aralık 2026)

Aynı 16 referans kamera (`before_v3` → `after_v3`), saat 14.00, 1600×900, 4× MSAA (Apple Silicon editör batchmode ölçümü; fiziksel telefon ölçümü değildir). Bu turda 62 yeni/yükseltilmiş WorldKit FBX modeli, Boğaz Asma Köprüsü tam mimari yenilemesi (44 m H-kuleler, kablo ankrajları, HGS gantrileri, aerodinamik çelik kutu kiriş ve gerçek gölgeler), 13 aktif bölge yansıma probu, `_GlobalWetness` yağmur ıslaklığı, 24 market eşyası, 7 servis aleti ve spor kompleksi tribün/kulübeleri eklendiği hâlde ortalama çizim süresi ve malzeme sayısı **azaldı**:

| Ölçü (16 referans görünümün ortalaması) | Önce (`before_v3`) | Sonra (`after_v3`) | Fark |
|---|---:|---:|---:|
| Çizim süresi (ms, CPU) | 3,40 | 3,14 | **−%7,6** |
| SetPass | 114,25 | 113,94 | −%0,3 |
| Üçgen | 562.177 | 549.326 | **−%2,3** |
| Köşe | 758.990 | 745.721 | −%1,7 |
| Görünen renderer | 959,3 | 908,3 | **−%5,3** |
| Görünen malzeme | 165,9 | 150,8 | **−%9,1** |
| Gölge düşüren | 95,2 | 96,1 | +%1,0 |
| Grafik sürücüsü belleği (MB) | 509,4 | 510,4 | +%0,2 |
| Toplam ayrılan bellek (MB) | 793,6 | 795,8 | +%0,3 |

### 4 Grafik Kalite Profili (`Low` vs `Ultra` Karşılaştırması – Tur 3)

`GraphicsProfileManager` artık `Low`, `Medium`, `High` ve `Ultra` olmak üzere 4 kademeyi destekler. Aynı 4 ana sahnede ölçülen `Low` ve `Ultra` farkı (`Logs/ArtAudit/after_v3_low/views.csv` vs `after_v3_ultra/views.csv`):

| Görünüm | `Low` Çizim (ms) | `Ultra` Çizim (ms) | `Low` SetPass → `Ultra` SetPass | `Low` Üçgen → `Ultra` Üçgen | `Low` GPU MB → `Ultra` GPU MB |
|---|---:|---:|---:|---:|---:|
| `01_selman_east` | 4,23 | 4,83 | 101 → 157 | 695.337 → 1.473.033 | 376 → 462 |
| `23_lake` | 1,55 | 3,20 | 93 → 146 | 590.598 → 953.207 | 368 → 446 |
| `50_aerial_town` | 5,72 | 8,02 | 183 → 237 | 887.029 → 1.873.493 | 409 → 540 |
| `61_bridge` | 0,60 | 1,73 | 26 → 66 | 160.609 → 305.176 | 395 → 482 |

## Yöntem (ilk tur)

- Aynı 15 kamera noktası, aynı saat (14.00), 1600×900, 4× kenar yumuşatma.
- Önce: ana projenin değiştirilmemiş kopyası. Sonra: yeni modellerin bulunduğu kopya. İkisi de tek başına, art arda çalıştırıldı.
- Çizim süresi `Camera.Render` çağrısının en iyi CPU süresidir; GPU süresini içermez.
- Ölçüm, çarpışma kutuları eklenmeden önce alındı. Görünen modeller aynı; fizik maliyeti ayrıca ölçülmedi (çarpıştırıcı sayısı 5.968 → 6.008).
- Trafik ve yayalar her çalıştırmada biraz değişir. Birkaç yüzdelik farklar gürültü sayılmalı.

## Sonuç

| Ölçü (15 görünümün ortalaması) | Önce | Sonra | Fark |
|---|---:|---:|---:|
| Üçgen | 1.332.753 | 612.411 | −54% |
| Köşe | 1.599.739 | 886.837 | −45% |
| Çizim süresi (ms, CPU) | 4,37 | 2,93 | −33% |
| SetPass | 128 | 128 | −0% |
| Görünen renderer | 2.669 | 1.522 | −43% |
| Görünen malzeme | 355 | 260 | −27% |
| Gölge düşüren | 134 | 109 | −19% |
| Grafik sürücüsü belleği (MB) | 443 | 471 | +6% |
| Toplam ayrılan bellek (MB) | 708 | 776 | +10% |

## Görünüm görünüm

| Görünüm | Üçgen önce | Üçgen sonra | Fark | Çizim ms önce | Çizim ms sonra | SetPass | Görünen renderer | Malzeme |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 01_selman_east | 1.821.063 | 1.039.495 | −43% | 5,67 | 3,82 | 175 → 170 | 3.463 → 2.238 | 520 → 381 |
| 02_selman_west | 2.079.918 | 1.178.553 | −43% | 7,38 | 4,83 | 190 → 191 | 4.365 → 2.874 | 584 → 460 |
| 06_clock_square | 1.312.183 | 658.328 | −50% | 2,93 | 2,02 | 100 → 99 | 1.622 → 768 | 296 → 210 |
| 14_mall | 1.904.317 | 838.947 | −56% | 5,91 | 4,62 | 242 → 246 | 4.236 → 3.217 | 470 → 378 |
| 16_gas_station | 1.766.522 | 749.444 | −58% | 5,05 | 2,92 | 122 → 119 | 3.510 → 1.464 | 425 → 279 |
| 22_prison | 3.119.879 | 1.262.351 | −60% | 10,04 | 6,86 | 255 → 254 | 6.849 → 3.792 | 726 → 566 |
| 23_lake | 619.825 | 478.557 | −23% | 1,95 | 1,59 | 76 → 79 | 651 → 592 | 177 → 146 |
| 28_circuit | 75.943 | 81.111 | +7% | 0,68 | 0,60 | 34 → 36 | 50 → 43 | 32 → 29 |
| 33_sultanahmet | 223.345 | 214.726 | −4% | 1,19 | 1,06 | 62 → 72 | 197 → 186 | 77 → 65 |
| 34_grand_bazaar | 180.562 | 204.097 | +13% | 0,97 | 0,87 | 66 → 68 | 129 → 124 | 62 → 52 |
| 50_aerial_town | 3.431.653 | 1.030.171 | −70% | 10,78 | 6,76 | 276 → 271 | 7.300 → 3.936 | 754 → 563 |
| 51_aerial_north | 1.736.894 | 534.568 | −69% | 5,60 | 2,78 | 125 → 120 | 3.681 → 1.461 | 449 → 296 |
| 52_aerial_south | 1.044.357 | 531.336 | −49% | 4,09 | 2,67 | 105 → 98 | 2.379 → 1.220 | 366 → 222 |
| 53_aerial_farm | 568.670 | 270.322 | −52% | 2,64 | 1,84 | 67 → 66 | 1.486 → 775 | 327 → 211 |
| 55_aerial_marina | 106.173 | 114.167 | +8% | 0,71 | 0,68 | 39 → 41 | 125 → 144 | 67 → 52 |

## AVM ve havuz (ikinci tur, ayrı ölçüm)

Aynı bilgisayar ve yöntem; "önce" bütün model çalışmasından önceki oyundur. Yukarıdaki 15 görünümlük tablo bu ikinci turdan önce alındı.

| Görünüm | Üçgen önce | Üçgen sonra | Çizim ms önce | Çizim ms sonra | Görünen renderer |
|---|---:|---:|---:|---:|---:|
| AVM giriş salonu | 1.758.751 | 1.199.874 | 7,83 | 4,31 | 5.242 → 2.366 |
| Market | 602.613 | 581.406 | 2,04 | 1,84 | 853 → 753 |
| Giyim mağazası | 575.152 | 561.929 | 1,90 | 1,82 | 885 → 759 |
| Yemek katı | 599.048 | 636.763 | 2,28 | 2,06 | 1.122 → 937 |
| Çatı terası | 447.018 | 427.859 | 2,13 | 1,77 | 894 → 785 |
| Havuz önü | 817.385 | 750.949 | 3,70 | 2,49 | 2.333 → 1.152 |

Yemek katında üçgen yaklaşık %6 arttı; diğer görünümlerde azaldı.

## Ne kazandırdı

1. Yüzlerce küp ve silindirden kurulan yapı tek mesh oldu. Sahne açılışında 371 model yerleşiyor, 3.151 eski renderer kalkıyor.
2. Yeni modellerin tümü tek malzeme ve tek 512 px doku kullanıyor; SRP Batcher ile birleşiyor.
3. Her yeni modelin uzaklık kaybı ve çoğunun LOD1'i var.
4. Ağır ama iyi modellere (karakter, araba, hayvan, ağaç) Unity Mesh LOD açıldı. Biçim yakında aynı; üçgen kazancının en büyük kısmı buradan geliyor.

## Bedeli

- Toplam ayrılan bellek yaklaşık 70 MB, grafik belleği yaklaşık 27 MB arttı (editör ölçüsü). Yeni model klasörü 28 MB FBX. Düşük bellekli telefonda izlenmeli.
- Seyrek alanlarda (pist, kapalıçarşı, marina) üçgen biraz arttı; bu alanlar zaten bütçenin çok altında.

## Yapılmayanlar

- Gerçek cihazda ortalama ve %1 düşük FPS, GPU süresi, ısınma, pil, uzun süreli çalışma.
- Overdraw ölçümü. Yeni modellerde saydam yüzey eklenmedi; otobüs camları eskisiyle aynı.
- `Batches` ve `Draw Calls` sayaçları batchmode'da 0 döndüğü için rapora alınmadı.

## Cihazda bakılacaklar

1. `Selman Sokağı`, `Hapishane önü` ve kasabaya yukarıdan bakış: en yoğun üç görünüm.
2. Araçla hızlı geçişte LOD değişimi ve ağaçların belirmesi.
3. 20 dakika oyun sonunda kare süresi ve sıcaklık.
4. 3 GB bellekli Android'de sahne açılışı.
