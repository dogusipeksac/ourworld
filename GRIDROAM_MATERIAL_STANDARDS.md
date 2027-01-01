# GRIDROAM: Malzeme Standartları

## 1. WorldKit (bütün yeni modeller)
Tek malzeme: `Resources/WorldKit/WK_Shared.mat`, shader `GRIDROAM/WorldKit`. Köşe rengi = renk, köşe A = gölgeleme, UV1.x = yüzey sınıfı, UV1.y = boya yuvası. Nesne başına yeni malzeme açılmaz; renk değişimi `WorldKit.Tint` ve `WorldKit.SetAccent` ile yapılır.

| İstenen malzeme | Kit sınıfı |
|---|---|
| Concrete | `CONCRETE` |
| Limestone, Travertine | `STONE` (renk farkı) |
| Marble | `MARBLE` (yeni, 16) |
| Plaster | `PLASTER` |
| Brick | `BRICK` |
| Wood | `WOOD` |
| Painted Metal | `PMETAL` |
| Galvanized Steel, Brass | `METAL` (renk farkı) |
| Copper, Oxidized Copper | `COPPER` (yeni, 17; yeşil pas rengi modelden) |
| Glass | `WINDOW`, vitrin için `SHOP` |
| Rubber | `RUBBER` |
| Fabric | `FABRIC` |
| Ceramic, Plastic | `PAINT` |
| Foliage | `LEAF` |
| Çatı kiremidi | `TILE` |
| Toprak, saman | `SOIL` |
| Işık | `EMIT` |

## 2. Zeminler (dünya ölçüsüyle döşenir)
| Yüzey | Doku | Bir tekrar |
|---|---|---|
| Meydan, büyük döşeme | `gr_paving` | 3,0 m |
| Kilit/parke taşı | `gr_sett`, kaldırımda kilit parke | 2,0 / 2,5 m |
| Kesme taş duvar, sur, rıhtım | `gr_ashlar` | 3,0 m |
| Tuğla | `gr_brick` | 2,0 m |
| Çimen | `WS_Grass` (`GRIDROAM/Ground`) | 3,2 m |
| Asfalt | `WS_Asphalt` (`GRIDROAM/Ground`) | 4 m |

`gr_*` dokuları `scripts/blender/textures/gen_masonry.py` üretir (1024 px, kendi üretimimiz). Meydanlarda `ph_cobblestone` kullanılmaz: taşları gerçekte olduğundan çok büyük görünüyordu. `RockLimestone` ve `StoneLight` hâlâ bu dokuyu kullanır (doğal kaya için).

## 3. Kurallar
- Çimen ya da asfalt için yeni malzeme yazılmaz; `WorldSurface.Adapt` ortak görünümü kopyalar.
- **Büyük zemin parçasında sis piksel başına hesaplanır.** Köşede hesaplanan sis 750 m'lik parçada yakın çimeni griye boyuyordu; iki farklı yeşilin sebebi buydu.
- `K.wall` pencere boşluğu yan yüzleri boşluğun içine bakar. Ters olursa pencere kenarından binanın içi görünür (2027-01-01'e kadar 119 modelde böyleydi).
- Oyuna yeni shader eklenirse APK'da da bakılır; derleme sırasında ayıklanan shader editörde fark edilmez.
