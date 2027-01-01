# GRIDROAM: Ana Sanat Yönü

Tarih: 2027-01-01. Bu dosya kararları tutar. Ayrıntılı kit kuralları `WORLD_ART_BIBLE.md` içinde, malzeme sayıları `GRIDROAM_MATERIAL_STANDARDS.md` içindedir.

## Hedef
Yarı gerçekçi, günümüz İstanbul mahallesi. Modern mobil/konsol kalitesi. Modeller özgündür; başka oyunlar yalnızca kalite ölçüsüdür, hiçbir model ya da marka kopyalanmaz.

İstenmeyenler: düz kutudan bina ya da eşya, plastik parlaklık, çizgi film rengi, her nesnede ayrı rastgele doku, ağsız havada duran parça.

## Örnek kalite: çeşme
`Street_Fountain` her yeni model için ölçüdür. Bir modelin "bitti" sayılması için:
1. Silueti 30 m'den ne olduğunu söyler.
2. Yakında gerçek derinlik vardır: pervaz, oluk, derz, kalınlık. Derinlik dokuyla taklit edilmez.
3. Kenarlar yalnızca LOD0'da ve yalnızca ışık yakalayacağı yerde pahlıdır.
4. En fazla 3-4 malzeme sınıfı kullanır, renkler aşağıdaki paletten gelir.
5. Dibinde hafif kir/nem vardır (kit gölgelemesi bunu yükseklikten hesaplar).
6. LOD1 ve LOD2 aynı silueti korur.

## Palet
| Kullanım | Renkler |
|---|---|
| Cephe | kırık beyaz, açık bej, solgun terakota, tek bir soğuk ton (gri mavi) |
| Taş | mermer `#D8D4CA`, traverten `#DDD2BC`, moloz `#A39A88` |
| Metal | koyu antrasit `#33393F`, galvaniz, pirinç, yaşlanmış bakır |
| Ahşap | doğal meşe/çam; turuncuya kaçmaz |
| Vurgu | sokak başına tek vurgu: tente, tabela ya da kapı |

Shader (`Weathered`) doygunluğu sıkıştırır. Yine de modele doygun renk verilmez; düzeltmeyi shader'a bırakmak gece ve yağmurda farklı sonuç verir.

## Yaşanmışlık
- **0-5 m:** kapı kolu, zil panosu, derz, musluk, pano vidası.
- **5-20 m:** klima, yağmur borusu, parmaklık, çiçek kutusu, kablo, elektrik kutusu.
- **20 m+:** yalnızca siluet, çatı, balkon ritmi.

Her cepheye hepsi birden konmaz. Yan cephede en fazla iki klima, bir boru, bir kablo hattı.

## Yazılar
Model üstündeki sabit yazı `streetscape.text()` ile Inter yazı tipinden (OFL) üretilir. Oyunda değişebilen yazıyı C# yazar. `K.lettering()` çizgi yazısı yalnızca uzaktan okunan genel dükkân adları içindir; Türkçe cümlede kullanılmaz.

## Performans ilkesi
Kazanç NPC, trafik ya da çözünürlük düşürerek sağlanmaz. Yeni model ortak `WK_Shared` malzemesini kullanır, LOD'suz gelmez, çarpışması görünen ağdan ayrıdır (`WorldKit.Solid`).
