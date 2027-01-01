# GRIDROAM: Sanat Çalışması Devam Notu

Durum: 2027-01-01. Değişiklikler çalışma klasöründe, **commit edilmedi, push edilmedi**. Dal `master`, origin'den 1 commit ileride; push için kullanıcının onayı gerekiyor.

## Kalan işler (öncelik sırasıyla)
1. **Telefon ölçümü ve APK.** Hiç APK alınmadı. Shader ayıklama yalnızca APK'da görünür (bkz. 1.6.1 hatası); `Ground.shader` ve `WorldKit.shader` değişti. 60 FPS hedefi cihazda ölçülmedi. Apartmanların LOD0 üçgeni yaklaşık %32-60 arttı, LOD1/2 neredeyse aynı.
2. **Bakkal içi** boş: raf, ürün, kasa, duvar dolusu gerekiyor (`Interior_MarketShelf` var).
3. **Bakılmamış aileler:** hastane, pazar, AVM içi, ev içleri, hayvanlar, elde taşınan eşyalar, marina, oyun parkı, sokak olayları. Önce görüntü al, sonra puan ver.
4. **Boş çimenlikler:** mahalle arası geniş alanlarda çalı, patika, çöp kutusu, elektrik kutusu az.
5. **Kalan primitifler:** AVM iç süsleri, göl halat şamandıraları, masa tenisi, yarış başlangıç ışıkları. Liste: denetim aracının "Visual primitive" satırları.
6. Kaynak kodu oyundaki dosyadan farklı 10 model (liste `GRIDROAM_MODEL_QUALITY_TRACKER.md` sonunda): hangisinin kalacağına karar ver, sonra kaynağı eşitle.
7. Eksik LOD ve çok malzemeli modeller (denetimde "MobileRisk").

## Bu işin dışında bulunan sorunlar
- `MX_Child_Ela/Kerem/Nil_Body2.mat`: üç çocukta toplam 6 eksik doku.
- `flood_lights_1k.fbx`: kablo ağlarında normal yok.
- Görünmeden durduran kalan yerler: Kız Kulesi gövdesi, Mission03 ve Mission04 arabaları, Paşaköy yelkenlileri, karaya oturmuş gemi, Aydos Kalesi güneydoğu kulesi.

## Nasıl çalışılır
- Model: `scripts/blender/worldkit/` içine yaz, sonra
  `/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python scripts/blender/worldkit/export.py -- ModelAdi`
  Ad ön ektir. Listeyi dar tut; toplu çalıştırma silinmiş modelleri geri getirir ve 10 farklı modeli değiştirir.
- Test kopyası: `./scripts/bot/sync_copy.sh GridroamBotTest`, sonra `./scripts/bot/run_bot.sh GridroamBotTest <etiket> 600 artaudit -artTag <etiket> -artInventory 0 -artOnly "09_zubeyde" -artNear "ad:NesneAdi:açı:uzaklık:yükseklik"`
- Görev başlamadan gizli duran nesneyi görmek için: `-artShow MissionProp_`. Renderer listesi: `-artFind Ad`. Denetim: `-artQuality 1`.
- Model ya da çarpışma değişince `unseen` (`-part 0` ve `-part 1`, iki kopyada aynı anda) ve `solid` çalıştır. EditMode testleri: `run_bot.sh <kopya> <etiket> 600 editmode`.
- Kit modeli bulunamazsa konsola `[WorldKit] model not found` yazılır. Dosya sağlamsa kopyanın `Library` önbelleği bozuktur; modeli yeniden dışa aktarmak düzeltir (kamelya böyleydi).

## Dokunma
Başka oturumun dosyaları: `NpcDailyMind`, `TownPedestrian`, `MixamoNpcSkin`, `GridroamBotPlaytest.Anim`, `SimulationHost*`, `Agro/*`, `Automotive/*`, `Parking/*`, `DiveReef`, `MainMenuController`, `OpenWorldDispatchJobs`. Kullanıcının dosyaları: `Assets/_Recovery`, `FleetReview`.

## Yeni oturuma yapıştırılacak metin
```
GRIDROAM sanat çalışmasına devam et. Önce GRIDROAM_ART_NEXT_SESSION.md, GRIDROAM_MASTER_ART_DIRECTION.md,
GRIDROAM_MATERIAL_STANDARDS.md ve GRIDROAM_GLOBAL_ASSET_AUDIT.md dosyalarını oku. Kodu sen yaz, Gemini'ye verme.
"Kalan işler" listesini sırayla yap: önce APK alıp telefonda yeni shader'ların göründüğünü ve FPS'i doğrula,
sonra bakkal içini doldur, sonra bakılmamış aileleri oyun içi görüntüyle puanlayıp 65 altındakileri yeniden modelle.
Her modelden sonra unseen, solid ve EditMode testlerini çalıştır, öncesi/sonrası görüntü al, takip dosyasını güncelle.
NPC ve trafik sayısını, çözünürlüğü, görevleri, kayıt sistemini ve başka oturumun dosyalarını değiştirme.
Push etme; commit için bana sor.
```
