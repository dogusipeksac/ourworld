# GRIDROAM – Dünya model envanteri

> Bu dosya `scripts/blender/worldkit/world_docs.py` ile üretilir. Elle değiştirme; veriyi ya da betiği değiştir.

- Toplam benzersiz model: **634** (462 WorldKit, 31 Fleet 3-LOD taşıt/deniz filosu, 135 korunan, 6 yerini WorldKit modeline bırakan eski dosya)
- Başlangıç ölçümü (editör): 23.101 görünür/görünmez renderer, 1.580 benzersiz mesh. Bunların 1.023 tanesi dosyası olmayan, kodla kurulan mesh; 14 bin kadar renderer Unity küpü, silindiri ya da küresiydi.
- Hedef platformlar: Android ve iOS (URP, 4 kalite profili: `Low` / `Medium` / `High` / `Ultra`). Kamera: üçüncü şahıs, oyuncunun 4–6 m arkasında; binalar 10–120 m, sokak eşyası 2–40 m arasından görülür.
- Seviye: **S** referans, **A** hedef düzey, **B** belirgin iyileştirme ister, **C** ciddi yeniden modelleme ister, **D** yer tutucu.

## Kategoriler

| Kategori | WorldKit modeli | Korunan model |
|---|---:|---:|
| Altyapı | 0 | 10 |
| Araç | 19 | 15 |
| Ağaç ve bitki | 0 | 16 |
| Bina | 95 | 0 |
| Cephe parçası | 0 | 9 |
| Doğa | 4 | 0 |
| Ekipman | 0 | 12 |
| Endüstriyel | 19 | 9 |
| Ev | 15 | 0 |
| Hayvan | 0 | 11 |
| Karakter | 0 | 9 |
| Kaya | 0 | 1 |
| Küçük nesne | 4 | 0 |
| Lunapark | 5 | 0 |
| Sokak mobilyası | 100 | 21 |
| Tabela | 6 | 0 |
| Yol ve zemin | 2 | 0 |
| infrastructure | 1 | 0 |
| Çiftlik | 38 | 0 |
| Özel yapı | 36 | 9 |
| İç mekân | 118 | 13 |

## Korunan modeller

| Model | Kategori | Seviye | Üçgen | Malzeme | Sahnede (en çok) | Yol |
|---|---|:-:|---:|---:|---:|---|
| Car_DeliveryVan | Araç | A | 8714 | 8 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Car_DeliveryVan.fbx` |
| Car_Hatchback | Araç | A | 9802 | 8 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Car_Hatchback.fbx` |
| Car_Pickup | Araç | A | 9370 | 8 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Car_Pickup.fbx` |
| Car_SUV | Araç | A | 9426 | 9 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Car_SUV.fbx` |
| Car_Sedan | Araç | A | 10314 | 8 | 40 | `Assets/GRIDROAM/Art/Models/Blender/Car_Sedan.fbx` |
| Car_SportsCoupe | Araç | A | 9506 | 8 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Car_SportsCoupe.fbx` |
| Car_Wheel | Araç | A | 4272 | 4 | 240 | `Assets/GRIDROAM/Art/Models/Blender/Car_Wheel.fbx` |
| OW_Bicycle | Araç | A | 5404 | 6 | 7 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Bicycle.fbx` |
| OW_CustomerCar | Araç | A | 14954 | 9 | 11 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_CustomerCar.fbx` |
| OW_FarmTractor | Araç | A | 19352 | 7 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_FarmTractor.fbx` |
| OW_Motorcycle | Araç | A | 6364 | 7 | 8 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Motorcycle.fbx` |
| OW_PoliceCruiser | Araç | A | 16078 | 14 | 1 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_PoliceCruiser.fbx` |
| OW_CarRoofRack | Araç | A | 1524 | 4 | 2 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_CarRoofRack.fbx` |
| OW_CarSpoilerSport | Araç | A | 1180 | 2 | 5 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_CarSpoilerSport.fbx` |
| OW_SteeringWheel | Araç | A | 1604 | 4 | 21 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_SteeringWheel.fbx` |
| Character_BossKuzgun | Karakter | A | 21038 | 12 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Character_BossKuzgun.fbx` |
| Character_CasualFemale | Karakter | A | 19568 | 12 | 18 | `Assets/GRIDROAM/Art/Models/Blender/Character_CasualFemale.fbx` |
| Character_CasualMale | Karakter | A | 20722 | 12 | 155 | `Assets/GRIDROAM/Art/Models/Blender/Character_CasualMale.fbx` |
| Character_Child | Karakter | A | 19926 | 11 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Character_Child.fbx` |
| Character_ElderFemale | Karakter | A | 18400 | 12 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Character_ElderFemale.fbx` |
| Character_ElderMale | Karakter | A | 21238 | 12 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Character_ElderMale.fbx` |
| Character_Shopkeeper | Karakter | A | 20466 | 11 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Character_Shopkeeper.fbx` |
| Character_SportyYouth | Karakter | A | 19554 | 12 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Character_SportyYouth.fbx` |
| Character_Worker | Karakter | A | 17476 | 11 | 14 | `Assets/GRIDROAM/Art/Models/Blender/Character_Worker.fbx` |
| OW_Chicken | Hayvan | A | 4320 | 6 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Chicken.fbx` |
| OW_Cow | Hayvan | A | 9940 | 7 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Cow.fbx` |
| OW_FarmGoat | Hayvan | A | 3656 | 5 | 5 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_FarmGoat.fbx` |
| OW_LakeFish | Hayvan | A | 2268 | 3 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_LakeFish.fbx` |
| OW_LakeSwan | Hayvan | A | 2496 | 4 | 4 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_LakeSwan.fbx` |
| OW_Pigeon | Hayvan | A | 2020 | 5 | 30 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Pigeon.fbx` |
| OW_PondDuck | Hayvan | A | 1836 | 6 | 3 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_PondDuck.fbx` |
| OW_Sheep | Hayvan | A | 9484 | 3 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Sheep.fbx` |
| OW_ShepherdDog | Hayvan | A | 7800 | 6 | 1 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_ShepherdDog.fbx` |
| OW_StreetCat | Hayvan | A | 4372 | 6 | 11 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_StreetCat.fbx` |
| OW_StreetDog | Hayvan | A | 7800 | 6 | 8 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_StreetDog.fbx` |
| TR_Cinar | Ağaç ve bitki | S | 3438 | 3 | 92 | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_Cinar.fbx` |
| TR_FistikCami | Ağaç ve bitki | S | 2318 | 3 | 44 | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_FistikCami.fbx` |
| TR_Selvi | Ağaç ve bitki | S | 1822 | 3 | 13 | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_Selvi.fbx` |
| TR_GrassClump | Ağaç ve bitki | S | 6 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_GrassClump.fbx` |
| OW_AydosPineTree | Ağaç ve bitki | A | 1348 | 2 | 54 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_AydosPineTree.fbx` |
| OW_BushCluster | Ağaç ve bitki | A | 1440 | 3 | 16 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_BushCluster.fbx` |
| OW_Crop_Corn | Ağaç ve bitki | A | 958 | 3 | 2 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Crop_Corn.fbx` |
| OW_Crop_Sunflower | Ağaç ve bitki | A | 3244 | 4 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Crop_Sunflower.fbx` |
| OW_Crop_Tomato | Ağaç ve bitki | A | 2416 | 3 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Crop_Tomato.fbx` |
| OW_Crop_Wheat | Ağaç ve bitki | A | 1224 | 2 | 2 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Crop_Wheat.fbx` |
| OW_CypressTree | Ağaç ve bitki | A | 612 | 2 | 19 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_CypressTree.fbx` |
| OW_FloweringShrub | Ağaç ve bitki | A | 2880 | 5 | 10 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_FloweringShrub.fbx` |
| OW_FlowerPlanter | Ağaç ve bitki | A | 1716 | 8 | 24 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_FlowerPlanter.fbx` |
| OW_GrassTuft | Ağaç ve bitki | A | 84 | 1 | 2 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_GrassTuft.fbx` |
| OW_PlaneTree | Ağaç ve bitki | A | 1500 | 3 | 68 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_PlaneTree.fbx` |
| Tree_PlaneTree | Ağaç ve bitki | A | 1420 | 3 | 54 | `Assets/GRIDROAM/Art/Models/Blender/Tree_PlaneTree.fbx` |
| OW_MossyRockCluster | Kaya | A | 2298 | 1 | 7 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_MossyRockCluster.fbx` |
| OW_AydosCastle | Özel yapı | S | 13340 | 5 | 1 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_AydosCastle.fbx` |
| OW_Windmill | Özel yapı | S | 11703 | 7 | 1 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Windmill.fbx` |
| Sultanbeyli_HzOsmanCamii | Özel yapı | S | 18702 | 7 | 1 | `Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_HzOsmanCamii.fbx` |
| Istanbul_BosphorusBridgeTower | Özel yapı | S | 1320 | 4 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Istanbul_BosphorusBridgeTower.fbx` |
| Mosque_InteriorProps | Özel yapı | A | 2860 | 8 | 1 | `Assets/GRIDROAM/Art/Models/Blender/Mosque_InteriorProps.fbx` |
| Mosque_Sadirvan | Özel yapı | A | 3140 | 4 | 1 | `Assets/GRIDROAM/Art/Models/Blender/Mosque_Sadirvan.fbx` |
| OW_IstanbulFountain | Özel yapı | A | 2784 | 7 | 4 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_IstanbulFountain.fbx` |
| OW_M5MetroEntrance | Özel yapı | A | 4312 | 7 | 2 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_M5MetroEntrance.fbx` |
| Town_Fountain | Özel yapı | A | 4142 | 2 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Town_Fountain.fbx` |
| Sultanbeyli_HighVoltagePylon | Altyapı | A | 1532 | 2 | 3 | `Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_HighVoltagePylon.fbx` |
| Sultanbeyli_PowerPole_Steel | Altyapı | A | 728 | 3 | 5 | `Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_PowerPole_Steel.fbx` |
| Sultanbeyli_PowerPole_Wood | Altyapı | A | 172 | 3 | 8 | `Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_PowerPole_Wood.fbx` |
| Sultanbeyli_StreetLamp | Altyapı | A | 376 | 4 | 36 | `Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_StreetLamp.fbx` |
| Street_Lamp | Altyapı | A | 492 | 2 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Street_Lamp.fbx` |
| street_lamp_01_1k | Altyapı | A | 4000 | 3 | kodla | `Assets/GRIDROAM/Art/Models/street_lamp_01/street_lamp_01_1k.fbx` |
| Traffic_Light_Pole | Altyapı | A | 624 | 2 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Traffic_Light_Pole.fbx` |
| OW_StreetUtilityBox | Altyapı | A | 2600 | 1 | 28 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_StreetUtilityBox.fbx` |
| Sultanbeyli_SpeedBumpSign | Altyapı | A | 81 | 4 | 1 | `Assets/GRIDROAM/Art/Models/Blender/Sultanbeyli_SpeedBumpSign.fbx` |
| concrete_road_barrier_1k | Altyapı | A | 3766 | 1 | kodla | `Assets/GRIDROAM/Art/Models/concrete_road_barrier/concrete_road_barrier_1k.fbx` |
| OW_IstanbulLantern | Sokak mobilyası | A | 2110 | 2 | 30 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_IstanbulLantern.fbx` |
| OW_MonoblocChair | Sokak mobilyası | A | 1200 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_MonoblocChair.fbx` |
| OW_ParkBench | Sokak mobilyası | A | 630 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_ParkBench.fbx` |
| OW_PlasticCrate | Sokak mobilyası | A | 1400 | 1 | 81 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_PlasticCrate.fbx` |
| OW_ShopAwning | Sokak mobilyası | A | 1184 | 5 | 33 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_ShopAwning.fbx` |
| OW_SimitCart | Sokak mobilyası | A | 3528 | 6 | 7 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_SimitCart.fbx` |
| OW_TeaGardenSet | Sokak mobilyası | A | 2984 | 8 | 13 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_TeaGardenSet.fbx` |
| OW_TrashBag | Sokak mobilyası | A | 1100 | 1 | 78 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_TrashBag.fbx` |
| Street_TrashCan | Sokak mobilyası | A | 548 | 3 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Street_TrashCan.fbx` |
| Town_Mailbox | Sokak mobilyası | A | 520 | 4 | 5 | `Assets/GRIDROAM/Art/Models/Blender/Town_Mailbox.fbx` |
| Town_ParkBench | Sokak mobilyası | A | 2060 | 3 | 25 | `Assets/GRIDROAM/Art/Models/Blender/Town_ParkBench.fbx` |
| Town_VendingMachine | Sokak mobilyası | A | 1620 | 10 | 6 | `Assets/GRIDROAM/Art/Models/Blender/Town_VendingMachine.fbx` |
| metal_trash_can_1k | Sokak mobilyası | A | 2891 | 2 | kodla | `Assets/GRIDROAM/Art/Models/metal_trash_can/metal_trash_can_1k.fbx` |
| painted_wooden_bench_1k | Sokak mobilyası | A | 630 | 1 | kodla | `Assets/GRIDROAM/Art/Models/painted_wooden_bench/painted_wooden_bench_1k.fbx` |
| fire_hydrant_1k | Sokak mobilyası | A | 4332 | 2 | 1 | `Assets/GRIDROAM/Art/Models/fire_hydrant/fire_hydrant_1k.fbx` |
| old_tyre_1k | Sokak mobilyası | A | 2880 | 1 | kodla | `Assets/GRIDROAM/Art/Models/old_tyre/old_tyre_1k.fbx` |
| wooden_crate_01_1k | Sokak mobilyası | A | 6576 | 1 | 6 | `Assets/GRIDROAM/Art/Models/wooden_crate_01/wooden_crate_01_1k.fbx` |
| Barrel_01_1k | Sokak mobilyası | A | 2682 | 1 | kodla | `Assets/GRIDROAM/Art/Models/Barrel_01/Barrel_01_1k.fbx` |
| ocean_buoy_1k | Sokak mobilyası | A | 1789 | 1 | kodla | `Assets/GRIDROAM/Art/Models/ocean_buoy/ocean_buoy_1k.fbx` |
| Istanbul_WaterJug | Sokak mobilyası | A | 328 | 2 | 3 | `Assets/GRIDROAM/Art/Models/Blender/Istanbul_WaterJug.fbx` |
| Istanbul_FootballGoal | Sokak mobilyası | A | 1188 | 3 | 1 | `Assets/GRIDROAM/Art/Models/Blender/Istanbul_FootballGoal.fbx` |
| Gas_FuelPump | Endüstriyel | A | 1240 | 7 | 2 | `Assets/GRIDROAM/Art/Models/Blender/Gas_FuelPump.fbx` |
| OW_CarWashGantry | Endüstriyel | A | 3040 | 7 | 1 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_CarWashGantry.fbx` |
| OW_GarageToolStation | Endüstriyel | A | 1380 | 6 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_GarageToolStation.fbx` |
| OW_HydraulicCarLift | Endüstriyel | A | 3456 | 4 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_HydraulicCarLift.fbx` |
| Shipping_Container | Endüstriyel | A | 3632 | 3 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Shipping_Container.fbx` |
| Work_FloodLight | Endüstriyel | A | 480 | 4 | kodla | `Assets/GRIDROAM/Art/Models/Blender/Work_FloodLight.fbx` |
| flood_lights_1k | Endüstriyel | A | 7203 | 2 | kodla | `Assets/GRIDROAM/Art/Models/flood_lights/flood_lights_1k.fbx` |
| rollershutter_door_1k | Endüstriyel | A | 1104 | 2 | kodla | `Assets/GRIDROAM/Art/Models/rollershutter_door/rollershutter_door_1k.fbx` |
| tool_cart_1k | Endüstriyel | A | 4327 | 1 | kodla | `Assets/GRIDROAM/Art/Models/tool_cart/tool_cart_1k.fbx` |
| Interior_BedroomSet | İç mekân | A | 656 | 7 | 20 | `Assets/GRIDROAM/Art/Models/Blender/Interior_BedroomSet.fbx` |
| Interior_DiningSet | İç mekân | A | 2032 | 6 | 8 | `Assets/GRIDROAM/Art/Models/Blender/Interior_DiningSet.fbx` |
| Interior_MarketShelf | İç mekân | A | 2100 | 8 | 2 | `Assets/GRIDROAM/Art/Models/Blender/Interior_MarketShelf.fbx` |
| Interior_PlumberBench | İç mekân | A | 780 | 7 | 3 | `Assets/GRIDROAM/Art/Models/Blender/Interior_PlumberBench.fbx` |
| Interior_StudyDesk | İç mekân | A | 756 | 7 | 11 | `Assets/GRIDROAM/Art/Models/Blender/Interior_StudyDesk.fbx` |
| Interior_TurkishRugKilim | İç mekân | A | 360 | 4 | 23 | `Assets/GRIDROAM/Art/Models/Blender/Interior_TurkishRugKilim.fbx` |
| Interior_TurkishSofaL | İç mekân | A | 1040 | 6 | 23 | `Assets/GRIDROAM/Art/Models/Blender/Interior_TurkishSofaL.fbx` |
| Interior_TurkishTeaTable | İç mekân | A | 1120 | 7 | 29 | `Assets/GRIDROAM/Art/Models/Blender/Interior_TurkishTeaTable.fbx` |
| Market_ManavReyonu | İç mekân | A | 4856 | 8 | 1 | `Assets/GRIDROAM/Art/Models/Blender/Market_ManavReyonu.fbx` |
| OW_HomeAquariumAndPlant | İç mekân | A | 2184 | 7 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_HomeAquariumAndPlant.fbx` |
| OW_HomeBackyardMangal | İç mekân | A | 3196 | 7 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_HomeBackyardMangal.fbx` |
| OW_HomeLuxurySofaSet | İç mekân | A | 3664 | 6 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_HomeLuxurySofaSet.fbx` |
| OW_HomeMediaAndConsole | İç mekân | A | 1592 | 8 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_HomeMediaAndConsole.fbx` |
| FK_BoilerFlue | Cephe parçası | A | 108 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_BoilerFlue.fbx` |
| FK_Dish | Cephe parçası | A | 202 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_Dish.fbx` |
| FK_Downpipe | Cephe parçası | A | 60 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_Downpipe.fbx` |
| FK_LaundryLine | Cephe parçası | A | 166 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_LaundryLine.fbx` |
| FK_SolarHeater | Cephe parçası | A | 656 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_SolarHeater.fbx` |
| FK_SplitAC | Cephe parçası | A | 322 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_SplitAC.fbx` |
| FK_TvAntenna | Cephe parçası | A | 140 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_TvAntenna.fbx` |
| FK_WaterTank | Cephe parçası | A | 192 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_WaterTank.fbx` |
| FK_WindowGrille | Cephe parçası | A | 172 | 1 | kodla | `Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_WindowGrille.fbx` |
| OW_DivingBoard | Ekipman | A | 1528 | 4 | 1 | `Assets/GRIDROAM/Resources/OurWorldLife/OW_DivingBoard.fbx` |
| OW_FishingRod | Ekipman | A | 1424 | 8 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_FishingRod.fbx` |
| OW_PoliceCap | Ekipman | A | 544 | 4 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_PoliceCap.fbx` |
| OW_Range_ClayThrower | Ekipman | A | 1232 | 6 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Range_ClayThrower.fbx` |
| OW_Range_SteelPlate | Ekipman | A | 936 | 5 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Range_SteelPlate.fbx` |
| OW_Range_TargetStand | Ekipman | A | 2328 | 7 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Range_TargetStand.fbx` |
| OW_TacticalHelmet | Ekipman | A | 568 | 4 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_TacticalHelmet.fbx` |
| OW_TacticalVest | Ekipman | A | 720 | 5 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_TacticalVest.fbx` |
| OW_Weapon_Carbine | Ekipman | A | 3848 | 10 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Weapon_Carbine.fbx` |
| OW_Weapon_Pistol | Ekipman | A | 3352 | 10 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Weapon_Pistol.fbx` |
| OW_Weapon_Shotgun | Ekipman | A | 2492 | 8 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Weapon_Shotgun.fbx` |
| OW_Weapon_Sniper | Ekipman | A | 4008 | 8 | kodla | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Weapon_Sniper.fbx` |

## Yerini yeni modele bırakan eski dosyalar

Dosyalar silinmedi; eski kaynaklar geri alınabilir.

| Eski model | Yeni model |
|---|---|
| Istanbul_GalataTower | Land_GalataTower |
| Istanbul_KizKulesi | Land_KizKulesi |
| Istanbul_Mosque | Land_BlueMosque / Dist_Mosque |
| Istanbul_Ferry | Vehicle_Ferry |
| Istanbul_Tram | Vehicle_Tram |
| Istanbul_StreetCat | OW_StreetCat |

## WorldKit modelleri

Tamamı `Assets/GRIDROAM/Resources/WorldKit/` klasöründe, tek malzeme (`WK_Shared.mat`) ve tek dokuyla. Ayrıntı: `WORLD_MODEL_UPGRADE_TRACKER.md`.

`Arena_Awning`, `Arena_BombPad`, `Arena_Comms`, `Arena_Container`, `Arena_Crate`, `Arena_Door`, `Arena_Gate`, `Arena_HouseA`, `Arena_HouseB`, `Arena_HouseC`, `Arena_Jersey`, `Arena_Lamp`, `Arena_Palace`, `Arena_Pallet`, `Arena_Pergola`, `Arena_Sandbags`, `Arena_Scar`, `Arena_Sign`, `Arena_SiteA`, `Arena_SiteB`, `Arena_Spool`, `Arena_Tower`, `Arena_Van`, `Arena_Walls`, `Beach_Bar`, `Beach_Buoys`, `Beach_Cabin`, `Beach_Castle`, `Beach_Lounger`, `Beach_Pedalo`, `Beach_Ring`, `Beach_Towel`, `Beach_Tower`, `Biz_Pavilion`, `Biz_Table`, `Bld_Booth`, `Bld_Hotel`, `Boardwalk_74x7`, `Bus_Body`, `Bus_Door`, `Bus_Steer`, `Bus_Wheel`, `City_2A`, `City_2B`, `City_2C`, `City_2D`, `City_2E`, `City_3A`, `City_3AS`, `City_3B`, `City_3BS`, `City_3C`, `City_3CS`, `City_3D`, `City_3DS`, `City_3E`, `City_3ES`, `City_4A`, `City_4AS`, `City_4B`, `City_4BS`, `City_4C`, `City_4CS`, `City_4D`, `City_4DS`, `City_4E`, `City_4ES`, `City_5A`, `City_5AS`, `City_5B`, `City_5BS`, `City_5C`, `City_5CS`, `City_5D`, `City_5DS`, `City_5E`, `City_5ES`, `Dist_AptA4`, `Dist_AptA5`, `Dist_AptB4`, `Dist_AptB5`, `Dist_AptC4`, `Dist_AptC5`, `Dist_Arch`, `Dist_Board`, `Dist_CivicHall`, `Dist_Fitness`, `Dist_Flag`, `Dist_Fountain`, `Dist_FuelCanopy`, `Dist_Goal`, `Dist_Hoop`, `Dist_Mosque`, `Dist_Pergola`, `Dist_Playground`, `Dist_Pole`, `Dist_Sandbox`, `Dist_School`, `Dist_Stall`, `Dist_TeaKiosk`, `District_Shop2`, `District_Shop3`, `District_Shop4`, `Fair_PrizeWheel`, `Fair_Stage`, `Fair_Stall`, `Fair_WheelBase`, `Fair_WheelRing`, `Farm_Arch`, `Farm_Bale`, `Farm_Barn`, `Farm_Crate`, `Farm_FeedStore`, `Farm_Gate`, `Farm_GreenhouseFrame`, `Farm_GrowLamp`, `Farm_Heater`, `Farm_House`, `Farm_House2`, `Farm_MilkStore`, `Farm_Nest`, `Farm_Office`, `Farm_PastureGate`, `Farm_Perch`, `Farm_Plate`, `Farm_Post`, `Farm_Rail`, `Farm_Silo`, `Farm_Stall`, `Farm_Tank`, `Farm_Trough`, `Farm_Vat`, `Farm_Warehouse`, `Farm_WaterTrough`, `Farm_Well`, `Farm_Workshop`, `Farm_chicken_coop`, `Farm_cow_shed`, `Farm_goat_shelter`, `Farm_pig_pen`, `Farm_rabbit_hutch`, `Farm_sheep_shelter`, `Farm_stable`, `Food_Ayran`, `Food_Cheese`, `Food_Simit`, `Food_Tea`, `Hamidiye_AtaturkHighwayGuardrail`, `Hamidiye_AziziyeShopBlock`, `Hamidiye_EyyubiBufeBlock`, `Hamidiye_FatihCommercialBlock`, `Hamidiye_FatihSaatKulesi`, `Hamidiye_MursitTrafoAndGreyApt`, `Hamidiye_PetrolYoluBrandaBlock`, `Hamidiye_SeyyidKutupApt`, `Hamidiye_ZubeydeBlueHouse`, `Home_AquaFish`, `Home_Chest`, `Home_Drawer`, `Home_Dress`, `Home_Wardrobe`, `Ind_Workshop`, `Interior_AcousticPiano`, `Interior_ArtEasel`, `Interior_BathroomSet`, `Interior_BedroomSet`, `Interior_CeilingLamp`, `Interior_DiningSet`, `Interior_DrinkFridge`, `Interior_GarageTools`, `Interior_KombiDisplay`, `Interior_MarketCounter`, `Interior_MarketShelf`, `Interior_PlumberBench`, `Interior_StudyDesk`, `Interior_TurkishKitchen`, `Interior_TurkishRugKilim`, `Interior_TurkishSofaL`, `Interior_TurkishTeaTable`, `Interior_TvUnitVitrin`, `Interior_WallSwitchSet`, `Interior_Wardrobe`, `Interior_WindowCurtain`, `Istanbul_ATM`, `Istanbul_SimitCart`, `Item_AyranCup`, `Item_BookStack`, `Item_BreadLoaf`, `Item_CheeseOlives`, `Item_EnergyDrink`, `Item_FirstAidCase`, `Item_FreshFruit`, `Item_FuelCan`, `Item_IceCreamCone`, `Item_JacketFolded`, `Item_MealTray`, `Item_MedicineBox`, `Item_PerfumeBottle`, `Item_PizzaBox`, `Item_PorcelainSet`, `Item_RunningShoes`, `Item_Simit`, `Item_StreetCap`, `Item_Sunglasses`, `Item_TechGadget`, `Item_ToastSandwich`, `Item_TurboKit`, `Item_TurkishCoffee`, `Item_TurkishTea`, `Item_WaterBottle`, `Item_Wristwatch`, `Land_AydosCastle`, `Land_BazaarGate`, `Land_BazaarWing`, `Land_BlueMosque`, `Land_BosphorusPylon`, `Land_BridgeAnchorage`, `Land_BridgePortalGantry`, `Land_BullStatue`, `Land_CastleWatchtower`, `Land_ClockTowerCoast`, `Land_EagleMonument`, `Land_GalataTower`, `Land_KizKulesi`, `Land_Lighthouse`, `Land_Obelisk`, `Land_PierHall`, `Land_PierPavilion`, `Land_PoolRim`, `Look_Tower`, `Mall_AirHockey`, `Mall_Arcade`, `Mall_BackWall`, `Mall_Bench`, `Mall_Binoculars`, `Mall_BookTable`, `Mall_Bookcase`, `Mall_Cabin`, `Mall_CallPanel`, `Mall_Chair`, `Mall_Chandelier`, `Mall_ChinaTable`, `Mall_CinemaSeat`, `Mall_ClothTable`, `Mall_Column`, `Mall_Cooler`, `Mall_Counter`, `Mall_Escalator`, `Mall_Espresso`, `Mall_FittingBooth`, `Mall_FloorOak`, `Mall_FoodKiosk`, `Mall_Fountain`, `Mall_FountainJet`, `Mall_Front110`, `Mall_Front196`, `Mall_Front82`, `Mall_Front90`, `Mall_GatePost`, `Mall_Gondola`, `Mall_InfoDesk`, `Mall_LoungeBar`, `Mall_Mannequin`, `Mall_Mirror`, `Mall_Pastry`, `Mall_Pergola`, `Mall_Planter`, `Mall_Popcorn`, `Mall_Rack`, `Mall_RoofKiosk`, `Mall_RoofPlanter`, `Mall_Screen`, `Mall_ShoeWall`, `Mall_Showcase`, `Mall_Stand`, `Mall_Table`, `Mall_TechTable`, `Mall_Vanity`, `Mall_WallShelf`, `Mall_WallTV`, `Market_DondurmaDolabi`, `Market_KasaBandi`, `Market_SarkuteriDolabi`, `Mod_AeroSplitter`, `Mod_DualExhaust`, `Mod_HoodCrest`, `Mod_SideSkirt`, `Mosque_InteriorProps`, `Mosque_Sadirvan`, `Nat_Islet`, `OW_HomeAquariumAndPlant`, `OW_HomeBackyardMangal`, `OW_HomeLuxurySofaSet`, `OW_HomeMediaAndConsole`, `Park_Board`, `Park_FlowerBed`, `Park_Gazebo`, `Park_LanternPost`, `Park_Picket`, `Park_PlotFrame`, `Park_Sign`, `Pier_28x5`, `Pier_36x7`, `Pier_Stone26`, `Plaza_26x22`, `Plaza_28x110`, `Plaza_32x64`, `Plaza_38x46`, `Plaza_44x44`, `Plaza_54x44`, `Plaza_54x48`, `Plaza_68x96`, `Plaza_82x82`, `Pool_Deck`, `Pool_Gate`, `Prison_CellBlock`, `Prison_CellDoor`, `Prison_Grime`, `Prison_Tower`, `Prison_Trash`, `Prison_Walls`, `Prison_Yard`, `Prop_ATM`, `Prop_ArrivalLuggage`, `Prop_Bench`, `Prop_Binocular`, `Prop_Bollard`, `Prop_BusShelter`, `Prop_Campfire`, `Prop_CardboardCarton`, `Prop_Cone`, `Prop_CrushedCan`, `Prop_DispatchKiosk`, `Prop_DolmusSign`, `Prop_FestoonPost`, `Prop_FireBarrel`, `Prop_FloodMast`, `Prop_Kiosk`, `Prop_Lifeguard`, `Prop_LotLamp`, `Prop_Lounger`, `Prop_MetroTotem`, `Prop_NoticeBoard`, `Prop_Parasol`, `Prop_ParkSign`, `Prop_ParkourPad`, `Prop_ParkourPost`, `Prop_ParkourStart`, `Prop_PayKiosk`, `Prop_PetBowl`, `Prop_PetDoghouse`, `Prop_PicnicTable`, `Prop_Planter`, `Prop_QuayLamp`, `Prop_RoadLamp`, `Prop_Sailboat`, `Prop_ShopCounter`, `Prop_ShopShelf`, `Prop_SimitCart`, `Prop_SpeedCam`, `Prop_Stanchion`, `Prop_StopTotem`, `Prop_StreetSign`, `Prop_StuntRamp`, `Prop_TeaChair`, `Prop_TrashLitterBag`, `Prop_Umbrella`, `Prop_ValetDesk`, `Prop_VendorStall`, `Prop_WarningTriangle`, `Prop_WheelStop`, `Race_Flood`, `Race_Gantry`, `Race_Kiosk`, `Race_Pit`, `Race_Stand`, `Road_AsphaltPatch`, `Road_ManholeCover`, `Road_StormDrain`, `Road_TactileRamp`, `Sea_Buoy`, `Sea_Keeper`, `Service_Balancer`, `Service_Bench`, `Service_Brush`, `Service_Compressor`, `Service_Counter`, `Service_Diag`, `Service_Drum`, `Service_Extinguisher`, `Service_HoseReel`, `Service_LiftCarriage`, `Service_LiftFrame`, `Service_OwnBay`, `Service_PartBox`, `Service_Repair0`, `Service_Repair1`, `Service_Repair2`, `Service_Repair3`, `Service_Repair4`, `Service_Shelf`, `Service_ToolChest`, `Service_TyreStack`, `Service_Wash0`, `Service_Wash1`, `Service_Wash2`, `Service_Wash3`, `Service_Wash4`, `Service_Washer`, `Ship_Aground`, `Ship_Cargo`, `Ship_Gulet`, `Ship_Rowboat`, `Ship_Trawler`, `Ship_Yacht`, `Shop_Fishmonger`, `Site_Bricks`, `Site_Scaffold`, `Sport_BallRack`, `Sport_Bleacher3Tier`, `Sport_TeamDugout`, `Street_AvenueLamp`, `Street_BuskSet`, `Street_HighwayGantry`, `Street_Pylon`, `Street_SimitTable`, `Sultanbeyli_Balcony_CamBalkon`, `Sultanbeyli_Balcony_ClassicIron`, `Sultanbeyli_Balcony_MasonryCorner`, `Sultanbeyli_BlueApartman81`, `Sultanbeyli_BrickConstruction`, `Sultanbeyli_CoralHouse`, `Sultanbeyli_CornerShop95`, `Sultanbeyli_Dumpster`, `Sultanbeyli_Garage73_LilacGate`, `Sultanbeyli_GreyPinkHouse46`, `Sultanbeyli_HalfBrickHouse`, `Sultanbeyli_House66South_Hafsa`, `Sultanbeyli_House66_Yellow`, `Sultanbeyli_House81_Rose`, `Sultanbeyli_HzOsmanCamii`, `Sultanbeyli_MahalleApartman`, `Sultanbeyli_ModernApartman`, `Sultanbeyli_PeachCornerHouse`, `Sultanbeyli_PinkApartman`, `Sultanbeyli_RustGarage63`, `Sultanbeyli_Selman48_House`, `Sultanbeyli_Shop58_ArchGate`, `Sultanbeyli_WhiteVillaEast`, `Sultanbeyli_YellowApartman`, `Tool_FoamCannon`, `Tool_ObdScanner`, `Tool_PolisherPad`, `Tool_PressureLance`, `Tool_RatchetWrench`, `Tool_SprayGun`, `Tool_WorkLamp`, `Track_Gantry`, `Tree_Bush`, `Vehicle_Ferry`, `Vehicle_Tram`, `Wash_Apron`

## Fleet taşıt, iki teker ve deniz filosu (3-LOD FBX)

Tamamı `Assets/GRIDROAM/Resources/Fleet/` klasöründe (`scripts/blender/fleetkit/`), L0/L1/L2 LOD zinciri ve paylaşımlı `GRIDROAM/Coachwork` malzemesiyle:

`Bike_BMX`, `Bike_City`, `Bike_Electric`, `Bike_Mountain`, `Bike_Road`, `Coach_Classic`, `Coach_Compact`, `Coach_Coupe`, `Coach_Executive`, `Coach_GT`, `Coach_Patrol`, `Coach_Pickup`, `Coach_Utility`, `Coach_Van`, `Comm_Combine`, `Comm_Tractor`, `Comm_Transit`, `Marine_Cargo`, `Marine_Ferry`, `Marine_Gulet`, `Marine_Sailboat`, `Marine_Skiff`, `Marine_Speedboat`, `Marine_Trawler`, `Marine_Yacht`, `Moto_Cruiser`, `Moto_Dirt`, `Moto_Naked`, `Moto_Sport`, `Moto_Touring`, `Wheels_Fleet`
