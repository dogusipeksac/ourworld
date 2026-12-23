using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using OurWorld.Fishing;

namespace OurWorld.World
{
    /// <summary>
    /// Animated 3D underwater fish schools (carp and trout)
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
            public FishVisual Visual;
            public Vector3 ScatterVel;
        }

        private readonly List<FishAgent> _fish = new List<FishAgent>(28);
        private GameObject _root;
        private float _cullTimer;
        private bool _visible = true;

        private void Start()
        {
            BuildFishSchools();
        }

        private void BuildFishSchools()
        {
            _root = new GameObject("SultanbeyliLake_UnderwaterFish");
            _root.transform.SetParent(transform, false);

            string[] species = { "common_carp", "grass_carp", "trout", "crucian_carp" };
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
                FishVisual visual = FishVisual.Create(_root.transform);
                visual.name = $"LakeFish_{i + 1:00}";
                visual.Show(FishingCatalog.Species(species[i % species.Length]), R(38f, 78f), i % species.Length == 0);

                float dirSign = (sIdx % 2 == 0) ? 1f : -1f;
                var fa = new FishAgent
                {
                    Tr = visual.transform,
                    SchoolCenter = schoolCenters[sIdx] + new Vector3(R(-2.2f, 2.2f), 0f, R(-1.8f, 1.8f)),
                    RadiusX = R(3.2f, 8.8f),
                    RadiusZ = R(2.6f, 6.8f),
                    DepthY = R(-2.85f, -0.58f),
                    Angle = R(0f, Mathf.PI * 2f),
                    AngularSpeed = dirSign * R(0.24f, 0.44f),
                    Phase = R(0f, 10f),
                    Visual = visual,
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
                    Quaternion look = Quaternion.LookRotation(vel.normalized, Vector3.up);
                    f.Tr.rotation = Quaternion.Slerp(f.Tr.rotation, look, 1f - Mathf.Exp(-9f * dt));
                }
                f.Visual.Animate(Mathf.Clamp01(vel.magnitude / (dt * 4f)), 0f, 0f, 1f, dt);
                _fish[i] = f;
            }
        }
    }
}
