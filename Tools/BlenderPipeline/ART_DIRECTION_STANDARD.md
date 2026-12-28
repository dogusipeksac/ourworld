# GRIDROAM — Oynanış Kamerası Odaklı Birleşik Sanat Yönetimi Standardı (v1.0)

Bu standart, yakın plan stüdyo renderlarından ziyade **GRIDROAM'un gerçek üçüncü şahıs oynanış kamerasında** (`ThirdPersonCameraRig`: yaya mesafesi `4,6–6,0 m`, araç mesafesi `7,4 m`, eğim `14°–16°`, taban `FOV 58°`, mobil `19,5:9` / `16:9` görünüm) tüm kategorilerin aynı ekip tarafından üretilmiş tek bir dünyaya ait görünmesi için bağlayıcı referanstır.

---

## 1. Ölçü ve Oran (İnsan-Metrik Ölçek)

`1 Unity birimi = 1,00 m` (Blender `METRIC`, `scale_length = 1.0`). Tüm varlıklar `1,75 m` karakter boyu (`1,62 m` birinci şahıs göz hizası) referans alınarak ölçeklenir:

| Kategori / Öğe | Zorunlu Gerçek Dünya Ölçüsü |
|---|---|
| Kaldırım bordürü / subasman | Bordür `12–15 cm`; bina taş subasmanı `42–50 cm` yükseklik, cepheden `+5..+7 cm` taşma |
| Zemin kat ticari cephe (Bakkal/Dükkân) | Kat yüksekliği `3,50–3,98 m`; temiz giriş açıklığı `2,35–2,50 × 2,40–2,50 m`; vitrin denizliği `48–55 cm` |
| Kapı, pencere ve tente | Tek kanat kapı `0,95 × 2,15 m`; pencere niş derinliği **`16–22 cm`** (düz yüzeye yapışık çerçeve yasak); tente açılımı `95–125 cm`, etek sarkması `16–18 cm` |
| Etkileşimli sokak otomatı / büfe | Gövde `1,00 × 0,80 × 1,98 m`; vitrin açıklığı `0,65–1,80 m` göz aralığında; ödeme tuş takımı `1,05–1,45 m` ergonomik erişim |
| C/D-segment binek sedan (`Coach_Classic`) | `4,42 m` boy × `1,88 m` genişlik × `1,46 m` tavan; dingil açıklığı `2,70 m` (`-1,32 / +1,38 m`); teker yarıçapı `0,34 m` (`Ø 68 cm`); omuz çizgisi `0,94 m` |

---

## 2. Oynanış Kamerasında Okunabilir Silüet (`70 / 20 / 10` Kütle Hiyerarşisi)

`6–18 m` oynanış kamerası mesafesinde `15 mm` altındaki mikro detaylar tek pikselin altına düşerek gürültüye dönüşür. Bu nedenle her modelde üç kademeli kütle okunurluğu zorunludur:

1. **Birincil Kütle (`%70`):** Tek bakışta türü tanıtan dış kontur (binada saçak/harpuşta + tente + kemerli avlu kapısı; otomatta yağmur siperlikli konsol + gömme vitrin; araçta kaput-kabin-bagaj üç kutu oranı + çamurluk omuz kabartısı).
2. **İkincil Yapısal Kırılımlar (`%20`, en az `4–12 cm` derinlik/taşma):** Güneş ve ortam gölgesi yakalayan gerçek hacimler — `18–22 cm` vitrin nişi, `8–14 cm` kat silmesi/harpuşta taşması, katlanır tente kolları, yağmur oluğu ve duvar kelepçeli iniş borusu; araçta tampon-çamurluk sarmalı, derin tekerlek davlumbazı, A/B/C sütunu ve yan koruma kuşağı.
3. **Üçüncül Odak Ayrıntıları (`%10`, `1,5–4 cm` pah ve derzler):** Yalnızca oyuncunun yaklaştığı odak noktalarında (kapı kolu, kilit aynası, otomat ödeme konsolu ve ürün rafları, araç far mercekleri, kapı derz olukları, plaka ve egzoz uçları).

---

## 3. Mimari ve Araç Yüzeylerinin PBR Tepkisi (Parlaklık Ayrımı)

Tüm sahnenin tek tip plastik gibi parlamasını önlemek için pürüzlülük/parlaklık (`smoothness`) bantları kesin olarak ayrılır:

| Yüzey Ailesi | Metaliklik | Smoothness (`1 - Roughness`) | GRIDROAM Gölgelendirici Karşılığı |
|---|---:|---:|---|
| Mineral sıva, kesme taş, beton subasman | `0,00` | `0,16 – 0,28` | `WK_Shared` (`PLASTER`, `STONE`, `CONCRETE`) / `PbrMaterialLibrary` |
| Tente kumaşı (akrilik dokuma) | `0,00` | `0,12 – 0,18` | `WK_Shared` (`FABRIC`) |
| Eloksallı antrasit alüminyum / ferforje (`RAL 7016`) | `0,65 – 0,80` | `0,46 – 0,56` | `WK_Shared` (`PMETAL`) / `Coachwork` (`SatinBlack`, `DarkMetal`) |
| Fırçalanmış paslanmaz çelik / galvaniz sac | `0,86 – 0,92` | `0,58 – 0,70` | `WK_Shared` (`METAL`) / `Coachwork` (`Steel`, `Alloy`) |
| Vernikli otomotiv kaporta boyası (`Clearcoat`) | `0,88 – 1,00` | `0,88 – 0,94` | `Coachwork` (`Paint`) + 13 bölge `ReflectionProbe` |
| Krom çıta, tampon bıçağı ve pirinç rozet | `0,94 – 0,98` | `0,86 – 0,94` | `Coachwork` (`Chrome`) / `WK_Shared` (`METAL` altın/krom) |
| EPDM cam fitili ve vulkanize lastik | `0,02 – 0,05` | `0,20 – 0,34` | `Coachwork` (`Rubber`, `TireGroove`) / `WK_Shared` (`RUBBER`) |
| Vitrin ve kabin camı | `0,00 – 0,15` | `0,92 – 0,96` | `WK_Shared` (`SHOP`, `WINDOW`) / `Coachwork` (`Glass`) |

---

## 4. Renk Paleti ve Yaşanmışlık Düzeyi (İstanbul Mahalle Dokusu)

- **Oran Kuralı (`75 / 18 / 7`):**
  - **`%75` Düşük Doygunluklu Sıcak Nötrler:** Traverten kremi (`#E8E1D2`), sıcak kum/toprak sıva (`#CE9664` – `#DCCB9C`), bazalt/beton subasman (`#848078`), koyu antrasit doğrama (`#262A2F`). Saf siyah (`#000000`) ve saf beyaz (`#FFFFFF`) yasaktır (alt/üst sınır: `#13171E` – `#EFEEEA`).
  - **`%18` Doğal Yapısal İkinciller:** Kiremit/tuğla (`#9E5E47`), meşe/ceviz ahşap (`#7F5332`), galvaniz/çelik (`#A2A8AC`).
  - **`%7` Kontrollü Odak Vurgusu:** Bakkal tentesinde geleneksel koyu kiremit-bordo (`#A6382E`) veya zümrüt yeşili (`#2F6849`) + kırık beyaz şerit; kemer ve tabela çerçevesinde mat pirinç (`#C4963E`); otomat başlığında aynı sıcak kehribar/pirinç şerit; araçta derin metalik gövde rengi.
- **Yaşanmışlık (`%15–25`, Temiz ama Yaşayan Sokak):** Aşırı kir/pas yerine zeminden ilk `45 cm` boyunca yağmur sıçrama koyulaşması ve saçak, denizlik, tente altı, davlumbaz içi ve kapı derzlerinde **Blender ışın izlemeli ortam kapatma (`BVHTree` Ray-Cast Vertex AO, `A` kanalı `0,26–1,00`)** kullanılır.

---

## 5. Gündüz–Gece Aydınlatma Hiyerarşisi

- **Gündüz (`14:00`, Açık Hava):** Yönlü güneş ışığında düz cephelerin parlamaması için tüm pencere, vitrin, kapı ve otomat rafları gerçek geometriyle içeri çekilir (`14–22 cm`); tente, harpuşta ve araç omuz çizgisi kendi gölgesini düşürür.
- **Gece (`22:00`, Açık Hava):** Aşırı bloom olmadan sokak okunurluğunu koruyan üç renk sıcaklığı katmanı:
  1. **Sıcak İç Mekân ve Tabela (`2900K–3200K`, `#FFE0AE`):** Bakkal vitrini üst aydınlatma bandı, tabela alın ışığı ve iç mekân lambası.
  2. **Nötr-Serin Ticari Vitrin (`4100K–4500K`, `#E4F0FA`):** Sokak otomatının iç ürün rafı LED dikmeleri ve ödeme ekranı — koyu antrasit gövde üzerinde ürünleri gece net okutur.
  3. **Otomotiv Aydınlatması (`5200K` Far / `625 nm` Stop / `4800K` Kadran):** Projektör far mercekleri (`Head`), oluklu kırmızı stop lambaları (`Tail`), geri vites (`Reverse`), kehribar sinyal (`Amber`) ve camdan seçilen hafif kadran ışıması (`DashGlow`).

---

## 6. Eşya – Bina – Araç Arasında Detay Yoğunluğu Dengesi ve Sahne Profilinden Bütçe Gerekçesi

### Mevcut Sahne Ölçümünden Çıkan Dengesizlik (Pilot Öncesi Taban)
`OurWorld_Prototype` sahnesinde `01_selman_east` kamera ölçümü ortalama **`549.326` üçgen**, **`114` SetPass**, **`908` görünür renderer** üretmektedir (`Low`: `695k` üçgen / `101` SetPass; `Ultra`: `1,47M` üçgen / `157` SetPass). Ancak Selman Sokağı No:58 üzerindeki üç komşu varlık incelendiğinde ciddi bir yoğunluk ve draw-call dengesizliği saptanmıştır:

| Varlık | Boyut (m) | Pilot Öncesi `LOD0` | LOD Sayısı | Malzeme / Draw Call | Sorun |
|---|---|---:|---:|---:|---|
| `Sultanbeyli_Shop58_ArchGate` (Cephe) | `11,5 × 8,2 × 4,0` | **`698` üçgen** | `2` (`LOD2` yok) | `1` (`WK_Shared`) | `~7,5 üçgen/m²`; düz kutu çatı, kağıt tente, sıfır taş subasman/iniş borusu/vitrin derinliği |
| `Town_VendingMachine` (Sokak Eşyası) | `1,0 × 0,8 × 2,0` | **`1.620` üçgen** | **`1` (`LOD` yok)** | **`10` ayrı malzeme** | `11,5 m` binanın 2,3 katı üçgen + **tek eşyada 10 draw call**, AO yok, parlak turkuaz plastik |
| `Coach_Classic` (Araç Gövdesi) | `4,42 × 1,88 × 1,46` | **`12.196` üçgen** | `3` (`L0/L1/L2`) | `6` (`Coachwork`) | Üçgenlerin `%65`'i (`7.912`) küçük `Trim` silindirlerinde; kaporta derzleri, alt ön valans, kapı kuşağı ve kelebek cam çerçevesi eksik |

### Sahne Profiline Dayalı Dengelenmiş Hedefler
Kör sayı hedefi yerine, Selman Sokağı'nın kare bütçesini büyütmeden **üç varlığın toplam draw call sayısını `17 → 8`'e (`-%53`) düşüren** ve görsel yoğunluğu oynanış kamerasındaki ekran alanına göre dengeleyen hedefler uygulanır:

- **Girilebilir Ticari Cephe / Bina (`environment` – `hero/walkable`):** `LOD0: 2.000 – 3.600` üçgen (`1` `WK_Shared` draw call), `LOD1: %40–55`, `LOD2: %15–25`.
- **Etkileşimli Sokak Eşyası (`props` – `interactive`):** `LOD0: 800 – 1.500` üçgen (**`1` `WK_Shared` draw call**; eski 10 malzemeli yapı yasak), `LOD1: %40–50`, `LOD2: %15–22`.
- **Sürülebilir Binek Araç Gövdesi (`vehicles` – `hero`, tekerlekler hariç gövde):** `LOD0: 8.500 – 11.000` üçgen (`6` `Coachwork` bitiş yuvası: `Paint, Glass, Head, Tail, Reverse, Trim`), `LOD1: 3.500 – 5.000`, `LOD2: 850 – 1.400`.

---

## 7. Diğer Kategorilere Öncelik Sırasıyla Yayılım Yol Haritası

Pilot doğrulandıktan sonra aynı 6 sütunlu standart aşağıdaki öncelik sırasıyla tüm oyuna yayılır:

1. **Öncelik 1 — Karakterler ve Yaya Kıyafetleri (`characters`):** Oynanış kamerasında sürekli kadraj merkezindedir. Cilt (`smoothness 0.32–0.38`), kumaş (`0.12–0.20`), deri ayakkabı (`0.48–0.58`) ve saç pürüzlülük ayrımı; `75/18/7` İstanbul sokak giyim paleti; yaka, paça, cep ve ayakkabı tabanı birleşim AO'su; `rigged_skeletal` (`bake_space_transform=False`) ve `LOD0/1/2` (`5.500 / 2.600 / 1.100` üçgen).
2. **Öncelik 2 — Bitki Örtüsü, Ağaçlar ve Kaldırım-Toprak Geçişleri (`environment/foliage`):** Sokak silüetinin `%30`'unu oluşturur. `WORLD_ART_BIBLE` yaprak paleti (`#3F632F` alt gölge → `#7A9A48` tepe ışık geçişi), kök-toprak oturma halkası ve ağaç dibi ızgarası (`tree grate`), rüzgâr faz çeşitliliği ve `ASTC 5x5` alfa-kesim LOD zinciri.
3. **Öncelik 3 — Kalan Sokak Eşyaları ve Kentsel Altyapı (`props`):** Hâlâ `Art/Models/Blender/` altında çoklu malzemeyle çalışan eski modellerin (`Town_Mailbox`, `Gas_FuelPump`, `Town_ParkBench`, direk ve büfeler) tek `WK_Shared` malzemeli 3-LOD yapısına geçirilerek SetPass sayısının düşürülmesi.
4. **Öncelik 4 — Ticari/Ağır Araçlar, İki Tekerliler ve Deniz Filosu (`vehicles` & `machinery`):** Kamyonet, otobüs, traktör, motosiklet ve Boğaz gemilerinde aynı derz gölgesi, cam çerçevesi ve gece aydınlatma sıcaklığı standardının uygulanması.
5. **Öncelik 5 — Girilebilir İç Mekânlar ve Tezgâh Üstü Eşyalar (`environment/interiors` & `props/small`):** Bakkal, ev, garaj ve AVM içlerinde süpürgelik, tavan kornişi, sıcak/serin iç aydınlatma dengesi ve tek-mesh raf doluluk standardı.
