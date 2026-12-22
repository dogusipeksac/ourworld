# GRIDROAM – Dünya performans raporu

> `scripts/blender/worldkit/world_docs.py` ile üretilir; metin `audit/perf_head.md` içindedir.

## Önemli: bunlar cihaz sonucu değildir

Bütün sayılar **Unity editöründe, Apple M5 bilgisayarda, batchmode** ile ölçüldü. Telefon FPS'i, ısınma, pil ve %1 düşük FPS **ölçülmedi**. 60 FPS ve 30 FPS hedeflerinin tuttuğu ancak gerçek cihazda söylenebilir. Sayılar yalnızca önce/sonra karşılaştırması için kullanılmalı.

## Yöntem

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
