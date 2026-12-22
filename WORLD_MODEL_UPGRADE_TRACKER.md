# GRIDROAM – Model yükseltme takibi

> `scripts/blender/worldkit/world_docs.py` ile üretilir.

**İlerleme: 366 / 366 WorldKit modeli modellendi, dışa aktarıldı ve oyuna bağlandı (%100).** Bilinçli olarak basit bırakılan eldeki küçük eşyalar `WORLD_MODEL_QA.md` içinde yazılı. Cihaz testi yapılmadı (bkz. `WORLD_PERFORMANCE_REPORT.md`).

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
| Biz_Pavilion | Bina | D | A | A |  | 795 / 340 | street.py |
| Biz_Table | Sokak mobilyası | D | A | A |  | 284 / 225 | street.py |
| Bld_Booth | Bina | D | A | A |  | 228 / 90 | props.py |
| Bld_Hotel | Bina | D | A | A |  | 4654 / 1312 | props.py |
| Boardwalk_74x7 | Bina | D | A | A |  | 1260 / 102 | wk.py |
| Bus_Body | Araç | D | A | A |  | 4076 / 1984 | bus.py |
| Bus_Door | Araç | D | A | A |  | 188 | bus.py |
| Bus_Steer | Araç | D | A | A |  | 246 | bus.py |
| Bus_Wheel | Araç | D | A | A |  | 744 / 192 | bus.py |
| City_2A | Bina | D | A | A |  | 1450 / 432 | city.py |
| City_2B | Bina | D | A | A |  | 1328 / 426 | city.py |
| City_2C | Bina | D | A | A |  | 1256 / 434 | city.py |
| City_2D | Bina | D | A | A |  | 1430 / 478 | city.py |
| City_2E | Bina | D | A | A |  | 1430 / 452 | city.py |
| City_3A | Bina | D | A | A |  | 2220 / 628 | city.py |
| City_3AS | Bina | D | A | A |  | 2390 / 626 | city.py |
| City_3B | Bina | D | A | A |  | 1974 / 582 | city.py |
| City_3BS | Bina | D | A | A |  | 2120 / 580 | city.py |
| City_3C | Bina | D | A | A |  | 1816 / 600 | city.py |
| City_3CS | Bina | D | A | A |  | 1950 / 598 | city.py |
| City_3D | Bina | D | A | A |  | 2088 / 658 | city.py |
| City_3DS | Bina | D | A | A |  | 2226 / 656 | city.py |
| City_3E | Bina | D | A | A |  | 2188 / 660 | city.py |
| City_3ES | Bina | D | A | A |  | 2352 / 658 | city.py |
| City_4A | Bina | D | A | A |  | 2950 / 842 | city.py |
| City_4AS | Bina | D | A | A |  | 3106 / 840 | city.py |
| City_4B | Bina | D | A | A |  | 2620 / 738 | city.py |
| City_4BS | Bina | D | A | A |  | 2752 / 736 | city.py |
| City_4C | Bina | D | A | A |  | 2376 / 766 | city.py |
| City_4CS | Bina | D | A | A |  | 2512 / 764 | city.py |
| City_4D | Bina | D | A | A |  | 2746 / 838 | city.py |
| City_4DS | Bina | D | A | A |  | 2896 / 836 | city.py |
| City_4E | Bina | D | A | A |  | 2946 / 868 | city.py |
| City_4ES | Bina | D | A | A |  | 3114 / 866 | city.py |
| City_5A | Bina | D | A | A |  | 3720 / 1038 | city.py |
| City_5AS | Bina | D | A | A |  | 3882 / 1036 | city.py |
| City_5B | Bina | D | A | A |  | 3266 / 894 | city.py |
| City_5BS | Bina | D | A | A |  | 3402 / 892 | city.py |
| City_5C | Bina | D | A | A |  | 2936 / 932 | city.py |
| City_5CS | Bina | D | A | A |  | 3094 / 930 | city.py |
| City_5D | Bina | D | A | A |  | 3404 / 1018 | city.py |
| City_5DS | Bina | D | A | A |  | 3536 / 1016 | city.py |
| City_5E | Bina | D | A | A |  | 3704 / 1076 | city.py |
| City_5ES | Bina | D | A | A |  | 3832 / 1074 | city.py |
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
| Dist_Mosque | Özel yapı | D | A | A |  | 4881 / 2244 | civic.py |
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
| Farm_GreenhouseFrame | Çiftlik | D | A | A |  | 1782 / 706 | farm.py |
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
| Home_Chest | İç mekân | D | A | A |  | 206 / 131 | mall.py |
| Home_Drawer | İç mekân | D | A | A |  | 346 / 187 | mall.py |
| Home_Dress | Ev | D | A | A |  | 2064 / 1854 | fittings.py |
| Home_Wardrobe | İç mekân | D | A | A |  | 298 / 118 | mall.py |
| Ind_Workshop | Endüstriyel | D | A | A |  | 1264 / 350 | landmarks.py |
| Interior_BathroomSet | İç mekân | C | A | A | 696 | 644 / 257 | fittings.py |
| Interior_DrinkFridge | İç mekân | C | A | A | 876 | 942 / 206 | fittings.py |
| Interior_GarageTools | İç mekân | C | A | A | 928 | 888 / 397 | fittings.py |
| Interior_KombiDisplay | İç mekân | C | A | A | 1080 | 770 / 273 | fittings.py |
| Interior_MarketCounter | İç mekân | C | A | A | 600 | 340 / 212 | fittings.py |
| Interior_TurkishKitchen | İç mekân | C | A | A | 848 | 996 / 467 | fittings.py |
| Interior_TvUnitVitrin | İç mekân | C | A | A | 720 | 519 / 218 | fittings.py |
| Interior_Wardrobe | İç mekân | C | A | A | 360 | 256 / 134 | fittings.py |
| Istanbul_ATM | Sokak mobilyası | C | A | A | 312 | 318 / 94 | fittings.py |
| Istanbul_SimitCart | Sokak mobilyası | C | A | A | 2276 | 1586 / 418 | fittings.py |
| Land_BazaarGate | Özel yapı | D | A | A |  | 500 / 300 | landmarks.py |
| Land_BazaarWing | Özel yapı | D | A | A |  | 4440 / 2002 | landmarks.py |
| Land_BlueMosque | Özel yapı | D | A | A |  | 4979 / 3499 | landmarks.py |
| Land_BullStatue | Özel yapı | D | A | A |  | 688 / 334 | landmarks.py |
| Land_ClockTowerCoast | Özel yapı | D | A | A |  | 3802 / 1057 | landmarks.py |
| Land_EagleMonument | Özel yapı | D | A | A |  | 396 / 224 | landmarks.py |
| Land_GalataTower | Özel yapı | D | A | A |  | 3153 / 1520 | landmarks.py |
| Land_KizKulesi | Özel yapı | D | A | A |  | 3384 / 1471 | landmarks.py |
| Land_Lighthouse | Özel yapı | D | A | A |  | 884 / 461 | landmarks.py |
| Land_Obelisk | Özel yapı | D | A | A |  | 314 / 98 | landmarks.py |
| Land_PierHall | Bina | D | A | A |  | 988 / 337 | landmarks.py |
| Land_PierPavilion | Özel yapı | D | A | A |  | 1340 / 745 | landmarks.py |
| Land_PoolRim | Sokak mobilyası | D | A | A |  | 584 / 338 | landmarks.py |
| Look_Tower | Özel yapı | D | A | A |  | 1146 / 805 | landmarks.py |
| Mall_AirHockey | İç mekân | D | A | A |  | 510 / 250 | mall.py |
| Mall_Arcade | İç mekân | D | A | A |  | 309 / 104 | mall.py |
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
| Mall_InfoDesk | İç mekân | D | A | A |  | 890 / 379 | mall.py |
| Mall_LoungeBar | İç mekân | D | A | A |  | 1668 / 224 | mall.py |
| Mall_Mannequin | İç mekân | D | A | A |  | 626 / 289 | mall.py |
| Mall_Mirror | İç mekân | D | A | A |  | 38 / 14 | mall.py |
| Mall_Pastry | İç mekân | D | A | A |  | 458 / 86 | mall.py |
| Mall_Pergola | İç mekân | D | A | A |  | 988 / 380 | mall.py |
| Mall_Planter | İç mekân | D | A | A |  | 382 / 234 | mall.py |
| Mall_Popcorn | İç mekân | D | A | A |  | 320 / 252 | mall.py |
| Mall_Rack | İç mekân | D | A | A |  | 850 / 250 | mall.py |
| Mall_RoofKiosk | İç mekân | D | A | A |  | 898 / 376 | mall.py |
| Mall_RoofPlanter | İç mekân | D | A | A |  | 296 / 132 | mall.py |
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
| Nat_Islet | Doğa | D | A | A |  | 800 / 200 | landmarks.py |
| Park_Board | Tabela | D | A | A |  | 102 | civic.py |
| Park_FlowerBed | Doğa | D | A | A |  | 866 / 258 | civic.py |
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
| Prop_Bench | Sokak mobilyası | D | A | A |  | 252 / 160 | props.py |
| Prop_Binocular | Sokak mobilyası | D | A | A |  | 420 / 244 | props.py |
| Prop_Bollard | Sokak mobilyası | D | A | A |  | 130 / 65 | props.py |
| Prop_BusShelter | Sokak mobilyası | D | A | A |  | 216 / 168 | props.py |
| Prop_Campfire | Sokak mobilyası | D | A | A |  | 310 / 296 | landmarks.py |
| Prop_Cone | Sokak mobilyası | D | A | A |  | 106 / 54 | props.py |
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
| Prop_PicnicTable | Sokak mobilyası | D | A | A |  | 168 / 132 | landmarks.py |
| Prop_Planter | Sokak mobilyası | D | A | A |  | 274 / 58 | props.py |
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
| Prop_StuntRamp | Sokak mobilyası | D | A | A |  | 296 / 208 | street.py |
| Prop_Umbrella | Sokak mobilyası | D | A | A |  | 80 / 72 | props.py |
| Prop_ValetDesk | Sokak mobilyası | D | A | A |  | 598 / 304 | street.py |
| Prop_VendorStall | Sokak mobilyası | D | A | A |  | 556 / 236 | street.py |
| Prop_WheelStop | Sokak mobilyası | D | A | A |  | 76 | farm.py |
| Race_Flood | Sokak mobilyası | D | A | A |  | 938 / 214 | civic.py |
| Race_Gantry | Sokak mobilyası | D | A | A |  | 1788 / 476 | civic.py |
| Race_Kiosk | Sokak mobilyası | D | A | A |  | 304 / 164 | civic.py |
| Race_Pit | Bina | D | A | A |  | 2574 / 1234 | civic.py |
| Race_Stand | Bina | D | A | A |  | 1568 / 344 | civic.py |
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
| Site_Bricks | Çiftlik | D | A | A |  | 255 / 138 | farm.py |
| Site_Scaffold | Çiftlik | D | A | A |  | 140 / 140 | farm.py |
| Street_BuskSet | Sokak mobilyası | D | A | A |  | 930 / 462 | bus.py |
| Street_HighwayGantry | Sokak mobilyası | D | A | A |  | 1156 / 452 | landmarks.py |
| Street_SimitTable | Sokak mobilyası | D | A | A |  | 798 / 208 | bus.py |
| Sultanbeyli_Balcony_CamBalkon | Bina | C | A | A | 2464 | 418 / 289 | fittings.py |
| Sultanbeyli_Balcony_ClassicIron | Bina | C | A | A | 4236 | 724 / 345 | fittings.py |
| Sultanbeyli_Balcony_MasonryCorner | Bina | C | A | A | 1836 | 640 / 382 | fittings.py |
| Sultanbeyli_BlueApartman81 | Ev | C | A | A | 1856 | 2238 / 690 | houses.py |
| Sultanbeyli_BrickConstruction | Bina | C | A | A | 4180 | 2204 / 1080 | houses.py |
| Sultanbeyli_CoralHouse | Ev | C | A | A | 1088 | 1072 / 250 | houses.py |
| Sultanbeyli_CornerShop95 | Ev | C | A | A | 744 | 730 / 274 | houses.py |
| Sultanbeyli_Dumpster | Sokak mobilyası | C | A | A | 440 | 416 / 208 | fittings.py |
| Sultanbeyli_Garage73_LilacGate | Ev | C | A | A | 612 | 576 / 322 | houses.py |
| Sultanbeyli_GreyPinkHouse46 | Ev | C | A | A | 1740 | 2440 / 614 | houses.py |
| Sultanbeyli_HalfBrickHouse | Ev | C | A | A | 1216 | 1496 / 528 | houses.py |
| Sultanbeyli_House66South_Hafsa | Ev | C | A | A | 2136 | 1908 / 634 | houses.py |
| Sultanbeyli_House66_Yellow | Ev | C | A | A | 2016 | 1794 / 514 | houses.py |
| Sultanbeyli_House81_Rose | Ev | C | A | A | 1720 | 2255 / 491 | houses.py |
| Sultanbeyli_MahalleApartman | Bina | C | A | A | 924 | 1810 / 418 | houses.py |
| Sultanbeyli_ModernApartman | Bina | C | A | A | 1932 | 2234 / 508 | houses.py |
| Sultanbeyli_PeachCornerHouse | Ev | C | A | A | 1188 | 1045 / 279 | houses.py |
| Sultanbeyli_PinkApartman | Bina | C | A | A | 1320 | 1820 / 430 | houses.py |
| Sultanbeyli_RustGarage63 | Ev | C | A | A | 788 | 596 / 252 | houses.py |
| Sultanbeyli_Selman48_House | Ev | C | A | A | 3216 | 1846 / 660 | houses.py |
| Sultanbeyli_Shop58_ArchGate | Ev | C | A | A | 1196 | 770 / 378 | houses.py |
| Sultanbeyli_WhiteVillaEast | Ev | C | A | A | 1184 | 2570 / 716 | houses.py |
| Sultanbeyli_YellowApartman | Bina | C | A | A | 1492 | 2036 / 498 | houses.py |
| Track_Gantry | Sokak mobilyası | D | A | A |  | 1312 / 336 | landmarks.py |
| Tree_Bush | Doğa | D | A | A |  | 60 / 60 | props.py |
| Vehicle_Ferry | Araç | D | A | A |  | 2718 / 595 | props.py |
| Vehicle_Tram | Araç | D | A | A |  | 1028 / 580 | props.py |
| Wash_Apron | Yol ve zemin | D | A | A |  | 160 | fittings.py |

## Korunan modeller

S ve A seviyesindeki mevcut modellerin biçimi değiştirilmedi. Ağır olanlara uzaklık için Unity Mesh LOD açıldı (`Editor/HeavyModelMeshLod.cs`).
