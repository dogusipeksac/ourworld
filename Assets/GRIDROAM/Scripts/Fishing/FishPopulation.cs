using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Fishing
{
    /// <summary>
    /// The living water at one location. Runs whether or not anyone holds the rod.
    /// Local space: x lateral metres, y depth metres (down), z metres away from the angler.
    /// </summary>
    public sealed class FishPopulation
    {
        public readonly LocationDef Location;
        public readonly List<FishAgent> Fish = new List<FishAgent>(24);
        public FishingConditions Conditions;
        public BaitPresentation Bait;
        public FishAgent TakenBy { get; private set; }

        /// <summary>Angler visibility: 0 hidden/absent, 1 standing, more while moving.</summary>
        public float AnglerPresence;

        public event Action<FishAgent> Inspected, Took, Spat, Refused;
        public event Action<FishAgent, float> Nibbled;
        public event Action<FishAgent, FishAgent> Preyed;
        public event Action BaitStolen;

        private readonly System.Random _rng;
        private readonly float[] _weights;
        private int _nextId, _nextSchool;
        private float _refill, _thinkClock;

        public FishPopulation(LocationDef location, int seed)
        {
            Location = location;
            _rng = new System.Random(seed);
            _weights = new float[location.species.Length];
        }

        public float Value => (float)_rng.NextDouble();
        public float Range(float a, float b) => a + (b - a) * Value;

        public void Populate(in FishingConditions c)
        {
            Conditions = c;
            Fish.Clear();
            int guard = 0;
            while (Fish.Count < Location.maxFish && guard++ < 60) SpawnGroup(false);
        }

        public void Tick(float dt)
        {
            FishingTuning t = FishingCatalog.Tuning;
            _thinkClock += dt;
            float interval = 1f / Mathf.Max(1, t.aiTickHz);
            for (int i = Fish.Count - 1; i >= 0; i--)
            {
                if (i >= Fish.Count) continue;   // something was eaten this step
                FishAgent f = Fish[i];
                f.NextThink -= dt;
                if (f.NextThink <= 0f)
                {
                    f.NextThink += interval;
                    f.Think(this, interval);
                }
                f.Move(this, dt);
                if (f.State == FishState.Leaving && (f.StateTime > f.StateDuration || f.Pos.z >= Location.reachM + 5.5f)) Fish.Remove(f);
            }
            _refill -= dt;
            if (_refill <= 0f)
            {
                _refill = t.populationRefillSeconds * Range(.6f, 1.5f);
                if (Fish.Count < Location.maxFish) SpawnGroup(true);
            }
        }

        public bool Contains(FishAgent f) => Fish.Contains(f);

        // --- Spawning --------------------------------------------------------

        private void SpawnGroup(bool fromEdge)
        {
            FishSpeciesDef s = PickSpecies();
            if (s == null) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(s.school * Range(.5f, 1.2f)), 1, Location.maxFish - Fish.Count);
            int school = ++_nextSchool;
            float z = fromEdge ? Location.reachM + 4f : Range(3f, Location.reachM);
            float x = Range(-Location.halfWidthM, Location.halfWidthM);
            float sizeBias = Value;
            for (int i = 0; i < count; i++)
            {
                FishAgent f = Create(s, RollWeight(s, Mathf.Lerp(Value, sizeBias, count > 1 ? .6f : 0f)));
                f.School = school;
                float spread = FishingCatalog.Tuning.schoolSpread;
                f.Pos = Clamp(new Vector3(x + Range(-spread, spread), 0f, z + Range(-spread, spread)), true);
                f.Pos.y = PreferredDepth(f, f.Pos.z);
                f.Target = WanderPoint(f, false);
                Fish.Add(f);
            }
        }

        public FishAgent Create(FishSpeciesDef s, float kg)
        {
            FishingTuning t = FishingCatalog.Tuning;
            float condition = Range(.94f, 1.07f);
            var f = new FishAgent
            {
                Id = ++_nextId, Species = s, Kg = kg, LengthCm = s.LengthCm(kg) * condition,
                Golden = Value < t.goldenChance, Boldness = Range(.65f, 1.35f), Hunger = Range(.15f, .95f),
                Energy = Range(.6f, 1f), LifeLeft = Range(t.fishLifeSeconds[0], t.fishLifeSeconds[1]), NextThink = Value / Mathf.Max(1, t.aiTickHz)
            };
            f.Yaw = Range(-3f, 3f);
            // Quality: trophy size first, then how plump the fish is for its length.
            f.Quality = kg >= Mathf.Lerp(s.typicalKg, s.maxKg, t.trophyPercent) ? 3 : condition < .97f ? 2 : condition < 1.03f ? 1 : 0;
            f.Enter(FishState.Cruise, Range(2f, 8f));
            return f;
        }

        public static float RollWeight(FishSpeciesDef s, float u)
        {
            // Two thirds are ordinary fish; the tail toward the record weight is long and thin.
            if (u < .66f) return Mathf.Lerp(s.minKg, s.typicalKg, Mathf.Pow(u / .66f, .85f));
            return s.typicalKg * Mathf.Pow(s.maxKg / s.typicalKg, Mathf.Pow((u - .66f) / .34f, 2.4f));
        }

        private FishSpeciesDef PickSpecies()
        {
            float total = 0f;
            float[] rarity = FishingCatalog.Tuning.rarityWeight;
            for (int i = 0; i < _weights.Length; i++)
            {
                FishSpeciesDef s = FishingCatalog.Species(Location.species[i].id);
                float depth = Mathf.Clamp((s.depthMin + s.depthMax) * .5f, 0f, Location.farDepth);
                // Presence follows the season and temperature; feeding mood is decided per fish.
                float rarityBoost = OurWorldIapManager.HasSimFishingSonar && s.Rarity >= FishRarity.Rare ? 1.60f : 1f;
                float w = Location.species[i].w * rarity[(int)s.Rarity] * rarityBoost * Mathf.Sqrt(Mathf.Max(.02f, FishingEnvironment.Activity(s, Conditions, depth)));
                if (s.depthMin > Location.farDepth) w = 0f;
                total += _weights[i] = w;
            }
            if (total <= 0f) return null;
            float r = Value * total;
            for (int i = 0; i < _weights.Length; i++) if ((r -= _weights[i]) <= 0f) return FishingCatalog.Species(Location.species[i].id);
            return FishingCatalog.Species(Location.species[_weights.Length - 1].id);
        }

        // --- Space -----------------------------------------------------------

        public float PreferredDepth(FishAgent f, float forward)
        {
            float bed = Location.DepthAt(forward);
            float mid = Mathf.Lerp(f.Species.depthMin, f.Species.depthMax, .35f + .3f * ((f.Id * .37f) % 1f));
            float d = f.Species.feeding == "bottom" ? bed - .15f : f.Species.feeding == "surface" ? Mathf.Min(mid, .9f) : Mathf.Min(mid, bed * .7f);
            // Bright sun pushes fish down, darkness lets them come up.
            if (f.Species.feeding != "bottom") d = Mathf.Lerp(d, Mathf.Max(.25f, d * (1.15f - .35f * (1f - Conditions.Light))), .8f);
            return Mathf.Clamp(d, .15f, Mathf.Max(.2f, bed - .1f));
        }

        public Vector3 WanderPoint(FishAgent f, bool forage)
        {
            Vector3 p;
            FishAgent mate = null;
            for (int i = 0; i < Fish.Count; i++) if (Fish[i].School == f.School && Fish[i].Id < f.Id) { mate = Fish[i]; break; }
            float spread = FishingCatalog.Tuning.schoolSpread;
            if (mate != null) p = mate.Target + new Vector3(Range(-spread, spread), 0f, Range(-spread, spread));
            else
            {
                float near = Mathf.Lerp(3f, Location.reachM * .3f, Mathf.Clamp01(f.Species.fear * AnglerPresence));
                p = new Vector3(Range(-Location.halfWidthM, Location.halfWidthM), 0f, Range(near, Location.reachM));
                // Scent in the water draws foraging fish toward the baited area.
                if (forage && Bait.InWater && !Bait.Bait.IsLure && Value < .25f + Bait.Attract)
                    p = Vector3.Lerp(p, Bait.Pos, Range(.3f, .9f));
            }
            // Search the shelf the species prefers.
            for (int k = 0; k < 4 && Location.DepthAt(p.z) < f.Species.depthMin; k++) p.z = Range(p.z, Location.reachM);
            p.y = Mathf.Max(.15f, PreferredDepth(f, p.z) + Range(-.4f, .3f));
            return Clamp(p, false);
        }

        public Vector3 EscapePoint(FishAgent f)
        {
            var p = new Vector3(f.Pos.x + Range(-6f, 6f), 0f, f.Pos.z + Range(5f, 11f));
            p.y = Location.DepthAt(p.z) - .2f;
            return Clamp(p, false);
        }

        public Vector3 ExitPoint(FishAgent f) => new Vector3(f.Pos.x + Range(-5f, 5f), f.Pos.y, Location.reachM + 6f);

        public Vector3 Clamp(Vector3 p, bool leaving)
        {
            p.x = Mathf.Clamp(p.x, -Location.halfWidthM, Location.halfWidthM);
            p.z = Mathf.Clamp(p.z, 1.2f, Location.reachM + (leaving ? 6f : 0f));
            p.y = Mathf.Clamp(p.y, .08f, Mathf.Max(.1f, Location.DepthAt(p.z) - .05f));
            return p;
        }

        // --- Senses ----------------------------------------------------------

        /// <summary>Distance as a fish senses it. In deep water a few metres up or down matter less.</summary>
        public float Separation(Vector3 a, Vector3 b)
        {
            a -= b;
            a.y /= 1f + Location.farDepth * .06f;
            return a.magnitude;
        }

        public float ActivityOf(FishAgent f) => FishingEnvironment.Activity(f.Species, Conditions, f.Pos.y);

        public float DetectionRange(FishAgent f)
        {
            FishingTuning t = FishingCatalog.Tuning;
            float sonarMul = OurWorldIapManager.HasSimFishingSonar ? 2.0f : 1f;
            float sight = t.visionRadius * Conditions.Clarity * (.35f + .65f * Conditions.Light) * (1f + Bait.Bait.flash) * f.Species.curiosity * 1.4f;
            if (Bait.Bait.IsLure) return (sight + t.aiSensorRadius * .35f) * sonarMul;   // lateral line picks up vibration even in the dark
            // Scent carries further with the current.
            float scent = t.scentRadius * Bait.Bait.scent * Mathf.Lerp(.3f, 1f, Bait.Freshness) * (1f + Conditions.Current * .5f) * (1f + Bait.Attract);
            return Mathf.Max(sight, scent) * sonarMul;
        }

        public void SenseDanger(FishAgent f, float dt)
        {
            FishingTuning t = FishingCatalog.Tuning;
            // Shadow and footfall near the edge, strongest for shy fish in shallow, clear, bright water.
            if (AnglerPresence > 0f && f.Pos.z < t.playerScareRadius)
            {
                float near = 1f - f.Pos.z / t.playerScareRadius;
                float seen = near * Mathf.Exp(-f.Pos.y * .45f) * (.3f + Conditions.Clarity * Conditions.Light);
                f.Fear = Mathf.Min(1f, f.Fear + seen * AnglerPresence * f.Species.fear * .45f / f.Boldness * dt);
            }
            if (f.Species.predator && f.Kg > 1f) return;
            for (int i = 0; i < Fish.Count; i++)
            {
                FishAgent p = Fish[i];
                if (p.State != FishState.Chase || p.Kg < f.Kg * 5f) continue;
                if ((p.Pos - f.Pos).sqrMagnitude < 12f) { f.Fear = Mathf.Min(1f, f.Fear + 2.5f * dt); return; }
            }
        }

        /// <summary>A splash or a lost fish spooks everything nearby.</summary>
        public void Disturb(Vector3 at, float strength)
        {
            float r = FishingCatalog.Tuning.castScareRadius * (.4f + strength);
            for (int i = 0; i < Fish.Count; i++)
            {
                FishAgent f = Fish[i];
                if (f.Busy) continue;
                float d = Vector2.Distance(new Vector2(f.Pos.x, f.Pos.z), new Vector2(at.x, at.z));
                if (d < r) f.Fear = Mathf.Min(1f, f.Fear + (1f - d / r) * strength * (.5f + f.Species.fear) * Mathf.Exp(-f.Pos.y * .15f));
            }
        }

        public bool TryFindPrey(FishAgent hunter, out FishAgent prey)
        {
            prey = null;
            float best = FishingCatalog.Tuning.preyRange * FishingCatalog.Tuning.preyRange;
            for (int i = 0; i < Fish.Count; i++)
            {
                FishAgent f = Fish[i];
                if (f == hunter || f.Busy || f.Kg > hunter.Kg * .12f) continue;
                float d = (f.Pos - hunter.Pos).sqrMagnitude;
                if (d < best) { best = d; prey = f; }
            }
            return prey != null && Value < .35f;
        }

        public void Eat(FishAgent hunter, FishAgent prey)
        {
            Fish.Remove(prey);
            hunter.Hunger = Mathf.Max(0f, hunter.Hunger - .55f);
            Preyed?.Invoke(hunter, prey);
        }

        // --- Bait interaction -------------------------------------------------

        public void RaiseInspect(FishAgent f) => Inspected?.Invoke(f);
        public void RaiseRefuse(FishAgent f) => Refused?.Invoke(f);

        public void RaiseNibble(FishAgent f, float strength)
        {
            Nibbled?.Invoke(f, strength);
            if (Bait.InWater && !Bait.Bait.IsLure && Value < FishingCatalog.Tuning.baitStealChance * (1.3f - f.Species.aggression) * (1.2f - Bait.Freshness * .6f))
            {
                f.Hunger = Mathf.Max(0f, f.Hunger - .2f);
                f.Refuse(this, true);
                BaitStolen?.Invoke();
            }
        }

        public void Take(FishAgent f)
        {
            if (TakenBy != null) return;
            TakenBy = f;
            FishingTuning t = FishingCatalog.Tuning;
            f.Enter(FishState.Take, Range(t.hookWindow[0], t.hookWindow[1]) * Mathf.Lerp(1.35f, .85f, Mathf.Clamp01(f.Species.aggression)));
            f.Target = Clamp(f.Pos + new Vector3(Range(-3f, 3f), Range(-.2f, .5f), Range(1.5f, 4f)), false);
            Took?.Invoke(f);
        }

        public void ExtendTake(float seconds) { if (TakenBy != null) TakenBy.StateDuration += seconds; }

        public void Spit(FishAgent f)
        {
            if (TakenBy == f) TakenBy = null;
            f.Fear = Mathf.Min(1f, f.Fear + .3f);
            f.Refuse(this, true);
            Spat?.Invoke(f);
        }

        public void Hook(FishAgent f) { TakenBy = f; f.Enter(FishState.Hooked); }

        public void ReleaseHooked(FishAgent f, bool removed)
        {
            if (TakenBy == f) TakenBy = null;
            if (removed) { Fish.Remove(f); return; }
            f.Fear = 1f;
            f.Energy = .3f;
            if (Bait.Bait != null) f.IgnoreBait(Bait.Bait.id, 240f);
            f.LifeLeft = Mathf.Min(f.LifeLeft, 40f);
            f.Flee(this);
        }
    }
}
