# GRIDROAM karakter ve animasyon envanteri

Kapsam, `Assets/GRIDROAM` altındaki karakter kaynakları, denetleyiciler ve çalışma anında poz üreten C# bileşenleri. Bir FBX dosyası bir kaynak kaydıdır. İçindeki take sayısı, rig geçerliliği veya sahnede hangi örneğin kullanıldığı dosya adından çıkarılamaz. Bu tablo dinamik NPC örneklerini tek tek saymaz.

[İlerleme](CHARACTER_ANIMATION_TRACKER.md) · [El ve nesne denetimi](CHARACTER_GRIP_POINT_AUDIT.md) · [Testler](CHARACTER_INTERACTION_QA.md) · [Mobil ölçümler](CHARACTER_ANIMATION_PERFORMANCE.md)

Notlar: **S** kusursuz, **A** görüntü ve ölçümle iyi, **B** iyi ama bilinen bir sınırı var, **C** çalışıyor, yakın plan görülmedi, **D** bozuk. "Görüldü" yalnızca aşağıda yazan koşullar için geçerlidir. Hiçbir satıra S verilmedi, çünkü gerçek telefonda bakılmadı.

Örnek görüntüler: [Docs/character-animation/](Docs/character-animation/)

## Karakter modelleri

| Kaynak | Durum |
|---|---|
| Art/Mixamo/NPC/Ayla/Ayla.fbx | B · yürüyüş, işler ve duruşlar görüldü. 3,8 m/sn koşuda ayak kayması %18 |
| Art/Mixamo/NPC/Baris/Baris.fbx | A · yürüyüş, işler ve duruşlar görüldü |
| Art/Mixamo/NPC/Defne/Defne.fbx | B · görüldü. 100 dereceden fazla bükülen dirsekte kol kumaşı köşeli |
| Art/Mixamo/NPC/Elif/Elif.fbx | B · görüldü, silah ve alet tutuşları dahil. 3,8 m/sn koşuda ayak kayması %22 |
| Art/Mixamo/NPC/Emre/Emre.fbx | B · görüldü, silah ve alet tutuşları dahil. Ceket dirseği köşeli |
| Art/Mixamo/NPC/Kaan/Kaan.fbx | B · görüldü. Dirsek kumaşı hafif köşeli. 3,8 m/sn koşuda ayak kayması %20 |
| Art/Mixamo/NPC/Selim/Selim.fbx | B · görüldü. Ceket dirseği köşeli |
| Art/Mixamo/Remy.fbx | A · oyuncu. 23 iş, 24 ürün, 4 tüketim, eğim ve basamak görüldü |
| Resources/OurWorldCharacters/Character_BossKuzgun.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_CasualFemale.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_CasualMale.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_Child.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_ElderFemale.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_ElderMale.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_Shopkeeper.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_SportyYouth.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |
| Resources/OurWorldCharacters/Character_Worker.fbx | Eski Blender modeli · yedek ya da gizli iskelet, ekranda görünen insan değil. Not verilmedi |

## Animasyon kaynakları

| Kaynak | Durum |
|---|---|
| Art/Mixamo/NPC/Anims/Npc@HitReaction.fbx | A · geçiş en hızlı anda 5,4 m/sn, sıçrama yok |
| Art/Mixamo/NPC/Anims/Npc@SittingIdle.fbx | C · oturma prosedürel yoldan görüldü, klip ayrıca izlenmedi |
| Art/Mixamo/NPC/Anims/Npc@Talking.fbx | A · en hızlı el 1,3 m/sn |
| Art/Mixamo/NPC/Anims/Npc@Terrified.fbx | A · irkilme görüldü |
| Art/Mixamo/NPC/Anims/Npc@Waving.fbx | D · 16 karelik parça. Artık kullanılmıyor, yerine 1,5 sn prosedürel selam (A) var |
| Art/Mixamo/Remy@CrouchedWalking.fbx | A · ayak kayması %39 → %10 |
| Art/Mixamo/Remy@DiveRoll.fbx | Kullanılmıyor · takla prosedürel (B) |
| Art/Mixamo/Remy@Idle.fbx | A · kişi başına farklı tempo ve başlangıç anı |
| Art/Mixamo/Remy@Jump.fbx | C · oyun botlarında çalıştı, yakın plan izlenmedi |
| Art/Mixamo/Remy@Punching.fbx | A · en hızlı yumruk 5,8 m/sn |
| Art/Mixamo/Remy@Running.fbx | B · ayak kayması %15 → %12 (oyuncu), NPC %9–22 |
| Art/Mixamo/Remy@Walking.fbx | A · ayak kayması %82 → %6 (1,1 m/sn), %26 → %8 (2,25 m/sn) |

## Pozun oluşumu

- `Art/Mixamo/Mixamo_Deniz_Controller.controller` içindeki LocomotionBlend, Speed değerini 0 / 0,5 / 1 eşiklerinde yorumluyor. NPC tarafındaki `NPC/Mixamo_NPC_Controller.controller` içinde NpcLocomotion eşikleri 0 / 1,35 / 3,8. Aynı sayısal girdiyi iki tarafta eşdeğer varsaymak kayma testini yanıltır.
- `Scripts/Player/ProceduralHumanoid.cs` içinde TickPose, bisiklet ve oturma için ayrı dallar kullanıyor. Ayakta taban hareketini boşta duruş, aktivite, spor ve taşıma izliyor. Kemik dönüşümleri ile ayak basışından sonra el IK çalışıyor.
- `ProceduralHumanoid.MixamoBridge.cs`, `MixamoNpcSkin.cs` ve `MixamoPoseRetargeter.cs` ile görünür iskeleti ayrıca kontrol et. Bir hedefin prosedürel önkola oturması görünen avuçta doğru konumu garanti etmez. `MixamoActionClipLibrary` spor eylemlerini ve DodgeRoll hareketini anahtarla arıyor. Anahtar bulunmadığında prosedürel yol test edilmeli.
- `PlayerActionAnimator` ev, çiftlik ve iş için 23 ayrı Run yordamına dağıtım yapıyor. `PlayerConsumeAnimator` mağaza ile çanta akışlarını ayrı yönetiyor. Her eylemin nesnesi ve kontrol noktası el denetiminde listelendi.

## CitizenArchetype · Scripts/World/IslandCitizensPopulator.cs

| Kaynak | Durum |
|---|---|
| ChildPlay | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| ChildWithParent | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| Mother | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| Father | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| ElderMan | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| ElderWoman | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| Student | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| Sweeper | A · işi 7 gövdede görüldü |
| Courier | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| Zabita | B · aynı 7 gövde ve aynı hareket yolu. Kalabalık sahnede görüldü, tür tür ayrı izlenmedi |
| Worker | A · işi 7 gövdede görüldü |

## CitizenBrainState · Scripts/World/TownPedestrian.cs

| Kaynak | Durum |
|---|---|
| Patrol | A · 0,8–3,8 m/sn ölçüldü |
| BenchBreak | B · oturma pozu görüldü, bankla birlikte izlenmedi |
| ChattingWithNeighbor | A · konuşma pozu görüldü |
| WatchingInterest | C · bakış kodu değişmedi |
| RainHurry | B · koşu yolu aynı |
| ConfrontPlayer | B · yumruk ve konuşma pozu görüldü |
| Fleeing | B · irkilme ve koşu görüldü |
| KnockedDown | A · düşme ve kalkma görüldü |
| FollowingPlayer | B · yürüyüş yolu aynı |
| SeekingRainShelter | B · yürüyüş yolu aynı |
| DailyActivity | A · beş iş 7 gövdede görüldü |
| HelpingVictim | C · ayrıca izlenmedi |

## CitizenWorkPose · Scripts/World/TownPedestrian.cs

| Kaynak | Durum |
|---|---|
| Phone | A · 7 gövde |
| Sweep | A · 7 gövde, el ile sap arası en çok 5 mm |
| Hammer | A · 7 gövde, çivi ve duvarla |
| Carry | A · 7 gövde, kutunun iki yanı |
| Arrange | A · 7 gövde, gerçek raf yüksekliğinde |

## SportAnimKind · Scripts/Player/ProceduralHumanoid.cs

| Kaynak | Durum |
|---|---|
| SoccerKick | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| SoccerSteal | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| BasketballJumpShot | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| BasketballPass | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| VolleyballBump | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| VolleyballSpike | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| VictoryJump | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| SoccerSlideTackle | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| SoccerFeint | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| GoalkeeperDive | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| VolleyballBlock | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| VolleyballDiveSave | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| VolleyballTip | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| SwimDiveStart | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |
| SwimFlipTurn | B · duruş görüldü, maç botu çalıştı. Topla temas anı yakından ölçülmedi |

## ConsumeAnimKind · Scripts/Player/PlayerConsumeAnimator.cs

| Kaynak | Durum |
|---|---|
| DrinkWater | A · elde, ağıza götürme ve bitiş görüldü |
| DrinkHotCup | A · elde, ağıza götürme ve bitiş görüldü |
| EatFood | A · elde, ağıza götürme ve bitiş görüldü |
| EatIceCream | A · elde, ağıza götürme ve bitiş görüldü |
