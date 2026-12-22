using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OurWorld.Core;
using OurWorld.Parking;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    public class ParkingTests
    {
        private static ParkingInput Good(BayKind kind = BayKind.Perpendicular) => new ParkingInput { HalfWidth = .87f, HalfLength = 2.1f, BayWidth = kind == BayKind.Parallel ? 2.2f : 2.6f, BayLength = kind == BayKind.Parallel ? 6f : 5.2f, Kind = kind, GapLeft = .9f, GapRight = .9f, GapFront = .9f, GapRear = .9f, CurbDistance = .2f, AllowedCorrections = 2, Seconds = 20f, ParSeconds = 60f };

        [Test]
        public void Evaluator_RewardsTheFinalPose_NotTheEntry()
        {
            Assert.That(ParkingEvaluator.Evaluate(Good()).Score, Is.EqualTo(100));
            ParkingInput p = Good(); p.Offset = new Vector2(.25f, .1f); p.Angle = 2.5f; ParkingResult r = ParkingEvaluator.Evaluate(p); Assert.That(r.Score, Is.InRange(80, 94)); Assert.True(r.Inside);
            p = Good(); p.Offset = new Vector2(1.1f, 0f); r = ParkingEvaluator.Evaluate(p); Assert.False(r.Inside); Assert.That(r.Score, Is.LessThan(50));
            p = Good(); p.Angle = 25f; Assert.That(ParkingEvaluator.Evaluate(p).Score, Is.LessThan(50));
            p = Good(); p.Angle = 181f; p.Mode = ParkMode.Reverse; Assert.That(ParkingEvaluator.Evaluate(p).Score, Is.GreaterThanOrEqualTo(95)); p.Mode = ParkMode.Forward; Assert.That(ParkingEvaluator.Evaluate(p).Score, Is.LessThan(70));
        }

        [Test]
        public void Evaluator_CollisionsTimeAndRulesCost()
        {
            float Score(Func<ParkingInput, ParkingInput> f) => ParkingEvaluator.Evaluate(f(Good())).Score;
            Assert.That(Score(p => { p.CurbHits = 1; return p; }), Is.EqualTo(96)); Assert.That(Score(p => { p.VehicleHits = 1; return p; }), Is.EqualTo(82)); Assert.That(Score(p => { p.PillarHits = 1; p.HardHits = 1; return p; }), Is.EqualTo(71));
            Assert.That(Score(p => { p.PedestrianHits = 1; return p; }), Is.LessThanOrEqualTo(40)); Assert.That(Score(p => { p.Corrections = 6; return p; }), Is.EqualTo(88)); Assert.That(Score(p => { p.Seconds = 90f; return p; }), Is.EqualTo(91)); Assert.That(Score(p => { p.ForbiddenBay = true; return p; }), Is.EqualTo(60)); Assert.That(Score(p => { p.GapLeft = .1f; return p; }), Is.LessThan(95));
            ParkingInput q = Good(BayKind.Parallel); q.CurbDistance = .7f; Assert.That(ParkingEvaluator.Evaluate(q).Score, Is.InRange(75, 90)); q.CurbDistance = 0f; Assert.That(ParkingEvaluator.Evaluate(q).Score, Is.EqualTo(90));
        }

        [Test]
        public void Config_EveryChallengePointsAtARealFreeBay()
        {
            ParkingConfig c = ParkingCatalog.Config; Assert.That(c.lots.Length, Is.EqualTo(10)); Assert.That(c.challenges.Length, Is.GreaterThanOrEqualTo(16));
            foreach (string env in new[] { "training", "mall", "residential", "underground", "office", "street", "beach", "hotel", "airport", "centre" }) Assert.True(c.lots.Any(l => l.env == env), env);
            foreach (ParkingChallengeDef h in c.challenges)
            {
                ParkingLotDef l = ParkingCatalog.Lot(h.lot); Assert.NotNull(l, h.id); Assert.That(h.row, Is.LessThan(l.rows.Length), h.id); BayRow r = l.rows[h.row]; Assert.That(h.bay, Is.LessThan(r.count), h.id);
                Assert.That(r.Kind == BayKind.Parallel, Is.EqualTo(h.Mode == ParkMode.Parallel), h.id); Assert.False(r.disabled.Contains(h.bay), h.id);
                Assert.That(new Vector2(h.startX - r.x - r.dx * h.bay, h.startZ - r.z - r.dz * h.bay).magnitude, Is.InRange(4f, 22f), h.id + " start distance");
                // Nobody may start inside a car that can stand in another bay.
                for (int ri = 0; ri < l.rows.Length; ri++) for (int b = 0; b < l.rows[ri].count; b++)
                {
                    if (ri == h.row && b == h.bay) continue; BayRow o = l.rows[ri]; Vector2 bay = new Vector2(o.x + o.dx * b, o.z + o.dz * b);
                    for (float u = -2.2f; u <= 2.21f; u += .44f) foreach (float v in new[] { -.95f, .95f })
                    {
                        Vector3 q = Quaternion.Euler(0f, h.startYaw, 0f) * new Vector3(v, 0f, u) + new Vector3(h.startX - bay.x, 0f, h.startZ - bay.y), k = Quaternion.Inverse(Quaternion.Euler(0f, o.yaw, 0f)) * q;
                        Assert.False(Mathf.Abs(k.x) < .95f && Mathf.Abs(k.z) < 2.2f, $"{h.id} starts inside bay {ri}/{b}");
                    }
                }
            }
            for (int day = 0; day < 40; day++) { ParkingChallengeDef x = ParkingCatalog.Daily(day, 1); Assert.That(x.Level, Is.EqualTo(1)); Assert.True(x.noCollision); }
        }

        /// <summary>Planner and follower on a bicycle model between two parked cars, for each way of parking and two car sizes.</summary>
        [TestCase("reverse")] [TestCase("parallel")]
        public void Assistant_WorksFromManyStartingPlaces(string mode)
        {
            for (int i = 0; i < 7; i++) Assistant_DrivesIntoTheBay_WithoutTouchingNeighbours(mode, mode == "parallel" ? 2.2f : 2.6f, 4.2f, mode == "parallel" ? -.35f + Mathf.Sin(i * 2.3f + .7f) * .3f : Mathf.Sin(i * 2.3f + .7f) * .7f, Mathf.Sin(i * 4.1f) * (mode == "parallel" ? 1.5f : .6f), Mathf.Sin(i * 1.7f + 2f) * (mode == "parallel" ? 5f : 11f));
        }

        [TestCase("reverse", 2.6f, 4.2f)] [TestCase("forward", 2.6f, 4.2f)] [TestCase("parallel", 2.2f, 4.2f)] [TestCase("parallel", 2.2f, 4.55f)] [TestCase("reverse", 2.6f, 4.55f)]
        public void Assistant_DrivesIntoTheBay_WithoutTouchingNeighbours(string mode, float width, float carLength, float dx = 0f, float dz = 0f, float dYaw = 0f)
        {
            bool par = mode == "parallel"; float hw = .92f, hl = carLength * .5f, wheel = 2.7f, bayLen = par ? 6f : 5.2f;
            // Bay centre at the origin, nose-in direction +z. Neighbours left/right, or in front/behind for parallel.
            var boxes = new List<(float x, float z, float w, float l)>();
            if (par) { boxes.Add((0f, bayLen, .87f, 2.1f)); boxes.Add((0f, -bayLen, .87f, 2.1f)); boxes.Add((width * .5f + .3f, 0f, .15f, 30f)); } else { boxes.Add((-width, 0f, .87f, 2.1f)); boxes.Add((width, 0f, .87f, 2.1f)); boxes.Add((0f, bayLen * .5f + 1f, 30f, .2f)); boxes.Add((0f, -11.5f, 30f, .3f)); }
            float bodyFromAxle = 1.35f;
            bool Touch(float x, float z, float h, float margin)
            {
                float s = Mathf.Sin(h), c = Mathf.Cos(h), cx = x + s * bodyFromAxle, cz = z + c * bodyFromAxle;
                for (float a = -1f; a <= 1.001f; a += .1f) foreach ((float px, float pz) in new[] { (a * (hw + margin), hl + margin), (a * (hw + margin), -hl - margin), (hw + margin, a * (hl + margin)), (-hw - margin, a * (hl + margin)) })
                { float wx = cx + px * c + pz * s, wz = cz - px * s + pz * c; foreach (var b in boxes) if (Mathf.Abs(wx - b.x) < b.w && Mathf.Abs(wz - b.z) < b.l) return true; }
                return false;
            }
            PathPoint Pose(float bx, float bz, float deg) { float h = deg * Mathf.Deg2Rad; return new PathPoint { X = bx - Mathf.Sin(h) * bodyFromAxle, Z = bz - Mathf.Cos(h) * bodyFromAxle, H = h }; }
            PathPoint start = par ? Pose(-2.7f + dx, -8f + dz, dYaw) : Pose(-7f + dx, -6.2f + dz, 90f + dYaw), goal = par ? Pose(width * .5f - hw - .1f, 0f, 0f) : Pose(0f, 0f, mode == "reverse" ? 180f : 0f);
            Assert.False(Touch(goal.X, goal.Z, goal.H, .05f), "goal is free"); Assert.False(Touch(start.X, start.Z, start.H, .1f), "start is free");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            ParkingPlanner plan = null; float used = 0f; foreach (float margin in new[] { .16f, .12f, .09f, .06f, .03f }) { used = margin; plan = new ParkingPlanner(start, goal, 4.3f, (x, z, h) => !Touch(x, z, h, margin)); plan.Work(int.MaxValue); if (plan.Path != null) break; }
            Assert.NotNull(plan.Path, "a path exists"); long ms = watch.ElapsedMilliseconds; Assert.True(plan.Exact, "the path starts at the car"); float cross = 0f;
            var follow = new PathFollower(plan.Path, wheel); float X = start.X, Z = start.Z, H = start.H, v = 0f, steer = 0f; int hits = 0, turns = 0; string where = ""; float t = 0f; bool rev = plan.Path[0].Reverse;
            while (!follow.Finished && t < 90f)
            {
                const float dt = .02f; t += dt; follow.Tick(X, Z, H, v, steer, dt, out float want, out float speed); cross = Mathf.Max(cross, follow.CrossError); if (follow.Reverse != rev) { rev = follow.Reverse; turns++; }
                steer = Mathf.MoveTowards(steer, Mathf.Clamp(want, -36f, 36f), 165f * dt); v = Mathf.MoveTowards(v, speed, 1.6f * dt); H += v * Mathf.Tan(steer * Mathf.Deg2Rad) / wheel * dt; X += Mathf.Sin(H) * v * dt; Z += Mathf.Cos(H) * v * dt;
                if (Touch(X, Z, H, 0f)) { hits++; where += $" t{t:0.0} axle {X:0.00},{Z:0.00} {H * Mathf.Rad2Deg:0} v {v:0.00} steer {steer:0}/{want:0} off path {follow.CrossError:0.00}"; }
            }
            float cxEnd = X + Mathf.Sin(H) * bodyFromAxle, czEnd = Z + Mathf.Cos(H) * bodyFromAxle; ParkingInput p = Good(par ? BayKind.Parallel : BayKind.Perpendicular); p.HalfWidth = hw; p.HalfLength = hl; p.Offset = new Vector2(cxEnd, czEnd); p.Angle = H * Mathf.Rad2Deg; p.Seconds = 30f;
            ParkingResult r = ParkingEvaluator.Evaluate(p);
            Debug.Log($"[SHEETS] assist {mode} {carLength}: {ms} ms, {plan.Expanded} nodes, margin {used}, {turns} turns, {t:0} s, end {cxEnd:0.00} {czEnd:0.00} {Mathf.DeltaAngle(0f, H * Mathf.Rad2Deg):0.0}°, score {r.Score}, touches {hits}, cross {cross:0.00}{where}"); Assert.That(cross, Is.LessThan(.15f), "stays on the path");
            Assert.True(follow.Finished, "finished"); Assert.That(hits, Is.EqualTo(0), "no contact"); Assert.That(r.Score, Is.GreaterThanOrEqualTo(85)); Assert.That(turns, Is.LessThanOrEqualTo(4));
        }

        [Test]
        public void Fees_PassesAndTickets()
        {
            ParkingLotDef l = ParkingCatalog.Lot("office");
            Assert.That(ParkingManager.Due(l, .1f, false), Is.EqualTo(0)); Assert.That(ParkingManager.Due(l, 1.5f, false), Is.EqualTo(10)); Assert.That(ParkingManager.Due(l, 20f, false), Is.EqualTo(34)); Assert.That(ParkingManager.Due(l, 26f, false), Is.EqualTo(44)); Assert.That(ParkingManager.Due(l, 26f, true), Is.EqualTo(0)); Assert.That(ParkingManager.Due(ParkingCatalog.Lot("academy"), 40f, false), Is.EqualTo(0));
            var t = new ParkingTicket { day = 3, amount = 40 }; Assert.That(ParkingManager.TicketNow(t, 4), Is.EqualTo(40)); Assert.That(ParkingManager.TicketNow(t, 6), Is.EqualTo(50)); Assert.That(ParkingManager.TicketNow(t, 90), Is.EqualTo(80));
        }

        [Test]
        public void Progress_XpBestsStreaksAndSave()
        {
            var d = new SaveData(); int paid = 0; ParkingChallengeDef c = ParkingCatalog.Challenge("b_forward"); ParkingResult perfect = ParkingEvaluator.Evaluate(Good());
            ParkingProgress.Record(d, perfect, "x", "Perpendicular", c, false, 1, n => paid += n, out _); Assert.That(d.parking.xp, Is.EqualTo(45)); Assert.That(paid, Is.EqualTo(c.reward + 20 + 40)); Assert.That(d.parking.perfect, Is.EqualTo(1));
            int xp = d.parking.xp, before = paid; ParkingProgress.Record(d, perfect, "x", "", c, false, 1, n => paid += n, out _); Assert.That(d.parking.xp - xp, Is.EqualTo(15)); Assert.That(paid, Is.EqualTo(before), "reward only once");
            xp = d.parking.xp; ParkingProgress.Record(d, perfect, "x", "", c, true, 1, n => paid += n, out _); Assert.That(d.parking.xp, Is.EqualTo(xp), "the assistant earns nothing");
            ParkingInput p = Good(); p.VehicleHits = 1; ParkingProgress.Record(d, ParkingEvaluator.Evaluate(p), "x", "", ParkingCatalog.Challenge("a_office"), false, 1, n => paid += n, out _); Assert.That(d.parking.cleanStreak, Is.EqualTo(0)); Assert.That(d.parking.xp, Is.EqualTo(xp), "no-contact test failed by a touch");
            SaveData e = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d)); Assert.That(e.parking.best.Count, Is.EqualTo(d.parking.best.Count)); Assert.That(e.parking.history.Count, Is.EqualTo(4)); Assert.That(e.parking.achievements, Is.EquivalentTo(d.parking.achievements));
        }
    }
}
