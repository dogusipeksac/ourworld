using System.Collections.Generic;
using System.Linq;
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
        // Old catalogue index -> body from the fishing species data. Entries set to null use bespoke Blender MarineLife models below.
        private static readonly string[] Body = { "common_carp", "mackerel", "trout", "bonito", "sea_bass", null, "catfish", null, "bluefish", null, null, null, "common_carp", null, null, null, null, null, null, null, null, null, null, null, null };
        private static readonly bool[] Schools = { true, true, false, true, false, true, false, false, true, false, false, false, false, true, true, true, false, false, false, false, false, false, true, true, false };
        // Blender bodies (MarineLife) by catalogue index: model, cruising speed m/s, body radius per metre of length.
        private static readonly Dictionary<int, (MarineSpecies model, float speed, float girth)> Models = new Dictionary<int, (MarineSpecies, float, float)>
        {
            { 5, (MarineSpecies.SeaBream, 1.35f, .15f) },
            { 7, (MarineSpecies.Octopus, .5f, .2f) }, { 9, (MarineSpecies.Swordfish, 3f, .1f) }, { 10, (MarineSpecies.Lobster, .5f, .2f) },
            { 11, (MarineSpecies.GiantGrouper, 1.05f, .18f) }, { 13, (MarineSpecies.GiantTuna, 3.1f, .14f) },
            { 14, (MarineSpecies.Garfish, 1.9f, .05f) }, { 15, (MarineSpecies.RedBream, 1.3f, .15f) }, { 16, (MarineSpecies.Barracuda, 2.3f, .07f) }, { 17, (MarineSpecies.Mahi, 2.6f, .12f) },
            { 18, (MarineSpecies.Turbot, .7f, .2f) }, { 19, (MarineSpecies.Scorpionfish, .6f, .14f) }, { 20, (MarineSpecies.Moray, .8f, .06f) }, { 21, (MarineSpecies.Lionfish, .5f, .15f) },
            { 22, (MarineSpecies.Amberjack, 2.5f, .12f) }, { 23, (MarineSpecies.Dentex, 1.55f, .15f) }, { 24, (MarineSpecies.Sailfish, 3.3f, .11f) }
        };
        private static bool OnBottom(int index) => index == 6 || index == 7 || index == 10 || index == 11 || (index >= 18 && index <= 20);
        private static bool Crawls(int index) => index == 7 || index == 10 || index == 18;

        public readonly List<DiveFish> Fish = new List<DiveFish>();
        private readonly Stack<DiveFish> _pool = new Stack<DiveFish>();
        private readonly List<Object> _owned = new List<Object>();
        private Material _mat;
        private Transform _root;
        private float _spawnClock;
        private int _groups, _probe;

        private sealed class Drifter { public Transform Tr; public Vector3 Home, Size; public float Rate, Phase; public int Kind; public Transform[] Fins; }
        private readonly List<Drifter> _drifters = new List<Drifter>();
        private float _sting;
        private bool _reefOn;
        private MarineEncounter _visitor;
        private ReefFish _reefFish;
        private BosphorusMarineLife _bosphorusLife;
        public bool SharkWarning => _visitor != null && _visitor.Warning;

        private static DiveTuning T => DiveTuning.Get;

        private void Awake()
        {
            _root = new GameObject("DiveLife").transform;
            _root.SetParent(transform, false);
            _mat = new Material(Resources.Load<Shader>("Diving/DiveCreature")) { name = "DiveCreature" };
            _owned.Add(_mat);
            _visitor = new MarineEncounter(_root, _mat);
            _bosphorusLife = new BosphorusMarineLife(_root, _mat);
        }

        private void OnDestroy() { _visitor?.Dispose(); foreach (Object o in _owned) if (o != null) Destroy(o); }

        // --- Meshes ------------------------------------------------------------------

        private readonly Dictionary<MarineSpecies, Mesh> _models = new Dictionary<MarineSpecies, Mesh>();

        private Mesh Model(MarineSpecies species)
        {
            if (!_models.TryGetValue(species, out Mesh m)) { _models[species] = m = MarineModels.Build(species); _owned.Add(m); }
            return m;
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
            else f.Vis.ShowMesh(Model(Models[spec.Index].model), f.LengthCm, spec.Index == 18);
            f.Speed = def != null ? def.speed : Models[spec.Index].speed;
            f.Radius = f.LengthCm * .01f * (def != null ? def.bodyHeight * .5f : Models[spec.Index].girth) + .05f;
            f.Bottom = OnBottom(spec.Index);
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
            if (dive.Salt && !BosphorusBathymetry.InStrait(p.x, p.z) && IslandDesertedOceanBuilder.SignedDistanceToCoast(p.x, p.z) < 6f) return;
            float deep = surf - floor;
            FishHabitat habitat = !dive.Salt ? FishHabitat.Lake : Random.value < (deep < 12f ? .7f : .4f) ? FishHabitat.StraitAndCoast : FishHabitat.DeepOceanAndDive;
            FishSpeciesSpec spec = FishingSimulationEconomy.RollHabitatCatch(habitat, FishingSimulationEconomy.HarpoonLevel, 2, false, true, out float kg);
            for (int i = 0; i < T.sizeRerolls && FishingSimulationEconomy.LengthCm(spec.Index, kg) < FishingSimulationEconomy.MinimumSizes[spec.Index]; i++) kg = FishingSimulationEconomy.RollWeight(spec);
            if (deep < 9.5f && (spec.Index == 9 || spec.Index == 13 || spec.Index == 17 || spec.Index == 22 || spec.Index == 24)) return;
            if (deep < 5f && spec.Index == 11) return;
            bool bottom = OnBottom(spec.Index);
            p.y = Crawls(spec.Index) ? floor + .03f : bottom ? floor + .45f : Mathf.Clamp(c.y + Random.Range(-3.5f, 3f), floor + .8f, surf - 1f);
            int group = ++_groups, count = Schools[spec.Index] ? (spec.Index == 13 || spec.Index == 22 ? Random.Range(2, 4) : Random.Range(3, 6)) : 1;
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
            if (!on) { _visitor.Reset(); if (Fish.Count > 0) Clear(); SetReef(false); _bosphorusLife?.SetActive(false); return; }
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
            if (_reefOn) { Drift(dive, dt); _reefFish.Tick(dive, dt); }
            bool inBosphorus = BosphorusBathymetry.InStrait(c.x, c.z);
            _bosphorusLife?.SetActive(inBosphorus);
            if (inBosphorus) _bosphorusLife.Tick(dive, dt);
            _visitor.Tick(dive, dt);
        }

        private void Swim(DiveFish f, DiveSystem dive, float distance, float scare, bool probe, float dt)
        {
            if (distance < scare && f.Fear < .6f) Scare(f, dive.Centre, Random.Range(1.6f, 3f));
            f.Fear -= dt;
            f.Retarget -= dt;
            if (probe && WaterZone.TrySampleWater(new Vector3(f.Pos.x, dive.SurfaceY - .3f, f.Pos.z), out _, out float fl)) f.Floor = fl;
            bool crawls = Crawls(f.Spec.Index);
            float low = f.Floor + (crawls ? .02f : f.Bottom ? (f.Spec.Index >= 19 ? .22f : .4f) : .7f), high = crawls ? low + .02f : Mathf.Max(low + .1f, f.Bottom ? f.Floor + 1.8f : dive.SurfaceY - .9f);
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
            Vector3 drift = BosphorusBathymetry.InStrait(f.Pos.x, f.Pos.z) ? BosphorusBathymetry.CurrentAt(f.Pos) * (f.Bottom ? 0.1f : 0.35f) : Vector3.zero;
            f.Vel = Vector3.Lerp(f.Vel, dir * speed + drift, 1f - Mathf.Exp(-(fleeing ? 5f : 1.5f) * dt));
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
            if (f.Bottom || f.Spec.Index == 21) face.y *= .3f;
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
            return Piece(name, parent, m);
        }

        private Transform Piece(string name, Transform parent, Mesh m)
        {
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
            if (on) _reefFish ??= new ReefFish(_root, _mat, Model);
            _reefFish?.Show(on);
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
                    Vector3 p = new Vector3(Mathf.Cos(a) * w * 1.7f, v * 1.1f, Mathf.Sin(a) * w * 3f) * q; float l = s.len * R(.8f, 1.2f);
                    MarineModels.ShoalFish(m, p, l, s.c);
                }
                Transform t = Part("Shoal", _root, m, 1f);
                _drifters.Add(new Drifter { Tr = t, Home = s.at, Size = new Vector3(R(6f, 11f), 1.3f, R(6f, 11f)), Rate = R(.1f, .16f), Phase = R(0f, 6f), Kind = 0 });
            }
            Transform turtle = null;                                     // Blender model: the body, then four flippers with their pivot at the shoulder
            var fins = new Transform[4];
            foreach (MeshFilter part in Resources.Load<GameObject>("MarineLife/Turtle").GetComponentsInChildren<MeshFilter>(true).OrderBy(x => x.name == "Turtle" ? 0 : 1))
            {
                bool fin = turtle != null;
                Transform t = Piece(part.name, fin ? turtle : _root, part.sharedMesh);
                if (!fin) { turtle = t; continue; }
                int i = part.name[part.name.Length - 1] - '0';
                fins[i] = t; t.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f) * (i < 2 ? .27f : .2f), -.02f, i < 2 ? .26f : -.34f);
            }
            _drifters.Add(new Drifter { Tr = turtle, Home = new Vector3(668f, -7f, 8f), Size = new Vector3(26f, 2.4f, 30f), Rate = .032f, Phase = 1f, Kind = 1, Fins = fins });
            var bells = new Material[3];
            for (int i = 0; i < bells.Length; i++)
            {
                bells[i] = new Material(_mat) { name = "Jellyfish" + i };
                bells[i].SetColor("_Tint", i == 0 ? new Color(.78f, .66f, .98f) : i == 1 ? new Color(.98f, .78f, .86f) : new Color(.70f, .88f, .98f));
                _owned.Add(bells[i]);
            }
            for (int i = 0; i < 9; i++)
            {
                Transform j = Piece("Jellyfish", _root, Model(MarineSpecies.Jellyfish));
                j.GetComponent<MeshRenderer>().sharedMaterial = bells[i % bells.Length];
                j.rotation = Quaternion.Euler(R(-9f, 9f), R(0f, 360f), R(-9f, 9f));
                _drifters.Add(new Drifter { Tr = j, Home = new Vector3(R(690f, 850f), R(-12f, -4f), R(-60f, 60f)), Size = new Vector3(5f, 1.5f, 5f), Rate = R(.03f, .06f), Phase = R(0f, 6f), Kind = 2 });
            }
            foreach (Drifter d in _drifters) d.Tr.gameObject.SetActive(false);
        }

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
