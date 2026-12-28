# GRIDROAM – Dünya performans raporu

> `scripts/blender/worldkit/world_docs.py` ile üretilir; metin `audit/perf_head.md` içindedir.

## Önemli: bunlar cihaz sonucu değildir

Bütün sayılar **Unity editöründe, Apple M5 bilgisayarda, batchmode** ile ölçüldü. Telefon FPS'i, ısınma, pil ve %1 düşük FPS **ölçülmedi**. 60 FPS ve 30 FPS hedeflerinin tuttuğu ancak gerçek cihazda söylenebilir. Sayılar yalnızca önce/sonra karşılaştırması için kullanılmalı.

## Gerçekçilik turu (son ölçüm)

Aynı 30 kamera, saat 14.00, 1600×900; "önce" 1.3.7 sürümüdür. Editör ölçüsüdür, telefon ölçüsü değildir.

{RMEAN}

Üçgeni en çok artan görünümler: {RWORST}.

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

{MEAN}

## Görünüm görünüm

{VIEWS}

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
