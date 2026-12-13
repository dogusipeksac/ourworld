using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Animated 3D underwater fish schools (Golden Koi, Silver Carp, Olive Trout, Crimson Koi)
    /// swimming inside Sultanbeyli Göleti at depths y = -0.65m..-2.95m.
    /// Sculpted streamlined fish mesh with dorsal/pectoral/forked tail fins, live tail-wag swim animation,
    /// player-dive scatter reaction, 85m distance culling, 0 extra lights, 0 B extra binary assets.
    /// </summary>
    public sealed class LakeFishSchool : MonoBehaviour
    {
        private static readonly Vector3 LakeCenter = new Vector3(-198f, 0f, 0f);
        private const float CullDistSq = 85f * 85f;

        private struct FishAgent
        {
            public Transform Tr;
            public Vector3 SchoolCenter;
            public float RadiusX;
            public float RadiusZ;
            public float DepthY;
            public float Angle;
            public float AngularSpeed;
            public float Phase;
            public float Scale;
            public Vector3 ScatterVel;
        }

        private readonly List<FishAgent> _fish = new List<FishAgent>(28);
        private readonly List<Object> _owned = new List<Object>(12);
        private GameObject _root;
        private float _cullTimer;
        private bool _visible = true;

        private void Start()
        {
            BuildFishSchools();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
        }

        private void BuildFishSchools()
        {
            _root = new GameObject("SultanbeyliLake_UnderwaterFish");
            _root.transform.SetParent(transform, false);

            Mesh fishMesh = BuildSculptedFishMesh();
            _owned.Add(fishMesh);

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color[] palette =
            {
                new Color(0.98f, 0.48f, 0.10f), // Golden-Orange Koi
                new Color(0.76f, 0.82f, 0.86f), // Silver Carp (Sazan)
                new Color(0.42f, 0.54f, 0.32f), // Olive Lake Trout (Alabalık)
                new Color(0.92f, 0.24f, 0.16f)  // Crimson Koi
            };
            Material[] mats = new Material[palette.Length];
            for (int i = 0; i < palette.Length; i++)
            {
                Material m = new Material(sh) { name = $"MAT_LakeFish_{i}" };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", palette[i]);
                if (m.HasProperty("_Color")) m.SetColor("_Color", palette[i]);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.72f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.22f);
                _owned.Add(m);
                mats[i] = m;
            }

            Vector3[] schoolCenters =
            {
                LakeCenter + new Vector3( 7.5f, 0f,  4.5f),
                LakeCenter + new Vector3(-6.5f, 0f, -5.0f),
                LakeCenter + new Vector3( 1.0f, 0f, -6.5f)
            };

            System.Random rng = new System.Random(2026);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

            int fishCount = 24;
            for (int i = 0; i < fishCount; i++)
            {
                int sIdx = i % schoolCenters.Length;
                GameObject go = new GameObject($"LakeFish_{i + 1:00}");
                go.transform.SetParent(_root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = fishMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[i % mats.Length];
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                float scale = R(0.75f, 1.35f);
                go.transform.localScale = Vector3.one * scale;

                float dirSign = (sIdx % 2 == 0) ? 1f : -1f;
                var fa = new FishAgent
                {
                    Tr = go.transform,
                    SchoolCenter = schoolCenters[sIdx] + new Vector3(R(-2.2f, 2.2f), 0f, R(-1.8f, 1.8f)),
                    RadiusX = R(3.2f, 8.8f),
                    RadiusZ = R(2.6f, 6.8f),
                    DepthY = R(-2.85f, -0.58f),
                    Angle = R(0f, Mathf.PI * 2f),
                    AngularSpeed = dirSign * R(0.24f, 0.44f),
                    Phase = R(0f, 10f),
                    Scale = scale,
                    ScatterVel = Vector3.zero
                };
                fa.Tr.position = EvaluateOrbit(fa, 0f);
                _fish.Add(fa);
            }
        }

        private static Vector3 EvaluateOrbit(in FishAgent f, float t)
        {
            float bob = Mathf.Sin(t * 1.4f + f.Phase) * 0.14f;
            return new Vector3(
                f.SchoolCenter.x + Mathf.Cos(f.Angle) * f.RadiusX,
                Mathf.Clamp(f.DepthY + bob, -3.15f, -0.35f),
                f.SchoolCenter.z + Mathf.Sin(f.Angle) * f.RadiusZ);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _root == null) return;

            PlayerModeController pm = PlayerModeController.Instance;
            Vector3 playerPos = pm != null ? pm.ActiveWorldPosition : Vector3.zero;

            _cullTimer -= dt;
            if (_cullTimer <= 0f)
            {
                _cullTimer = 0.7f;
                bool show = pm == null || (playerPos - LakeCenter).sqrMagnitude <= CullDistSq;
                if (_visible != show)
                {
                    _visible = show;
                    _root.SetActive(show);
                }
            }
            if (!_visible) return;

            float t = Time.time;
            bool playerInWater = pm != null && playerPos.y < 0.35f && (playerPos - LakeCenter).sqrMagnitude < 32f * 32f;

            for (int i = 0; i < _fish.Count; i++)
            {
                FishAgent f = _fish[i];
                if (f.Tr == null) continue;

                Vector3 prevPos = f.Tr.position;
                f.Angle += f.AngularSpeed * dt;
                Vector3 orbitPos = EvaluateOrbit(f, t);

                // Gently scatter away if player dives right next to this fish
                if (playerInWater)
                {
                    Vector3 away = prevPos - playerPos;
                    float sq = away.sqrMagnitude;
                    if (sq < 2.6f * 2.6f && sq > 0.01f)
                    {
                        f.ScatterVel = Vector3.Lerp(f.ScatterVel, away.normalized * 2.8f, dt * 6f);
                    }
                }
                f.ScatterVel = Vector3.MoveTowards(f.ScatterVel, Vector3.zero, dt * 2.2f);

                Vector3 targetPos = Vector3.Lerp(prevPos, orbitPos, 1f - Mathf.Exp(-3.2f * dt)) + f.ScatterVel * dt;
                targetPos.y = Mathf.Clamp(targetPos.y, -3.15f, -0.30f);
                f.Tr.position = targetPos;

                Vector3 vel = targetPos - prevPos;
                if (vel.sqrMagnitude > 0.00001f)
                {
                    // Natural sinusoidal tail-swish yaw oscillation!
                    float wagYaw = Mathf.Sin(t * (7.5f + f.Scale * 2f) + f.Phase) * 11f;
                    Quaternion look = Quaternion.LookRotation(vel.normalized, Vector3.up);
                    f.Tr.rotation = Quaternion.Slerp(f.Tr.rotation, look * Quaternion.Euler(0f, wagYaw, 0f), 1f - Mathf.Exp(-9f * dt));
                }

                _fish[i] = f;
            }
        }

        /// <summary>Builds a clean, streamlined 3D fish mesh facing +Z with dorsal fin, pectoral fins &amp; forked tail.</summary>
        private static Mesh BuildSculptedFishMesh()
        {
            var verts = new List<Vector3>(36);
            var tris = new List<int>(96);

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            // Key body stations along +Z (nose = +0.26, tail tip = -0.32)
            Vector3 nose = new Vector3(0f, 0.00f, 0.26f);
            Vector3 topF = new Vector3(0f, 0.085f, 0.07f);
            Vector3 botF = new Vector3(0f, -0.075f, 0.07f);
            Vector3 midL = new Vector3(-0.068f, 0.005f, 0.05f);
            Vector3 midR = new Vector3( 0.068f, 0.005f, 0.05f);
            Vector3 tailRoot = new Vector3(0f, 0.00f, -0.20f);

            // Front half (nose -> mid body)
            AddTri(nose, topF, midR);
            AddTri(nose, midR, botF);
            AddTri(nose, botF, midL);
            AddTri(nose, midL, topF);

            // Rear half (mid body -> tail root)
            AddTri(topF, tailRoot, midR);
            AddTri(midR, tailRoot, botF);
            AddTri(botF, tailRoot, midL);
            AddTri(midL, tailRoot, topF);

            // Forked Tail Fin (double-sided)
            Vector3 tUp = new Vector3(0f, 0.11f, -0.33f);
            Vector3 tMid = new Vector3(0f, 0.00f, -0.26f);
            Vector3 tDn = new Vector3(0f, -0.10f, -0.33f);
            AddTri(tailRoot, tUp, tMid); AddTri(tailRoot, tMid, tUp);
            AddTri(tailRoot, tMid, tDn); AddTri(tailRoot, tDn, tMid);

            // Dorsal Fin (top ridge, double-sided)
            Vector3 dFront = new Vector3(0f, 0.075f, 0.06f);
            Vector3 dPeak  = new Vector3(0f, 0.145f, -0.04f);
            Vector3 dBack  = new Vector3(0f, 0.035f, -0.11f);
            AddTri(dFront, dPeak, dBack); AddTri(dFront, dBack, dPeak);

            // Left & Right Pectoral Fins (double-sided)
            Vector3 pRootL = new Vector3(-0.055f, -0.02f, 0.05f);
            Vector3 pTipL  = new Vector3(-0.145f, -0.06f, -0.04f);
            Vector3 pBackL = new Vector3(-0.045f, -0.03f, -0.04f);
            AddTri(pRootL, pTipL, pBackL); AddTri(pRootL, pBackL, pTipL);

            Vector3 pRootR = new Vector3( 0.055f, -0.02f, 0.05f);
            Vector3 pTipR  = new Vector3( 0.145f, -0.06f, -0.04f);
            Vector3 pBackR = new Vector3( 0.045f, -0.03f, -0.04f);
            AddTri(pRootR, pBackR, pTipR); AddTri(pRootR, pTipR, pBackR);

            Mesh m = new Mesh { name = "SculptedLakeFish" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
