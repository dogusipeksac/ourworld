using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Automatically upgrades all walk-in multi-story houses in Hamidiye & Sultanbeyli
    /// (whose exterior height >= 5.6m) with a real walkable indoor oak staircase, stairwell cutout,
    /// 2nd-floor parquet landing, safety railing, perimeter walls, and cozy upstairs bedroom/study furniture!
    /// </summary>
    public sealed class MultiStoryHouseInteriorSystem : MonoBehaviour
    {
        public static MultiStoryHouseInteriorSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private struct WalkInHouseSpec
        {
            public string ObjectName;
            public float MinX, MaxX, MinZ, MaxZ;
            public float Floor2Y;
            public bool IsPlayerHome;
        }

        // Exact interior footprints matching OurWorldPrototypeSetup.Sultanbeyli AddHollowRoomColliders
        private static readonly WalkInHouseSpec[] MultiStoryHouses =
        {
            new WalkInHouseSpec { ObjectName = "Selman_No48_HeroHouse",            MinX = -4.0f, MaxX = 4.4f, MinZ = -6.2f, MaxZ =  0.6f, Floor2Y = 3.25f, IsPlayerHome = true },
            new WalkInHouseSpec { ObjectName = "Selman_No48_Backdrop_YellowApt",   MinX = -5.0f, MaxX = 5.0f, MinZ = -4.6f, MaxZ =  4.6f, Floor2Y = 3.25f },
            new WalkInHouseSpec { ObjectName = "Selman_No48_Backdrop_ModernApt",   MinX = -5.6f, MaxX = 5.6f, MinZ = -4.8f, MaxZ =  4.8f, Floor2Y = 3.25f },
            new WalkInHouseSpec { ObjectName = "Selman_No52_House",                MinX = -4.4f, MaxX = 4.4f, MinZ = -6.5f, MaxZ =  0.6f, Floor2Y = 3.35f },
            new WalkInHouseSpec { ObjectName = "Selman_No66_House",                MinX = -2.0f, MaxX = 4.0f, MinZ = -5.8f, MaxZ =  0.2f, Floor2Y = 3.30f },
            new WalkInHouseSpec { ObjectName = "Selman_No81_PowderBlueApt",        MinX = -4.4f, MaxX = 4.4f, MinZ = -8.3f, MaxZ = -0.6f, Floor2Y = 3.20f },
            new WalkInHouseSpec { ObjectName = "Selman_WhiteVilla",                MinX = -5.0f, MaxX = 5.0f, MinZ = -6.2f, MaxZ =  1.0f, Floor2Y = 3.20f },
            new WalkInHouseSpec { ObjectName = "Selman_No46S_House",               MinX = -4.3f, MaxX = 4.3f, MinZ = -6.3f, MaxZ =  0.6f, Floor2Y = 3.15f },
            new WalkInHouseSpec { ObjectName = "Selman_PeachCornerApt",            MinX = -4.5f, MaxX = 4.5f, MinZ = -5.9f, MaxZ =  0.9f, Floor2Y = 3.35f }
        };

        private readonly List<Material> _mats = new List<Material>(8);
        private Material _oakMat;
        private Material _darkWoodMat;
        private Material _wallCreamMat;
        private Material _rugMat;
        private Material _bedMat;
        private Material _glowMat;

        public static MultiStoryHouseInteriorSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("MultiStoryHouseInteriorSystem");
            Instance = go.AddComponent<MultiStoryHouseInteriorSystem>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            BuildMaterials();
            UpgradeAllMultiStoryHouses();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _mats.Count; i++)
            {
                if (_mats[i] != null) Destroy(_mats[i]);
            }
            _mats.Clear();
            if (Instance == this) Instance = null;
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Sprites/Default");

            _oakMat       = MakeMat(lit, "HouseF2_Oak",      new Color(0.66f, 0.48f, 0.30f), 0.36f, "wood_oak_albedo", null);
            _darkWoodMat  = MakeMat(lit, "HouseF2_DarkWood", new Color(0.32f, 0.22f, 0.14f), 0.38f, "wood_oak_albedo", "wood_oak_normal");
            _wallCreamMat = MakeMat(lit, "HouseF2_Wall",     new Color(0.92f, 0.89f, 0.84f), 0.20f, "facade_plaster_weathered_albedo", null);
            _rugMat       = MakeMat(lit, "HouseF2_Rug",      new Color(0.58f, 0.18f, 0.22f), 0.14f, "fabric_linen_albedo", "fabric_linen_normal");
            _bedMat       = MakeMat(lit, "HouseF2_Bed",      new Color(0.20f, 0.42f, 0.56f), 0.18f, "fabric_linen_albedo", "fabric_linen_normal");

            _glowMat = new Material(lit) { name = "HouseF2_Glow" };
            if (_glowMat.HasProperty("_BaseColor")) _glowMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.82f));
            if (_glowMat.HasProperty("_EmissionColor"))
            {
                _glowMat.EnableKeyword("_EMISSION");
                _glowMat.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.76f) * 1.15f);
            }
            _mats.Add(_glowMat);
        }

        private void UpgradeAllMultiStoryHouses()
        {
            int upgraded = 0;
            for (int i = 0; i < MultiStoryHouses.Length; i++)
            {
                WalkInHouseSpec spec = MultiStoryHouses[i];
                GameObject house = GameObject.Find(spec.ObjectName);
                if (house == null) continue;

                // Only add 2nd floor if the house mesh actually looks 2+ stories tall (>= 5.4m)!
                Bounds b = ComputeRendererBounds(house);
                if (b.size.y < 5.2f) continue;

                if (house.transform.Find("SecondFloor_Walkable") != null) continue;
                BuildSecondFloorAndStairs(house.transform, spec);
                upgraded++;
            }

            if (upgraded > 0)
            {
                Debug.Log($"[MultiStoryHouses] Added walkable oak stairs & furnished 2nd floor to {upgraded} multi-story houses.");
            }
        }

        private void BuildSecondFloorAndStairs(Transform houseRoot, WalkInHouseSpec spec)
        {
            // Remove any old solid ceiling/roof collider at Floor2Y so players walk cleanly up the stairs!
            BoxCollider[] existingBoxes = houseRoot.GetComponentsInChildren<BoxCollider>(true);
            for (int i = 0; i < existingBoxes.Length; i++)
            {
                BoxCollider bc = existingBoxes[i];
                if (bc == null || bc.isTrigger) continue;
                string bn = bc.name.ToLowerInvariant();
                if (bn.Contains("roof") || bn.Contains("ceil") || (bc.center.y >= 2.8f && bc.center.y <= 3.9f && bc.size.y <= 0.65f))
                {
                    bc.enabled = false;
                }
            }

            Transform f2Root = new GameObject("SecondFloor_Walkable").transform;
            f2Root.SetParent(houseRoot, false);

            float w = spec.MaxX - spec.MinX;
            float d = spec.MaxZ - spec.MinZ;
            float cx = (spec.MinX + spec.MaxX) * 0.5f;
            float cz = (spec.MinZ + spec.MaxZ) * 0.5f;
            float fy = spec.Floor2Y;

            // Place the staircase cleanly along the right/east interior wall (width 1.35m)
            float stairW = 1.32f;
            float stairX = spec.MaxX - stairW * 0.5f - 0.14f;
            float stairZBot = spec.MaxZ - 0.65f;
            float stairZTop = spec.MinZ + 1.45f;
            float stairRun = Mathf.Max(2.8f, stairZBot - stairZTop);
            float stairMidZ = (stairZBot + stairZTop) * 0.5f;

            // 1. Walkable smooth collision ramp + 13 oak visual stair steps (y: 0.09 -> fy)
            float rise = fy - 0.09f;
            float hyp = Mathf.Sqrt(stairRun * stairRun + rise * rise);
            float pitchDeg = Mathf.Atan2(rise, stairRun) * Mathf.Rad2Deg;

            GameObject rampColGo = new GameObject("StairWalkRampCollider");
            rampColGo.transform.SetParent(f2Root, false);
            rampColGo.transform.localPosition = new Vector3(stairX, 0.09f + rise * 0.5f - 0.10f, stairMidZ);
            rampColGo.transform.localRotation = Quaternion.Euler(pitchDeg, 0f, 0f);
            BoxCollider rbc = rampColGo.AddComponent<BoxCollider>();
            rbc.size = new Vector3(stairW, 0.18f, hyp + 0.35f);

            const int stepCount = 13;
            float stepDepth = stairRun / stepCount;
            for (int s = 0; s < stepCount; s++)
            {
                float t = (s + 0.5f) / stepCount;
                float sy = Mathf.Lerp(0.14f, fy - 0.06f, t);
                float sz = Mathf.Lerp(stairZBot, stairZTop, t);
                Box($"Step_{s}", f2Root, new Vector3(stairX, sy, sz), new Vector3(stairW - 0.04f, 0.10f, stepDepth + 0.06f), _oakMat, col: false);
            }

            // Inner wooden stair handrail
            GameObject rail = Box("StairHandrail", f2Root, new Vector3(stairX - stairW * 0.48f, 0.92f + rise * 0.5f, stairMidZ), new Vector3(0.07f, 0.08f, hyp), _darkWoodMat, col: false);
            rail.transform.localRotation = Quaternion.Euler(pitchDeg, 0f, 0f);

            // 2. Second-Floor Parquet Slab split cleanly around the stairwell cutout!
            float mainFloorMaxX = stairX - stairW * 0.5f - 0.06f;
            float mainFloorW = Mathf.Max(2.2f, mainFloorMaxX - spec.MinX);
            float mainFloorCx = (spec.MinX + mainFloorMaxX) * 0.5f;
            Box("Floor2_MainSlab", f2Root, new Vector3(mainFloorCx, fy - 0.08f, cz), new Vector3(mainFloorW, 0.16f, d), _oakMat, col: true);

            // The slab is seen from the ground floor too: a plastered ceiling hides its underside.
            Box("Floor2_Ceiling", f2Root, new Vector3(mainFloorCx, fy - 0.175f, cz), new Vector3(mainFloorW, 0.03f, d), _wallCreamMat, col: false);

            // Top landing slab connecting the top of the stairs to the main 2nd floor
            float landingD = Mathf.Max(1.35f, stairZTop - spec.MinZ);
            float landingCz = spec.MinZ + landingD * 0.5f;
            Box("Floor2_TopLanding", f2Root, new Vector3(stairX, fy - 0.08f, landingCz), new Vector3(stairW + 0.24f, 0.16f, landingD), _oakMat, col: true);

            // Safety railing along the open stairwell edge on Floor 2
            Box("StairwellGuardRail", f2Root, new Vector3(mainFloorMaxX + 0.04f, fy + 0.52f, stairMidZ + 0.2f), new Vector3(0.08f, 1.04f, stairRun - 0.2f), _darkWoodMat, col: true);

            // 3. Second-Floor Perimeter Containment Walls + Ceiling LED Panel
            float wallH = 2.85f;
            float wallCy = fy + wallH * 0.5f;
            Box("F2_Wall_W", f2Root, new Vector3(spec.MinX - 0.06f, wallCy, cz), new Vector3(0.16f, wallH, d), _wallCreamMat, col: true);
            Box("F2_Wall_E", f2Root, new Vector3(spec.MaxX + 0.06f, wallCy, cz), new Vector3(0.16f, wallH, d), _wallCreamMat, col: true);
            Box("F2_Wall_N", f2Root, new Vector3(cx, wallCy, spec.MinZ - 0.06f), new Vector3(w, wallH, 0.16f), _wallCreamMat, col: true);
            Box("F2_Wall_S", f2Root, new Vector3(cx, wallCy, spec.MaxZ + 0.06f), new Vector3(w, wallH, 0.16f), _wallCreamMat, col: true);
            Box("F2_CeilingLed", f2Root, new Vector3(mainFloorCx, fy + wallH - 0.08f, cz), new Vector3(1.6f, 0.05f, 0.65f), _glowMat, col: false);

            // 4. Cozy Upstairs Bedroom & Study Furnishings!
            // Woven rug
            Box("F2_Rug", f2Root, new Vector3(mainFloorCx, fy + 0.015f, cz), new Vector3(Mathf.Min(2.8f, mainFloorW - 0.8f), 0.02f, Mathf.Min(2.4f, d - 1.2f)), _rugMat, col: false);

            // Double bed against the West wall
            float bedX = spec.MinX + 1.15f;
            float bedZ = spec.MinZ + 1.65f;
            Box("F2_BedFrame",    f2Root, new Vector3(bedX, fy + 0.22f, bedZ), new Vector3(1.90f, 0.34f, 1.45f), _darkWoodMat, col: true);
            Box("F2_BedMattress", f2Root, new Vector3(bedX, fy + 0.44f, bedZ), new Vector3(1.80f, 0.18f, 1.36f), _bedMat, col: false);
            Box("F2_BedPillow1",  f2Root, new Vector3(bedX - 0.68f, fy + 0.56f, bedZ - 0.30f), new Vector3(0.34f, 0.12f, 0.48f), _wallCreamMat, col: false);
            Box("F2_BedPillow2",  f2Root, new Vector3(bedX - 0.68f, fy + 0.56f, bedZ + 0.30f), new Vector3(0.34f, 0.12f, 0.48f), _wallCreamMat, col: false);

            // Study desk & bookcase against the South window wall
            float deskZ = spec.MaxZ - 0.65f;
            Box("F2_StudyDesk", f2Root, new Vector3(mainFloorCx, fy + 0.38f, deskZ), new Vector3(1.55f, 0.76f, 0.72f), _oakMat, col: true);
            Box("F2_Bookshelf", f2Root, new Vector3(spec.MinX + 0.38f, fy + 1.05f, spec.MaxZ - 1.45f), new Vector3(0.45f, 2.10f, 1.35f), _darkWoodMat, col: true);
        }

        private static Bounds ComputeRendererBounds(GameObject go)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = default;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!has) { b = rends[i].bounds; has = true; }
                else b.Encapsulate(rends[i].bounds);
            }
            return b;
        }

        private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool col)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!col) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private Material MakeMat(Shader sh, string name, Color col, float smooth, string albName, string nrmName)
        {
            Material m = new Material(sh) { name = name };
            _mats.Add(m);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (!string.IsNullOrEmpty(albName))
            {
                Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albName);
                if (alb != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
            }
            if (!string.IsNullOrEmpty(nrmName) && m.HasProperty("_BumpMap"))
            {
                Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + nrmName);
                if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            }
            return m;
        }
    }
}
