# GRIDROAM – Model yükseltme takibi

> `scripts/blender/worldkit/world_docs.py` ile üretilir.

**İlerleme: 462 / 462 WorldKit modeli modellendi, dışa aktarıldı ve oyuna bağlandı (%100).** Bilinçli olarak basit bırakılan eldeki küçük eşyalar `WORLD_MODEL_QA.md` içinde yazılı. Cihaz testi yapılmadı (bkz. `WORLD_PERFORMANCE_REPORT.md`).

- "Önceki seviye" D: küp, silindir ve düz yüzeylerle kodda kurulan yer tutucu. C: zayıf FBX.
- "Önce" sütunu boşsa eski hâli tek bir dosya değildi; kodda parça parça kuruluyordu.
- Blender kaynağı `scripts/blender/worldkit/` altındadır; Unity dosyası `Assets/GRIDROAM/Resources/WorldKit/<ad>.fbx`.

| Model | Kategori | Önce | Hedef | Şimdi | Üçgen önce | Üçgen yeni (LOD0 / LOD1…) | Kaynak |
|---|---|:-:|:-:|:-:|---:|---|---|
| Arena_Awning | Sokak mobilyası | D | A | A |  | 228 | arena.py |
| Arena_BombPad | Tabela | D | A | A |  | 240 | arena.py |
| Arena_Comms | Sokak mobilyası | D | A | A |  | 174 | arena.py |
| Arena_Container | Endüstriyel | D | A | A |  | 606 / 378 | arena.py |
| Arena_Crate | Sokak mobilyası | D | A | A |  | 288 / 212 | arena.py |
| Arena_Door | Özel yapı | D | A | A |  | 300 | arena.py |
| Arena_Gate | Özel yapı | D | A | A |  | 1426 / 476 | arena.py |
| Arena_HouseA | Bina | D | A | A |  | 640 / 348 | wk.py |
| Arena_HouseB | Bina | D | A | A |  | 534 / 308 | wk.py |
| Arena_HouseC | Bina | D | A | A |  | 746 / 360 | wk.py |
| Arena_Jersey | Sokak mobilyası | D | A | A |  | 170 / 138 | arena.py |
| Arena_Lamp | Özel yapı | D | A | A |  | 54 | arena.py |
| Arena_Palace | Özel yapı | D | A | A |  | 1404 / 630 | arena.py |
| Arena_Pallet | Sokak mobilyası | D | A | A |  | 108 | arena.py |
| Arena_Pergola | Sokak mobilyası | D | A | A |  | 188 | arena.py |
| Arena_Sandbags | Sokak mobilyası | D | A | A |  | 756 / 252 | arena.py |
| Arena_Scar | Sokak mobilyası | D | A | A |  | 329 | arena.py |
| Arena_Sign | Tabela | D | A | A |  | 80 | arena.py |
| Arena_SiteA | Özel yapı | D | A | A |  | 626 / 502 | arena.py |
| Arena_SiteB | Özel yapı | D | A | A |  | 684 / 336 | arena.py |
| Arena_Spool | Sokak mobilyası | D | A | A |  | 412 / 163 | arena.py |
| Arena_Tower | Özel yapı | D | A | A |  | 496 / 335 | arena.py |
| Arena_Van | Araç | D | A | A |  | 1508 / 796 | arena.py |
| Arena_Walls | Özel yapı | D | A | A |  | 3798 / 2154 | arena.py |
| Beach_Bar | Sokak mobilyası | D | A | A |  | 1230 / 222 | sea.py |
| Beach_Buoys | Sokak mobilyası | D | A | A |  | 316 | sea.py |
| Beach_Cabin | Sokak mobilyası | D | A | A |  | 432 / 408 | sea.py |
| Beach_Castle | Sokak mobilyası | D | A | A |  | 466 | sea.py |
| Beach_Lounger | Sokak mobilyası | D | A | A |  | 252 / 180 | sea.py |
| Beach_Pedalo | Araç | D | A | A |  | 778 / 210 | sea.py |
| Beach_Ring | Sokak mobilyası | D | A | A |  | 256 | sea.py |
| Beach_Towel | Sokak mobilyası | D | A | A |  | 190 | sea.py |
| Beach_Tower | Sokak mobilyası | D | A | A |  | 488 / 438 | sea.py |
| Biz_Pavilion | Bina | D | A | A |  | 795 / 340 | street.py |
| Biz_Table | Sokak mobilyası | D | A | A |  | 284 / 225 | street.py |
| Bld_Booth | Bina | D | A | A |  | 228 / 90 | props.py |
| Bld_Hotel | Bina | D | A | A |  | 5254 / 1312 | props.py |
| Boardwalk_74x7 | Bina | D | A | A |  | 1260 / 102 | wk.py |
| Bus_Body | Araç | D | A | A |  | 4076 / 1984 | bus.py |
| Bus_Door | Araç | D | A | A |  | 188 | bus.py |
| Bus_Steer | Araç | D | A | A |  | 246 | bus.py |
| Bus_Wheel | Araç | D | A | A |  | 744 / 192 | bus.py |
| City_2A | Bina | D | A | A |  | 1985 / 432 | city.py |
| City_2B | Bina | D | A | A |  | 1739 / 426 | city.py |
| City_2C | Bina | D | A | A |  | 2151 / 434 | city.py |
| City_2D | Bina | D | A | A |  | 2174 / 478 | city.py |
| City_2E | Bina | D | A | A |  | 2025 / 452 | city.py |
| City_3A | Bina | D | A | A |  | 2917 / 628 | city.py |
| City_3AS | Bina | D | A | A |  | 3593 / 626 | city.py |
| City_3B | Bina | D | A | A |  | 3132 / 582 | city.py |
| City_3BS | Bina | D | A | A |  | 2671 / 580 | city.py |
| City_3C | Bina | D | A | A |  | 2628 / 600 | city.py |
| City_3CS | Bina | D | A | A |  | 2944 / 598 | city.py |
| City_3D | Bina | D | A | A |  | 3206 / 658 | city.py |
| City_3DS | Bina | D | A | A |  | 3553 / 656 | city.py |
| City_3E | Bina | D | A | A |  | 2867 / 660 | city.py |
| City_3ES | Bina | D | A | A |  | 2803 / 658 | city.py |
| City_4A | Bina | D | A | A |  | 4162 / 842 | city.py |
| City_4AS | Bina | D | A | A |  | 4357 / 840 | city.py |
| City_4B | Bina | D | A | A |  | 4043 / 738 | city.py |
| City_4BS | Bina | D | A | A |  | 3724 / 736 | city.py |
| City_4C | Bina | D | A | A |  | 3610 / 766 | city.py |
| City_4CS | Bina | D | A | A |  | 3564 / 764 | city.py |
| City_4D | Bina | D | A | A |  | 4564 / 838 | city.py |
| City_4DS | Bina | D | A | A |  | 4415 / 836 | city.py |
| City_4E | Bina | D | A | A |  | 3921 / 868 | city.py |
| City_4ES | Bina | D | A | A |  | 4149 / 866 | city.py |
| City_5A | Bina | D | A | A |  | 4891 / 1038 | city.py |
| City_5AS | Bina | D | A | A |  | 5108 / 1036 | city.py |
| City_5B | Bina | D | A | A |  | 4649 / 894 | city.py |
| City_5BS | Bina | D | A | A |  | 5200 / 892 | city.py |
| City_5C | Bina | D | A | A |  | 4816 / 932 | city.py |
| City_5CS | Bina | D | A | A |  | 5520 / 930 | city.py |
| City_5D | Bina | D | A | A |  | 5977 / 1018 | city.py |
| City_5DS | Bina | D | A | A |  | 6006 / 1016 | city.py |
| City_5E | Bina | D | A | A |  | 4793 / 1076 | city.py |
| City_5ES | Bina | D | A | A |  | 4981 / 1074 | city.py |
| Dist_AptA4 | Bina | D | A | A |  | 3540 / 696 | civic.py |
| Dist_AptA5 | Bina | D | A | A |  | 4312 / 872 | civic.py |
| Dist_AptB4 | Bina | D | A | A |  | 3368 / 780 | civic.py |
| Dist_AptB5 | Bina | D | A | A |  | 4152 / 972 | civic.py |
| Dist_AptC4 | Bina | D | A | A |  | 3072 / 608 | civic.py |
| Dist_AptC5 | Bina | D | A | A |  | 3750 / 724 | civic.py |
| Dist_Arch | Sokak mobilyası | D | A | A |  | 740 / 326 | civic.py |
| Dist_Board | Tabela | D | A | A |  | 76 | civic.py |
| Dist_CivicHall | Bina | D | A | A |  | 4032 / 1250 | civic.py |
| Dist_Fitness | Sokak mobilyası | D | A | A |  | 448 | civic.py |
| Dist_Flag | Tabela | D | A | A |  | 160 | civic.py |
| Dist_Fountain | Özel yapı | D | A | A |  | 1488 / 342 | civic.py |
| Dist_FuelCanopy | Bina | D | A | A |  | 738 / 324 | civic.py |
| Dist_Goal | Sokak mobilyası | D | A | A |  | 344 | civic.py |
| Dist_Hoop | Sokak mobilyası | D | A | A |  | 380 | civic.py |
| Dist_Mosque | Özel yapı | D | A | A |  | 7174 / 2478 | civic.py |
| Dist_Pergola | Sokak mobilyası | D | A | A |  | 398 / 230 | civic.py |
| Dist_Playground | Sokak mobilyası | D | A | A |  | 874 / 633 | civic.py |
| Dist_Pole | Sokak mobilyası | D | A | A |  | 88 | civic.py |
| Dist_Sandbox | Sokak mobilyası | D | A | A |  | 404 | civic.py |
| Dist_School | Bina | D | A | A |  | 2558 / 566 | civic.py |
| Dist_Stall | Sokak mobilyası | D | A | A |  | 1390 / 494 | civic.py |
| Dist_TeaKiosk | Sokak mobilyası | D | A | A |  | 1116 / 276 | civic.py |
| District_Shop2 | Bina | D | A | A |  | 1424 / 480 | civic.py |
| District_Shop3 | Bina | D | A | A |  | 2000 / 600 | civic.py |
| District_Shop4 | Bina | D | A | A |  | 2576 / 720 | civic.py |
| Fair_PrizeWheel | Lunapark | D | A | A |  | 531 / 275 | props.py |
| Fair_Stage | Lunapark | D | A | A |  | 3784 / 312 | landmarks.py |
| Fair_Stall | Lunapark | D | A | A |  | 1010 / 167 | landmarks.py |
| Fair_WheelBase | Lunapark | D | A | A |  | 612 / 358 | landmarks.py |
| Fair_WheelRing | Lunapark | D | A | A |  | 3488 / 1272 | landmarks.py |
| Farm_Arch | Çiftlik | D | A | A |  | 244 / 180 | civic.py |
| Farm_Bale | Çiftlik | D | A | A |  | 60 / 36 | farm.py |
| Farm_Barn | Çiftlik | D | A | A |  | 1140 / 329 | farm.py |
| Farm_Crate | Çiftlik | D | A | A |  | 446 / 158 | farm.py |
| Farm_FeedStore | Çiftlik | D | A | A |  | 750 / 194 | farm.py |
| Farm_Gate | Çiftlik | D | A | A |  | 384 / 236 | farm.py |
| Farm_GreenhouseFrame | Çiftlik | D | A | A |  | 6750 / 706 | farm.py |
| Farm_GrowLamp | Çiftlik | D | A | A |  | 30 | farm.py |
| Farm_Heater | Çiftlik | D | A | A |  | 150 / 108 | farm.py |
| Farm_House | Çiftlik | D | A | A |  | 1936 / 504 | farm.py |
| Farm_House2 | Çiftlik | D | A | A |  | 2130 / 618 | farm.py |
| Farm_MilkStore | Çiftlik | D | A | A |  | 814 / 210 | farm.py |
| Farm_Nest | Çiftlik | D | A | A |  | 82 | farm.py |
| Farm_Office | Çiftlik | D | A | A |  | 152 / 128 | farm.py |
| Farm_PastureGate | Çiftlik | D | A | A |  | 120 / 120 | farm.py |
| Farm_Perch | Çiftlik | D | A | A |  | 84 | farm.py |
| Farm_Plate | Çiftlik | D | A | A |  | 32 | farm.py |
| Farm_Post | Çiftlik | D | A | A |  | 12 | farm.py |
| Farm_Rail | Çiftlik | D | A | A |  | 48 / 49 | farm.py |
| Farm_Silo | Çiftlik | D | A | A |  | 2272 / 262 | farm.py |
| Farm_Stall | Çiftlik | D | A | A |  | 78 | farm.py |
| Farm_Tank | Çiftlik | D | A | A |  | 812 / 260 | farm.py |
| Farm_Trough | Çiftlik | D | A | A |  | 116 / 116 | farm.py |
| Farm_Vat | Çiftlik | D | A | A |  | 352 / 232 | farm.py |
| Farm_Warehouse | Çiftlik | D | A | A |  | 1022 / 210 | farm.py |
| Farm_WaterTrough | Çiftlik | D | A | A |  | 132 / 116 | farm.py |
| Farm_Well | Çiftlik | D | A | A |  | 609 / 223 | farm.py |
| Farm_Workshop | Çiftlik | D | A | A |  | 1496 / 210 | farm.py |
| Farm_chicken_coop | Çiftlik | D | A | A |  | 694 / 246 | farm.py |
| Farm_cow_shed | Çiftlik | D | A | A |  | 806 / 246 | farm.py |
| Farm_goat_shelter | Çiftlik | D | A | A |  | 694 / 246 | farm.py |
| Farm_pig_pen | Çiftlik | D | A | A |  | 694 / 246 | farm.py |
| Farm_rabbit_hutch | Çiftlik | D | A | A |  | 574 / 212 | farm.py |
| Farm_sheep_shelter | Çiftlik | D | A | A |  | 774 / 246 | farm.py |
| Farm_stable | Çiftlik | D | A | A |  | 774 / 246 | farm.py |
| Food_Ayran | Küçük nesne | D | A | A |  | 63 | bus.py |
| Food_Cheese | Küçük nesne | D | A | A |  | 19 | bus.py |
| Food_Simit | Küçük nesne | D | A | A |  | 120 | bus.py |
| Food_Tea | Küçük nesne | D | A | A |  | 88 | bus.py |
| Hamidiye_AtaturkHighwayGuardrail | infrastructure | C | A | A | 1824 | 160 / 60 | buildings.py |
| Hamidiye_AziziyeShopBlock | Bina | C | A | A | 5192 | 2752 / 692 | buildings.py |
| Hamidiye_EyyubiBufeBlock | Bina | C | A | A | 3980 | 1640 / 468 | buildings.py |
| Hamidiye_FatihCommercialBlock | Bina | C | A | A | 19676 | 4204 / 1050 | buildings.py |
| Hamidiye_FatihSaatKulesi | Özel yapı | C | A | A | 20228 | 3250 / 1703 | buildings.py |
| Hamidiye_MursitTrafoAndGreyApt | Bina | C | A | A | 4240 | 2175 / 551 | buildings.py |
| Hamidiye_PetrolYoluBrandaBlock | Bina | C | A | A | 4628 | 2368 / 662 | buildings.py |
| Hamidiye_SeyyidKutupApt | Bina | C | A | A | 5420 | 3354 / 810 | buildings.py |
| Hamidiye_ZubeydeBlueHouse | Bina | C | A | A | 2696 | 1960 / 494 | buildings.py |
| Home_AquaFish | İç mekân | D | A | A |  | 152 / 112 | home.py |
| Home_Chest | İç mekân | D | A | A |  | 206 / 131 | mall.py |
| Home_Drawer | İç mekân | D | A | A |  | 346 / 187 | mall.py |
| Home_Dress | Ev | D | A | A |  | 2064 / 1854 | fittings.py |
| Home_Wardrobe | İç mekân | D | A | A |  | 298 / 118 | mall.py |
| Ind_Workshop | Endüstriyel | D | A | A |  | 1264 / 350 | landmarks.py |
| Interior_AcousticPiano | İç mekân | D | A | A |  | 2262 / 358 | home.py |
| Interior_ArtEasel | İç mekân | D | A | A |  | 222 / 90 | home.py |
| Interior_BathroomSet | İç mekân | C | A | A | 696 | 644 / 257 | fittings.py |
| Interior_BedroomSet | İç mekân | C | A | A | 656 | 3416 / 1534 | home.py |
| Interior_CeilingLamp | İç mekân | D | A | A |  | 280 / 95 | home.py |
| Interior_DiningSet | İç mekân | C | A | A | 2032 | 3176 / 1532 | home.py |
| Interior_DrinkFridge | İç mekân | C | A | A | 876 | 942 / 206 | fittings.py |
| Interior_GarageTools | İç mekân | C | A | A | 928 | 888 / 397 | fittings.py |
| Interior_KombiDisplay | İç mekân | C | A | A | 1080 | 770 / 273 | fittings.py |
| Interior_MarketCounter | İç mekân | C | A | A | 600 | 340 / 212 | fittings.py |
| Interior_MarketShelf | İç mekân | C | A | A | 2100 | 5074 / 2726 | home.py |
| Interior_PlumberBench | İç mekân | C | A | A | 780 | 1880 / 744 | home.py |
| Interior_StudyDesk | İç mekân | C | A | A | 756 | 2314 / 863 | home.py |
| Interior_TurkishKitchen | İç mekân | C | A | A | 848 | 996 / 467 | fittings.py |
| Interior_TurkishRugKilim | İç mekân | C | A | A | 360 | 1990 / 492 | home.py |
| Interior_TurkishSofaL | İç mekân | C | A | A | 1040 | 2580 / 1234 | home.py |
| Interior_TurkishTeaTable | İç mekân | C | A | A | 1120 | 2182 / 888 | home.py |
| Interior_TvUnitVitrin | İç mekân | C | A | A | 720 | 519 / 218 | fittings.py |
| Interior_WallSwitchSet | İç mekân | D | A | A |  | 268 | home.py |
| Interior_Wardrobe | İç mekân | C | A | A | 360 | 256 / 134 | fittings.py |
| Interior_WindowCurtain | İç mekân | D | A | A |  | 204 / 116 | home.py |
| Istanbul_ATM | Sokak mobilyası | C | A | A | 312 | 318 / 94 | fittings.py |
| Istanbul_SimitCart | Sokak mobilyası | C | A | A | 2276 | 1586 / 418 | fittings.py |
| Item_AyranCup | İç mekân | D | A | A |  | 126 / 45 | everyday_props.py |
| Item_BookStack | İç mekân | D | A | A |  | 192 / 96 | everyday_props.py |
| Item_BreadLoaf | İç mekân | D | A | A |  | 120 / 60 | everyday_props.py |
| Item_CheeseOlives | İç mekân | D | A | A |  | 304 / 179 | everyday_props.py |
| Item_EnergyDrink | İç mekân | D | A | A |  | 154 / 55 | everyday_props.py |
| Item_FirstAidCase | İç mekân | D | A | A |  | 164 / 116 | everyday_props.py |
| Item_FreshFruit | İç mekân | D | A | A |  | 678 / 172 | everyday_props.py |
| Item_FuelCan | İç mekân | D | A | A |  | 180 / 63 | everyday_props.py |
| Item_IceCreamCone | İç mekân | D | A | A |  | 240 / 65 | everyday_props.py |
| Item_JacketFolded | İç mekân | D | A | A |  | 192 / 72 | everyday_props.py |
| Item_MealTray | İç mekân | D | A | A |  | 442 / 141 | everyday_props.py |
| Item_MedicineBox | İç mekân | D | A | A |  | 96 / 72 | everyday_props.py |
| Item_PerfumeBottle | İç mekân | D | A | A |  | 156 / 59 | everyday_props.py |
| Item_PizzaBox | İç mekân | D | A | A |  | 102 | everyday_props.py |
| Item_PorcelainSet | İç mekân | D | A | A |  | 466 / 167 | everyday_props.py |
| Item_RunningShoes | İç mekân | D | A | A |  | 312 / 96 | everyday_props.py |
| Item_Simit | İç mekân | D | A | A |  | 320 / 100 | everyday_props.py |
| Item_StreetCap | İç mekân | D | A | A |  | 148 / 64 | everyday_props.py |
| Item_Sunglasses | İç mekân | D | A | A |  | 264 / 126 | everyday_props.py |
| Item_TechGadget | İç mekân | D | A | A |  | 90 / 26 | everyday_props.py |
| Item_ToastSandwich | İç mekân | D | A | A |  | 220 / 60 | everyday_props.py |
| Item_TurboKit | İç mekân | D | A | A |  | 492 / 154 | everyday_props.py |
| Item_TurkishCoffee | İç mekân | D | A | A |  | 282 / 108 | everyday_props.py |
| Item_TurkishTea | İç mekân | D | A | A |  | 304 / 100 | everyday_props.py |
| Item_WaterBottle | İç mekân | D | A | A |  | 266 / 95 | everyday_props.py |
| Item_Wristwatch | İç mekân | D | A | A |  | 212 / 78 | everyday_props.py |
| Land_AydosCastle | Özel yapı | D | A | A |  | 13380 / 3358 | faith.py |
| Land_BazaarGate | Özel yapı | D | A | A |  | 500 / 300 | landmarks.py |
| Land_BazaarWing | Özel yapı | D | A | A |  | 4440 / 2002 | landmarks.py |
| Land_BlueMosque | Özel yapı | D | A | A |  | 4979 / 3499 | landmarks.py |
| Land_BosphorusPylon | Özel yapı | D | A | A |  | 1570 / 492 | bridge_infra.py |
| Land_BridgeAnchorage | Özel yapı | D | A | A |  | 424 / 160 | bridge_infra.py |
| Land_BridgePortalGantry | Sokak mobilyası | D | A | A |  | 1576 / 224 | bridge_infra.py |
| Land_BullStatue | Özel yapı | D | A | A |  | 688 / 334 | landmarks.py |
| Land_CastleWatchtower | Özel yapı | D | A | A |  | 1570 / 372 | landmarks.py |
| Land_ClockTowerCoast | Özel yapı | D | A | A |  | 3802 / 1057 | landmarks.py |
| Land_EagleMonument | Özel yapı | D | A | A |  | 516 / 224 | landmarks.py |
| Land_GalataTower | Özel yapı | D | A | A |  | 3153 / 1520 | landmarks.py |
| Land_KizKulesi | Özel yapı | D | A | A |  | 4272 / 1411 | landmarks.py |
| Land_Lighthouse | Özel yapı | D | A | A |  | 884 / 461 | landmarks.py |
| Land_Obelisk | Özel yapı | D | A | A |  | 314 / 98 | landmarks.py |
| Land_PierHall | Bina | D | A | A |  | 988 / 337 | landmarks.py |
| Land_PierPavilion | Özel yapı | D | A | A |  | 1340 / 745 | landmarks.py |
| Land_PoolRim | Sokak mobilyası | D | A | A |  | 584 / 338 | landmarks.py |
| Look_Tower | Özel yapı | D | A | A |  | 1146 / 805 | landmarks.py |
| Mall_AirHockey | İç mekân | D | A | A |  | 510 / 250 | mall.py |
| Mall_Arcade | İç mekân | D | A | A |  | 293 / 104 | mall.py |
| Mall_BackWall | İç mekân | D | A | A |  | 344 / 134 | mall.py |
| Mall_Bench | İç mekân | D | A | A |  | 336 / 216 | mall.py |
| Mall_Binoculars | İç mekân | D | A | A |  | 416 / 195 | mall.py |
| Mall_BookTable | İç mekân | D | A | A |  | 336 / 112 | mall.py |
| Mall_Bookcase | İç mekân | D | A | A |  | 1458 / 254 | mall.py |
| Mall_Cabin | İç mekân | D | A | A |  | 306 / 162 | mall.py |
| Mall_CallPanel | İç mekân | D | A | A |  | 114 | mall.py |
| Mall_Chair | İç mekân | D | A | A |  | 128 / 80 | mall.py |
| Mall_Chandelier | İç mekân | D | A | A |  | 1668 / 588 | mall.py |
| Mall_ChinaTable | İç mekân | D | A | A |  | 816 / 285 | mall.py |
| Mall_CinemaSeat | İç mekân | D | A | A |  | 280 / 145 | mall.py |
| Mall_ClothTable | İç mekân | D | A | A |  | 564 / 100 | mall.py |
| Mall_Column | İç mekân | D | A | A |  | 456 / 130 | mall.py |
| Mall_Cooler | İç mekân | D | A | A |  | 3594 / 1032 | mall.py |
| Mall_Counter | İç mekân | D | A | A |  | 262 / 134 | mall.py |
| Mall_Escalator | İç mekân | D | A | A |  | 1142 / 174 | mall.py |
| Mall_Espresso | İç mekân | D | A | A |  | 480 / 183 | mall.py |
| Mall_FittingBooth | İç mekân | D | A | A |  | 496 / 265 | mall.py |
| Mall_FloorOak | İç mekân | D | A | A |  | 170 | mall.py |
| Mall_FoodKiosk | İç mekân | D | A | A |  | 416 / 214 | mall.py |
| Mall_Fountain | İç mekân | D | A | A |  | 1318 / 335 | mall.py |
| Mall_FountainJet | İç mekân | D | A | A |  | 192 | mall.py |
| Mall_Front110 | İç mekân | D | A | A |  | 404 / 198 | mall.py |
| Mall_Front196 | İç mekân | D | A | A |  | 452 / 246 | mall.py |
| Mall_Front82 | İç mekân | D | A | A |  | 388 / 182 | mall.py |
| Mall_Front90 | İç mekân | D | A | A |  | 388 / 182 | mall.py |
| Mall_GatePost | İç mekân | D | A | A |  | 194 / 104 | mall.py |
| Mall_Gondola | İç mekân | D | A | A |  | 1420 / 292 | mall.py |
| Mall_InfoDesk | İç mekân | D | A | A |  | 982 / 379 | mall.py |
| Mall_LoungeBar | İç mekân | D | A | A |  | 1668 / 224 | mall.py |
| Mall_Mannequin | İç mekân | D | A | A |  | 626 / 289 | mall.py |
| Mall_Mirror | İç mekân | D | A | A |  | 38 / 14 | mall.py |
| Mall_Pastry | İç mekân | D | A | A |  | 458 / 86 | mall.py |
| Mall_Pergola | İç mekân | D | A | A |  | 988 / 380 | mall.py |
| Mall_Planter | İç mekân | D | A | A |  | 1938 / 234 | mall.py |
| Mall_Popcorn | İç mekân | D | A | A |  | 320 / 252 | mall.py |
| Mall_Rack | İç mekân | D | A | A |  | 850 / 250 | mall.py |
| Mall_RoofKiosk | İç mekân | D | A | A |  | 898 / 376 | mall.py |
| Mall_RoofPlanter | İç mekân | D | A | A |  | 1582 / 132 | mall.py |
| Mall_Screen | İç mekân | D | A | A |  | 382 / 118 | mall.py |
| Mall_ShoeWall | İç mekân | D | A | A |  | 1746 / 422 | mall.py |
| Mall_Showcase | İç mekân | D | A | A |  | 148 / 98 | mall.py |
| Mall_Stand | İç mekân | D | A | A |  | 176 / 98 | mall.py |
| Mall_Table | İç mekân | D | A | A |  | 272 / 106 | mall.py |
| Mall_TechTable | İç mekân | D | A | A |  | 208 / 58 | mall.py |
| Mall_Vanity | İç mekân | D | A | A |  | 324 / 300 | mall.py |
| Mall_WallShelf | İç mekân | D | A | A |  | 1240 / 212 | mall.py |
| Mall_WallTV | İç mekân | D | A | A |  | 53 / 23 | mall.py |
| Market_DondurmaDolabi | İç mekân | C | A | A | 540 | 462 / 130 | fittings.py |
| Market_KasaBandi | İç mekân | C | A | A | 628 | 432 / 146 | fittings.py |
| Market_SarkuteriDolabi | İç mekân | C | A | A | 900 | 726 / 346 | fittings.py |
| Mod_AeroSplitter | Araç | D | A | A |  | 70 / 54 | everyday_props.py |
| Mod_DualExhaust | Araç | D | A | A |  | 464 / 164 | everyday_props.py |
| Mod_HoodCrest | Araç | D | A | A |  | 274 | everyday_props.py |
| Mod_SideSkirt | Araç | D | A | A |  | 76 / 28 | everyday_props.py |
| Mosque_InteriorProps | İç mekân | C | A | A | 2860 | 7500 / 2014 | faith.py |
| Mosque_Sadirvan | Özel yapı | C | A | A | 3140 | 6672 / 1968 | faith.py |
| Nat_Islet | Doğa | D | A | A |  | 13376 / 1850 | landmarks.py |
| OW_HomeAquariumAndPlant | İç mekân | C | A | A | 2184 | 1904 / 384 | home.py |
| OW_HomeBackyardMangal | İç mekân | C | A | A | 3196 | 8034 / 2145 | home.py |
| OW_HomeLuxurySofaSet | İç mekân | C | A | A | 3664 | 5300 / 2058 | home.py |
| OW_HomeMediaAndConsole | İç mekân | C | A | A | 1592 | 1918 / 530 | home.py |
| Park_Board | Tabela | D | A | A |  | 102 | civic.py |
| Park_FlowerBed | Doğa | D | A | A |  | 2482 / 258 | civic.py |
| Park_Gazebo | Sokak mobilyası | D | A | A |  | 706 / 519 | civic.py |
| Park_LanternPost | Sokak mobilyası | D | A | A |  | 172 / 146 | civic.py |
| Park_Picket | Çiftlik | D | A | A |  | 94 | civic.py |
| Park_PlotFrame | Doğa | D | A | A |  | 328 | street.py |
| Park_Sign | Tabela | D | A | A |  | 88 | civic.py |
| Pier_28x5 | Bina | D | A | A |  | 826 / 222 | wk.py |
| Pier_36x7 | Bina | D | A | A |  | 1014 / 258 | wk.py |
| Pier_Stone26 | Yol ve zemin | D | A | A |  | 910 / 562 | landmarks.py |
| Plaza_26x22 | Bina | D | A | A |  | 142 | wk.py |
| Plaza_28x110 | Bina | D | A | A |  | 622 | wk.py |
| Plaza_32x64 | Bina | D | A | A |  | 418 | wk.py |
| Plaza_38x46 | Bina | D | A | A |  | 394 | wk.py |
| Plaza_44x44 | Bina | D | A | A |  | 398 | wk.py |
| Plaza_54x44 | Bina | D | A | A |  | 496 | wk.py |
| Plaza_54x48 | Bina | D | A | A |  | 538 | wk.py |
| Plaza_68x96 | Bina | D | A | A |  | 1258 | wk.py |
| Plaza_82x82 | Bina | D | A | A |  | 1234 | wk.py |
| Pool_Deck | Sokak mobilyası | D | A | A |  | 2152 / 1096 | mall.py |
| Pool_Gate | Sokak mobilyası | D | A | A |  | 510 / 224 | fittings.py |
| Prison_CellBlock | Özel yapı | D | A | A |  | 2012 / 1269 | prison.py |
| Prison_CellDoor | Özel yapı | D | A | A |  | 236 | prison.py |
| Prison_Grime | Özel yapı | D | A | A |  | 210 | prison.py |
| Prison_Tower | Özel yapı | D | A | A |  | 836 / 363 | prison.py |
| Prison_Trash | Özel yapı | D | A | A |  | 184 | prison.py |
| Prison_Walls | Özel yapı | D | A | A |  | 2152 / 1772 | prison.py |
| Prison_Yard | Özel yapı | D | A | A |  | 958 | prison.py |
| Prop_ATM | Sokak mobilyası | D | A | A |  | 318 / 94 | props.py |
| Prop_ArrivalLuggage | Sokak mobilyası | D | A | A |  | 692 / 112 | props.py |
| Prop_Bench | Sokak mobilyası | D | A | A |  | 252 / 160 | props.py |
| Prop_Binocular | Sokak mobilyası | D | A | A |  | 420 / 244 | props.py |
| Prop_Bollard | Sokak mobilyası | D | A | A |  | 130 / 65 | props.py |
| Prop_BusShelter | Sokak mobilyası | D | A | A |  | 216 / 168 | props.py |
| Prop_Campfire | Sokak mobilyası | D | A | A |  | 850 / 296 | landmarks.py |
| Prop_CardboardCarton | Sokak mobilyası | D | A | A |  | 72 | everyday_props.py |
| Prop_Cone | Sokak mobilyası | D | A | A |  | 106 / 54 | props.py |
| Prop_CrushedCan | Sokak mobilyası | D | A | A |  | 120 | everyday_props.py |
| Prop_DispatchKiosk | Sokak mobilyası | D | A | A |  | 148 / 76 | street.py |
| Prop_DolmusSign | Sokak mobilyası | D | A | A |  | 362 / 256 | street.py |
| Prop_FestoonPost | Sokak mobilyası | D | A | A |  | 68 | street.py |
| Prop_FireBarrel | Sokak mobilyası | D | A | A |  | 406 / 151 | street.py |
| Prop_FloodMast | Sokak mobilyası | D | A | A |  | 320 / 101 | street.py |
| Prop_Kiosk | Sokak mobilyası | D | A | A |  | 518 / 232 | props.py |
| Prop_Lifeguard | Sokak mobilyası | D | A | A |  | 332 / 244 | street.py |
| Prop_LotLamp | Sokak mobilyası | D | A | A |  | 122 / 71 | farm.py |
| Prop_Lounger | Sokak mobilyası | D | A | A |  | 162 / 138 | street.py |
| Prop_MetroTotem | Sokak mobilyası | D | A | A |  | 278 / 114 | street.py |
| Prop_NoticeBoard | Sokak mobilyası | D | A | A |  | 130 / 76 | street.py |
| Prop_Parasol | Sokak mobilyası | D | A | A |  | 324 / 232 | landmarks.py |
| Prop_ParkSign | Sokak mobilyası | D | A | A |  | 160 / 88 | props.py |
| Prop_ParkourPad | Sokak mobilyası | D | A | A |  | 170 / 86 | street.py |
| Prop_ParkourPost | Sokak mobilyası | D | A | A |  | 8 | street.py |
| Prop_ParkourStart | Sokak mobilyası | D | A | A |  | 244 / 156 | street.py |
| Prop_PayKiosk | Sokak mobilyası | D | A | A |  | 174 / 82 | street.py |
| Prop_PetBowl | Sokak mobilyası | D | A | A |  | 112 | everyday_props.py |
| Prop_PetDoghouse | Sokak mobilyası | D | A | A |  | 166 / 64 | everyday_props.py |
| Prop_PicnicTable | Sokak mobilyası | D | A | A |  | 168 / 132 | landmarks.py |
| Prop_Planter | Sokak mobilyası | D | A | A |  | 826 / 58 | props.py |
| Prop_QuayLamp | Sokak mobilyası | D | A | A |  | 352 / 251 | props.py |
| Prop_RoadLamp | Sokak mobilyası | D | A | A |  | 166 / 112 | street.py |
| Prop_Sailboat | Araç | D | A | A |  | 300 / 232 | landmarks.py |
| Prop_ShopCounter | İç mekân | D | A | A |  | 360 / 106 | props.py |
| Prop_ShopShelf | İç mekân | D | A | A |  | 938 / 290 | props.py |
| Prop_SimitCart | Sokak mobilyası | D | A | A |  | 1586 / 418 | props.py |
| Prop_SpeedCam | Sokak mobilyası | D | A | A |  | 220 / 82 | street.py |
| Prop_Stanchion | Sokak mobilyası | D | A | A |  | 104 / 65 | street.py |
| Prop_StopTotem | Sokak mobilyası | D | A | A |  | 336 / 206 | street.py |
| Prop_StreetSign | Sokak mobilyası | D | A | A |  | 108 / 81 | street.py |
| Prop_StuntRamp | Sokak mobilyası | D | A | A |  | 382 / 250 | street.py |
| Prop_TeaChair | Sokak mobilyası | D | A | A |  | 366 / 136 | home.py |
| Prop_TrashLitterBag | Sokak mobilyası | D | A | A |  | 136 | everyday_props.py |
| Prop_Umbrella | Sokak mobilyası | D | A | A |  | 80 / 72 | props.py |
| Prop_ValetDesk | Sokak mobilyası | D | A | A |  | 598 / 304 | street.py |
| Prop_VendorStall | Sokak mobilyası | D | A | A |  | 556 / 236 | street.py |
| Prop_WarningTriangle | Sokak mobilyası | D | A | A |  | 144 | everyday_props.py |
| Prop_WheelStop | Sokak mobilyası | D | A | A |  | 76 | farm.py |
| Race_Flood | Sokak mobilyası | D | A | A |  | 938 / 214 | civic.py |
| Race_Gantry | Sokak mobilyası | D | A | A |  | 1788 / 476 | civic.py |
| Race_Kiosk | Sokak mobilyası | D | A | A |  | 304 / 164 | civic.py |
| Race_Pit | Bina | D | A | A |  | 2574 / 1234 | civic.py |
| Race_Stand | Bina | D | A | A |  | 1568 / 344 | civic.py |
| Road_AsphaltPatch | Sokak mobilyası | D | A | A |  | 20 | bridge_infra.py |
| Road_ManholeCover | Sokak mobilyası | D | A | A |  | 260 | bridge_infra.py |
| Road_StormDrain | Sokak mobilyası | D | A | A |  | 142 | bridge_infra.py |
| Road_TactileRamp | Sokak mobilyası | D | A | A |  | 526 | bridge_infra.py |
| Sea_Buoy | Sokak mobilyası | D | A | A |  | 296 / 158 | civic.py |
| Sea_Keeper | Bina | D | A | A |  | 414 / 102 | civic.py |
| Service_Balancer | Endüstriyel | D | A | A |  | 348 / 148 | farm.py |
| Service_Bench | Endüstriyel | D | A | A |  | 474 / 354 | farm.py |
| Service_Brush | Endüstriyel | D | A | A |  | 76 / 40 | farm.py |
| Service_Compressor | Endüstriyel | D | A | A |  | 242 / 154 | farm.py |
| Service_Counter | Endüstriyel | D | A | A |  | 184 / 112 | farm.py |
| Service_Diag | Endüstriyel | D | A | A |  | 74 | farm.py |
| Service_Drum | Endüstriyel | D | A | A |  | 370 / 137 | farm.py |
| Service_Extinguisher | Endüstriyel | D | A | A |  | 119 | farm.py |
| Service_HoseReel | Endüstriyel | D | A | A |  | 200 | farm.py |
| Service_LiftCarriage | Endüstriyel | D | A | A |  | 448 / 288 | farm.py |
| Service_LiftFrame | Endüstriyel | D | A | A |  | 276 / 156 | farm.py |
| Service_OwnBay | Endüstriyel | D | A | A |  | 318 / 162 | farm.py |
| Service_PartBox | Endüstriyel | D | A | A |  | 58 | farm.py |
| Service_Repair0 | Bina | D | A | A |  | 794 / 376 | wk.py |
| Service_Repair1 | Bina | D | A | A |  | 852 / 402 | wk.py |
| Service_Repair2 | Bina | D | A | A |  | 910 / 428 | wk.py |
| Service_Repair3 | Bina | D | A | A |  | 968 / 454 | wk.py |
| Service_Repair4 | Bina | D | A | A |  | 1026 / 480 | wk.py |
| Service_Shelf | Endüstriyel | D | A | A |  | 72 / 72 | farm.py |
| Service_ToolChest | Endüstriyel | D | A | A |  | 306 / 150 | farm.py |
| Service_TyreStack | Endüstriyel | D | A | A |  | 588 / 210 | farm.py |
| Service_Wash0 | Bina | D | A | A |  | 794 / 376 | wk.py |
| Service_Wash1 | Bina | D | A | A |  | 782 / 380 | wk.py |
| Service_Wash2 | Bina | D | A | A |  | 770 / 384 | wk.py |
| Service_Wash3 | Bina | D | A | A |  | 758 / 388 | wk.py |
| Service_Wash4 | Bina | D | A | A |  | 746 / 392 | wk.py |
| Service_Washer | Endüstriyel | D | A | A |  | 332 / 204 | farm.py |
| Ship_Aground | Araç | D | A | A |  | 1677 / 389 | sea.py |
| Ship_Cargo | Araç | D | A | A |  | 6281 / 842 / 782 | sea.py |
| Ship_Gulet | Araç | D | A | A |  | 2297 / 521 | sea.py |
| Ship_Rowboat | Araç | D | A | A |  | 967 / 255 | sea.py |
| Ship_Trawler | Araç | D | A | A |  | 2139 / 359 | sea.py |
| Ship_Yacht | Araç | D | A | A |  | 1323 / 311 | sea.py |
| Shop_Fishmonger | Bina | D | A | A |  | 1082 / 383 | civic.py |
| Site_Bricks | Çiftlik | D | A | A |  | 255 / 138 | farm.py |
| Site_Scaffold | Çiftlik | D | A | A |  | 140 / 140 | farm.py |
| Sport_BallRack | Sokak mobilyası | D | A | A |  | 792 / 288 | bridge_infra.py |
| Sport_Bleacher3Tier | Sokak mobilyası | D | A | A |  | 648 / 456 | bridge_infra.py |
| Sport_TeamDugout | Sokak mobilyası | D | A | A |  | 670 / 266 | bridge_infra.py |
| Street_AvenueLamp | Sokak mobilyası | D | A | A |  | 320 / 96 | street.py |
| Street_BuskSet | Sokak mobilyası | D | A | A |  | 410 / 145 | bus.py |
| Street_HighwayGantry | Sokak mobilyası | D | A | A |  | 1156 / 452 | landmarks.py |
| Street_Pylon | Sokak mobilyası | D | A | A |  | 2388 / 816 | street.py |
| Street_SimitTable | Sokak mobilyası | D | A | A |  | 798 / 208 | bus.py |
| Sultanbeyli_Balcony_CamBalkon | Bina | C | A | A | 2464 | 612 / 289 | fittings.py |
| Sultanbeyli_Balcony_ClassicIron | Bina | C | A | A | 4236 | 724 / 345 | fittings.py |
| Sultanbeyli_Balcony_MasonryCorner | Bina | C | A | A | 1836 | 768 / 382 | fittings.py |
| Sultanbeyli_BlueApartman81 | Ev | C | A | A | 1856 | 2238 / 690 | houses.py |
| Sultanbeyli_BrickConstruction | Bina | C | A | A | 4180 | 2204 / 1080 | houses.py |
| Sultanbeyli_CoralHouse | Ev | C | A | A | 1088 | 1072 / 250 | houses.py |
| Sultanbeyli_CornerShop95 | Ev | C | A | A | 744 | 730 / 274 | houses.py |
| Sultanbeyli_Dumpster | Sokak mobilyası | C | A | A | 440 | 416 / 208 | fittings.py |
| Sultanbeyli_Garage73_LilacGate | Ev | C | A | A | 612 | 576 / 322 | houses.py |
| Sultanbeyli_GreyPinkHouse46 | Ev | C | A | A | 1740 | 4376 / 614 | houses.py |
| Sultanbeyli_HalfBrickHouse | Ev | C | A | A | 1216 | 1496 / 528 | houses.py |
| Sultanbeyli_House66South_Hafsa | Ev | C | A | A | 2136 | 3508 / 634 | houses.py |
| Sultanbeyli_House66_Yellow | Ev | C | A | A | 2016 | 5768 / 514 | houses.py |
| Sultanbeyli_House81_Rose | Ev | C | A | A | 1720 | 2255 / 491 | houses.py |
| Sultanbeyli_HzOsmanCamii | Özel yapı | C | A | A | 18702 | 29459 / 7183 | faith.py |
| Sultanbeyli_MahalleApartman | Bina | C | A | A | 924 | 1810 / 418 | houses.py |
| Sultanbeyli_ModernApartman | Bina | C | A | A | 1932 | 5364 / 512 | houses.py |
| Sultanbeyli_PeachCornerHouse | Ev | C | A | A | 1188 | 1045 / 279 | houses.py |
| Sultanbeyli_PinkApartman | Bina | C | A | A | 1320 | 1820 / 430 | houses.py |
| Sultanbeyli_RustGarage63 | Ev | C | A | A | 788 | 596 / 252 | houses.py |
| Sultanbeyli_Selman48_House | Ev | C | A | A | 3216 | 7856 / 762 | houses.py |
| Sultanbeyli_Shop58_ArchGate | Ev | C | A | A | 1196 | 698 / 306 | houses.py |
| Sultanbeyli_WhiteVillaEast | Ev | C | A | A | 1184 | 2570 / 716 | houses.py |
| Sultanbeyli_YellowApartman | Bina | C | A | A | 1492 | 5202 / 498 | houses.py |
| Tool_FoamCannon | İç mekân | D | A | A |  | 296 / 148 | everyday_props.py |
| Tool_ObdScanner | İç mekân | D | A | A |  | 202 / 74 | everyday_props.py |
| Tool_PolisherPad | İç mekân | D | A | A |  | 240 / 75 | everyday_props.py |
| Tool_PressureLance | İç mekân | D | A | A |  | 158 / 85 | everyday_props.py |
| Tool_RatchetWrench | İç mekân | D | A | A |  | 226 / 98 | everyday_props.py |
| Tool_SprayGun | İç mekân | D | A | A |  | 344 / 177 | everyday_props.py |
| Tool_WorkLamp | İç mekân | D | A | A |  | 136 / 52 | everyday_props.py |
| Track_Gantry | Sokak mobilyası | D | A | A |  | 1312 / 336 | landmarks.py |
| Tree_Bush | Doğa | D | A | A |  | 1056 / 60 | props.py |
| Vehicle_Ferry | Araç | D | A | A |  | 2718 / 595 | props.py |
| Vehicle_Tram | Araç | D | A | A |  | 1028 / 580 | props.py |
| Wash_Apron | Yol ve zemin | D | A | A |  | 160 | fittings.py |

## Korunan modeller

S ve A seviyesindeki mevcut modellerin biçimi değiştirilmedi. Ağır olanlara uzaklık için Unity Mesh LOD açıldı (`Editor/HeavyModelMeshLod.cs`).

## Gerçekçilik turu

78 model yeniden üretildi ya da ayrıntılandırıldı. Eski FBX sürümleri git geçmişinde; dosya yolları ve GUID değerleri aynı kaldı.

| Model | Kategori | Eski yol | Yeni yol | Üçgen önce | Üçgen yeni | Malzeme | Doku | Blender kaynağı | Sınama |
|---|---|---|---|---|---|---|---|---|---|
| City_2A | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_2A.fbx` | 1450 / 432 | 1985 / 432 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_2B | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_2B.fbx` | 1328 / 426 | 1739 / 426 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_2C | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_2C.fbx` | 1256 / 434 | 2151 / 434 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_2D | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_2D.fbx` | 1430 / 478 | 2174 / 478 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_2E | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_2E.fbx` | 1430 / 452 | 2025 / 452 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3A | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3A.fbx` | 2220 / 628 | 2917 / 628 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3AS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3AS.fbx` | 2390 / 626 | 3593 / 626 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3B | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3B.fbx` | 1974 / 582 | 3132 / 582 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3BS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3BS.fbx` | 2120 / 580 | 2671 / 580 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3C | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3C.fbx` | 1816 / 600 | 2628 / 600 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3CS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3CS.fbx` | 1950 / 598 | 2944 / 598 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3D | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3D.fbx` | 2088 / 658 | 3206 / 658 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3DS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3DS.fbx` | 2226 / 656 | 3553 / 656 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3E | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3E.fbx` | 2188 / 660 | 2867 / 660 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_3ES | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_3ES.fbx` | 2352 / 658 | 2803 / 658 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4A | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4A.fbx` | 2950 / 842 | 4162 / 842 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4AS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4AS.fbx` | 3106 / 840 | 4357 / 840 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4B | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4B.fbx` | 2620 / 738 | 4043 / 738 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4BS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4BS.fbx` | 2752 / 736 | 3724 / 736 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4C | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4C.fbx` | 2376 / 766 | 3610 / 766 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4CS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4CS.fbx` | 2512 / 764 | 3564 / 764 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4D | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4D.fbx` | 2746 / 838 | 4564 / 838 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4DS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4DS.fbx` | 2896 / 836 | 4415 / 836 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4E | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4E.fbx` | 2946 / 868 | 3921 / 868 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_4ES | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_4ES.fbx` | 3114 / 866 | 4149 / 866 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5A | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5A.fbx` | 3720 / 1038 | 4891 / 1038 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5AS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5AS.fbx` | 3882 / 1036 | 5108 / 1036 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5B | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5B.fbx` | 3266 / 894 | 4649 / 894 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5BS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5BS.fbx` | 3402 / 892 | 5200 / 892 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5C | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5C.fbx` | 2936 / 932 | 4816 / 932 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5CS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5CS.fbx` | 3094 / 930 | 5520 / 930 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5D | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5D.fbx` | 3404 / 1018 | 5977 / 1018 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5DS | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5DS.fbx` | 3536 / 1016 | 6006 / 1016 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5E | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5E.fbx` | 3704 / 1076 | 4793 / 1076 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| City_5ES | Bina | aynı | `Assets/GRIDROAM/Resources/WorldKit/City_5ES.fbx` | 3832 / 1074 | 4981 / 1074 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/city.py` | oyunda görüldü (sokak ve kuşbakışı) |
| Street_AvenueLamp | Altyapı | sahnedeki Lamp_* parçaları | `Assets/GRIDROAM/Resources/WorldKit/Street_AvenueLamp.fbx` | sahne parçaları (4 mesh) | 320 / 96 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/street.py` | oyunda görüldü |
| Street_Pylon | Altyapı | Assets/GRIDROAM/Art/Models/…/Sultanbeyli_HighVoltagePylon.fbx | `Assets/GRIDROAM/Resources/WorldKit/Street_Pylon.fbx` | 1532 | 2388 / 816 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/street.py` | oyunda görüldü |
| Car_Sedan | Araç | aynı | `Assets/GRIDROAM/Art/Models/Blender/Car_Sedan.fbx` | 4414 | 7744 | 6 (SUV 7), eski sıra korundu | yok (malzeme rengi) | `scripts/blender/generate_cars_v2.py` | oyunda: park, sürüş, boya, cam filmi, kokpit, dyno |
| Car_Hatchback | Araç | aynı | `Assets/GRIDROAM/Art/Models/Blender/Car_Hatchback.fbx` | 4400 | 7680 | 6 (SUV 7), eski sıra korundu | yok (malzeme rengi) | `scripts/blender/generate_cars_v2.py` | Blender önizlemesi; oyun içi yakın çekim yok |
| Car_SportsCoupe | Araç | aynı | `Assets/GRIDROAM/Art/Models/Blender/Car_SportsCoupe.fbx` | 4410 | 7546 | 6 (SUV 7), eski sıra korundu | yok (malzeme rengi) | `scripts/blender/generate_cars_v2.py` | Blender önizlemesi; oyun içi yakın çekim yok |
| Car_SUV | Araç | aynı | `Assets/GRIDROAM/Art/Models/Blender/Car_SUV.fbx` | 4352 | 8812 | 6 (SUV 7), eski sıra korundu | yok (malzeme rengi) | `scripts/blender/generate_cars_v2.py` | Blender önizlemesi; oyun içi yakın çekim yok |
| Car_Pickup | Araç | aynı | `Assets/GRIDROAM/Art/Models/Blender/Car_Pickup.fbx` | 4354 | 7948 | 6 (SUV 7), eski sıra korundu | yok (malzeme rengi) | `scripts/blender/generate_cars_v2.py` | oyunda görüldü |
| Car_DeliveryVan | Araç | aynı | `Assets/GRIDROAM/Art/Models/Blender/Car_DeliveryVan.fbx` | 4002 | 7672 | 6 (SUV 7), eski sıra korundu | yok (malzeme rengi) | `scripts/blender/generate_cars_v2.py` | Blender önizlemesi; oyun içi yakın çekim yok |
| OW_CustomerCar | Araç | aynı | `Assets/GRIDROAM/Resources/OurWorldLife/OW_CustomerCar.fbx` | 5182 + 4×596 | sedan gövdesi + 4×596 | 8, eski sıra korundu | ortak normal dokular | `scripts/blender/generate_cars_v2.py` | oyunda: galeri |
| Dolphin | Deniz canlısı | Scripts/Diving/MarineModels.cs (kod) | `Assets/GRIDROAM/Resources/MarineLife/Dolphin.fbx` | kodla kurulan mesh | 6480 | dalış malzemesi (ortak) | yok (vertex rengi) | `scripts/blender/generate_marine_life.py` | oyunda: dalış |
| Shark | Deniz canlısı | Scripts/Diving/MarineModels.cs (kod) | `Assets/GRIDROAM/Resources/MarineLife/Shark.fbx` | kodla kurulan mesh | 7636 | dalış malzemesi (ortak) | yok (vertex rengi) | `scripts/blender/generate_marine_life.py` | oyunda: dalış |
| Whale | Deniz canlısı | Scripts/Diving/MarineModels.cs (kod) | `Assets/GRIDROAM/Resources/MarineLife/Whale.fbx` | kodla kurulan mesh | 7416 | dalış malzemesi (ortak) | yok (vertex rengi) | `scripts/blender/generate_marine_life.py` | oyunda: dalış |
| Turtle | Deniz canlısı | Scripts/Diving/DiveLife.cs (kod) | `Assets/GRIDROAM/Resources/MarineLife/Turtle.fbx` | kodla kurulan mesh | 9448 (5 parça) | dalış malzemesi (ortak) | yok (vertex rengi) | `scripts/blender/generate_marine_life.py` | oyunda: dalış |
| TR_Cinar | Ağaç ve bitki | aynı | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_Cinar.fbx` | 2648 / 784 / 6 | 2648 / 784 / 6 | GRIDROAM/Foliage | TR_LeafAtlas_Albedo 1024 (ortak), billboard | `scripts/blender/generate_flora_v2.py` | oyunda görüldü |
| TR_Selvi | Ağaç ve bitki | aynı | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_Selvi.fbx` | 1336 / 480 / 6 | 1336 / 480 / 6 | GRIDROAM/Foliage | TR_LeafAtlas_Albedo 1024 (ortak), billboard | `scripts/blender/generate_flora_v2.py` | oyunda görüldü |
| TR_FistikCami | Ağaç ve bitki | aynı | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_FistikCami.fbx` | 1652 / 660 / 6 | 1652 / 660 / 6 | GRIDROAM/Foliage | TR_LeafAtlas_Albedo 1024 (ortak), billboard | `scripts/blender/generate_flora_v2.py` | oyunda görüldü |
| TR_GrassClump | Ağaç ve bitki | aynı | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_GrassClump.fbx` | aynı | aynı | GRIDROAM/Foliage | TR_LeafAtlas_Albedo 1024 (ortak), billboard | `scripts/blender/generate_flora_v2.py` | oyunda görüldü |
| TR_Shrub | Ağaç ve bitki | Assets/GRIDROAM/Resources/…/OW_BushCluster.fbx | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_Shrub.fbx` | plastik görünüşlü eski çalı | 176 / 60 | GRIDROAM/Foliage | TR_LeafAtlas_Albedo (ortak) | `scripts/blender/generate_flora_v2.py` | oyunda görüldü |
| TR_ShrubFlower | Ağaç ve bitki | Assets/GRIDROAM/Resources/…/OW_FloweringShrub.fbx | `Assets/GRIDROAM/Resources/OurWorldTrees/TR_ShrubFlower.fbx` | plastik görünüşlü eski çalı | 176 / 60 | GRIDROAM/Foliage | TR_LeafAtlas_Albedo (ortak) | `scripts/blender/generate_flora_v2.py` | oyunda görüldü |
| OW_PoliceCruiser | Araç | aynı | `Assets/GRIDROAM/Resources/OurWorldLife/OW_PoliceCruiser.fbx` | 16078 | 15174 | OurWorldModelLibrary araç malzemeleri | yok | `scripts/blender/generate_vehicles_v2.py` | oyunda görüldü (park hâlinde) |
| OW_Motorcycle | Araç | aynı | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Motorcycle.fbx` | 6364 | 14030 | OurWorldModelLibrary araç malzemeleri | yok | `scripts/blender/generate_vehicles_v2.py` | oyunda görüldü |
| OW_FarmTractor | Araç | aynı | `Assets/GRIDROAM/Resources/OurWorldLife/OW_FarmTractor.fbx` | 19352 | 22522 | OurWorldModelLibrary araç malzemeleri | yok | `scripts/blender/generate_vehicles_v2.py` | yalnız Blender önizlemesinde görüldü |
| OW_Bicycle | Araç | aynı | `Assets/GRIDROAM/Resources/OurWorldLife/OW_Bicycle.fbx` | 5404 | 8798 | OurWorldModelLibrary araç malzemeleri | yok | `scripts/blender/generate_vehicles_v2.py` | oyunda görüldü |
| Interior_TurkishSofaL | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_TurkishSofaL.fbx` | 1040 | 2580 / 1234 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda görüldü |
| Interior_TurkishTeaTable | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_TurkishTeaTable.fbx` | 1120 | 2182 / 888 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda görüldü |
| Interior_TurkishRugKilim | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_TurkishRugKilim.fbx` | 360 | 1990 / 492 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | yalnız Blender önizlemesinde görüldü |
| Interior_DiningSet | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_DiningSet.fbx` | 2032 | 3176 / 1532 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | yalnız Blender önizlemesinde görüldü |
| Interior_StudyDesk | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_StudyDesk.fbx` | 756 | 2314 / 863 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda görüldü |
| Interior_BedroomSet | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_BedroomSet.fbx` | 656 | 3416 / 1534 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda uzaktan görüldü |
| Interior_MarketShelf | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_MarketShelf.fbx` | 2100 | 5074 / 2726 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | yalnız Blender önizlemesinde görüldü |
| Interior_PlumberBench | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Interior_PlumberBench.fbx` | 780 | 1880 / 744 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | yalnız Blender önizlemesinde görüldü |
| OW_HomeLuxurySofaSet | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/OW_HomeLuxurySofaSet.fbx` | 3664 | 5300 / 2058 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda görüldü |
| OW_HomeMediaAndConsole | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/OW_HomeMediaAndConsole.fbx` | 1592 | 1918 / 530 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda görüldü |
| OW_HomeAquariumAndPlant | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/OW_HomeAquariumAndPlant.fbx` | 2184 | 1904 / 384 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda görüldü |
| OW_HomeBackyardMangal | İç mekân | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/OW_HomeBackyardMangal.fbx` | 3196 | 8034 / 2145 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/home.py` | oyunda görüldü |
| Sultanbeyli_HzOsmanCamii | Anıt | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Sultanbeyli_HzOsmanCamii.fbx` | 18702 | 29459 / 7183 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/faith.py` | oyunda görüldü |
| Mosque_InteriorProps | Anıt | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Mosque_InteriorProps.fbx` | 2860 | 7500 / 2014 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/faith.py` | oyunda görüldü |
| Mosque_Sadirvan | Anıt | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Mosque_Sadirvan.fbx` | 3140 | 6672 / 1968 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/faith.py` | oyunda görüldü |
| Land_AydosCastle | Anıt | eski FBX yerinde | `Assets/GRIDROAM/Resources/WorldKit/Land_AydosCastle.fbx` | 13340 | 13380 / 3358 | WK_Shared | WK_Detail (ortak) | `scripts/blender/worldkit/faith.py` | oyunda görüldü |
| Octopus | Deniz canlısı | kod | `Assets/GRIDROAM/Resources/MarineLife/Octopus.fbx` | kodda kuruluyordu | 9236 | GRIDROAM/DiveCreature | yok (köşe rengi) | `scripts/blender/generate_marine_life.py` | dalış botunda görüldü |
| Lobster | Deniz canlısı | kod | `Assets/GRIDROAM/Resources/MarineLife/Lobster.fbx` | kodda kuruluyordu | 7856 | GRIDROAM/DiveCreature | yok (köşe rengi) | `scripts/blender/generate_marine_life.py` | dalış botunda görüldü |
| Swordfish | Deniz canlısı | kod | `Assets/GRIDROAM/Resources/MarineLife/Swordfish.fbx` | kodda kuruluyordu | 5724 | GRIDROAM/DiveCreature | yok (köşe rengi) | `scripts/blender/generate_marine_life.py` | dalış botunda görüldü |
| Jellyfish | Deniz canlısı | kod | `Assets/GRIDROAM/Resources/MarineLife/Jellyfish.fbx` | kodda kuruluyordu | 4732 | GRIDROAM/DiveCreature | yok (köşe rengi) | `scripts/blender/generate_marine_life.py` | dalış botunda görüldü |
