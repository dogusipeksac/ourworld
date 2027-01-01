# GRIDROAM: Genel Model Denetimi

Tarih: 2027-01-01. Puanlar oyun içi ekran görüntülerine bakılarak verildi; bakılmayan aileye puan verilmedi.
90-100 örnek, 80-89 küçük düzeltme, 65-79 ayrıntılı iyileştirme, 0-64 yeniden modelleme.

| Aile | Önce | Sonra | Ne görüldü / ne yapıldı |
|---|:-:|:-:|---|
| Çeşme | 52 | 90 | Kaba küre kubbe, sığ tekne. Sıfırdan: mermer gövde, bakır kubbe, derin yalak, gerçek yazı |
| Cami çevresi (kitabe, zemin, duvar) | 62 | 82 | Dev arnavut kaldırımı dokusu. Yeni taş döşeme ve kesme taş |
| Mahalle apartmanları (`City_*`) | 74 | 83 | Yan cepheye zemin kat ve banyo penceresi, parmaklık, kablo ve kutu eklendi |
| Kitle yapılmış bütün pencereler | 70 | 82 | Kenardan binanın içi görünüyordu; 119 modelde düzeltildi |
| Satılık evler | 35 | 82 | Düz kutulardı. Üç ayrı ev, veranda, havuz |
| Oto galeri | 48 | 81 | Kutulardan kuruluydu. Tek model |
| Okul (Mevlana) | 40 | 80 | Kutu bina yerine kit okulu |
| Trafik ışığı | 50 | 85 | Silindir ve kutu. Yeni direk, kafa, yaya ışığı |
| Sokak adı tabelası | 55 | 84 | Kutu direk ve levha. Yeni direk ve emaye levha |
| Simit arabası, çay takımı, fener, tente, saksı | 60-68 | 82-86 | Kit diline uymuyordu; yeniden yapıldı |
| Oto yıkama, sıçrama tahtası, metro girişi | 55-65 | 81 | Yeniden yapıldı |
| Görev eşyaları (kasa, bohça, alet çantası, defter) | 30 | 80 | Küplerdi; yeni modeller |
| Akaryakıt sundurması | 58 | 82 | Oyundaki dosyada pompa yoktu, çarpışması vardı. Kaynak modele dönüldü |
| Koltuk ve yatak | 60 | 80 | Kaynaktaki daha iyi sürüme dönüldü. Puan Blender çizimine göre; ev içinde bakılmadı |
| Çimen | 60 | 80 | Yan yana iki farklı yeşil vardı; sis hesabı düzeltildi |
| Yol, kaldırım | 78 | 80 | Yalnızca doku ölçüleri düzenlendi |
| Ağaçlar | 80 | 80 | Değişmedi |
| Araçlar | 82 | 82 | Sokakta görüldü, değişmedi (filo son sürümde yenilendi) |
| NPC'ler | 76 | 76 | Yalnızca uzaktan görüldü, değişmedi |
| Bakkal içi | 60 | 60 | **Raflar ve duvarlar boş. Yapılmadı** |

**Bakılmadığı için puanlanmayanlar:** hastane, pazar, AVM içi, ev içlerinin çoğu, hayvanlar, elde taşınan eşyalar, marina, oyun parkı, spor sahalarının çoğu, sokak olayı modelleri. Bu aileler için karar verilmedi; sıradaki işin başı bunlar.

**Oyunda olmayanlar:** yol haritasındaki Hacı Ömer Camii, kütüphane, polis merkezi ve Sütçüoğlu kafe ada sınırının dışında kaldığı için hiç kurulmuyor. Kodları kutu yerine gerçek modele bağlandı, ancak görüntüyle doğrulanamadı.

## Araç
`Tools > GRIDROAM > Art Direction > Global Asset Quality Audit`. Sonuç: `Logs/ArtDirection/asset_quality_audit.csv` ve `.md`. Play modunda çalıştırılmalı; şehrin çoğu oyun başlarken kuruluyor. "LookAtIt" satırları hata değildir, insan gözüyle bakılacak adaydır.

Son çalıştırma (2027-01-01 15:34): Error 9, MobileRisk 367, Warning 3, LookAtIt 587.
