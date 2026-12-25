# GRIDROAM – Malzeme kütüphanesi

Amaç: az malzeme, az doku, çok çeşit. Yeni malzeme açmadan önce buradan seç.

| Malzeme / gölgelendirici | Nerede | Doku | Not |
|---|---|---|---|
| `WK_Shared` (GRIDROAM/WorldKit) | bütün WorldKit modelleri | `WK_Detail` 512, dört kanala paketli: R sıva gürültüsü, G tuğla, B ahşap, A kiremit | Renk ve ortam gölgesi köşe renginde, yüzey sınıfı UV1.x. Kabartma aynı dokudan hesaplanır, ayrı normal map yok. Duvarda yağmur izi, solma, kirli etek |
| `GRIDROAM/Ground` | çim, asfalt, eski dünyanın yolları | var olan çim ve asfalt dokuları + `WK_Detail` R | Dünya koordinatından kaplanır; ikinci, döndürülmüş ölçek döşeme tekrarını kırar. Yağmurda ıslak yansıma |
| `GRIDROAM/Foliage` | ağaç, çalı, ot | `TR_LeafAtlas_Albedo` 1024, `TR_GrassAtlas`, uzak resimler | Rüzgâr ekran kartında; her ağaçta küçük renk farkı; yumuşak LOD geçişi. Normal map kaldırıldı |
| `MAT_Sedan_*`, `MAT_Car_*` | araçlar | yok | Boya, cam, krom, koyu plastik, lamba. Oyuncunun boyası yalnız BodyPaint yuvasına uygulanır |
| Dalış malzemesi | balık, resif, deniz canlısı | yok | Köşe rengi + kıvrılma dalgası |
| `MAT_OW_*` | kod kütüphanesinin eski modelleri | ortak küçük normal dokular | `OurWorldModelLibrary` addan seçer |

## Kurallar

- `_WorldRich` genel anahtarı Düşük grafikte 0'dır: duvar kabartması, yağmur izi ve asfalt çatlağı kapanır, doku okuması azalır.
- `WorldSurface.Adapt(material)` kodla kurulan çim ve asfaltı ortak zemin malzemesine çevirir. Yeni zemin kuran kod bunu çağırır.
- 4K doku yok. Büyük yüzey 1024, ortak ayrıntı 512, küçük eşya dokusuz (köşe rengi).
- Her modele ayrı malzeme açılmaz; renk çeşidi köşe rengi ya da `SetShaderUserValue` ile verilir.
- Malzeme adında "Car" geçerse eski boyama kodu onu gövde boyası sanır. Lastik, krom ve plastik adlarından bu yüzden "Car" kaldırıldı.
