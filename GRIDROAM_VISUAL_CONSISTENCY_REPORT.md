# GRIDROAM: Görsel Uyum Raporu

Tarih: 2027-01-01. Görüntüler Unity oyun görünümünden, aynı kamera ve aynı ışıkla alındı.

- [Çeşme: 1, 3, 10, 30, 60 m ve arkadan; gündüz, gece, yağmur](Docs/art-direction/cesme_once_sonra.jpg) (her çiftte sol önce, sağ sonra)
- [Şehir: 10 görünüm, gündüz](Docs/art-direction/sehir_once_sonra.jpg) (sol önce, sağ sonra)

## Ölçüm (84 şehir görünümü, gündüz, aynı kamera)
Mac üzerindeki Unity editöründe ölçüldü. **Telefon değeri değildir; telefonda ölçüm yapılmadı.**

| Ortalama | Önce | Sonra |
|---|--:|--:|
| SetPass | 133 | 131 |
| Üçgen | 523.563 | 528.493 |
| Görünen malzeme | 188 | 166 |
| Doku belleği (MB) | 555 | 565 |
| Ağ belleği (MB) | 1038 | 1053 |

Çeşme yakınında üçgen artışı daha fazladır: 1 m gündüzde 180.673 → 216.730. Yayalar ve araçlar hareketli olduğu için tek tek görünümlerde birkaç puanlık fark normaldir.

## Testler
| Test | Sonuç |
|---|---|
| Derleme | hata yok |
| EditMode | 192 / 192 geçti |
| Görünmez engel (`unseen`, iki parça) | 19 → 7 yer (önceki ölçüm bu çalışmanın ara sürümünde alındı) |
| İçinden geçme (`solid`) | açık model 567 → 559, sebepleri tek tek incelenmedi |
| Denetim aracı | 9 hata (6 eksik doku, 3 normalsiz ağ), 367 mobil risk, 3 uyarı, 587 göz kontrolü |

## Doğrulanmayanlar
- APK alınmadı; telefonda FPS, bellek ve shader görünümü ölçülmedi.
- Gece ve yağmur yalnızca çeşme ve cami çevresinde bakıldı.
- Görevler, olaylar, çeşmeden içme ve kayıt baştan sona oynanmadı; yalnızca testler ve gezinme botları çalıştı.
- Koltuk ve yatak ev içinde, kit modeline bağlanan cami/kütüphane/karakol/kafe hiçbir yerde görülmedi.

Kalan işler: `GRIDROAM_ART_NEXT_SESSION.md`.
