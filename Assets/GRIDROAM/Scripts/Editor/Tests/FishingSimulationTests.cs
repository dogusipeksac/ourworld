using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using OurWorld.Core;
using OurWorld.Fishing;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    public sealed class FishingSimulationTests
    {
        private static FishingTuning T => FishingCatalog.Tuning;

        private static FishingRig Rig(params string[] ids)
        {
            var save = new FishingSimSave { bait = "worm" };
            foreach (string id in ids) { if (FishingCatalog.Bait(id) != null) save.bait = id; else { Assert.NotNull(FishingCatalog.Gear(id), id); save.equipped.Add(id); } }
            return FishingRig.From(save);
        }

        private static FishingConditions Env(string loc, float hour = 7f, int day = 45, int weather = 1)
            => FishingEnvironment.Build(FishingCatalog.Location(loc), day, hour, weather, .3f, Vector2.right);

        [Test]
        public void Config_IsValidAndCoversTheBrief()
        {
            FishingConfig c = FishingCatalog.Config;
            Assert.That(FishingCatalog.Validate(c), Is.Empty);
            Assert.That(c.species.Count(s => s.water == "fresh"), Is.EqualTo(10));
            Assert.That(c.species.Count(s => s.water == "salt"), Is.EqualTo(10));
            Assert.That(c.baits.Count(b => !b.IsLure), Is.EqualTo(8));
            Assert.That(c.baits.Count(b => b.IsLure), Is.EqualTo(6));
            foreach (var s in c.species) Assert.That(c.locations.Any(l => l.species.Any(w => w.id == s.id)), s.id + " lives nowhere");
        }

        [Test]
        public void Validate_ReportsBrokenData()
        {
            var c = JsonUtility.FromJson<FishingConfig>(Resources.Load<TextAsset>(FishingCatalog.ResourcePath).text);
            c.species[0].baits[0].id = "nope";
            c.locations[0].species[0].id = "tuna";
            c.gear[0].slot = "wheel";
            Assert.That(FishingCatalog.Validate(c).Count, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void Environment_SeasonsNightAndRainMatter()
        {
            Assert.That(Env("lake_pier", 14f, 45).SurfaceTemp, Is.GreaterThan(Env("lake_pier", 14f, 105).SurfaceTemp + 8f));
            Assert.That(Env("lake_pier", 12f, 45, 2).Clarity, Is.LessThan(Env("lake_pier", 12f, 45, 0).Clarity));
            var cat = FishingCatalog.Species("catfish");
            var night = Env("lake_boat", 23f); var noon = Env("lake_boat", 13f);
            Assert.That(FishingEnvironment.Activity(cat, night, 4f), Is.GreaterThan(FishingEnvironment.Activity(cat, noon, 4f) * 2.5f));
        }

        private struct BiteRun { public float Time; public string Species; public int Inspect, Nibble, Refuse; }

        private static BiteRun WaitForTake(string loc, FishingRig rig, float hour, int seed, float limit = 600f, float presence = .5f, float depth01 = 1f)
        {
            LocationDef l = FishingCatalog.Location(loc);
            var pop = new FishPopulation(l, seed);
            pop.Populate(Env(loc, hour));
            var run = new BiteRun { Time = -1f };
            pop.Inspected += _ => run.Inspect++;
            pop.Nibbled += (_, _) => run.Nibble++;
            pop.Refused += _ => run.Refuse++;
            pop.Took += f => run.Species = f.Species.id;
            pop.AnglerPresence = presence;
            float z = l.reachM * .6f, age = 0f;
            for (float t = 0f; t < limit; t += .05f)
            {
                age += .05f;
                float life = rig.Bait.IsLure ? 1f : Mathf.Clamp01(1f - age / rig.Bait.life);
                if (life <= .05f) { age = 0f; }
                if (rig.Bait.IsLure) { z -= (rig.Bait.vMin + rig.Bait.vMax) * .5f * .05f; if (z < 3f) z = l.reachM * .6f; }
                float bed = l.DepthAt(z);
                pop.Bait = new BaitPresentation { InWater = true, Bait = rig.Bait, Pos = new Vector3(0f, rig.Bait.IsLure ? bed * rig.Bait.runDepth : Mathf.Max(.2f, bed * depth01 - .15f), z),
                    Freshness = life, LineVisibility = rig.LineVisibility, HookSize = rig.Hook.size, Speed = rig.Bait.IsLure ? (rig.Bait.vMin + rig.Bait.vMax) * .5f : 0f };
                pop.Tick(.05f);
                if (run.Species != null) { run.Time = t; break; }
            }
            return run;
        }

        [Test]
        public void Bites_ComeFromFishAndAreIrregular()
        {
            var log = new StringBuilder();
            foreach (var (loc, bait, hour) in new[] { ("lake_pier", "worm", 7f), ("lake_pier", "bread", 13f), ("lake_reeds", "corn", 19f), ("lake_boat", "small_fish", 23f), ("stream", "spinner", 7f),
                ("strait_quay", "spoon", 19f), ("strait_quay", "shrimp", 12f), ("marina_cove", "maggot", 9f), ("beach_surf", "shrimp", 19f), ("ocean_pier_east", "mussel", 10f), ("ocean_pier_north", "small_fish", 19f), ("skiff_coast", "jig", 9f), ("skiff_deep", "small_fish", 7f) })
            {
                var runs = Enumerable.Range(1, 24).Select(i => WaitForTake(loc, Rig(bait), hour, i * 31, depth01: loc == "skiff_deep" || loc == "ocean_pier_north" ? .6f : 1f)).ToList();
                var times = runs.Where(r => r.Time >= 0f).Select(r => r.Time).OrderBy(x => x).ToList();
                log.AppendLine($"{loc,-17}{bait,-11}{hour,3:0}h takes {times.Count}/24 median {(times.Count > 0 ? times[times.Count / 2] : -1):0}s p10 {(times.Count > 0 ? times[times.Count / 10] : -1):0}s p90 {(times.Count > 0 ? times[times.Count * 9 / 10] : -1):0}s inspect {runs.Average(r => r.Inspect):0.0} nibble {runs.Average(r => r.Nibble):0.0} refuse {runs.Average(r => r.Refuse):0.0}  "
                    + string.Join(" ", runs.Where(r => r.Species != null).GroupBy(r => r.Species).OrderByDescending(g => g.Count()).Select(g => g.Key + ":" + g.Count())));
                Assert.That(times.Count, Is.GreaterThanOrEqualTo(17), loc + " " + bait);
                Assert.That(times[times.Count * 9 / 10], Is.GreaterThan(times[times.Count / 10] * 2f), "bite times must vary: " + loc);
            }
            System.IO.File.WriteAllText("Logs/FishingBites.txt", log.ToString());
        }

        [Test]
        public void UnlovedBait_IsIgnored()
        {
            Assert.That(Enumerable.Range(1, 6).Count(i => WaitForTake("skiff_deep", Rig("boilies"), 8f, i, 200f).Time >= 0f), Is.Zero);
        }

        [Test]
        public void Population_LivesWithoutAnglerAndPredatorsHunt()
        {
            var pop = new FishPopulation(FishingCatalog.Location("lake_pier"), 5);
            pop.Populate(Env("lake_pier"));
            int hunted = 0; pop.Preyed += (_, _) => hunted++;
            var start = pop.Fish.ToDictionary(f => f.Id, f => f.Pos);
            for (int i = 0; i < 20 * 1200; i++) pop.Tick(.05f);
            Assert.That(pop.Fish.Count, Is.InRange(5, 15));
            Assert.That(pop.Fish.Count(f => !start.ContainsKey(f.Id)), Is.GreaterThan(3), "fish should come and go");
            foreach (var f in pop.Fish) Assert.That(f.Pos.y, Is.InRange(0f, pop.Location.DepthAt(f.Pos.z) + .01f));
            TestContext.WriteLine("hunted " + hunted);
        }

        private static FightModel Fight(string species, float kg, FishingRig rig, string loc, int seed, bool clever, bool relaxed = false)
        {
            LocationDef l = FishingCatalog.Location(loc);
            var pop = new FishPopulation(l, seed);
            FishAgent f = pop.Create(FishingCatalog.Species(species), kg);
            f.Pos = new Vector3(0f, l.DepthAt(l.reachM * .6f) * .6f, l.reachM * .6f);
            f.Enter(FishState.Hooked);
            var m = new FightModel(f, rig, l, .85f, 2.5f, seed) { Relaxed = relaxed };
            m.Drag01 = clever ? Mathf.Clamp01(m.MaxDragFor(T) / rig.MaxDragN) : 1f;
            for (float t = 0f; t < 900f && m.End == FightEnd.None; t += 1f / 60f)
            {
                m.Reel01 = clever || relaxed ? (m.DragSlipping || m.Jumping ? 0f : 1f) : 1f;
                m.Tick(1f / 60f);
                Assert.That(float.IsNaN(m.Tension) || float.IsNaN(f.Pos.x), Is.False);
                if (m.InNetRange(T) && m.Beaten(T)) m.TryNet(T);
            }
            return m;
        }

        [Test]
        public void Fights_DependOnTackleAndSkill()
        {
            var log = new StringBuilder();
            float Win(string sp, float kg, FishingRig rig, string loc, bool clever, bool relaxed, out float secs)
            {
                var ms = Enumerable.Range(1, 30).Select(i => Fight(sp, kg, rig, loc, i * 13, clever, relaxed)).ToList();
                var won = ms.Where(m => m.End == FightEnd.Netted).ToList();
                secs = won.Count > 0 ? won.Average(m => m.Elapsed) : -1f;
                log.AppendLine($"{sp,-13}{kg,6:0.00}kg {rig.Rod.id,-13}{rig.Line.id,-17} {(clever ? "clever" : "brute"),-6} relaxed={relaxed} win {won.Count}/30 avg {secs:0}s  " + string.Join(" ", ms.GroupBy(m => m.End).Select(g => g.Key + ":" + g.Count())) + $" wear {ms.Average(m => m.LineWear):0.00}");
                return won.Count / 30f;
            }
            var starter = Rig("rod_beginner", "reel_basic", "line_mono", "hook_10", "net_small");
            var carp = Rig("rod_carp", "reel_spinning", "line_braid", "hook_6", "net_large");
            var heavy = Rig("rod_heavy", "reel_heavy", "line_braid_heavy", "hook_1", "net_gaff", "swivel_bearing");
            var none = Rig("rod_beginner", "reel_basic", "line_mono", "hook_10");
            float small = Win("roach", .2f, starter, "lake_pier", true, false, out float roachS);
            Win("anchovy", .013f, starter, "strait_quay", true, false, out _);
            Win("mackerel", .3f, starter, "strait_quay", true, false, out _);
            float carpGood = Win("common_carp", 2.6f, starter, "lake_pier", true, false, out float carpS);
            float carpBrute = Win("common_carp", 9f, starter, "lake_pier", false, false, out _);
            Win("common_carp", 9f, starter, "lake_pier", true, false, out _);
            float carpGear = Win("common_carp", 9f, carp, "lake_pier", true, false, out float bigS);
            Win("pike", 3.2f, starter, "lake_pier", true, false, out _);
            Win("bonito", 1.1f, starter, "strait_quay", true, false, out _);
            Win("bonito", 1.1f, starter, "strait_quay", false, true, out _);
            Win("bluefish", .9f, starter, "strait_quay", true, false, out _);
            Win("grouper", 6.5f, heavy, "skiff_deep", true, false, out _);
            Win("grouper", 6.5f, carp, "skiff_coast", true, false, out _);
            float tuna = Win("tuna", 38f, heavy, "skiff_deep", true, false, out float tunaS);
            Win("tuna", 120f, heavy, "skiff_deep", true, false, out _);
            float tunaWeak = Win("tuna", 38f, starter, "skiff_deep", true, false, out _);
            Win("catfish", 8f, carp, "lake_boat", true, false, out _);
            Win("common_carp", 2.6f, none, "lake_pier", true, false, out _);
            System.IO.File.WriteAllText("Logs/FishingFights.txt", log.ToString());
            Assert.That(small, Is.GreaterThan(.85f)); Assert.That(roachS, Is.InRange(2f, 40f));
            Assert.That(carpGood, Is.GreaterThan(.55f)); Assert.That(carpS, Is.InRange(15f, 150f));
            Assert.That(carpBrute, Is.LessThan(carpGear)); Assert.That(carpGear, Is.GreaterThan(.55f)); Assert.That(bigS, Is.InRange(30f, 260f));
            Assert.That(tuna, Is.GreaterThan(.4f)); Assert.That(tunaS, Is.InRange(60f, 480f));
            Assert.That(tunaWeak, Is.LessThan(.05f));
        }

        [Test]
        public void Cast_ReachesPlannedDistanceAndWindMatters()
        {
            float Land(float d, Vector3 wind, float w)
            {
                var p = new CastProjectile { Pos = Vector3.up * 2.4f, Vel = CastProjectile.Launch(Vector3.forward, d, 2.4f, T.gravity) };
                for (int i = 0; i < 2000 && p.Pos.y > 0f; i++) p.Step(1f / 120f, wind, w, T);
                return p.Pos.z;
            }
            Assert.That(Land(30f, Vector3.zero, 60f), Is.InRange(18f, 30.5f));
            Assert.That(Land(30f, Vector3.back, 10f), Is.LessThan(Land(30f, Vector3.forward, 10f) - 2f));
            Assert.That(Land(30f, Vector3.zero, 90f), Is.GreaterThan(Land(30f, Vector3.zero, 5f)));
            Assert.That(Rig("rod_sea", "sinker_grip").MaxCastM(T), Is.GreaterThan(Rig("rod_beginner").MaxCastM(T) * 1.5f));
        }

        [Test]
        public void Save_RoundTripsThroughJsonUtility()
        {
            var d = new SaveData();
            d.fishingSim.fish.Add(new CaughtFish { uid = 7, species = "trout", kg = 1.2f, bait = "spinner", location = "stream", day = 3 });
            d.fishingSim.daily.Add(new FishingTask { id = "d_any5", progress = 2 });
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));
            Assert.That(back.fishingSim.fish[0].species, Is.EqualTo("trout"));
            Assert.That(back.fishingSim.daily[0].progress, Is.EqualTo(2f));
            // A save written before the module existed.
            var old = JsonUtility.FromJson<SaveData>("{\"money\":5}");
            Assert.That(old.fishingSim == null || old.fishingSim.version == 0);
        }

        [Test]
        public void Rope_StaysAttachedAndSags()
        {
            var r = new LineRope(16);
            Vector3 a = Vector3.up * 3f, b = Vector3.forward * 12f;
            for (int i = 0; i < 240; i++) r.Simulate(a, b, .8f, .05f, 0f, Vector3.zero, 1f / 60f);
            Assert.That(Vector3.Distance(r.Nodes[0], a), Is.LessThan(.3f));
            Assert.That(Vector3.Distance(r.Nodes[15], b), Is.LessThan(.3f));
            Assert.That(r.Nodes[7].y, Is.LessThan(Vector3.Lerp(a, b, 7f / 15f).y - .1f));
        }
    }
}
