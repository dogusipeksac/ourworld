# GRIDROAM NPC animasyonları · Claude devam promptu

GRIDROAM Unity 6000.4.4f1 projesinde karakter animasyonlarını iyileştirmeye devam et. Önce AGENTS.md talimatlarını uygula, yapısal araştırma için codebase-memory kullan. Çalışma ağacını ve hedef dosyaların diff’ini incele. Başka bir çalışma dünya modellerini, çeşmeyi ve materyalleri düzenliyor. Onlara dokunma. Mevcut değişiklikleri geri alma.

## Devraldığın durum

[Animasyon envanteri](CHARACTER_ANIMATION_INVENTORY.md), [ilerleme](CHARACTER_ANIMATION_TRACKER.md), [temas testleri](CHARACTER_INTERACTION_QA.md) ve [tutuş denetimini](CHARACTER_GRIP_POINT_AUDIT.md) oku. Eski belgelerdeki performans ve kalite sonuçlarını yeni sürümde tekrar ölç. OPUS_ANIMATION_HANDOFF.md içindeki bazı maddeler sonradan tamamlandı. Güncel kodda çekiç ve raf yüzeyi araması mevcut.

Assets/GRIDROAM içinde 12 adet @ isimli FBX kaynağı ve sıfır bağımsız .anim dosyası bulundu. Dosya adları klip sayısını kanıtlamaz. Günlük hareketler C# ile üretiliyor. Bu turda FBX, rig veya Animator Controller değiştirilmedi.

| Hareket | Güncel uygulama | Kontrol edilecek nokta |
|---|---|---|
| Telefon, ayakta ve oturarak | NpcDailyMind.SamplePhone ve PosePhone. Sağ el belden veya dizden ekrana yay çiziyor. | Avuç, cep, diz ve ekran yönü. Oyuncu banka yaklaştığında ani kaybolma. |
| Fotoğraf | Aynı yardımcılar. Sol el sonradan destek veriyor. Telefon eğimi kadraj hedefine göre ayarlanıyor. | Sol elin ekranı kapatması, el bileği, yüksek hedef, dönüş tamamlanmadan poz alma. |
| Süpürme | TownPedestrian.SampleSweep. 1,84 saniyelik döngünün yüzde 61’inde temas, dönüşte fırça kalkışı. | Düz zeminde ve eğimde iki el ile sap, fırça ile zemin, kaldırım kenarları. |
| Paket | TownPedestrian.ApplyWorkPose. Belden kaldırma, gövdeye yaklaştırma, hafif çömelme ve indirme. | Başlangıç ve bitişte kutunun havada kalması, dirsekler ve gövde kesişmesi. |
| Yüzey silme | Aynı yordamda Arrange. Ardışık geçişlerde bezin izi kayıyor. | Raf kenarında taşma, avuç ve bez teması. |

TownPedestrian.UpdateDailyActivity artık iş hareketlerine uzaktaki NPC’ler için de doğru zaman adımını geçiriyor. Çekiçte de bunu doğrula. NpcDailyMind.cs ve TownPedestrian.cs, Assets/GRIDROAM/Scripts/World altında.

[60 Hz hareket örnekleri](Docs/character-animation/npc-motion-samples.csv) dosyasında 944 satır var. İlk üç hareket dört saniyelik örneklerdir. Değerler birim karakter ölçeğinde yerel hedeflerdir. Süpürgede yatay ofset orta konuma göre, kalkış mesafesi zemin temasına göredir. Bunlar son IK uygulanmış kemik ölçümleri değildir. C# derlemesi ve 15, 30, 60, 120 Hz düzeylerinde telefon ile süpürge eğrilerinin 12.742 sayısal kontrolü geçti. Yeni sürümde Play Mode görsel kabulü ve cihaz testi açık.

## 2027-01-01 sonunda durum

Beş maddenin testi çalıştı. Sonuçlar ve açık kusurlar [ilerleme belgesinde](CHARACTER_ANIMATION_TRACKER.md). `SampleSweep` artık `World/HandTool.cs` içindeki `SweepLane.Sample`. AGENTS.md projede yok. Telefonda deneme açık.

## Öncelik sırası

1. Mevcut Editor/GridroamBotPlaytest.Anim.cs içindeki animjobs testini Emre, Baris, Kaan, Selim, Elif, Defne ve Ayla için çalıştır. Aynı projede açık Unity oturumu varsa kapatmadan izole proje kopyası kullan. Unity komut satırında -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode animjobs -animOut ile ayrı bir çıktı dizini ver. Görüntü almak için grafik aygıtı açık olsun. Bot kendi kapanışını yönetiyor. Bu test NpcDailyMind fotoğraf ve bank hareketlerini kapsamıyor. Onlar için ayrı, tekrarlanabilir senaryo ekle.
2. Giriş, tutuş, bırakma ve kesilme anlarını önden ve yandan kaydet. Elin gerçek tutuş noktasına mesafesini LateUpdate sonrasında ölç. Sabit tutuşta 3 cm üzeri hataları araştır. Korna, yağmur, oyuncu etkileşimi ve görünürlük değişiminde hayalet eşya veya kilitli kol kalmasın. IslandCitizensPopulator içindeki ayrı süpürge ve el hedeflerini de incele.
3. animloco ile 3,8 m/sn koşuda özellikle Elif, Kaan ve Ayla için ayak kaymasını ölç. Adım frekansını gerçek yer değiştirmeye göre ayarla. Dönüş, duruş ve ilk adımda sıçrama olmasın. Yürüyüşü, çocukları, oyuncuyu ve araçlara geçişi geriletme.
4. Sonra zıplama ve iniş, banka oturma ve kalkma, spor sırasında ayak veya el ile topun temas anı üzerinde çalış. Oyun fiziğini ve etkileşim zamanlamasını koru.
5. Sorunları kodda düzelt, testleri tekrarla ve önce/sonra görüntülerini aynı açılarda karşılaştır. Değişen dosyaları, ölçümleri, kalan kusurları ve cihazda denenmeyenleri açıkça raporla. Eski kalite notlarını otomatik olarak yeni sürüme taşıma.
