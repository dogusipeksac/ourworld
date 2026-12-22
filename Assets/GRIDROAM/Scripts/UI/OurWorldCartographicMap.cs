using System;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.UI
{
    /// <summary>
    /// Procedural dark-slate cartographic renderer for Kuzeyyaka Island (GTA V / Apple Maps Dark style).
    /// Frames the entire rounded island surrounded 360° by endless deserted ocean.
    /// </summary>
    public static class OurWorldCartographicMap
    {
        public const float WorldMinX = -1215f;
        public const float WorldMaxX =   665f;
        public const float WorldMinZ =  -940f;
        public const float WorldMaxZ =   940f;
        public const float WorldSpan =  1880f;
        public const int TextureSize = 1024;

        internal static readonly (float ax, float az, float bx, float bz, float w)[] IstanbulRoads =
            {
                (-350f,    0f, -785f,    0f, 16f), // TEM + Bosphorus Bridge!
                (-530f, -275f, -530f,  310f, 13f), // Anadolu Sahil Yolu (Üsküdar <-> Kadıköy <-> Moda)
                (-785f, -275f, -785f,  288f, 15f), // Avrupa Sahil Yolu (Galata <-> Beşiktaş <-> Sultanahmet)
                (-785f,  195f, -860f,  195f, 13f), // Galata Connector
                (-785f, -195f, -942f, -195f, 13f), // Sultanahmet -> Kapalıçarşı Connector
                // Anadolu Yakası real city grid (Kadıköy, Moda, Üsküdar)
                (-484f,   32f, -484f,  310f, 11f), // Söğütlüçeşme Cd.
                (-508f,   32f, -508f,  175f,  9f), // Bahariye Cd.
                (-508f,  238f, -508f,  310f,  9f), // Moda Cd.
                (-484f, -275f, -484f,  -32f, 11f), // Doğancılar Cd.
                (-508f, -275f, -508f,  -32f,  9f), // Hâkimiyeti Milliye Cd.
                (-552f,   86f, -472f,   86f,  9f), // General Asım Gündüz Cd.
                (-552f,  146f, -472f,  146f,  7f), // Caferağa Sk.
                (-552f,  248f, -472f,  248f,  8f), // Mühürdar Cd.
                (-532f,  306f, -472f,  306f,  7f), // Ferit Tek Sk.
                (-552f,  -86f, -472f,  -86f,  9f), // Salacak Sahil Yolu
                (-528f, -154f, -472f, -154f,  8f), // Ahmediye Cd.
                (-552f, -236f, -472f, -236f,  7f), // Aziz Mahmud Hüdayi Sk.
                // Avrupa Yakası real city grid (Beşiktaş, Galata/Beyoğlu, Sultanahmet, Kapalıçarşı)
                (-835f,   28f, -835f,  148f, 12f), // Barbaros Blv.
                (-890f,   28f, -890f,  148f,  9f), // Ihlamurdere Cd.
                (-915f,  148f, -915f,  288f, 10f), // Meşrutiyet Cd.
                (-965f,   32f, -965f,  288f, 12f), // Tarlabaşı Blv.
                (-815f, -140f, -815f,  -30f, 11f), // Divanyolu Cd.
                (-915f, -140f, -915f,  -30f, 10f), // Beyazıt Meydanı Cd.
                (-978f, -278f, -978f,  -30f, 10f), // Nuruosmaniye Cd.
                (-965f,   46f, -772f,   46f, 10f), // Çırağan Cd.
                (-965f,  140f, -772f,  140f,  8f), // Sinanpaşa Sk.
                (-965f,  258f, -772f,  258f,  9f), // Galip Dede Cd.
                (-965f,  -46f, -772f,  -46f, 10f), // Karaköy Kemeraltı Cd.
                (-978f, -118f, -772f, -118f,  9f), // Alemdar Cd.
                (-978f, -272f, -772f, -272f, 11f)  // Kennedy Sahil Yolu
            };

        private static Texture2D _cachedTexture;

        // Palette — Istanbul Night Slate Cartography
        private static readonly Color32 ColLandBase       = new Color32(40, 58, 69, 255);
        private static readonly Color32 ColLandOuter      = new Color32(29, 45, 57, 255);
        private static readonly Color32 ColUrbanBlock     = new Color32(50, 66, 83, 255);
        private static readonly Color32 ColParkFill       = new Color32(37, 98, 76, 255);
        private static readonly Color32 ColParkBorder     = new Color32(54, 135, 96, 255);
        private static readonly Color32 ColFarmFill       = new Color32(30, 62, 42, 255);
        private static readonly Color32 ColFarmStrip      = new Color32(42, 74, 46, 255);
        private static readonly Color32 ColWaterDeep      = new Color32(21, 103, 151, 255);
        private static readonly Color32 ColWaterShallow   = new Color32(31, 150, 180, 255);
        private static readonly Color32 ColWaterRim       = new Color32(94, 205, 215, 255);
        private static readonly Color32 ColPoolWater      = new Color32(46, 186, 224, 255);
        private static readonly Color32 ColPlaza          = new Color32(42, 52, 66, 255);
        private static readonly Color32 ColRoadCasing     = new Color32(26, 38, 54, 255);
        private static readonly Color32 ColRoadLocal      = new Color32(105, 126, 146, 255);
        private static readonly Color32 ColRoadMajor      = new Color32(150, 172, 185, 255);
        private static readonly Color32 ColRoadBlvd       = new Color32(208, 216, 215, 255);
        private static readonly Color32 ColRoadCenterDash = new Color32(224, 235, 237, 255);
        private static readonly Color32 ColBlvdGoldDash   = new Color32(226, 184, 86, 255);
        private static readonly Color32 ColMetroLine      = new Color32(218, 56, 68, 255);
        private static readonly Color32 ColBuildingShadow = new Color32(12, 18, 26, 255);
        private static readonly Color32 ColBuildingFill   = new Color32(64, 82, 99, 255);
        private static readonly Color32 ColBuildingRoof   = new Color32(77, 94, 110, 255);
        private static readonly Color32 ColLandmarkGold   = new Color32(168, 132, 56, 255);
        private static readonly Color32 ColLandmarkTeal   = new Color32(44, 148, 142, 255);
        private static readonly Color32 ColLandmarkCoral  = new Color32(182, 82, 58, 255);
        private static readonly Color32 ColLandmarkStone  = new Color32(126, 114, 96, 255);
        private static readonly Color32 ColLandmarkIvory  = new Color32(186, 198, 214, 255);
        private static readonly Color32 ColSportPitch     = new Color32(32, 102, 66, 255);
        private static readonly Color32 ColTennisCourt    = new Color32(142, 74, 56, 255);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            _cachedTexture = null;
        }

        public static Vector2 WorldToNormalizedUv(Vector3 worldPos)
        {
            float u = (worldPos.x - WorldMinX) / WorldSpan;
            float v = (worldPos.z - WorldMinZ) / WorldSpan;
            return new Vector2(u, v);
        }

        public static Vector3 NormalizedUvToWorld(float u, float v)
        {
            return new Vector3(WorldMinX + u * WorldSpan, 0.2f, WorldMinZ + v * WorldSpan);
        }

        public static Texture2D GetOrBuildTexture()
        {
            if (_cachedTexture != null) return _cachedTexture;

            // Synthesize live cartographic map (< 35ms once, cached in memory) so map always matches current world layout.
            _cachedTexture = BuildTexture(TextureSize);
            return _cachedTexture;
        }

        public static Texture2D BuildTexture(int size = TextureSize)
        {
            Color32[] px = new Color32[size * size];

            // 1. Rounded organic Kuzeyyaka Island surrounded 360° by endless deserted open ocean!
            Color32 colOceanAbyss = new Color32(11, 56, 94, 255);
            Color32 colBeachSand  = new Color32(158, 144, 112, 255);

            float invSize = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float wz = WorldMinZ + (y + 0.5f) * invSize * WorldSpan;
                bool majorGridY = (y % 64) == 0;
                for (int x = 0; x < size; x++)
                {
                    float wx = WorldMinX + (x + 0.5f) * invSize * WorldSpan;
                    float sd = IslandDesertedOceanBuilder.SignedDistanceToCoast(wx, wz);

                    Color32 c;
                    if (sd > 0f)
                    {
                        if (sd < 6.5f)
                        {
                            c = ColWaterRim;
                        }
                        else if (sd < 42f)
                        {
                            float t = (sd - 6.5f) / 35.5f;
                            c = Lerp32(ColWaterShallow, ColWaterDeep, t);
                        }
                        else
                        {
                            float t = Mathf.Clamp01((sd - 42f) / 260f);
                            c = Lerp32(ColWaterDeep, colOceanAbyss, t);
                        }

                        if (majorGridY || (x % 64) == 0)
                        {
                            c = Blend32(c, new Color32(90, 165, 200, 24));
                        }
                    }
                    else
                    {
                        float inland = -sd;
                        if (inland < 13f)
                        {
                            c = Lerp32(colBeachSand, ColLandBase, inland / 13f);
                        }
                        else
                        {
                            float edgeT = Mathf.Clamp01(1f - inland / 420f);
                            c = Lerp32(ColLandBase, ColLandOuter, edgeT * 0.65f);
                        }

                        if (majorGridY || (x % 64) == 0)
                        {
                            c = Blend32(c, new Color32(34, 48, 66, 44));
                        }
                    }

                    px[y * size + x] = c;
                }
            }

            // 2. Urban neighborhood blocks (Hamidiye core + 6 outer districts)
            FillRectWorld(px, size, -155f, -195f, 155f, 195f, ColUrbanBlock);
            FillDiscWorld(px, size,  180f,  195f, 66f, ColUrbanBlock); // Abdurrahmangazi
            FillDiscWorld(px, size,   -6f,  285f, 68f, ColUrbanBlock); // Mehmet Akif M5
            FillDiscWorld(px, size, -185f,  195f, 66f, ColUrbanBlock); // Hasanpaşa
            FillDiscWorld(px, size, -185f, -185f, 66f, ColUrbanBlock); // Battalgazi
            FillDiscWorld(px, size,  -52f, -282f, 66f, ColUrbanBlock); // Mimar Sinan
            FillDiscWorld(px, size,  238f, -138f, 70f, ColUrbanBlock); // Turgut Reis / Aydos Castle

            // 3. Parks, Green Valleys, Farm & Sports Complex
            // Sultanbeyli Göleti surrounding grove
            FillEllipseWorld(px, size, -198f, 0f, 62f, 72f, ColParkBorder);
            FillEllipseWorld(px, size, -198f, 0f, 58f, 68f, ColParkFill);

            // Aydos Green Valley & Farm (East)
            FillRectWorld(px, size, 130f, -58f, 246f, 58f, ColParkBorder);
            FillRectWorld(px, size, 133f, -55f, 243f, 55f, ColFarmFill);
            // The farm's real fields, striped along the furrows
            foreach (OurWorld.Agro.FieldDef f in OurWorld.Agro.AgroCatalog.Config.fields)
            {
                float hw = f.w * OurWorld.Agro.AgroCatalog.Config.cellSize * .5f, hl = f.l * OurWorld.Agro.AgroCatalog.Config.cellSize * .5f;
                for (float fx = -hw; fx < hw - 1f; fx += 4.5f)
                    FillRectWorld(px, size, f.x + fx, f.z - hl, Mathf.Min(f.x + fx + 2.6f, f.x + hw), f.z + hl, ColFarmStrip);
            }

            // Hasanpaşa Millet Parkı
            FillDiscWorld(px, size, -185f, 195f, 52f, ColParkBorder);
            FillDiscWorld(px, size, -185f, 195f, 49f, ColParkFill);

            // Mimar Sinan Kültür Parkı
            FillDiscWorld(px, size, -52f, -282f, 52f, ColParkBorder);
            FillDiscWorld(px, size, -52f, -282f, 49f, ColParkFill);

            // Turgut Reis Aydos Hill Pine Grove
            FillDiscWorld(px, size, 238f, -138f, 56f, ColParkBorder);
            FillDiscWorld(px, size, 238f, -138f, 52f, ColParkFill);

            // Hamidiye Çay Bahçesi & Park
            FillRectWorld(px, size, -35f, 56f, -5f, 84f, ColParkBorder);
            FillRectWorld(px, size, -33f, 58f, -7f, 82f, ColParkFill);

            // Sports Complex (Football pitch + Tennis court)
            FillRectWorld(px, size, -52f, -58f, -30f, -8f, ColParkBorder);
            FillRectWorld(px, size, -49f, -27f, -33f, -10f, ColSportPitch);
            FillRectWorld(px, size, -49f, -55f, -33f, -31f, ColTennisCourt);

            // Plazas (Kent Meydanı, Saat Kulesi Meydanı, Semt Pazarı)
            FillRectWorld(px, size, 153f, 180f, 207f, 216f, ColPlaza);  // Abdurrahmangazi Kent Meydanı
            FillRectWorld(px, size, -28f, 126f, 28f, 154f, ColPlaza);   // Fatih Saat Kulesi Meydanı
            FillRectWorld(px, size, -208f, -204f, -152f, -164f, ColPlaza); // Battalgazi Semt Pazarı

            // 4. Water Features — Sultanbeyli Lake + Hidden Island + Pier + Swimming Pool + Fountains
            FillEllipseWorld(px, size, -196f, 0f, 34f, 49f, ColWaterRim);
            FillEllipseWorld(px, size, -196f, 0f, 31.5f, 46.5f, ColWaterShallow);
            FillEllipseWorld(px, size, -196f, 0f, 23f, 35f, ColWaterDeep);
            // Hidden island in lake center
            FillEllipseWorld(px, size, -197f, 2f, 8.5f, 9.5f, ColParkFill);
            FillEllipseWorld(px, size, -197f, 2f, 6.0f, 6.8f, ColFarmStrip);
            // Lake wooden pier (East shore)
            FillRectWorld(px, size, -172f, -4f, -158f, 4f, ColLandmarkStone);

            // Hamidiye Swimming Pool
            FillRectWorld(px, size, 4f, -50f, 28f, -29f, ColPlaza);
            FillRectWorld(px, size, 7f, -47f, 25f, -32f, ColPoolWater);

            // Kent Meydanı & Saat Kulesi Fountains
            FillDiscWorld(px, size, 180f, 196f, 5.2f, ColPoolWater);
            FillDiscWorld(px, size, 0f, 136f, 4.5f, ColLandmarkGold);

            // Outer Expansion Landmarks: Aydos Pine Reserve (NE), Sanayi Drift Track (NW), Paşaköy Marina Cove (SW), Yavuz Selim Fairground (SE)
            FillEllipseWorld(px, size, 376f, 362f, 42f, 36f, ColParkFill);
            FillRectWorld(px, size, -426f, 355f, -342f, 413f, ColPlaza);
            FillRectWorld(px, size, -397f, 378f, -371f, 390f, ColParkFill);
            FillRectWorld(px, size, -430f, -416f, -358f, -372f, ColWaterShallow);
            FillRectWorld(px, size, -422f, -410f, -366f, -378f, ColWaterDeep);
            FillRectWorld(px, size, -431f, -373f, -357f, -365f, ColLandmarkStone);
            FillRectWorld(px, size, 357f, -400f, 411f, -352f, ColPlaza);
            FillDiscWorld(px, size, 368f, -378f, 9.5f, ColLandmarkGold);

            // Outer Ring Highway (Sultanbeyli Çevre Yolu: X=±350, Z=±340) + 4 Radial Connectors + 2 North Motorsport Circuits
            // Paint GT Car Autodrome (-210, 418) & MotoGP Circuit (-10, 418) aprons and closed asphalt loops
            FillRectWorld(px, size, -292f, 366f, -128f, 470f, ColPlaza);
            FillEllipseWorld(px, size, -210f, 420f, 68f, 42f, ColRoadCasing);
            FillEllipseWorld(px, size, -210f, 420f, 61f, 35f, ColRoadBlvd);
            FillEllipseWorld(px, size, -210f, 420f, 47f, 22f, ColParkFill);

            FillRectWorld(px, size, -86f, 368f, 66f, 468f, ColPlaza);
            FillEllipseWorld(px, size, -10f, 420f, 62f, 40f, ColRoadCasing);
            FillEllipseWorld(px, size, -10f, 420f, 56f, 34f, ColRoadMajor);
            FillEllipseWorld(px, size, -10f, 420f, 44f, 22f, ColParkFill);

            (float ax, float az, float bx, float bz, float w)[] outerRing =
            {
                (-350f,  340f,  350f,  340f, 14f),
                (-350f, -340f,  350f, -340f, 14f),
                ( 350f, -340f,  350f,  340f, 14f),
                (-350f, -340f, -350f,  340f, 14f),
                (  -6f,  282f,   -6f,  340f, 11f),
                ( -52f, -282f,  -52f, -340f, 11f),
                ( 208f,    0f,  350f,    0f, 11f),
                (-220f,    0f, -350f,    0f, 11f),
                (-210f,  340f, -210f,  376f, 13f),
                ( -10f,  340f,  -10f,  376f, 13f)
            };
            for (int i = 0; i < outerRing.Length; i++)
                DrawRoadLineWorld(px, size, outerRing[i].ax, outerRing[i].az, outerRing[i].bx, outerRing[i].bz, outerRing[i].w + 3.4f, ColRoadCasing);
            for (int i = 0; i < outerRing.Length; i++)
                DrawRoadLineWorld(px, size, outerRing[i].ax, outerRing[i].az, outerRing[i].bx, outerRing[i].bz, outerRing[i].w, ColRoadBlvd);
            for (int i = 0; i < 4; i++)
                DrawDashedLineWorld(px, size, outerRing[i].ax, outerRing[i].az, outerRing[i].bx, outerRing[i].bz, 1.6f, ColBlvdGoldDash, dashLen: 12f, gapLen: 8f);

            // GÖKSU STRAIT: Connects north & south ocean cleanly through the rounded island!
            FillRectWorld(px, size, -745f, -555f, -575f, 555f, ColWaterShallow);
            FillRectWorld(px, size, -725f, -555f, -595f, 555f, ColWaterDeep);
            // Waterfront blocks and promenades are painted before the street casings.
            FillRectWorld(px,size,-987,-286,-757,300,ColUrbanBlock);
            FillRectWorld(px,size,-573,-286,-468,321,ColUrbanBlock);
            FillRectWorld(px,size,-764,-280,-749,285,ColParkFill);
            FillRectWorld(px,size,-573,-281,-560,310,ColParkFill);
            // Maiden's Tower Islet
            FillDiscWorld(px, size, -625f, -170f, 12f, ColLandmarkGold);
            // Üsküdar Shore, Kadıköy Square, Moda Pier, Beşiktaş, Galata Plaza, Sultanahmet & Kapalıçarşı
            FillRectWorld(px, size, -572f, -225f, -544f, -115f, ColPlaza);
            FillRectWorld(px, size, -552f,  188f, -508f,  232f, ColPlaza);
            FillRectWorld(px, size, -564f,  248f, -532f,  312f, ColParkFill);
            FillRectWorld(px, size, -596f,  275f, -564f,  285f, ColLandmarkStone); // Moda Pier
            FillRectWorld(px, size, -824f,   77f, -786f,  123f, ColPlaza); // Beşiktaş Square
            FillRectWorld(px, size, -774f,   94f, -748f,  106f, ColLandmarkStone); // Beşiktaş Pier
            FillRectWorld(px, size, -889f,  147f, -821f,  243f, ColPlaza);
            FillDiscWorld(px, size, -847f,  195f, 10f, ColLandmarkCoral);
            FillRectWorld(px, size, -896f, -236f, -814f, -154f, ColPlaza);
            FillDiscWorld(px, size, -871f, -195f, 14f, ColLandmarkTeal);
            FillRectWorld(px, size, -965f, -217f, -911f, -173f, ColLandmarkCoral); // Kapalıçarşı Grand Bazaar
            // Istanbul Highways + Drivable Bosphorus Suspension Bridge
            var istRoads = IstanbulRoads;
            for (int i = 0; i < istRoads.Length; i++)
                DrawRoadLineWorld(px, size, istRoads[i].ax, istRoads[i].az, istRoads[i].bx, istRoads[i].bz, istRoads[i].w + 3.6f, ColRoadCasing);
            for (int i = 0; i < istRoads.Length; i++)
                DrawRoadLineWorld(px, size, istRoads[i].ax, istRoads[i].az, istRoads[i].bx, istRoads[i].bz, istRoads[i].w, istRoads[i].w >= 14 ? ColRoadBlvd : (istRoads[i].w >= 10 ? ColRoadMajor : ColRoadLocal));
            DrawDashedLineWorld(px, size, -350f, 0f, -785f, 0f, 2.0f, ColBlvdGoldDash, dashLen: 12f, gapLen: 8f);

            // 5. Island Streets & Buildings from JSON — strictly clipped INSIDE the rounded island coastline!
            const float istanbulCutoffX = -465f;
            LayoutDto layout = LoadHamidiyeLayout();
            if (layout != null && layout.segments != null)
            {
                // Draw casings first so intersections merge seamlessly like real vector maps!
                for (int i = 0; i < layout.segments.Length; i++)
                {
                    SegDto s = layout.segments[i];
                    if (Mathf.Min(s.x0, s.x1) < istanbulCutoffX) continue;
                    if (!IslandDesertedOceanBuilder.IsInsideBuildArea(s.x0, s.z0) ||
                        !IslandDesertedOceanBuilder.IsInsideBuildArea(s.x1, s.z1)) continue;
                    float w = Mathf.Clamp(s.width, 5.5f, 13f);
                    DrawRoadLineWorld(px, size, s.x0, s.z0, s.x1, s.z1, w + 2.6f, ColRoadCasing);
                }
                for (int i = 0; i < layout.segments.Length; i++)
                {
                    SegDto s = layout.segments[i];
                    if (Mathf.Min(s.x0, s.x1) < istanbulCutoffX) continue;
                    if (!IslandDesertedOceanBuilder.IsInsideBuildArea(s.x0, s.z0) ||
                        !IslandDesertedOceanBuilder.IsInsideBuildArea(s.x1, s.z1)) continue;
                    bool major = s.isMajor || s.roadType == 0;
                    float w = Mathf.Clamp(s.width, 5.5f, 12.5f);
                    DrawRoadLineWorld(px, size, s.x0, s.z0, s.x1, s.z1, w, major ? ColRoadMajor : ColRoadLocal);
                }
            }

            // 6. Core Hamidiye Grid + 10 Connecting Sultanbeyli Boulevards (Layer B & C)
            RoadDef[] coreRoads = BuildCoreAndDistrictRoads();
            // Pass 1: Dark road casings
            for (int i = 0; i < coreRoads.Length; i++)
            {
                RoadDef r = coreRoads[i];
                DrawRoadLineWorld(px, size, r.Ax, r.Az, r.Bx, r.Bz, r.Width + 3.2f, ColRoadCasing);
            }
            // Pass 2: Road surface fills
            for (int i = 0; i < coreRoads.Length; i++)
            {
                RoadDef r = coreRoads[i];
                Color32 fill = r.Tier == 2 ? ColRoadBlvd : (r.Tier == 1 ? ColRoadMajor : ColRoadLocal);
                DrawRoadLineWorld(px, size, r.Ax, r.Az, r.Bx, r.Bz, r.Width, fill);
            }
            // Pass 3: Subtle center-line dashes on boulevards & major roads
            for (int i = 0; i < coreRoads.Length; i++)
            {
                RoadDef r = coreRoads[i];
                if (r.Tier >= 1)
                {
                    DrawDashedLineWorld(px, size, r.Ax, r.Az, r.Bx, r.Bz,
                        r.Tier == 2 ? 1.5f : 1.1f,
                        r.Tier == 2 ? ColBlvdGoldDash : ColRoadCenterDash,
                        dashLen: 9f, gapLen: 7f);
                }
            }

            // 7. M5 Metro Line (Istanbul Crimson dashed rail linking Hasanpaşa -> Mehmet Akif -> Kent Meydanı)
            DrawDashedLineWorld(px, size, -174f, 188f, -6f, 266f, 2.4f, ColMetroLine, dashLen: 10f, gapLen: 6f);
            DrawDashedLineWorld(px, size, -6f, 266f, 172f, 184f, 2.4f, ColMetroLine, dashLen: 10f, gapLen: 6f);
            // Metro station dots
            DrawMetroStationWorld(px, size, -174f, 188f);
            DrawMetroStationWorld(px, size,   -6f, 266f);
            DrawMetroStationWorld(px, size,  172f, 184f);

            // 8. Architectural Building Footprints — strictly clipped INSIDE the rounded island coastline!
            if (layout != null && layout.buildings != null)
            {
                for (int i = 0; i < layout.buildings.Length; i++)
                {
                    BldgDto b = layout.buildings[i];
                    if (b.x < istanbulCutoffX) continue;
                    if (!IslandDesertedOceanBuilder.IsInsideBuildArea(b.x, b.z)) continue;
                    DrawBuildingWorld(px, size, b.x, b.z, Mathf.Clamp(b.w, 6f, 24f), Mathf.Clamp(b.d, 6f, 24f), ColBuildingFill, ColBuildingRoof);
                }
            }

            // 9. Hero Landmarks & District Buildings (visually recognizable silhouettes!)
            // Atlas AVM (large amber commercial mall)
            DrawBuildingWorld(px, size, -116f, -42f, 36f, 44f, ColLandmarkGold, new Color32(204, 166, 78, 255));
            // Oto Galeri (teal showroom)
            DrawBuildingWorld(px, size, -115f, 56f, 28f, 22f, ColLandmarkTeal, new Color32(72, 188, 180, 255));
            // Home No:48 (bright ivory home)
            DrawBuildingWorld(px, size, -62f, 4f, 15f, 13f, ColLandmarkIvory, new Color32(226, 234, 246, 255));
            // Hz. Osman Camii (mosque + dome)
            DrawBuildingWorld(px, size, 81f, -37f, 22f, 22f, ColPlaza, ColBuildingRoof);
            FillDiscWorld(px, size, 81f, -37f, 7.5f, ColLandmarkTeal);
            // 4v4 Tactical Arena (tactical coral compound)
            DrawBuildingWorld(px, size, 96f, -206f, 44f, 36f, ColLandmarkCoral, new Color32(216, 108, 76, 255));
            // Sultanbeyli Belediyesi Civic Hall
            DrawBuildingWorld(px, size, 180f, 224f, 32f, 18f, ColLandmarkTeal, ColLandmarkIvory);
            // Abdurrahmangazi Merkez Camii
            DrawBuildingWorld(px, size, 218f, 198f, 22f, 22f, ColPlaza, ColBuildingRoof);
            FillDiscWorld(px, size, 218f, 198f, 7.5f, ColLandmarkTeal);
            // Aydos Castle Fortress (stone ring + central keep!)
            FillDiscWorld(px, size, 238f, -138f, 26f, ColLandmarkStone);
            FillDiscWorld(px, size, 238f, -138f, 19f, ColUrbanBlock);
            DrawBuildingWorld(px, size, 238f, -138f, 14f, 14f, ColLandmarkGold, ColLandmarkIvory);
            // Battalgazi Semt Pazarı stalls
            for (float mx = -196f; mx <= -160f; mx += 12f)
            {
                DrawBuildingWorld(px, size, mx, -176f, 8f, 12f, ColLandmarkGold, ColLandmarkCoral);
            }
            // Aydos Farm buildings
            foreach (OurWorld.Agro.FarmBuildingDef b in OurWorld.Agro.AgroCatalog.Config.buildings)
                if (b.w > 3f && b.l > 3f) DrawBuildingWorld(px, size, b.x, b.z, b.w, b.l, ColLandmarkCoral, ColLandmarkGold);
            // Auto service: customer workshop and the player's own bay
            DrawBuildingWorld(px, size, OurWorld.Automotive.BusinessSite.Workshop.x, OurWorld.Automotive.BusinessSite.Workshop.z, 18f, 10f, ColLandmarkTeal, ColLandmarkIvory);
            DrawBuildingWorld(px, size, OurWorld.Automotive.OwnCarBay.Position.x, OurWorld.Automotive.OwnCarBay.Position.z, 9f, 11f, ColLandmarkTeal, ColLandmarkIvory);

            // Core residential block silhouettes along Selman / Mürşit / Atatürk / Petrol Yolu
            float[] coreBlockZ = { 162f, 114f, 68f, 22f, -26f, -96f, -130f, -166f };
            float[] coreBlockX = { -118f, -64f, -22f, 26f, 68f, 122f };
            for (int iz = 0; iz < coreBlockZ.Length; iz++)
            {
                for (int ix = 0; ix < coreBlockX.Length; ix++)
                {
                    float bx = coreBlockX[ix];
                    float bz = coreBlockZ[iz];
                    // Skip parks, mall, gallery, pool, mosque, home footprints
                    if (bx < -92f && bz > -72f && bz < 72f) continue;
                    if (bx > -56f && bx < -26f && bz > -60f && bz < -4f) continue;
                    if (bx > -38f && bx < -4f && bz > 54f && bz < 86f) continue;
                    if (bx > 0f && bx < 34f && bz > -54f && bz < -24f) continue;
                    if (bx > 64f && bx < 96f && bz > -56f && bz < -18f) continue;
                    if (Mathf.Abs(bx - (-62f)) < 14f && Mathf.Abs(bz - 4f) < 14f) continue;
                    DrawBuildingWorld(px, size, bx, bz, 16f, 12f, ColBuildingFill, ColBuildingRoof);
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = "OurWorld_CartographicMap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            tex.SetPixels32(px);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            return tex;
        }

        private struct RoadDef
        {
            public float Ax, Az, Bx, Bz, Width;
            public int Tier; // 0=local, 1=major, 2=boulevard
        }

        private static RoadDef[] BuildCoreAndDistrictRoads()
        {
            return new[]
            {
                // Core East-West Avenues
                new RoadDef { Ax = -168f, Az =  186f, Bx =  162f, Bz =  186f, Width = 10.5f, Tier = 1 }, // Havadis Sk.
                new RoadDef { Ax = -182f, Az =  136f, Bx =  176f, Bz =  136f, Width = 14.5f, Tier = 2 }, // Fatih Bulvarı
                new RoadDef { Ax = -172f, Az =   97f, Bx =  166f, Bz =   97f, Width = 10.5f, Tier = 1 }, // Atatürk Cd.
                new RoadDef { Ax = -168f, Az =   46f, Bx =  162f, Bz =   46f, Width =  9.5f, Tier = 1 }, // Mürşit Cd.
                new RoadDef { Ax = -160f, Az =    0f, Bx =  146f, Bz =    0f, Width = 10.0f, Tier = 2 }, // Selman Sk. + Lake/Farm axis
                new RoadDef { Ax = -168f, Az =  -78f, Bx =  162f, Bz =  -78f, Width = 11.5f, Tier = 2 }, // Petrol Yolu Cd.
                new RoadDef { Ax = -168f, Az = -114f, Bx =  162f, Bz = -114f, Width =  9.5f, Tier = 1 }, // Aziziye Cd.
                new RoadDef { Ax = -168f, Az = -146f, Bx =  162f, Bz = -146f, Width =  9.5f, Tier = 1 }, // Zübeyde Hanım Cd.
                new RoadDef { Ax = -168f, Az = -186f, Bx =  162f, Bz = -186f, Width = 10.5f, Tier = 1 }, // Kadife Sk.

                // Core North-South Avenues
                new RoadDef { Ax = -148f, Az = -194f, Bx = -148f, Bz =  194f, Width = 10.5f, Tier = 1 }, // Eyyubi Cd.
                new RoadDef { Ax =  -85f, Az = -194f, Bx =  -85f, Bz =  194f, Width = 11.5f, Tier = 2 }, // Seyyid Kutup Cd.
                new RoadDef { Ax =    0f, Az = -186f, Bx =    0f, Bz =  186f, Width =  8.5f, Tier = 0 }, // Central Connector
                new RoadDef { Ax =   99f, Az = -212f, Bx =   99f, Bz =  194f, Width = 11.5f, Tier = 2 }, // Abdülkadir Udeh Cd. + 4v4 Arena

                // 10 Sultanbeyli Connecting Boulevards (exact KuzeyyakaDistrictsBuilder coords!)
                new RoadDef { Ax =   -6f, Az =  186f, Bx =   -6f, Bz =  292f, Width = 12.5f, Tier = 2 }, // Fatih Blv. North -> M5 Metro
                new RoadDef { Ax =   60f, Az =  186f, Bx =  226f, Bz =  186f, Width = 11.5f, Tier = 2 }, // Havadis -> Abdurrahmangazi
                new RoadDef { Ax =  138f, Az =   46f, Bx =  138f, Bz =  186f, Width = 10.5f, Tier = 1 }, // Çiftlik -> Abdurrahmangazi
                new RoadDef { Ax = -225f, Az =  186f, Bx =  -64f, Bz =  186f, Width = 11.5f, Tier = 2 }, // Havadis -> Hasanpaşa
                new RoadDef { Ax = -142f, Az =   44f, Bx = -142f, Bz =  186f, Width = 10.0f, Tier = 1 }, // NW Ave
                new RoadDef { Ax = -142f, Az = -186f, Bx = -142f, Bz =  -44f, Width = 10.0f, Tier = 1 }, // SW Ave
                new RoadDef { Ax = -225f, Az = -186f, Bx =  -64f, Bz = -186f, Width = 11.5f, Tier = 2 }, // Kadife -> Bosna Blv. / Battalgazi
                new RoadDef { Ax =  -52f, Az = -292f, Bx =  -52f, Bz = -186f, Width = 11.0f, Tier = 2 }, // Kadife -> Mimar Sinan
                new RoadDef { Ax =  214f, Az = -164f, Bx =  214f, Bz =  -42f, Width = 11.0f, Tier = 1 }, // Çiftlik -> Turgut Reis
                new RoadDef { Ax =  146f, Az = -148f, Bx =  244f, Bz = -148f, Width = 11.0f, Tier = 2 }, // Demokrasi -> Aydos Castle
                new RoadDef { Ax =  134f, Az =  174f, Bx =  226f, Bz =  174f, Width = 10.5f, Tier = 1 }, // Abdurrahmangazi Main
                new RoadDef { Ax =  -52f, Az =  266f, Bx =   46f, Bz =  266f, Width = 10.5f, Tier = 1 }, // Mehmet Akif Metro Plaza Ave
                new RoadDef { Ax =  -96f, Az = -268f, Bx =   -8f, Bz = -268f, Width = 10.0f, Tier = 1 }, // Mimar Sinan Park Ave
            };
        }

        // ---- Lightweight JSON loader for HamidiyeGoogleMapsLayout ----
        [Serializable] private sealed class SegDto { public float x0, z0, x1, z1, width; public bool isMajor; public int roadType; }
        [Serializable] private sealed class BldgDto { public float x, z, w, d; }
        [Serializable] private sealed class LayoutDto { public SegDto[] segments; public BldgDto[] buildings; }

        private static LayoutDto LoadHamidiyeLayout()
        {
            TextAsset asset = Resources.Load<TextAsset>("Maps/KuzeyyakaStreetLayout");
            if (asset == null || string.IsNullOrEmpty(asset.text)) return null;
            try
            {
                return JsonUtility.FromJson<LayoutDto>(asset.text);
            }
            catch
            {
                return null;
            }
        }

        private static bool SegmentNearWorld(float x0, float z0, float x1, float z1)
        {
            float pad = 25f;
            if (Mathf.Max(x0, x1) < WorldMinX - pad || Mathf.Min(x0, x1) > WorldMaxX + pad) return false;
            if (Mathf.Max(z0, z1) < WorldMinZ - pad || Mathf.Min(z0, z1) > WorldMaxZ + pad) return false;
            return true;
        }

        // ---- Crisp Raster Primitives ----
        private static float WxToPx(float wx, int size) => (wx - WorldMinX) / WorldSpan * (size - 1);
        private static float WzToPx(float wz, int size) => (wz - WorldMinZ) / WorldSpan * (size - 1);

        private static void DrawMetroStationWorld(Color32[] px, int size, float wx, float wz)
        {
            FillDiscWorld(px, size, wx, wz, 7.2f, ColMetroLine);
            FillDiscWorld(px, size, wx, wz, 4.0f, new Color32(242, 246, 252, 255));
        }

        private static void DrawBuildingWorld(Color32[] px, int size, float cx, float cz, float w, float d, Color32 fill, Color32 roof)
        {
            float hw = w * 0.5f;
            float hd = d * 0.5f;
            // Subtle SE drop shadow
            FillRectWorld(px, size, cx - hw + 1.8f, cz - hd - 1.8f, cx + hw + 1.8f, cz + hd - 1.8f, ColBuildingShadow);
            FillRectWorld(px, size, cx - hw, cz - hd, cx + hw, cz + hd, fill);
            if (w > 6f && d > 6f)
            {
                FillRectWorld(px, size, cx - hw + 1.6f, cz - hd + 1.6f, cx + hw - 1.6f, cz + hd - 1.6f, roof);
            }
        }

        private static void FillRectWorld(Color32[] px, int size, float minX, float minZ, float maxX, float maxZ, Color32 col)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(WxToPx(minX, size)), 0, size - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(WxToPx(maxX, size)), 0, size - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(WzToPx(minZ, size)), 0, size - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(WzToPx(maxZ, size)), 0, size - 1);
            for (int y = y0; y <= y1; y++)
            {
                int row = y * size;
                for (int x = x0; x <= x1; x++) px[row + x] = col;
            }
        }

        private static void FillDiscWorld(Color32[] px, int size, float cx, float cz, float radiusM, Color32 col)
        {
            FillEllipseWorld(px, size, cx, cz, radiusM, radiusM, col);
        }

        private static void FillEllipseWorld(Color32[] px, int size, float cx, float cz, float rxM, float rzM, Color32 col)
        {
            float pcx = WxToPx(cx, size);
            float pcy = WzToPx(cz, size);
            float prx = rxM / WorldSpan * size;
            float pry = rzM / WorldSpan * size;
            if (prx < 0.5f || pry < 0.5f) return;

            int x0 = Mathf.Clamp(Mathf.FloorToInt(pcx - prx - 1f), 0, size - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(pcx + prx + 1f), 0, size - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(pcy - pry - 1f), 0, size - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(pcy + pry + 1f), 0, size - 1);
            float invRx = 1f / prx;
            float invRy = 1f / pry;

            for (int y = y0; y <= y1; y++)
            {
                float ny = (y - pcy) * invRy;
                float ny2 = ny * ny;
                int row = y * size;
                for (int x = x0; x <= x1; x++)
                {
                    float nx = (x - pcx) * invRx;
                    if (nx * nx + ny2 <= 1f)
                    {
                        px[row + x] = col;
                    }
                }
            }
        }

        private static void DrawRoadLineWorld(Color32[] px, int size, float ax, float az, float bx, float bz, float widthM, Color32 col)
        {
            float x0 = WxToPx(ax, size);
            float y0 = WzToPx(az, size);
            float x1 = WxToPx(bx, size);
            float y1 = WzToPx(bz, size);
            float r = Mathf.Max(0.8f, widthM * 0.5f / WorldSpan * size);

            int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(x0, x1) - r - 1f), 0, size - 1);
            int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(x0, x1) + r + 1f), 0, size - 1);
            int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(y0, y1) - r - 1f), 0, size - 1);
            int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(y0, y1) + r + 1f), 0, size - 1);

            float dx = x1 - x0;
            float dy = y1 - y0;
            float lenSq = dx * dx + dy * dy;
            float rSq = r * r;

            for (int y = minY; y <= maxY; y++)
            {
                int row = y * size;
                for (int x = minX; x <= maxX; x++)
                {
                    float t = lenSq > 0.0001f ? Mathf.Clamp01(((x - x0) * dx + (y - y0) * dy) / lenSq) : 0f;
                    float cx = x0 + dx * t;
                    float cy = y0 + dy * t;
                    float ddx = x - cx;
                    float ddy = y - cy;
                    if (ddx * ddx + ddy * ddy <= rSq)
                    {
                        px[row + x] = col;
                    }
                }
            }
        }

        private static void DrawDashedLineWorld(
            Color32[] px, int size,
            float ax, float az, float bx, float bz,
            float widthM, Color32 col, float dashLen, float gapLen)
        {
            float dx = bx - ax;
            float dz = bz - az;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist < 1f) return;
            float ux = dx / dist;
            float uz = dz / dist;
            float step = dashLen + gapLen;
            for (float d = 0f; d < dist; d += step)
            {
                float end = Mathf.Min(d + dashLen, dist);
                DrawRoadLineWorld(px, size, ax + ux * d, az + uz * d, ax + ux * end, az + uz * end, widthM, col);
            }
        }

        private static Color32 Lerp32(Color32 a, Color32 b, float t)
        {
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.r, b.r, t)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.g, b.g, t)),
                (byte)Mathf.RoundToInt(Mathf.Lerp(a.b, b.b, t)),
                255);
        }

        private static Color32 Blend32(Color32 dst, Color32 src)
        {
            float a = src.a / 255f;
            float ia = 1f - a;
            return new Color32(
                (byte)Mathf.RoundToInt(src.r * a + dst.r * ia),
                (byte)Mathf.RoundToInt(src.g * a + dst.g * ia),
                (byte)Mathf.RoundToInt(src.b * a + dst.b * ia),
                255);
        }
    }
}
