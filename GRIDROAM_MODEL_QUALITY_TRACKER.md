# GRIDROAM: Model Kalite Takibi

Tarih: 2027-01-01. Yol: `Assets/GRIDROAM/Resources/WorldKit/<ad>.fbx`. Kaynak: `scripts/blender/worldkit/` (`streetscape.py`, `estate.py`, `quest.py`, `city.py`).

Yeni modellerin hepsi tek ortak malzeme (`WK_Shared`) kullanır ve kendi dokusu yoktur (ek doku maliyeti 0). Üçgenler LOD0 / LOD1 / LOD2 sırasıyladır. "Görüldü" = Unity oyun görüntüsünde bakıldı.

## Yeniden yapılanlar

| Model | Yerine geçtiği | Sorun | Üçgen önce | Üçgen sonra | Eski doku | Görüldü | Durum |
|---|---|---|--:|---|---|---|---|
| Street_Fountain | OW_IstanbulFountain | kaba kubbe, sığ tekne | 2760 | 7036 / 1894 / 368 | 512 px | 1/3/10/30/60 m, gündüz-gece-yağmur | bitti |
| Street_SimitCart | OW_SimitCart | farklı malzeme dili | 3528 | 4356 / 1040 / 60 | 512 px | evet | bitti |
| Street_TeaSet | OW_TeaGardenSet | parlak, ağır | 2792 | 2420 / 618 / 54 | 512 px | evet | bitti |
| Street_FlowerTrough | OW_FlowerPlanter | gevşek çiçek yumakları | 1716 | 3032 / 266 / 20 | 512 px | evet | bitti |
| Street_Lantern | OW_IstanbulLantern | düz pirinç | 2034 | 642 / 311 | 0 | evet | bitti |
| Street_Tente | OW_ShopAwning | plastik görünüm | 1184 | 352 / 146 / 6 | 0 | evet | bitti |
| Street_MetroEntrance | OW_M5MetroEntrance | plastik görünüm | 4312 | 4242 / 1456 / 90 | 0 | evet | bitti |
| Sport_Springboard | OW_DivingBoard | kutu gövde | 1512 | 712 / 292 / 22 | 0 | evet | bitti |
| Wash_Gantry | GantryArch | primitif | 968 | 1812 / 370 / 60 | 0 | evet | bitti |
| Wash_BrushTop | TopBrushRoller | silindir | 752 | 3204 / 260 | 0 | evet | bitti |
| Wash_BrushSide | BrushRollerL/R | silindir | 660 | 2196 / 260 | 0 | evet | bitti |

## Kodla kurulan kutuların yerine gelenler

| Model | Önceki hâli | Üçgen sonra | Görüldü | Durum |
|---|---|---|---|---|
| Signal_Mast | trafik direği: primitif | 718 / 199 / 20 | evet | bitti |
| Signal_Head | ışık kafası: primitif (132 üçgen) | 752 / 223 / 24 | evet | bitti |
| Signal_Ped | yaya ışığı: primitif | 384 / 134 / 12 | evet | bitti |
| Signal_CrossSign | geçit levhası | 87 / 23 | evet | bitti |
| Dist_Kitabe | cami kitabesi: düz kutu | 306 / 50 | evet | bitti |
| Sign_StreetPole | sokak tabelası direği: kutu | 302 / 75 | evet | bitti |
| Sign_StreetPlate | sokak tabelası levhası: kutu | 72 / 32 | evet | bitti |
| Estate_Cabin | satılık ev: kutu | 4910 / 258 / 34 | evet | bitti |
| Estate_Residence | satılık ev: kutu | 1488 / 314 / 66 | evet | bitti |
| Estate_Villa | satılık ev: kutu | 3278 / 696 / 70 | evet | bitti |
| Estate_Deck | veranda: kutu | 348 / 174 / 52 | evet | bitti |
| Estate_PoolRim | havuz kenarı: kutu | 266 / 74 | evet | bitti |
| Biz_Showroom | oto galeri: kutular | 3394 / 1362 / 262 | evet | bitti |
| Quest_Crates | görev kasası: küp | 848 / 152 | evet | bitti |
| Quest_Bundle | görev bohçası: küp | 554 / 138 | evet | bitti |
| Quest_Toolbox | alet çantası: küp | 516 / 70 | evet | bitti |
| Quest_Ledger | veresiye defteri: küp | 354 / 56 | kısmen (bank önünü kapatıyor) | bitti |

## Değişen mevcut modeller

| Model | Değişiklik | Önce | Sonra |
|---|---|---|---|
| City_2A | parmaklık, yan pencere, klima, kablo | 2021 / 432 / 64 | 3109 / 456 / 76 |
| City_2B | parmaklık, yan pencere, klima, kablo | 1811 / 426 / 110 | 2899 / 450 / 122 |
| City_2C | parmaklık, yan pencere, klima, kablo | 2054 / 434 / 124 | 3142 / 458 / 136 |
| City_2D | parmaklık, yan pencere, klima, kablo | 2156 / 478 / 128 | 3244 / 502 / 140 |
| City_2E | parmaklık, yan pencere, klima, kablo | 2097 / 452 / 144 | 3185 / 476 / 156 |
| City_3A | parmaklık, yan pencere, klima, kablo | 2861 / 628 / 100 | 4157 / 660 / 116 |
| City_3AS | parmaklık, yan pencere, klima, kablo | 3619 / 626 / 128 | 4915 / 658 / 144 |
| City_3B | parmaklık, yan pencere, klima, kablo | 2975 / 582 / 160 | 4271 / 614 / 176 |
| City_3BS | parmaklık, yan pencere, klima, kablo | 2697 / 580 / 188 | 3993 / 612 / 204 |
| City_3C | parmaklık, yan pencere, klima, kablo | 2646 / 600 / 180 | 3942 / 632 / 196 |
| City_3CS | parmaklık, yan pencere, klima, kablo | 2880 / 598 / 208 | 4176 / 630 / 224 |
| City_3D | parmaklık, yan pencere, klima, kablo | 3188 / 658 / 188 | 4484 / 690 / 204 |
| City_3DS | parmaklık, yan pencere, klima, kablo | 3192 / 656 / 216 | 4488 / 688 / 232 |
| City_3E | parmaklık, yan pencere, klima, kablo | 2921 / 660 / 212 | 4217 / 692 / 228 |
| City_3ES | parmaklık, yan pencere, klima, kablo | 2847 / 658 / 240 | 4143 / 690 / 256 |
| City_4A | parmaklık, yan pencere, klima, kablo | 4143 / 842 / 138 | 5647 / 882 / 158 |
| City_4AS | parmaklık, yan pencere, klima, kablo | 4329 / 840 / 166 | 5833 / 880 / 186 |
| City_4B | parmaklık, yan pencere, klima, kablo | 4049 / 738 / 210 | 5553 / 778 / 230 |
| City_4BS | parmaklık, yan pencere, klima, kablo | 3587 / 736 / 238 | 5091 / 776 / 258 |
| City_4C | parmaklık, yan pencere, klima, kablo | 3610 / 766 / 236 | 5114 / 806 / 256 |
| City_4CS | parmaklık, yan pencere, klima, kablo | 3518 / 764 / 264 | 5022 / 804 / 284 |
| City_4D | parmaklık, yan pencere, klima, kablo | 4546 / 838 / 248 | 6050 / 878 / 268 |
| City_4DS | parmaklık, yan pencere, klima, kablo | 4584 / 836 / 276 | 6088 / 876 / 296 |
| City_4E | parmaklık, yan pencere, klima, kablo | 3957 / 868 / 280 | 5461 / 908 / 300 |
| City_4ES | parmaklık, yan pencere, klima, kablo | 4157 / 866 / 308 | 5661 / 906 / 328 |
| City_5A | parmaklık, yan pencere, klima, kablo | 4945 / 1038 / 174 | 6657 / 1086 / 198 |
| City_5AS | parmaklık, yan pencere, klima, kablo | 5389 / 1036 / 202 | 7101 / 1084 / 226 |
| City_5B | parmaklık, yan pencere, klima, kablo | 4667 / 894 / 260 | 6379 / 942 / 284 |
| City_5BS | parmaklık, yan pencere, klima, kablo | 4879 / 892 / 288 | 6591 / 940 / 312 |
| City_5C | parmaklık, yan pencere, klima, kablo | 4690 / 932 / 292 | 6402 / 980 / 316 |
| City_5CS | parmaklık, yan pencere, klima, kablo | 4802 / 930 / 320 | 6514 / 978 / 344 |
| City_5D | parmaklık, yan pencere, klima, kablo | 5418 / 1018 / 308 | 7130 / 1066 / 332 |
| City_5DS | parmaklık, yan pencere, klima, kablo | 5380 / 1016 / 336 | 7092 / 1064 / 360 |
| City_5E | parmaklık, yan pencere, klima, kablo | 4829 / 1076 / 348 | 6541 / 1124 / 372 |
| City_5ES | parmaklık, yan pencere, klima, kablo | 4989 / 1074 / 376 | 6701 / 1122 / 400 |
| Dist_FuelCanopy | kaynak modele dönüldü (pompa, iki direk) | 516 / 332 / 116 | 738 / 324 |
| Interior_BedroomSet | kaynak modele dönüldü | 482 / 214 / 142 | 3416 / 1534 |
| Interior_TurkishSofaL | kaynak modele dönüldü | 588 / 228 / 204 | 2580 / 1234 |

Ayrıca duvarlı 119 kit modelinde pencere yan yüzlerinin yönü düzeltildi; üçgen sayıları aynı kaldı.

## Dikkat: kaynak koddan farklı dosyalar

Şu 10 modelin oyundaki FBX dosyası, Blender kaynak kodunun ürettiğinden farklı (1.6.0 sürümünde başka yolla değişmiş). Topluca dışa aktarma bunları sessizce eski hâline çevirir:

`Bus_Body`, `Hamidiye_AtaturkHighwayGuardrail`, `Interior_TurkishKitchen`, `Interior_BathroomSet`, `Interior_GarageTools`, `Prop_Planter`, `Prop_StopTotem`, `Prop_WheelStop`, `Prop_BusShelter`, `Sultanbeyli_Dumpster`.
