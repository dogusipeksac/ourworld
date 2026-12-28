using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;
using GraphicsTier = OurWorld.Core.GraphicsTier;

namespace OurWorld.World
{
    /// <summary>
    /// Mobile-optimized, single-draw-call world-space ship wake, Kelvin V-wave, bow wave collar,
    /// stern prop-wash and reverse-gear foam system shared across all player and NPC vessels.
    /// Zero per-frame GC allocations; scales trail sample budgets cleanly with GraphicsProfileManager.
    /// </summary>
    public sealed class MarineWakeSystem : MonoBehaviour
    {
        public static MarineWakeSystem Instance { get; private set; }
        public static float WaterlineLiftM => 0.088f;

        private readonly struct WakeProfile
        {
            public readonly float InitialHalfWidthMul;
            public readonly float SpreadRateMps;
            public readonly float MaxAge;
            public readonly float PropIntensity;
            public readonly float BowScale;
            public readonly float Sharpness;
            public readonly float SprayStrength;

            public WakeProfile(float initMul, float spread, float maxAge, float prop, float bow, float sharp, float spray)
            {
                InitialHalfWidthMul = initMul;
                SpreadRateMps = spread;
                MaxAge = maxAge;
                PropIntensity = prop;
                BowScale = bow;
                Sharpness = sharp;
                SprayStrength = spray;
            }

            public static WakeProfile Of(MarineStyle style) => style switch
            {
                // Heavy displacement vessels: wide lingering V-wake, heavy twin-screw prop wash & broad bow wave
                MarineStyle.Cargo     => new WakeProfile(1.12f, 1.48f, 6.2f, 1.15f, 1.32f, 0.45f, 0.95f),
                MarineStyle.Ferry     => new WakeProfile(1.08f, 1.32f, 5.8f, 1.25f, 1.18f, 0.54f, 0.90f),
                // Narrow planing high-speed runabout: crisp narrow long V-wake + lively rooster-tail & bow spray
                MarineStyle.Speedboat => new WakeProfile(0.86f, 0.68f, 4.8f, 1.22f, 1.05f, 0.92f, 1.15f),
                // Semi-displacement motor vessels
                MarineStyle.Yacht     => new WakeProfile(0.98f, 0.96f, 4.9f, 0.96f, 1.04f, 0.72f, 0.85f),
                MarineStyle.Trawler   => new WakeProfile(1.04f, 1.05f, 4.9f, 0.92f, 1.02f, 0.50f, 0.75f),
                // Light outboard fishing skiff: nimble tight wake + lively outboard prop wash
                MarineStyle.Skiff     => new WakeProfile(0.92f, 0.66f, 3.9f, 0.86f, 0.88f, 0.78f, 0.72f),
                // Traditional gulet & wind-driven sailboat: silky gentle V-wave, minimal soft prop wash
                MarineStyle.Gulet     => new WakeProfile(0.96f, 0.82f, 4.5f, 0.34f, 0.82f, 0.36f, 0.40f),
                MarineStyle.Sailboat  => new WakeProfile(0.86f, 0.62f, 4.1f, 0.22f, 0.76f, 0.40f, 0.32f),
                _                     => new WakeProfile(1.00f, 0.90f, 4.6f, 0.85f, 0.95f, 0.60f, 0.70f)
            };
        }

        private struct TrailSample
        {
            public Vector3 Pos;
            public Vector3 Right;
            public float HalfWidth;
            public float SpreadRate;
            public float Age;
            public float MaxAge;
            public float DistanceAccum;
            public float Intensity;
            public float PropIntensity;
            public float Sharpness;
        }

        private sealed class VesselWakeTrack
        {
            public Transform Vessel;
            public MarineStyle Style;
            public WakeProfile Profile;
            public readonly TrailSample[] Samples = new TrailSample[40];
            public int Head;   // index of oldest sample
            public int Count;  // active sample count
            public float DistanceAccum;
            public Vector3 LastEmitPos;
            public bool HasLastEmit;
            public float SprayCooldown;
            public float LastReportedTime;

            // Live hull state for curved bow/stern waterline collar
            public Vector3 HullPos;
            public Vector3 HullFwd;
            public Vector3 HullRight;
            public float HullLength;
            public float HullHalfBeam;
            public float WaterY;
            public float Speed01;
            public float SignedSpeed;
            public bool LastEmissionReverse;

            public void Clear()
            {
                Head = 0;
                Count = 0;
                HasLastEmit = false;
                Speed01 = 0f;
                SignedSpeed = 0f;
            }
        }

        private const int MaxTracks = 24;
        private readonly Dictionary<Transform, VesselWakeTrack> _tracks = new Dictionary<Transform, VesselWakeTrack>(MaxTracks);
        private readonly List<VesselWakeTrack> _trackList = new List<VesselWakeTrack>(MaxTracks);
        private readonly List<Transform> _pruneKeys = new List<Transform>(8);

        // Pre-allocated dynamic mesh buffers (zero per-frame GC!)
        private Mesh _mesh;
        private Material _mat;
        private readonly List<Vector3> _verts = new List<Vector3>(2048);
        private readonly List<Vector2> _uv0 = new List<Vector2>(2048);
        private readonly List<Vector2> _uv1 = new List<Vector2>(2048);
        private readonly List<Color32> _cols = new List<Color32>(2048);
        private readonly List<int> _tris = new List<int>(6144);

        public int ActiveRibbonCount { get; private set; }
        public int ActiveVertexCount { get; private set; }

        public int CurrentMaxSamplesPerVessel
        {
            get
            {
                var gpm = GraphicsProfileManager.Instance;
                if (gpm != null)
                {
                    if (gpm.CurrentTier == GraphicsTier.Low) return 14;
                    if (gpm.CurrentTier == GraphicsTier.Medium) return 22;
                }
                return 34;
            }
        }

        private int CurrentMaxActiveRibbons
        {
            get
            {
                var gpm = GraphicsProfileManager.Instance;
                if (gpm != null)
                {
                    if (gpm.CurrentTier == GraphicsTier.Low) return 4;
                    if (gpm.CurrentTier == GraphicsTier.Medium) return 8;
                }
                return 14;
            }
        }

        private float CurrentCullDistance
        {
            get
            {
                var gpm = GraphicsProfileManager.Instance;
                if (gpm != null)
                {
                    if (gpm.CurrentTier == GraphicsTier.Low) return 145f;
                    if (gpm.CurrentTier == GraphicsTier.Medium) return 220f;
                }
                return 340f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            EnsureInstance();
        }

        public static MarineWakeSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("OurWorld_MarineWakeSystem");
            Instance = go.AddComponent<MarineWakeSystem>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            Shader sh = Resources.Load<Shader>("ShipWakeSurface");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            _mat = new Material(sh) { name = "MAT_ShipWakeSurface" };

            _mesh = new Mesh { name = "MarineWake_DynamicRibbon" };
            _mesh.MarkDynamic();
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_mat != null) Destroy(_mat);
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Reports a vessel's live kinematic state on the water. Emits world-space V-wake ribbon samples,
        /// bow wave collar and pooled 3D spray/foam scaled to hull beam, vessel class, speed and gear direction.
        /// Stationary vessels emit zero new samples while previously emitted world-space trails decay naturally.
        /// </summary>
        public void ReportVessel(
            Transform vessel,
            MarineStyle style,
            Vector3 worldPos,
            Vector3 forward,
            Vector3 right,
            float length,
            float halfBeam,
            float signedSpeed,
            float maxSpeed,
            float waterY)
        {
            if (vessel == null) return;

            Camera cam = Camera.main;
            float cullDist = CurrentCullDistance;
            if (cam != null && (worldPos - cam.transform.position).sqrMagnitude > cullDist * cullDist)
            {
                if (_tracks.TryGetValue(vessel, out VesselWakeTrack farTrack))
                {
                    farTrack.Speed01 = 0f;
                    farTrack.SignedSpeed = 0f;
                }
                return;
            }

            if (!_tracks.TryGetValue(vessel, out VesselWakeTrack track))
            {
                if (_trackList.Count >= MaxTracks) return;
                track = new VesselWakeTrack { Vessel = vessel, Style = style, Profile = WakeProfile.Of(style) };
                _tracks[vessel] = track;
                _trackList.Add(track);
            }
            else if (track.Style != style)
            {
                track.Style = style;
                track.Profile = WakeProfile.Of(style);
            }

            Vector3 flatFwd = new Vector3(forward.x, 0f, forward.z);
            if (flatFwd.sqrMagnitude < 0.0001f) flatFwd = Vector3.forward;
            else flatFwd.Normalize();
            Vector3 flatRight = new Vector3(right.x, 0f, right.z);
            if (flatRight.sqrMagnitude < 0.0001f) flatRight = new Vector3(flatFwd.z, 0f, -flatFwd.x);
            else flatRight.Normalize();

            float absSpeed = Mathf.Abs(signedSpeed);
            float speed01 = Mathf.Clamp01(absSpeed / Mathf.Max(5.5f, maxSpeed));
            bool reverse = signedSpeed < -0.55f;

            track.LastReportedTime = Time.time;
            track.HullPos = worldPos;
            track.HullFwd = flatFwd;
            track.HullRight = flatRight;
            track.HullLength = Mathf.Max(3.5f, length);
            track.HullHalfBeam = Mathf.Max(0.75f, halfBeam);
            track.WaterY = waterY;
            track.SignedSpeed = signedSpeed;
            track.Speed01 = absSpeed >= 0.55f ? Mathf.Clamp01(0.18f + 0.82f * speed01) : 0f;

            if (absSpeed < 0.55f)
            {
                track.HasLastEmit = false;
                return;
            }

            // Detect large teleport jumps (> 24m in one frame) and cleanly start a fresh ribbon
            if (track.HasLastEmit && (worldPos - track.LastEmitPos).sqrMagnitude > 24f * 24f)
            {
                track.Clear();
                track.HullPos = worldPos;
                track.HullFwd = flatFwd;
                track.HullRight = flatRight;
                track.HullLength = Mathf.Max(3.5f, length);
                track.HullHalfBeam = Mathf.Max(0.75f, halfBeam);
                track.WaterY = waterY;
                track.SignedSpeed = signedSpeed;
                track.Speed01 = Mathf.Clamp01(0.18f + 0.82f * speed01);
            }

            // In forward gear: wake starts right under the stern quarters (-0.41*L) for seamless hull join.
            // In reverse gear: propeller boils wash forward past midship while stern cuts water first!
            Vector3 emitOrigin = reverse
                ? worldPos - flatFwd * (length * 0.14f)
                : worldPos - flatFwd * (length * 0.40f);
            emitOrigin.y = waterY + WaterlineLiftM;

            float spacing = Mathf.Clamp(halfBeam * 0.62f, 0.72f, 2.65f);
            bool shouldPush = !track.HasLastEmit;
            float stepDist = 0f;
            if (!shouldPush)
            {
                Vector3 delta = emitOrigin - track.LastEmitPos;
                delta.y = 0f;
                stepDist = delta.magnitude;
                if (stepDist >= spacing) shouldPush = true;
            }

            if (shouldPush)
            {
                track.DistanceAccum += stepDist;
                track.LastEmitPos = emitOrigin;
                track.HasLastEmit = true;
                track.LastEmissionReverse = reverse;

                WakeProfile p = track.Profile;
                float initHalfW = halfBeam * p.InitialHalfWidthMul * (reverse ? 1.18f : (0.78f + 0.28f * speed01));
                float maxAge = p.MaxAge * Mathf.Lerp(0.62f, 1.08f, speed01);

                var sample = new TrailSample
                {
                    Pos = emitOrigin,
                    Right = flatRight,
                    HalfWidth = initHalfW,
                    SpreadRate = p.SpreadRateMps * (0.48f + 0.68f * speed01) * (reverse ? 0.85f : 1f),
                    Age = 0f,
                    MaxAge = maxAge,
                    DistanceAccum = track.DistanceAccum,
                    Intensity = Mathf.Clamp01(0.32f + 0.68f * speed01),
                    PropIntensity = reverse ? Mathf.Min(1.35f, p.PropIntensity * 1.18f) : p.PropIntensity,
                    Sharpness = reverse ? 0.35f : p.Sharpness
                };
                PushSample(track, sample);
            }

            // Pooled 3D bow spray droplets & stern prop mist (respects mobile budget & reverse gear!)
            track.SprayCooldown -= Time.deltaTime;
            if (track.SprayCooldown <= 0f && absSpeed > 1.8f)
            {
                float tierInterval = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == GraphicsTier.Low ? 0.22f : 0.12f;
                track.SprayCooldown = tierInterval;
                Vector3 bowPos = worldPos + flatFwd * (length * 0.45f);
                Vector3 sternPos = worldPos - flatFwd * (length * 0.46f);
                bowPos.y = sternPos.y = waterY + WaterlineLiftM;
                VisualEffectsManager.SpawnShipWake(
                    bowPos,
                    sternPos,
                    flatFwd,
                    flatRight,
                    halfBeam,
                    speed01,
                    reverse,
                    track.Profile.PropIntensity,
                    track.Profile.SprayStrength);
            }
        }

        private void PushSample(VesselWakeTrack track, TrailSample s)
        {
            int cap = Mathf.Min(track.Samples.Length, CurrentMaxSamplesPerVessel);
            if (track.Count >= cap)
            {
                // Drop oldest sample from ring buffer
                int drop = track.Count - cap + 1;
                track.Head = (track.Head + drop) % track.Samples.Length;
                track.Count -= drop;
            }
            int writeIdx = (track.Head + track.Count) % track.Samples.Length;
            track.Samples[writeIdx] = s;
            track.Count++;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _verts.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _cols.Clear();
            _tris.Clear();
            _pruneKeys.Clear();

            int maxRibbons = CurrentMaxActiveRibbons;
            int maxSamplesCap = CurrentMaxSamplesPerVessel;
            int ribbonsBuilt = 0;

            for (int i = 0; i < _trackList.Count; i++)
            {
                VesselWakeTrack track = _trackList[i];
                if (track.Vessel == null)
                {
                    _pruneKeys.Add(track.Vessel);
                    continue;
                }

                // If vessel hasn't reported recently (e.g. stopped/docked/culled), fade its bow collar cleanly
                if (Time.time - track.LastReportedTime > 0.25f)
                {
                    track.Speed01 = Mathf.MoveTowards(track.Speed01, 0f, dt * 3.5f);
                    track.SignedSpeed = 0f;
                    track.HasLastEmit = false;
                }

                // Age all active world-space samples & widen their Kelvin V-arms naturally
                int alive = 0;
                for (int k = 0; k < track.Count; k++)
                {
                    int idx = (track.Head + k) % track.Samples.Length;
                    TrailSample s = track.Samples[idx];
                    s.Age += dt;
                    if (s.Age >= s.MaxAge) continue;
                    s.HalfWidth += s.SpreadRate * dt * (1f - 0.35f * (s.Age / s.MaxAge));
                    track.Samples[idx] = s;
                    if (alive == 0 && k > 0)
                    {
                        track.Head = idx;
                    }
                    alive++;
                }
                if (alive == 0)
                {
                    track.Count = 0;
                }
                else
                {
                    track.Count = alive;
                    // Enforce dynamic tier cap cleanly when switching High -> Low
                    if (track.Count > maxSamplesCap)
                    {
                        int trim = track.Count - maxSamplesCap;
                        track.Head = (track.Head + trim) % track.Samples.Length;
                        track.Count -= trim;
                    }
                }

                if (ribbonsBuilt >= maxRibbons) continue;

                bool drewAny = false;
                if (track.Count >= 2)
                {
                    AppendWakeRibbon(track);
                    drewAny = true;
                }

                if (track.Speed01 > 0.08f)
                {
                    AppendBowWaveCollar(track);
                    drewAny = true;
                }

                if (drewAny) ribbonsBuilt++;
            }

            if (_pruneKeys.Count > 0)
            {
                for (int i = 0; i < _pruneKeys.Count; i++)
                {
                    Transform k = _pruneKeys[i];
                    if (k != null) _tracks.Remove(k);
                }
                _trackList.RemoveAll(t => t.Vessel == null);
            }

            ActiveRibbonCount = ribbonsBuilt;
            ActiveVertexCount = _verts.Count;

            _mesh.Clear();
            if (_verts.Count > 0)
            {
                _mesh.SetVertices(_verts);
                _mesh.SetUVs(0, _uv0);
                _mesh.SetUVs(1, _uv1);
                _mesh.SetColors(_cols);
                _mesh.SetTriangles(_tris, 0);
                // Wide static bounds guarantee Unity never frustum-culls active ocean/strait wakes
                _mesh.bounds = new Bounds(new Vector3(-250f, 0f, 0f), new Vector3(4000f, 120f, 4000f));
            }
        }

        private void AppendWakeRibbon(VesselWakeTrack track)
        {
            int count = track.Count;
            int baseV = _verts.Count;

            for (int k = 0; k < count; k++)
            {
                int idx = (track.Head + k) % track.Samples.Length;
                TrailSample s = track.Samples[idx];
                float age01 = Mathf.Clamp01(s.Age / Mathf.Max(0.01f, s.MaxAge));

                // Smooth feather at both oldest tail (k==0) and newest stern contact (k==count-1) — zero boxy cut!
                float tailFade = k == 0 ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 2.5f));
                float headFade = k == count - 1 ? (track.Speed01 < 0.05f ? 0.18f : 0.42f) : 1f;
                float tAge = Mathf.InverseLerp(0.18f, 1.0f, age01);
                float ageFade = 1f - (tAge * tAge * (3f - 2f * tAge));
                float alpha = Mathf.Clamp01(tailFade * headFade * ageFade);

                Vector3 leftPos = s.Pos - s.Right * s.HalfWidth;
                Vector3 rightPos = s.Pos + s.Right * s.HalfWidth;

                Color32 c = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(s.Intensity * 255f), 0, 255),
                    0, // bowCollarFlag = 0 (V-wake ribbon)
                    (byte)Mathf.Clamp(Mathf.RoundToInt(s.Sharpness * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255));

                _verts.Add(leftPos);
                _verts.Add(rightPos);
                _uv0.Add(new Vector2(0f, s.DistanceAccum));
                _uv0.Add(new Vector2(1f, s.DistanceAccum));
                _uv1.Add(new Vector2(age01, s.PropIntensity));
                _uv1.Add(new Vector2(age01, s.PropIntensity));
                _cols.Add(c);
                _cols.Add(c);

                if (k > 0)
                {
                    int v0 = baseV + (k - 1) * 2;
                    int v1 = v0 + 1;
                    int v2 = v0 + 2;
                    int v3 = v0 + 3;
                    _tris.Add(v0); _tris.Add(v2); _tris.Add(v1);
                    _tris.Add(v1); _tris.Add(v2); _tris.Add(v3);
                }
            }
        }

        private void AppendBowWaveCollar(VesselWakeTrack track)
        {
            // Curved foam moustache wrapping from bow stem along port & starboard forward hull shoulders
            // In reverse gear, wraps softly around the stern transom cutting backward into the water!
            bool rev = track.SignedSpeed < -0.55f;
            Vector3 leadDir = rev ? -track.HullFwd : track.HullFwd;
            float halfLen = track.HullLength * 0.48f;
            float beam = track.HullHalfBeam;
            float collarSpread = Mathf.Lerp(0.55f, 1.85f, Mathf.Clamp01(beam / 4.5f)) * track.Profile.BowScale * (0.55f + 0.55f * track.Speed01);
            float y = track.WaterY + WaterlineLiftM + 0.015f;
            float intensity = Mathf.Clamp01(track.Speed01 * (rev ? 0.72f : 1.05f));

            const int segs = 6;
            for (int side = -1; side <= 1; side += 2)
            {
                int baseV = _verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs; // 0 = stem tip, 1 = aft shoulder taper
                    float zAlong = Mathf.Lerp(halfLen * 1.03f, -halfLen * 0.22f, t);
                    float hullW = beam * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t * 1.25f) * Mathf.PI * 0.5f), 0.72f);
                    float outerOffset = collarSpread * Mathf.Lerp(0.24f, 1.32f, t);

                    Vector3 innerPt = track.HullPos + leadDir * zAlong + track.HullRight * (side * hullW * 0.92f);
                    Vector3 outerPt = track.HullPos + leadDir * (zAlong - outerOffset * 0.42f) + track.HullRight * (side * (hullW + outerOffset));
                    innerPt.y = outerPt.y = y;

                    float alpha = Mathf.Sin(t * Mathf.PI) * intensity;
                    Color32 c = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(intensity * 255f), 0, 255),
                        255, // bowCollarFlag = 1 (bow/hull waterline wave)
                        (byte)Mathf.Clamp(Mathf.RoundToInt(track.Profile.Sharpness * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f), 0, 255));

                    _verts.Add(innerPt);
                    _verts.Add(outerPt);
                    _uv0.Add(new Vector2(0f, t));
                    _uv0.Add(new Vector2(1f, t));
                    _uv1.Add(new Vector2(t * 0.3f, track.Profile.PropIntensity));
                    _uv1.Add(new Vector2(t * 0.3f, track.Profile.PropIntensity));
                    _cols.Add(c);
                    _cols.Add(c);

                    if (i > 0)
                    {
                        int v0 = baseV + (i - 1) * 2;
                        int v1 = v0 + 1;
                        int v2 = v0 + 2;
                        int v3 = v0 + 3;
                        _tris.Add(v0); _tris.Add(v2); _tris.Add(v1);
                        _tris.Add(v1); _tris.Add(v2); _tris.Add(v3);
                    }
                }
            }
        }

        // --- Diagnostic / QA Inspection Helpers ---

        public int GetSampleCount(Transform vessel)
            => vessel != null && _tracks.TryGetValue(vessel, out VesselWakeTrack t) ? t.Count : 0;

        public bool IsLastEmissionReverse(Transform vessel)
            => vessel != null && _tracks.TryGetValue(vessel, out VesselWakeTrack t) && t.LastEmissionReverse;

        public float GetProfilePropIntensity(Transform vessel)
            => vessel != null && _tracks.TryGetValue(vessel, out VesselWakeTrack t) ? t.Profile.PropIntensity : 0f;

        public float GetMaxTrailHalfWidth(Transform vessel)
        {
            if (vessel == null || !_tracks.TryGetValue(vessel, out VesselWakeTrack t) || t.Count == 0) return 0f;
            float maxW = 0f;
            for (int k = 0; k < t.Count; k++)
            {
                int idx = (t.Head + k) % t.Samples.Length;
                if (t.Samples[idx].HalfWidth > maxW) maxW = t.Samples[idx].HalfWidth;
            }
            return maxW;
        }

        /// <summary>Measures maximum perpendicular deviation (meters) of world-space trail points from the chord connecting oldest to newest sample.</summary>
        public float MeasureTrailCurvature(Transform vessel)
        {
            if (vessel == null || !_tracks.TryGetValue(vessel, out VesselWakeTrack t) || t.Count < 3) return 0f;
            Vector3 p0 = t.Samples[t.Head].Pos;
            Vector3 p1 = t.Samples[(t.Head + t.Count - 1) % t.Samples.Length].Pos;
            Vector2 a = new Vector2(p0.x, p0.z);
            Vector2 b = new Vector2(p1.x, p1.z);
            Vector2 ab = b - a;
            float len = ab.magnitude;
            if (len < 1f) return 0f;
            Vector2 dir = ab / len;
            float maxDev = 0f;
            for (int k = 1; k < t.Count - 1; k++)
            {
                Vector3 pk = t.Samples[(t.Head + k) % t.Samples.Length].Pos;
                Vector2 ap = new Vector2(pk.x - a.x, pk.z - a.y);
                float cross = Mathf.Abs(ap.x * dir.y - ap.y * dir.x);
                if (cross > maxDev) maxDev = cross;
            }
            return maxDev;
        }
    }
}
