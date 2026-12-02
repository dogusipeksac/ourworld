# Mixamo aksiyon klipleri (futbol, takla, spor)

Bu klasöre bırakılan Mixamo klipleri oyuncuda ve Mixamo kaplı bütün NPC'lerde (futbolcular, kaleci, voleybolcu…)
prosedürel animasyonun yerine **gerçek mocap** olarak oynar. Klibi olmayan aksiyon eskisi gibi prosedürel kalır.

## İndirme ayarları (mixamo.com → Download)
| Ayar | Değer |
|---|---|
| Format | **FBX for Unity (.fbx)** |
| Skin | **Without Skin** |
| Frames per Second | **30** |
| Keyframe Reduction | none |
| In Place (varsa) | işaretli |

Karakter olarak Mixamo'da varsayılan **Y Bot** kullanılabilir. Unity tarafı Humanoid retarget ile Remy/Barış/Elif'e uyarlar.
İndirmeden önce Mixamo'daki **Trim** sürgüsüyle baştaki/sondaki boş bekleyişi kes. Kısa klip oyunda daha canlı görünür.

## Dosya adı → oyun aksiyonu
Dosyayı `Action@<Anahtar>.fbx` diye adlandır (en garantisi). Mixamo'nun kendi adı da çoğu zaman otomatik tanınır.

| Öncelik | Anahtar (dosya adı) | Oyundaki aksiyon | Mixamo'da ara | Not |
|---|---|---|---|---|
| 1 | `Action@SoccerKick.fbx` | Şut / pas | "soccer kick", "penalty kick", "soccer pass" | Sağ ayakla vuruş |
| 1 | `Action@GoalkeeperDive.fbx` | Kaleci plonjonu | "goalkeeper diving save" | **Sağa** ya da sola uçuş fark etmez, araç otomatik çevirir ve aynalı kopyasını üretir |
| 1 | `Action@DodgeRoll.fbx` | Takla / kaçış | "roll" → "sprinting forward roll" gibi **kısa** (≤ 1.3 sn) bir öne takla | Oyundaki takla 0.48 sn sürer; klip 2.6× hıza kadar sığdırılır |
| 2 | `Action@SoccerSlideTackle.fbx` | Kayarak müdahale | "soccer tackle", "slide" | Aynalı kopya otomatik |
| 2 | `Action@SoccerSteal.fbx` | Ayakta top kapma | "tackle", "soccer trip" | |
| 2 | `Action@SoccerFeint.fbx` | Çalım | "dribble", "soccer spin", "juke" | Aynalı kopya otomatik |
| 2 | `Action@VictoryJump.fbx` | Gol/maç sevinci | "victory", "cheering" | |
| 3 | `Action@BasketballJumpShot.fbx` | Basket şutu | "jump shot", "shooting" | |
| 3 | `Action@BasketballPass.fbx` | Basket pası | "chest pass" | |
| 3 | `Action@VolleyballBump.fbx` | Manşet | "volleyball bump" | |
| 3 | `Action@VolleyballSpike.fbx` | Smaç | "volleyball spike" | |
| 3 | `Action@VolleyballBlock.fbx` | Blok | "block" | |
| 3 | `Action@VolleyballDiveSave.fbx` | Plonjonla kurtarış | "dive" | Aynalı kopya otomatik |

## Unity'de bağlama
1. FBX dosyalarını bu klasöre (`Assets/GRIDROAM/Art/Mixamo/Actions`) kopyala.
2. Menü: **GRIDROAM → Karakterler → 3b. Mixamo Aksiyon Kliplerini Bağla (Futbol, Takla...)**
3. Açılan pencere hangi dosyanın hangi aksiyona bağlandığını listeler.
   Kütüphane `Resources/OurWorldCharacters/Mixamo/MixamoActionClipLibrary.asset` dosyasına yazılır.
   Hız sınırları ve geçiş süreleri bu asset'te elle de ayarlanabilir.

Araç klipleri Humanoid yapar ve gövde dönüşünü ile yüksekliği poza gömer. Yatay kayma atılır, yani karakteri oyun kodu taşır ve klip yerinde oynar.
