using System.Collections.Generic;
using OurWorld.Fishing;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Diving
{
    public sealed class DiveFish
    {
        public FishSpeciesSpec Spec;
        public float Kg, LengthCm, Radius, Speed, Fear, Retarget, Floor, Stamina, Turn;
        public bool Undersized, Bottom, Speared, Dead;
        public int Group;
        public Vector3 Pos, Vel, Target, Flee, Offset;
        public Transform Tr;
        public FishVisual Vis;
        public Vector3 Nose => Pos + Tr.forward * (LengthCm * .005f);
        public Vector3 Tail => Pos - Tr.forward * (LengthCm * .004f);
    }

    /// <summary>
    /// Game fish that hunt, school, hide on the bottom and bolt from a noisy diver, plus the reef's scenery animals.
    /// </summary>
    public sealed class DiveLife : MonoBehaviour
    {
        // Old catalogue index -> body from the fishing species data. 7, 9 and 10 have their own meshes.
        private static readonly string[] Body = { "common_carp", "mackerel", "trout", "bonito", "sea_bass", "sea_bream", "catfish", null, "bluefish", null, null, "grouper", "common_carp", "tuna" };
        private static readonly bool[] Schools = { true, true, false, true, false, true, false, false, true, false, false, false, false, false };

        public readonly List<DiveFish> Fish = new List<DiveFish>();
        private readonly Stack<DiveFish> _pool = new Stack<DiveFish>();
        private readonly List<Object> _owned = new List<Object>();
        private Material _mat;
        private Mesh _octopus, _lobster, _sword;
        private Transform _root;
        private float _spawnClock;
        private int _groups, _probe;

        private sealed class Drifter { public Transform Tr; public Vector3 Home, Size; public float Rate, Phase; public int Kind; public Transform[] Fins; }
        private readonly List<Drifter> _drifters = new List<Drifter>();
        private float _sting;
        private bool _reefOn;

        private static DiveTuning T => DiveTuning.Get;

        private void Awake()
        {
            _root = new GameObject("DiveLife").transform;
            _root.SetParent(transform, false);
            _mat = new Material(Resources.Load<Shader>("Diving/DiveCreature")) { name = "DiveCreature" };
            _owned.Add(_mat);
        }

        private void OnDestroy() { foreach (Object o in _owned) if (o != null) Destroy(o); }

        // --- Meshes ------------------------------------------------------------------

        private Mesh Own(Mesh m) { m.bounds = new Bounds(Vector3.zero, Vector3.one * 1.8f); _owned.Add(m); return m; }

        private Mesh Octopus()
        {
            if (_octopus != null) return _octopus;
            var m = new DiveMesh();
            Color a = new Color(.72f, .36f, .28f), b = new Color(.88f, .62f, .48f);
            m.Blob(new Vector3(0f, .17f, -.12f), new Vector3(.12f, .13f, .17f), a, b, .12f, 4, 8, 12);
            m.Blob(new Vector3(0f, .11f, .04f), new Vector3(.09f, .08f, .08f), a, b, .08f, 5, 6, 10);
            foreach (float s in new[] { -1f, 1f }) { m.Blob(new Vector3(s * .06f, .18f, .06f), Vector3.one * .024f, Color.white, Color.white, 0f, 1, 4, 6); m.Blob(new Vector3(s * .07f, .185f, .078f), Vector3.one * .014f, Color.black, Color.black, 0f, 1, 4, 5); }
            for (int i = 0; i < 8; i++)
            {
                float an = (i + .5f) * Mathf.PI / 4f; Vector3 d = new Vector3(Mathf.Sin(an), 0f, Mathf.Cos(an)), side = new Vector3(d.z, 0f, -d.x) * (i % 2 == 0 ? 1f : -1f);
                m.Branch(new[] { d * .05f + Vector3.up * .08f, d * .16f + Vector3.up * .035f, d * .3f + side * .05f + Vector3.up * .02f, d * .4f + side * .13f + Vector3.up * .03f, d * .42f + side * .22f + Vector3.up * .06f }, .036f, .006f, a, b, 6, .5f);
            }
            return _octopus = Own(m.Build("Octopus"));
        }

        private Mesh Lobster()
        {
            if (_lobster != null) return _lobster;
            var m = new DiveMesh();
            Color a = new Color(.55f, .16f, .10f), b = new Color(.85f, .36f, .16f), blue = new Color(.18f, .2f, .32f);
            m.Blob(new Vector3(0f, .07f, .08f), new Vector3(.065f, .055f, .16f), a, b, .06f, 2, 8, 10);
            for (int i = 0; i < 6; i++) m.Blob(new Vector3(0f, .062f - i * .004f, -.08f - i * .055f), new Vector3(.055f - i * .005f, .042f - i * .003f, .036f), i % 2 == 0 ? a : blue, b, .02f, i, 5, 9);
            for (int i = -2; i <= 2; i++) m.Blob(new Vector3(i * .032f, .04f, -.42f + Mathf.Abs(i) * .015f), new Vector3(.018f, .006f, .045f), a, b, 0f, 1, 4, 6);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Branch(new[] { new Vector3(s * .05f, .06f, .18f), new Vector3(s * .13f, .07f, .26f), new Vector3(s * .1f, .07f, .36f) }, .018f, .022f, a, b, 6);
                m.Blob(new Vector3(s * .1f, .07f, .42f), new Vector3(.04f, .022f, .08f), a, b, .1f, 3, 6, 8);
                m.Branch(new[] { new Vector3(s * .02f, .1f, .22f), new Vector3(s * .16f, .24f, .4f), new Vector3(s * .3f, .22f, .62f) }, .006f, .002f, b, a, 4, .1f);
                for (int i = 0; i < 4; i++) m.Branch(new[] { new Vector3(s * .05f, .05f, .14f - i * .055f), new Vector3(s * .13f, .08f, .15f - i * .065f), new Vector3(s * .17f, 0f, .16f - i * .075f) }, .009f, .004f, a, b, 4);
            }
            return _lobster = Own(m.Build("Lobster"));
        }

        private Mesh Swordfish()
        {
            if (_sword != null) return _sword;
            var m = new DiveMesh();
            Color top = new Color(.13f, .19f, .30f), side = new Color(.55f, .62f, .70f);
            const int rings = 18, n = 12;
            for (int i = 0; i <= rings; i++)
            {
                float u = i / (float)rings, z = .22f - u * .64f, h = .095f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(u * .86f + .1f) * Mathf.PI), .75f) + .006f;
                for (int j = 0; j < n; j++) { float a = j * Mathf.PI * 2f / n; m.V(new Vector3(Mathf.Sin(a) * h * .72f, Mathf.Cos(a) * h, z), Color.Lerp(side, top, Mathf.Cos(a) * 1.4f + .35f), .5f - z); }
                if (i == 0) continue;
                for (int j = 0; j < n; j++) m.Q((i - 1) * n + j, (i - 1) * n + (j + 1) % n, i * n + (j + 1) % n, i * n + j);
            }
            void Fin(Vector3 a, Vector3 b, Vector3 c) => m.T(m.V(a, top, .5f - a.z), m.V(b, top, .5f - b.z), m.V(c, top * 1.3f, .5f - c.z));
            m.Branch(new[] { new Vector3(0f, .005f, .2f), new Vector3(0f, .012f, .36f), new Vector3(0f, .014f, .5f) }, .026f, .003f, top, side, 6);
            Fin(new Vector3(0f, .08f, .12f), new Vector3(0f, .09f, -.02f), new Vector3(0f, .24f, .01f));
            Fin(new Vector3(0f, -.08f, -.18f), new Vector3(0f, -.06f, -.27f), new Vector3(0f, -.15f, -.27f));
            Fin(new Vector3(0f, .02f, -.4f), new Vector3(0f, 0f, -.43f), new Vector3(0f, .19f, -.52f));
            Fin(new Vector3(0f, -.02f, -.4f), new Vector3(0f, 0f, -.43f), new Vector3(0f, -.19f, -.52f));
            foreach (float s in new[] { -1f, 1f }) { Fin(new Vector3(s * .05f, -.04f, .1f), new Vector3(s * .05f, -.05f, .05f), new Vector3(s * .13f, -.13f, -.08f)); m.Blob(new Vector3(s * .046f, .02f, .16f), Vector3.one * .014f, Color.black, Color.black, 0f, 1, 4, 6); }
            return _sword = Own(m.Build("Swordfish"));
        }

        // --- Population ----------------------------------------------------------------

        private DiveFish Rent(FishSpeciesSpec spec, float kg, Vector3 pos, float floor, int group)
        {
            DiveFish f = _pool.Count > 0 ? _pool.Pop() : new DiveFish();
            if (f.Vis == null) { f.Vis = FishVisual.Create(_root); f.Vis.SetMaterial(_mat); f.Tr = f.Vis.transform; }
            f.Spec = spec; f.Kg = kg; f.LengthCm = Mathf.Max(18f, FishingSimulationEconomy.LengthCm(spec.Index, kg));
            f.Undersized = FishingSimulationEconomy.LengthCm(spec.Index, kg) < FishingSimulationEconomy.MinimumSizes[spec.Index];
            FishSpeciesDef def = Body[spec.Index] != null ? FishingCatalog.Species(Body[spec.Index]) : null;
            if (def != null) f.Vis.Show(def, f.LengthCm, spec.Index == 12);
            else f.Vis.ShowMesh(spec.Index == 7 ? Octopus() : spec.Index == 10 ? Lobster() : Swordfish(), f.LengthCm);
            f.Speed = def != null ? def.speed : spec.Index == 9 ? 3f : .5f;
            f.Radius = f.LengthCm * .01f * (def != null ? def.bodyHeight * .5f : spec.Index == 9 ? .1f : .2f) + .05f;
            f.Bottom = spec.Index == 6 || spec.Index == 7 || spec.Index == 10 || spec.Index == 11;
            f.Pos = f.Target = pos; f.Vel = Random.onUnitSphere * .2f; f.Floor = floor; f.Group = group; f.Offset = Random.insideUnitSphere * 1.5f;
            f.Fear = f.Retarget = f.Turn = 0f; f.Speared = f.Dead = false; f.Stamina = 1f;
            f.Tr.SetPositionAndRotation(pos, Quaternion.Euler(0f, Random.value * 360f, 0f));
            Fish.Add(f);
            return f;
        }

        public void Remove(DiveFish f)
        {
            if (!Fish.Remove(f)) return;
            f.Tr.gameObject.SetActive(false);
            _pool.Push(f);
        }

        private void Clear() { for (int i = Fish.Count - 1; i >= 0; i--) Remove(Fish[i]); }

        private void Spawn(DiveSystem dive, bool first)
        {
            float a = Random.value * Mathf.PI * 2f, d = Random.Range(first ? T.fishNear * .8f : T.fishFar * .7f, T.fishFar);
            Vector3 c = dive.Centre, p = new Vector3(c.x + Mathf.Cos(a) * d, dive.SurfaceY - .5f, c.z + Mathf.Sin(a) * d);
            if (!WaterZone.TrySampleWater(p, out float surf, out float floor) || surf > .5f || surf - floor < 1.3f) return;
            if (dive.Salt && IslandDesertedOceanBuilder.SignedDistanceToCoast(p.x, p.z) < 6f) return;
            float deep = surf - floor;
            FishHabitat habitat = !dive.Salt ? FishHabitat.Lake : Random.value < (deep < 12f ? .7f : .4f) ? FishHabitat.StraitAndCoast : FishHabitat.DeepOceanAndDive;
            FishSpeciesSpec spec = FishingSimulationEconomy.RollHabitatCatch(habitat, FishingSimulationEconomy.HarpoonLevel, 2, false, true, out float kg);
            for (int i = 0; i < T.sizeRerolls && FishingSimulationEconomy.LengthCm(spec.Index, kg) < FishingSimulationEconomy.MinimumSizes[spec.Index]; i++) kg = FishingSimulationEconomy.RollWeight(spec);
            if (deep < 12f && (spec.Index == 9 || spec.Index == 13)) return;
            if (deep < 5f && spec.Index == 11) return;
            bool bottom = spec.Index == 6 || spec.Index == 7 || spec.Index == 10 || spec.Index == 11;
            p.y = spec.Index == 7 || spec.Index == 10 ? floor + .03f : bottom ? floor + .4f : Mathf.Clamp(c.y + Random.Range(-3f, 2.5f), floor + .7f, surf - 1f);
            int group = ++_groups, count = Schools[spec.Index] ? Random.Range(3, 6) : 1;
            for (int i = 0; i < count && Fish.Count < T.fishAround; i++)
                Rent(spec, i == 0 ? kg : Mathf.Clamp(kg * Random.Range(.75f, 1.2f), spec.MinWeightKg, spec.MaxWeightKg), p + Random.insideUnitSphere * (i == 0 ? 0f : 1.2f), floor, group);
        }

        /// <summary>A noise in the water: everything near bolts away from it.</summary>
        public void Startle(Vector3 at, float radius, float seconds)
        {
            foreach (DiveFish f in Fish)
                if (!f.Speared && (f.Pos - at).sqrMagnitude < radius * radius) Scare(f, at, seconds);
        }

        private static void Scare(DiveFish f, Vector3 from, float seconds)
        {
            Vector3 away = f.Pos - from;
            away.y *= .35f;
            f.Flee = (away.normalized + Random.insideUnitSphere * .45f).normalized;
            if (f.Fear <= 0f && f.Spec.Index == 7) DiveSystem.Instance.View.Ink(f.Pos);
            f.Fear = seconds;
        }

        private void Update()
        {
            DiveSystem dive = DiveSystem.Instance;
            float dt = Time.deltaTime;
            bool on = dive != null && dive.IsDiving;
            if (!on) { if (Fish.Count > 0) Clear(); SetReef(false); return; }
            if (dt <= 0f) return;
            Vector3 c = dive.Centre;
            _spawnClock -= dt;
            bool first = dive.Seconds < 1f;
            for (int i = 0; i < (first ? 4 : 1) && Fish.Count < T.fishAround && (first || _spawnClock <= 0f); i++) { Spawn(dive, first); _spawnClock = .5f; }
            _probe++;
            float noise = T.scareRadius * (.5f + dive.Velocity.magnitude * .28f);
            for (int i = Fish.Count - 1; i >= 0; i--)
            {
                DiveFish f = Fish[i];
                if (f.Speared) continue;
                Vector3 to = c - f.Pos;
                if (to.sqrMagnitude > T.fishForget * T.fishForget) { Remove(f); continue; }
                Swim(f, dive, to.magnitude, noise * (f.Bottom ? .5f : 1f), (_probe + i) % 6 == 0, dt);
            }
            SetReef(c.x > DiveReef.X0 - 60f && Mathf.Abs(c.z) < 160f && dive.Salt);
            if (_reefOn) Drift(dive, dt);
        }

        private void Swim(DiveFish f, DiveSystem dive, float distance, float scare, bool probe, float dt)
        {
            if (distance < scare && f.Fear < .6f) Scare(f, dive.Centre, Random.Range(1.6f, 3f));
            f.Fear -= dt;
            f.Retarget -= dt;
            if (probe && WaterZone.TrySampleWater(new Vector3(f.Pos.x, dive.SurfaceY - .3f, f.Pos.z), out _, out float fl)) f.Floor = fl;
            bool crawls = f.Spec.Index == 7 || f.Spec.Index == 10;
            float low = f.Floor + (crawls ? .02f : f.Bottom ? .4f : .7f), high = crawls ? low + .02f : Mathf.Max(low + .1f, f.Bottom ? f.Floor + 1.8f : dive.SurfaceY - .9f);
            if (f.Retarget <= 0f || (f.Target - f.Pos).sqrMagnitude < 1f)
            {
                f.Retarget = Random.Range(4f, 9f);
                DiveFish lead = null;
                foreach (DiveFish o in Fish) if (o.Group == f.Group) { lead = o; break; }
                if (lead != null && lead != f) { f.Target = lead.Target + f.Offset; f.Retarget = lead.Retarget + Random.value; }
                else
                {
                    Vector2 r = Random.insideUnitCircle * (f.Bottom ? 4f : 13f);
                    f.Target = new Vector3(f.Pos.x + r.x, Random.Range(low, Mathf.Min(high, low + (f.Bottom ? .6f : 6f))), f.Pos.z + r.y);
                }
            }
            bool fleeing = f.Fear > 0f;
            Vector3 dir = fleeing ? f.Flee : (f.Target - f.Pos).normalized;
            float speed = fleeing ? Mathf.Min(6.5f, f.Speed * 1.9f + 1.4f) : f.Speed * .5f + .12f;
            if (probe && f.Vel.sqrMagnitude > .01f && Physics.Raycast(f.Pos, f.Vel, out RaycastHit hit, 1.1f + f.Vel.magnitude * .5f, ~0, QueryTriggerInteraction.Ignore))
            {
                Vector3 off = (Vector3.ProjectOnPlane(f.Vel, hit.normal) + hit.normal * 1.2f).normalized;
                f.Target = f.Pos + off * 5f; f.Flee = off; f.Retarget = 4f;
            }
            Vector3 old = f.Vel;
            f.Vel = Vector3.Lerp(f.Vel, dir * speed, 1f - Mathf.Exp(-(fleeing ? 5f : 1.5f) * dt));
            f.Pos += f.Vel * dt;
            if (f.Pos.y < low) { f.Pos.y = low; f.Vel.y = Mathf.Max(0f, f.Vel.y); }
            if (f.Pos.y > high) { f.Pos.y = Mathf.MoveTowards(f.Pos.y, high, 2f * dt); f.Vel.y = Mathf.Min(0f, f.Vel.y); }
            Pose(f, Vector3.SignedAngle(old, f.Vel, Vector3.up) / dt, f.Vel.magnitude / 5f, dt);
        }

        public void Pose(DiveFish f, float turnRate, float effort, float dt)
        {
            Vector3 face = f.Vel;
            // Octopus and lobster shoot off backwards.
            if (f.Fear > 0f && (f.Spec.Index == 7 || f.Spec.Index == 10)) face = -face;
            if (f.Bottom || f.Spec.Index == 10) face.y *= .3f;
            if (face.sqrMagnitude > .0004f) f.Tr.rotation = Quaternion.Slerp(f.Tr.rotation, Quaternion.LookRotation(face), 1f - Mathf.Exp(-7f * dt));
            f.Tr.position = f.Pos;
            f.Turn = Mathf.Lerp(f.Turn, Mathf.Clamp(turnRate / 240f, -1f, 1f), 1f - Mathf.Exp(-5f * dt));
            f.Vis.Animate(Mathf.Clamp01(effort), f.Turn * .35f, -999f, 1f, dt);
        }

        // --- Scenery animals of the reef ---------------------------------------------------

        private Transform Part(string name, Transform parent, DiveMesh mesh, float room = 0f)
        {
            Mesh m = mesh.Build(name);
            if (room > 0f) m.bounds = new Bounds(m.bounds.center, m.bounds.size + Vector3.one * room);
            _owned.Add(m);
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }

        private void SetReef(bool on)
        {
            if (_reefOn == on) return;
            _reefOn = on;
            if (on && _drifters.Count == 0) BuildDrifters();
            foreach (Drifter d in _drifters) d.Tr.gameObject.SetActive(on);
        }

        private void BuildDrifters()
        {
            var r = new System.Random(12);
            float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            (Vector3 at, Color c, float len, int n)[] shoals =
            {
                (new Vector3(640f, -5.2f, -18f), new Color(.95f, .55f, .16f), .11f, 90), (new Vector3(652f, -8f, 26f), new Color(.55f, .68f, .80f), .16f, 120),
                (new Vector3(676f, -11f, -4f), new Color(.95f, .82f, .25f), .15f, 80), (new Vector3(735f, -16f, 20f), new Color(.60f, .66f, .74f), .2f, 110), (new Vector3(790f, -15f, -38f), new Color(.80f, .35f, .42f), .14f, 90)
            };
            foreach (var s in shoals)
            {
                var m = new DiveMesh();
                for (int i = 0; i < s.n; i++)
                {
                    float a = R(0f, 6.28f), v = R(-1f, 1f), q = Mathf.Pow((float)r.NextDouble(), .4f), w = Mathf.Sqrt(1f - v * v);
                    Vector3 p = new Vector3(Mathf.Cos(a) * w * 1.7f, v * 1.1f, Mathf.Sin(a) * w * 3f) * q; float l = s.len * R(.8f, 1.2f), ph = R(0f, 1f);
                    Color back = s.c * .55f, side = s.c, belly = Color.Lerp(s.c, Color.white, .6f);
                    int nose = m.V(p + new Vector3(0f, 0f, l * .5f), side, ph), up = m.V(p + new Vector3(0f, l * .2f, l * .08f), back, ph), lo = m.V(p + new Vector3(0f, -l * .19f, l * .08f), belly, ph), le = m.V(p + new Vector3(-l * .075f, 0f, l * .1f), side, ph), ri = m.V(p + new Vector3(l * .075f, 0f, l * .1f), side, ph);
                    int root = m.V(p + new Vector3(0f, 0f, -l * .34f), side, ph + .5f), t1 = m.V(p + new Vector3(0f, l * .17f, -l * .54f), back, ph + .7f), t2 = m.V(p + new Vector3(0f, -l * .17f, -l * .54f), back, ph + .7f);
                    m.T(nose, up, le); m.T(nose, ri, up); m.T(nose, le, lo); m.T(nose, lo, ri); m.T(root, le, up); m.T(root, up, ri); m.T(root, lo, le); m.T(root, ri, lo); m.T(root, t1, t2);
                }
                Transform t = Part("Shoal", _root, m, 1f);
                _drifters.Add(new Drifter { Tr = t, Home = s.at, Size = new Vector3(R(6f, 11f), 1.3f, R(6f, 11f)), Rate = R(.1f, .16f), Phase = R(0f, 6f), Kind = 0 });
            }
            var body = new DiveMesh();
            Color shell = new Color(.27f, .22f, .15f), plate = new Color(.38f, .31f, .20f), seam = new Color(.52f, .47f, .34f), skin = new Color(.36f, .38f, .24f);
            TurtleShell(body, shell, plate, seam);
            body.Blob(new Vector3(0f, .02f, .58f), new Vector3(.09f, .085f, .13f), skin * .8f, skin, .06f, 3, 7, 9);
            body.Branch(new[] { new Vector3(0f, 0f, .38f), new Vector3(0f, .01f, .52f) }, .08f, .07f, skin, skin, 7);
            Transform turtle = Part("Turtle", _root, body);
            var fins = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f, len = i < 2 ? .52f : .24f; var fin = new DiveMesh();
                fin.At = Matrix4x4.Scale(new Vector3(1f, .2f, 1f));
                fin.Branch(new[] { Vector3.zero, new Vector3(s * len * .4f, 0f, i < 2 ? len * .06f : -len * .2f), new Vector3(s * len * .8f, 0f, -len * .22f), new Vector3(s * len, 0f, -len * .55f) }, len * .2f, len * .05f, skin, skin * .7f, 8);
                fins[i] = Part("Flipper", turtle, fin);
                fins[i].localPosition = new Vector3(s * (i < 2 ? .27f : .2f), -.02f, i < 2 ? .26f : -.34f);
            }
            _drifters.Add(new Drifter { Tr = turtle, Home = new Vector3(668f, -7f, 8f), Size = new Vector3(26f, 2.4f, 30f), Rate = .032f, Phase = 1f, Kind = 1, Fins = fins });
            for (int i = 0; i < 9; i++)
            {
                var j = new DiveMesh();
                Color c = Color.Lerp(new Color(.75f, .55f, .95f), new Color(.95f, .75f, .85f), (float)r.NextDouble());
                j.Lathe(new[] { new Vector2(.01f, .16f), new Vector2(.11f, .14f), new Vector2(.19f, .06f), new Vector2(.21f, -.03f), new Vector2(.17f, -.05f), new Vector2(.15f, .03f), new Vector2(.02f, .1f) }, c * 1.25f, 14, c * .8f);
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; Vector3 e = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .15f; j.Branch(new[] { e, e * .8f + Vector3.down * .3f, e * 1.1f + Vector3.down * .62f, e * .7f + Vector3.down * .95f }, .009f, .003f, c, c * .8f, 3, .6f); }
                _drifters.Add(new Drifter { Tr = Part("Jellyfish", _root, j, .3f), Home = new Vector3(R(690f, 850f), R(-12f, -4f), R(-60f, 60f)), Size = new Vector3(5f, 1.5f, 5f), Rate = R(.03f, .06f), Phase = R(0f, 6f), Kind = 2 });
            }
            foreach (Drifter d in _drifters) d.Tr.gameObject.SetActive(false);
        }

        /// <summary>Domed carapace with darker plates between pale seams, and a flat cream belly.</summary>
        private static void TurtleShell(DiveMesh m, Color dark, Color plate, Color seam)
        {
            const int rings = 18, sides = 30;
            foreach (bool top in new[] { true, false })
            {
                var id = new int[rings + 1, sides + 1];
                for (int i = 0; i <= rings; i++)
                    for (int j = 0; j <= sides; j++)
                    {
                        float q = i / (float)rings, a = j * Mathf.PI * 2f / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        float x = c * q * .36f, z = s * q * (s < 0f ? .50f : .43f);
                        float edge = Mathf.Abs(x) < .1f ? Mathf.Min(.1f - Mathf.Abs(x), Cell(z, .17f)) : q > .84f ? Mathf.Min((q - .84f) * .4f, Cell(a * .4f, .2f)) : Mathf.Min(Mathf.Min(Mathf.Abs(x) - .1f, (.84f - q) * .4f), Cell(z + .085f, .2f));
                        Color col = top ? Color.Lerp(seam, Color.Lerp(plate, dark, Mathf.Clamp01(edge / .05f)), Mathf.Clamp01(edge / .012f)) : new Color(.80f, .74f, .54f);
                        float y = top ? .17f * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)) - .02f : -.02f - .06f * (1f - q * q * q);
                        id[i, j] = m.V(new Vector3(x, y, z), col);
                    }
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < sides; j++)
                        if (top) m.Q(id[i, j], id[i, j + 1], id[i + 1, j + 1], id[i + 1, j]); else m.Q(id[i, j], id[i + 1, j], id[i + 1, j + 1], id[i, j + 1]);
            }
        }

        private static float Cell(float v, float size) { float f = Mathf.Repeat(v, size); return Mathf.Min(f, size - f); }

        private void Drift(DiveSystem dive, float dt)
        {
            float t = Time.time;
            _sting -= dt;
            foreach (Drifter d in _drifters)
            {
                float a = t * d.Rate + d.Phase;
                Vector3 want = d.Home + Vector3.Scale(new Vector3(Mathf.Cos(a), Mathf.Sin(a * 1.7f), Mathf.Sin(a * 1.31f)), d.Size);
                if (d.Kind != 2) want.y = Mathf.Max(want.y, DiveReef.FloorAt(want.x, want.z) + (d.Kind == 0 ? 1.7f : 1f));
                want.y = Mathf.Min(want.y, dive.SurfaceY - 1.4f);
                Vector3 off = want - dive.Centre;
                if (d.Kind == 0 && off.sqrMagnitude < 25f) want = dive.Centre + off.normalized * 5f;      // the shoal parts around a diver
                if (d.Tr.position.sqrMagnitude < 1f) d.Tr.position = want;
                Vector3 before = d.Tr.position;
                d.Tr.position = Vector3.Lerp(before, want, 1f - Mathf.Exp(-1.6f * dt));
                Vector3 v = (d.Tr.position - before) / dt;
                if (d.Kind == 2)
                {
                    float pulse = Mathf.Sin(t * 2.2f + d.Phase * 3f);
                    d.Tr.localScale = new Vector3(1f + pulse * .13f, 1f - pulse * .16f, 1f + pulse * .13f) * 1.3f;
                    if (_sting <= 0f && (d.Tr.position + Vector3.down * .4f - dive.Centre).sqrMagnitude < .8f)
                    {
                        _sting = 3f;
                        PlayerNeedsController.Instance?.TakeEnvironmentalDamage(T.jellyDamage, d.Tr.position, "Denizanası yaktı!", "A jellyfish stung you!");
                    }
                    continue;
                }
                if (v.sqrMagnitude > .001f) d.Tr.rotation = Quaternion.Slerp(d.Tr.rotation, Quaternion.LookRotation(new Vector3(v.x, v.y * .5f, v.z)), 1f - Mathf.Exp(-2f * dt));
                if (d.Fins == null) continue;
                float beat = Mathf.Sin(t * 1.9f);
                for (int i = 0; i < 4; i++) d.Fins[i].localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? -1f : 1f) * beat * (i < 2 ? 34f : 12f)) * Quaternion.Euler(Mathf.Cos(t * 1.9f) * 14f, 0f, 0f);
            }
        }
    }
}
