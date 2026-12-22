# Animasyon ilerlemesi

**Kaynak taraması** tamamlanan başlıklarda dosya adları ve giriş noktaları belirlendi. **Açık** satırları görsel kabul bekliyor. Uygulama ve test sonuçları yalnızca kanıtlanan kapsam için geçerli. S, A, B, C ve D notları aynı açıdaki kayıtlar incelendikten sonra verilebilir.

- [Karakter modeli, klip, vatandaş türü, davranış, spor ve tüketim kayıtları](CHARACTER_ANIMATION_INVENTORY.md)
- [Her iş, araç ve taşınabilir nesnenin durumu](CHARACTER_GRIP_POINT_AUDIT.md)
- [Geçiş ve oyun testi](CHARACTER_INTERACTION_QA.md)
- [Mobil ölçüm durumu](CHARACTER_ANIMATION_PERFORMANCE.md)

Notlar: **S** kusursuz, **A** görüntü ve ölçümle iyi, **B** iyi ama bilinen bir sınırı var, **C** çalışıyor, yakın plan görülmedi, **D** bozuk. "Görüldü" yalnızca aşağıda yazan koşullar için geçerlidir. Hiçbir satıra S verilmedi, çünkü gerçek telefonda bakılmadı.

## Önce ve sonra

| Ölçüm | Önce | Sonra |
|---|---|---|
| Oyuncu ayak kayması, 1,1 m/sn yürüyüş | %82 | %6 |
| Oyuncu, 2,25 m/sn yürüyüş | %26 | %8 |
| Oyuncu, 4,25 m/sn koşu | %15 | %12 |
| Oyuncu, çömelerek yürüyüş | %39 | %10 |
| NPC, 0,8 m/sn yürüyüş | %92 | %7–10 |
| Ayakta duran oyuncunun parmak ucu kemiği, yandan eğimde ve basamakta | zeminden 67 mm yukarıda | 15 mm (taban kalınlığı) |
| Bisiklet ve motosiklette elin gidona uzaklığı | 60–84 mm | 0–1 mm |
| Silahların baktığı yön (arena, botlar, poligon) | geriye | ileriye |
| Üçüncü yumruk vuruşu (tekme) | görünen gövde yumruk atıyordu | tekme atıyor |
| Arena botunun bomba atışı | kol hareketi yok | sol el savurup silaha dönüyor |
| Selam | yarım saniyelik klip, oyuncuda hiç yok | 1,5 sn akıcı hareket, oyuncu dahil |

Kayma yüzdesi, basılı ayağın kat ettiği yolun gövdenin yoluna oranıdır. NPC değerleri 7 gövdede 2,75 m/sn hıza kadar %5–15. 3,8 m/sn koşuda: Emre %9, Baris %14, Kaan %20, Selim %9, Elif %22, Defne %11, Ayla %18. En zayıf nokta bu hızlı koşu.

## Hareket ve etkileşim girişleri

Aşırı yüklenmiş yordamlar tek isim altında gruplandı. Bunlar ayrı animasyon klipleri olarak sayılmamalı.

| Giriş | Scripts/Player | Görsel kabul |
|---|---|---|
| SetDiving | ProceduralHumanoid.Diving.cs | B · poz görüldü |
| SetWeaponGripWorldPose | ProceduralHumanoid.MixamoBridge.cs | A |
| SetCycling | ProceduralHumanoid.VehiclesAndPoses.cs | A |
| SetMotorcyclePose | ProceduralHumanoid.VehiclesAndPoses.cs | A |
| SetTennisRacket | ProceduralHumanoid.VehiclesAndPoses.cs | B |
| SetTennisLeftHand | ProceduralHumanoid.VehiclesAndPoses.cs | C |
| PlayTennisSwing | ProceduralHumanoid.VehiclesAndPoses.cs | C · tenis botu çalıştı |
| ClearTennisSwing | ProceduralHumanoid.VehiclesAndPoses.cs | C |
| SetShelfReach | ProceduralHumanoid.VehiclesAndPoses.cs | A |
| SetConsumePose | ProceduralHumanoid.VehiclesAndPoses.cs | A |
| SetAutoRandomWave | ProceduralHumanoid.cs | A |
| SetLocomotion | ProceduralHumanoid.cs | A |
| SetLookAtPoint | ProceduralHumanoid.cs | C · değişmedi |
| PlayWave | ProceduralHumanoid.cs | A |
| SetTalking | ProceduralHumanoid.cs | A |
| PlayPunch | ProceduralHumanoid.cs | A |
| PlayCombatMove | ProceduralHumanoid.cs | A · yumruk ve tekme görüldü |
| PlaySportAnim | ProceduralHumanoid.cs | B |
| PlayHitReact | ProceduralHumanoid.cs | A |
| PlayKnockdown | ProceduralHumanoid.cs | A |
| PlayVault | ProceduralHumanoid.cs | B · engelsiz görüldü |
| SetCrouch | ProceduralHumanoid.cs | A |
| SetSprintSlide | ProceduralHumanoid.cs | B |
| PlayDodgeRoll | ProceduralHumanoid.cs | B |
| PlayLanding | ProceduralHumanoid.cs | C · NPC gövdesinde görünür etkisi yok |
| SetSwimming | ProceduralHumanoid.cs | B |
| SetPrayerPose | ProceduralHumanoid.cs | A |
| SetLyingDown | ProceduralHumanoid.cs | B · yataksız görüldü |
| PlayStartled | ProceduralHumanoid.cs | A |
| SetSitting | ProceduralHumanoid.cs | B · koltuksuz görüldü |
| SetSittingPose | ProceduralHumanoid.cs | B |
| SetSteeringAngle | ProceduralHumanoid.cs | A |
| SetDrivingDynamics | ProceduralHumanoid.cs | C |
| SetSteeringWheel | ProceduralHumanoid.cs | A |
| SetSeatContact | ProceduralHumanoid.cs | C |
| BeginSeatTransition | ProceduralHumanoid.cs | B · biniş ve iniş görüldü |
| PlaySeatedCheer | ProceduralHumanoid.cs | B |
| PlayDoorReach | ProceduralHumanoid.cs | A |
| PlayCarryThrowFollowThrough | ProceduralHumanoid.cs | C · fırlatma izlenmedi |
| SetWeaponAimPose | ProceduralHumanoid.cs | A |
| SetDualHandAction | ProceduralHumanoid.cs | A |
| SetKneel | ProceduralHumanoid.cs | A |

## Açık kalanlar

- Gerçek telefonda ölçüm ve bakış yapılmadı.
- Zıpkın, lift, yük fırlatma ve sporda topla temas anı yakın planda izlenmedi.
- Ceket ve kapüşonlu dirsekleri 100 dereceden sonra köşeli. Modelde dirsekte yeterli nokta yok, ağırlık düzeltmesi denendi, daha kötü oldu, geri alındı.
- Keskin nişancı tüfeğinin çatal ayağı gövdeden kopuk (model kusuru).
- 14 derecelik yokuş yukarı duruşta öndeki ayakkabının burnu zemine en çok 3 cm giriyor.

## Oturum devri

[Opus devir notu ve Unity test sonuçları](OPUS_ANIMATION_HANDOFF.md). Sekiz avatarın sentetik avuç testi geçti. BasketballJumpShot kamera sırasında sıfırlanıyordu. Düzeltme sonrasında 15 sporun Play Mode testi geçti. Gerçek maç doğrulaması açık.

İkinci oturum son kontrolü geçti. TownPedestrian için dört işin avuç mesafesi ve nesne gizleme testi tamam. Sırada diğer avatarlar, gerçek yüzeyler, mağaza, taşıma ve görev geçişleri var. [Ölçüm kapsamı](CHARACTER_INTERACTION_QA.md).
