# Karakter animasyonlarında mobil performans

**Cihaz ölçümü bekleniyor.** Hedef orta ve üst segmentte 60 FPS (16,67 ms), düşük segmentte 30 FPS (33,33 ms). Bu süreler bütün kareyi kapsar.

## Editörde ölçülenler (telefon sonucu değildir)

| Ölçüm | Değer |
|---|---|
| El tutuş katmanı, 28 kişi, 14'ü çalışıyor | kare başına yaklaşık 0,18 ms, en kötü 0,24 ms |
| Aynı sahne, kimse nesne tutmuyor | 0,015 ms |
| Kalabalıkta bellek ayırma farkı | ölçüm gürültüsü içinde (editör tabanı 42–48 KB/kare) |
| Boşta oyuncu döngüsü | 0,47 KB/kare, animasyon kodundan gelen yok |

- El katmanı kameradan 18 birimden uzakta çalışmaz. Uzak NPC'de animatör ve poz aktarımı kapanır (düşük kalitede 34, diğerlerinde 44 birim).
- `perfaudit` botu 2 KB sınırını aşan fark bildiriyor. Bu koşuda boşta taban alışılmadık düşüktü (32,8 KB). Mutlak değer 49–53 KB, eski raporlarda 53–57 KB.
- 60 ve 30 FPS hedefleri doğrulanmadı.

## Mevcut çalışma düzeni

`Scripts/Player/ProceduralHumanoid.cs` içindeki PoseTickIntervalForDistance prosedürel iskeletin güncelleme sıklığını belirliyor. Oyuncu, AlwaysFullRatePose ve ana kamera bulunmayan durumlar tam hız yolunu kullanıyor.

| NPC kamera uzaklığı | Poz aralığı | 60 FPS sırasında yaklaşık örnek/s |
|---|---|---|
| 30 birimin altı | Her kare | 60 |
| 30 dahil, 70 hariç | İki karede bir | 30 |
| 70 ve üstü | Dört karede bir | 15 |

Bunlar kaynak kodundan hesaplanan hızlar. Mixamo görünümüyle prosedürel aktarım ve bakış gerektirmeyen bazı NPC’lerde yalnızca zamanlayıcılar ve bakış güncellenir. Tam poz yolunda atlanan süre birikir, sonraki TickPose çağrısında süre 0,25 saniyeyle sınırlanır. Bu düzen tek başına görünmeyen karakterlerin tüm Animator, skinning ve yapay zekâ işlerini durdurmaz.

## Karşılaştırma

Aynı cihaz, grafik ayarı, rota ve NPC sayısını koru. Isınma sonrası kalabalık bir bölgede yürüyüş ve koşuyu, arka arkaya nesne alıp bırakmayı, araç kullanımını ve kamera uzaklığı değişimini tekrarla. Eşiklerin iki yanında titreşim ve yük sıçraması ara. Görev sürelerini aynı eylemin tam hızdaki örneğiyle karşılaştır.

| Ölçüm | Android önce / sonra | iOS önce / sonra |
|---|---|---|
| FPS, en düşük %1 ve kare süresi | Bekliyor | Bekliyor |
| CPU ana iş parçacığı, Animator, IK, fizik | Bekliyor | Bekliyor |
| GPU ve skinning | Bekliyor | Bekliyor |
| GC Alloc, yükleme ve temastaki tahsisler | Bekliyor | Bekliyor |
| RAM ve klip belleği | Bekliyor | Bekliyor |
| Uzun oturumda termal sınırlama ve pil | Bekliyor | Bekliyor |

Unity Profiler zaman çizelgesinde sürekli hareket maliyetiyle bir nesne ilk oluşturulduğunda yapılan mesh, materyal ve GameObject maliyetini ayır. Kayıt başına cihaz modeli, sürüm, sahne, görünür NPC sayısı, test süresi ve ölçüm aracını belirt.

## Özel hareket sırasında Animator

MixamoPoseRetargeter poz aktarımı sırasında kameranın kemikleri bekleme pozuna döndürmesini önlemek için geçici olarak AlwaysAnimate kullanır. Geçiş bittiğinde veya bileşen kapatıldığında önceki ayar geri yüklenir. Uzak NPC kapatma sistemi korunuyor. Kamera arkasında aynı anda çalışan NPC'lerle CPU maliyetini cihazda ölç. İş nesneleri ilk kullanımda üretilip aynı kişi için tekrar kullanılır.
