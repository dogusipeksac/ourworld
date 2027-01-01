# Karakter etkileşim testleri

## Başlangıç bulguları

- İlk kaynak taramasında `TownPedestrian.ApplyWorkPose` içindeki Sweep hareketi iki hedefi zamana göre kaydırıyordu. Yordam kendi başına bir süpürge üretmiyordu. Gerçek sahnede sapın iki avuçtan geçip geçmediği ve fırçanın yerde kalması kontrol edilmeli. Hammer, Carry ve Arrange için gerçek hedefle mesafe de ölçülmeli.
- `PlayerActionAnimator` ile `PlayerConsumeAnimator` iptal akışlarını ayrı yönetiyor. Görsel hareketin kesilmesi sonucunda görev, envanter ya da enerji güncellemesi kaybolmamalı veya iki kez uygulanmamalı.
- `AutoServiceLiveActionRunner.LastTipGap` ve `LastGripGap` temas araçlarında iki ayrı mesafeyi bildirir. Yalnızca son değeri okumak yerine etkin temas aralığının en büyük hatasını da kaydet. Püskürtmede nozulu yüzeye yapıştırmak yerine akışın çarpma noktasına bak.

## Kabul senaryoları

| Durum | İzlenecek kanıt | Durum |
|---|---|---|
| Boşta → yürüme → koşma → durma | Basılı ayağın dünya koordinatı, adım ile hız uyumu, kalçanın toparlanması | A · ayak kayması ölçüldü, duruş kareleri görüldü |
| Yerinde ve hareketli dönüş | Sabit destek ayağı, başın öncülüğü, çapraz adım | C · yakından izlenmedi |
| Eğim, merdiven, atlama, iniş | Tabanın yüzeye uzaklığı ve dizin bükülme yönü | B · 14 derece eğim ve 15 cm basamak ölçüldü. Oyuncunun atlama ve inişi animsport ile ölçüldü |
| Otur, kalk, araca bin ve in | Kalça ve koltuk, kapı kolu, direksiyon, gidon, ayaklar | B · bisiklet ve motosiklet görüldü, araba botla çalıştı |
| Yaklaş → çalış → uzaklaş | 23 işin her birinde ilk temas karesi, oyun sonucu ve ayrılma | A · 23 işin hepsi doruğa ulaştı ve bitti |
| Al → incele → taşı → bırak veya fırlat | İki avuçta yük, gövdeyle kesişme ve bırakma hızı | B · al, taşı, bırak görüldü. Fırlatma izlenmedi |
| Alışveriş ve çantadan tüketim | Raf, avuç, ağız, son yudum veya ısırık ve envanter farkı | A · 24 ürün ve 4 tüketim görüldü |
| Esc, yeni eylem ve devre dışı kalma | Kilit açılması, geçici nesne temizliği, sonuç sayısı | B · animdaily `cut`: iptal, korna, konuşma, çarpma, yumruk, yağmur, gizlenme ve uzaklık 5 işte denendi |
| Spor ve dalış | Temasın top veya su olayına zaman farkı, sağ ve sol taraf | B · animsport temas anında elin veya ayağın topa uzaklığını yazar. Servis, smaç ve futbol şutu hâlâ açık |
| Kalabalık NPC sahnesi | Çocuk, yetişkin ve yaşlı oranları, yinelenen jestlerin fazı, LOD geçişi | A · 28 kişi, 22–24 farklı bekleme anı, 16–17 farklı tempo |

Her satırda normal hız, yavaş çekim ve gerçek kamera kaydını aynı eylem başlangıcıyla eşleştir. Yakın çekimde ön, arka, iki yan ve üstten bak. Hazırlık, temas, geri dönüş ve döngü sınırını ayır. Önceki ve yeni sürümde karakter, hedef, kamera ve hız aynı kalmalı.

## Projedeki test girişleri

`Scripts/Editor/PoseLabCapture.cs` için CaptureBatch yordamı prayer, bicycle, motorcycle, roll, football, basketball, volleyball ve misc kümelerini tanıyor. `PoseLabSportsPoseTest.RunBatch` ve `PoseLabMocapPlayTest.RunBatch` spor ile klip yollarını ayrıca sınayabilir. Tek karelik poz çıktısı ayak kaymasını veya bir işin zamanlamasını tek başına doğrulamaz.

## Unity 6000.4.4f1 kontrol sonuçları

- PoseLabCapture grips ile 8 FBX üzerinde sentetik iki el hedefleri geçti. En yüksek raporlanan hata 0,000001 m. Oyun eşyasının gerçek şekli, elin içinden geçmesi veya parmak kapanması bu ölçüme dahil değil.
- PoseLabSportsPoseTest ile 15 spor eylemi, 5 faz, 2 kamera. Özel pozların kamera çiziminde sıfırlanması giderildi. Kamera sonrası kalça kontrolü tümünde, sıçrama ve el yüksekliği kontrolü yalnızca BasketballJumpShot için çalışıyor. Gerçek maçta topla temas doğrulanmadı.
- Aynı Play Mode testinde -poseLabKinds jobs ile Emre üzerinde Sweep, Hammer, Carry ve Phone oynatıldı. Animasyonun %12–95 bölümünde avuç orta noktası ve hedef mesafesi 2,5 cm sınırının altında. Süpürge ilk turda 7,11 cm hata verdi. Sap ve tutuş düzeltmesi sonrası dört işin her birinde en büyük mesafe dört ondalık basamakta 0,0000 m. İş bitiminde dört nesnenin de devre dışı kaldığı doğrulandı. Çekiç başının yüzeye teması ölçülmedi. Süpürge düz zemin için ayarlı.

## Animasyon botları

`Scripts/Editor/GridroamBotPlaytest.Anim.cs` içindeki kipler gerçek oyunu açar, kare şeritleri ve ölçüm yazar. `-animFilter A,B` ile daraltılır.

| Kip | Ne denetler |
|---|---|
| animactions | 23 oyuncu işi |
| animshop | 24 ürün taşıma, 4 tüketim |
| animjobs | 5 esnaf işi × 7 gövde |
| animprops | Aletler, 6 silah, şarjör değiştirme, bomba atışı, direksiyon, bisiklet, motosiklet, raket |
| animreal | Sahnedeki gerçek araç, çiftlik, servis ve taşınabilir nesne |
| animloco | Ayak kayması, oyuncu ve 7 gövde |
| animslope | Eğim ve basamakta ayak ile zemin arası |
| animstates | 36 duruş ve spor hareketi, kare başına el ve kalça hızı |
| animcrowd | 28 kişilik kalabalık, çeşitlilik ve süre |
| animdaily | NPC telefonu, fotoğraf, bank, kesilmeler (`cut`), zeminde süpürme (`ground`), belediye süpürgecisi ve vardiya işçisi (`municipal`) |
| animsport | Oyuncu inişi, basketbol, futbol ve voleybolda topla temas (`landing`, `basketball`, `football`, `volleyball`) |

Test sahnesinde yalnızca kamera çekim yaparken güncellenen gövde sahte sıçrama gösterir. Yeni kip yazarken `AnimatorCullingMode.AlwaysAnimate` kullan. İlk kaydın ilk karesindeki T-pozu da açılıştan gelir, oyun hatası değildir.

## Koşular (2027-01-01, Unity 6000.4.4f1, editör)

- Son kodla: EditMode 192/192, transport ve raf silme (`animjobs`, 7 gövde) temiz.
- Son düzeltmeden (rafa yaklaşma) hemen önceki kodla temiz: animjobs, animdaily (bench, cut, photo, ground), animloco (Elif, Kaan, Ayla), animsport, animstates, animcrowd.
- animdaily içindeki "BUG: bench found" bir hata değil, koltuğu yoldan geçen biri almış.
- El katmanı 28 kişide kare başına 0,20 ms (editör).
- Android 1.8.0 (21) paketi emülatörde açıldı, sokakta yüründü. Gerçek telefonda denenmedi.

## Son koşular (2026-12-22, Unity 6000.4.4f1, editör)

- EditMode: 112/112, son kodla.
- Son kodla hata satırı vermeyenler: fullsweep, swimshoot, animprops ve animstates (son değişen pozlarla sınırlı).
- Tekme ve bomba hareketi eklenmeden hemen önceki kodla temiz: animactions, animshop, animloco, animjobs, fishing, divelife, transport, agro, streetsports, basketball.
- Daha önceki kodla temiz: farm, autobusiness, racquet, divelake, vehiclecare. Sonrasında oyuncu kapsülü, selam, tekme ve bomba değişti.
- farmstaff bir kez traktör uyarısı verdi, tekrarında geçti.
- volleyball (yan değişim oranı, ralli uzunluğu) ve football (taç ve korner çıkmaması) uyarı veriyor. Aynı uyarılar değişiklik öncesi `HEAD` kodunda da çıktı, maç rastlantısına bağlı.
- basketball serbest atış uyarısı iki koşuda çıktı, sonraki iki koşuda çıkmadı.
- perfaudit uyarısı için [performans notuna](CHARACTER_ANIMATION_PERFORMANCE.md) bak.
