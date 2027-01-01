#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Street life poses that animjobs does not reach: phone, photo and bench of NpcDailyMind, work cut short by a horn, rain, talk,
    /// a bump or distance, sweeping on uneven ground, and the municipal sweeper.
    /// -botMode animdaily -animOut DIR [-animFilter phone,photo,bench,cut,ground,municipal,Emre]
    /// Everything is measured in LateUpdate after the last pose script, on a fixed 60 Hz clock.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>Steps a mind from Update like its real owners do, with a player the test can place.</summary>
        private sealed class MindDriver : MonoBehaviour
        {
            public NpcDailyMind Mind;
            public ProceduralHumanoid Hum;
            public Vector3 Player;
            public bool Rain;
            private void Update()
            {
                if (Mind != null && !Mind.Tick(Time.deltaTime, Player, (Player - transform.position).sqrMagnitude, Rain)) Hum.SetLocomotion(0f, true, 0f);
            }
        }

        private sealed class DailyMeter
        {
            private readonly ProceduralHumanoid _h;
            private readonly Transform _root;
            private readonly Animator _a;
            private readonly Vector3[] _last = new Vector3[3];
            private bool _has;
            public float Gap, Bend, Speed, SpeedAt, FloatTime, HipSpeed, SettledGap;
            public string SpeedHand = "";
            public Func<float, bool> Settled;

            public DailyMeter(ProceduralHumanoid h, Transform root) { _h = h; _root = root; _a = h.GetComponentInChildren<Animator>(); }

            public Transform Prop => _root.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "Mind_Phone" || t.name.StartsWith("Work_") || t.name.StartsWith("Sweep_"));

            /// <summary>Palm skin to the nearest solid part of the thing that is shown, whatever the grip layer believes.</summary>
            public float ToProp(Transform prop, bool left)
            {
                Vector3 palm = _h.Grip.PalmWorld(left);
                float best = 9f;
                foreach (MeshFilter f in prop.GetComponentsInChildren<MeshFilter>(false))
                    best = Mathf.Min(best, Vector3.Distance(palm, f.transform.TransformPoint(f.sharedMesh.bounds.ClosestPoint(f.transform.InverseTransformPoint(palm)))));
                return best;
            }

            public void Tick(float t)
            {
                if (_h == null || _h.Grip == null || !_h.Grip.Ready || !_h.gameObject.activeInHierarchy) { _has = false; return; }
                float dt = Mathf.Max(0.008f, Time.deltaTime);
                Transform prop = Prop;
                foreach (bool left in new[] { true, false })
                {
                    if (_h.Grip.Measure(left, out float gap, out float bend))
                    {
                        Gap = Mathf.Max(Gap, gap); 
                        if (Settled == null || Settled(t)) { SettledGap = Mathf.Max(SettledGap, gap); Bend = Mathf.Max(Bend, bend); }
                    }
                }
                if (prop != null && Mathf.Min(ToProp(prop, true), ToProp(prop, false)) > 0.07f) FloatTime += Time.deltaTime;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = _h.transform.InverseTransformPoint(_a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftHand : i == 1 ? HumanBodyBones.RightHand : HumanBodyBones.Hips).position);
                    if (_has)
                    {
                        float v = (p - _last[i]).magnitude / dt;
                        if (i == 2) HipSpeed = Mathf.Max(HipSpeed, v);
                        else if (v > Speed) { Speed = v; SpeedAt = t; SpeedHand = i == 0 ? "left" : "right"; }
                    }
                    _last[i] = p;
                }
                _has = true;
            }

            public override string ToString() =>
                $"palm gap settled {SettledGap * 1000f:F0} mm, whole {Gap * 1000f:F0} mm{(SettledGap > 0.03f ? " <-- FAR" : "")}; wrist max {Bend:F0} deg; fastest hand {Speed:F1} m/s ({SpeedHand}, {SpeedAt:F2}s){(Speed > 6f ? " <-- POP" : "")}; hips {HipSpeed:F1} m/s; prop alone {FloatTime * 1000f:F0} ms{(FloatTime > 0.05f ? " <-- FLOATS" : "")}";

            /// <summary>After an interruption nothing may stay in the air and no arm may stay locked.</summary>
            public void ExpectFree(string when)
            {
                Transform prop = Prop;
                float w = _h.Grip != null ? _h.Grip.ArmLock : 0f;
                Expect(prop == null && w < 0.02f, $"{when}: hands free (prop {(prop != null ? prop.name : "none")}, arm lock {w:F2})");
            }
        }

        private static void WatchBody(ProceduralHumanoid h, Transform root, Vector3 side)
        {
            _eye.Root = root;
            _eye.Body = h.GetComponentInChildren<Animator>();
            _eye.Body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _eye.Side = side;
            _eye.FrameHands = true;
            _eye.AndSide = true;
        }

        private static MindDriver AnimMind(string key, Vector3 at, Quaternion turn, float scale)
        {
            ProceduralHumanoid h = AnimCitizen(key, at, scale);
            h.transform.rotation = turn;
            MindDriver d = h.gameObject.AddComponent<MindDriver>();
            d.Hum = h;
            d.Player = at + Vector3.back * 12f;
            d.Mind = new NpcDailyMind(h.transform, null, h, key, 1.3f, 2f, false, false);
            SetMind(d.Mind, "_nextIdea", 9999f);
            SetMind(d.Mind, "_nextEventCheck", float.MaxValue);
            SetMind(d.Mind, "_nextGreet", float.MaxValue);
            return d;
        }

        private static void SetMind(NpcDailyMind m, string field, object value) => typeof(NpcDailyMind).GetField(field, Hidden).SetValue(m, value);
        private static void StartMind(NpcDailyMind m, NpcDailyMind.Doing what, float seconds, Vector3 look)
        {
            SetMind(m, "_look", look);
            typeof(NpcDailyMind).GetMethod("Begin", Hidden).Invoke(m, new object[] { what, seconds });
        }

        private static float AnimScale(int i) => i % 3 == 1 ? 1.06f : i % 3 == 2 ? 0.92f : 1f;
        private static bool DailyWanted(string part, string who = null)
        {
            string[] f = Arg("-animFilter", "").Split(',').Where(x => x.Length > 0).ToArray();
            string[] parts = { "phone", "photo", "bench", "cut", "ground", "municipal" };
            bool anyPart = f.Any(x => parts.Contains(x)), anyWho = f.Any(x => !parts.Contains(x));
            return (!anyPart || f.Contains(part)) && (!anyWho || who == null || f.Contains(who));
        }

        private static IEnumerator Play_animdaily()
        {
            yield return AnimBoot();
            Mode.FootController.TeleportTo(AnimSpot + new Vector3(0f, 0f, -9f), Quaternion.identity);
            yield return Frames(0.5f);
            for (int i = 0; i < AnimSkins.Length; i++)
            {
                if (DailyWanted("phone", AnimSkins[i])) yield return DailyPhone(AnimSkins[i], AnimScale(i));
                if (DailyWanted("photo", AnimSkins[i]))
                {
                    yield return DailyPhoto(AnimSkins[i], AnimScale(i), false);
                    yield return DailyPhoto(AnimSkins[i], AnimScale(i), true);
                }
                if (DailyWanted("bench", AnimSkins[i])) yield return DailyBench(AnimSkins[i], AnimScale(i));
            }
            if (DailyWanted("ground")) yield return DailyGround();
            if (DailyWanted("municipal")) yield return DailyMunicipal();
            if (DailyWanted("cut")) yield return DailyCuts();
            _eye.AndSide = false;
        }

        private static IEnumerator DailyPhone(string key, float scale)
        {
            _context = "daily phone " + key;
            MindDriver d = AnimMind(key, AnimSpot, Quaternion.identity, scale);
            yield return Frames(0.6f);
            WatchBody(d.Hum, d.transform, new Vector3(1.15f, 0.25f, 1.45f));
            DailyMeter m = new DailyMeter(d.Hum, d.transform) { Settled = t => t > 0.9f && t < 3.2f };
            float screen = 0f;
            _eye.Probe = t =>
            {
                m.Tick(t);
                if (t > 1f && t < 3f && m.Prop != null) screen = Mathf.Max(screen, ScreenOff(_eye.Body, m.Prop));
            };
            _eye.Begin("daily_phone_" + key, 0.5f, 9);
            StartMind(d.Mind, NpcDailyMind.Doing.Phone, 4f, d.transform.position + Vector3.forward * 3f);
            yield return Frames(4.6f);
            Note(m + $"; screen off the eyes by {screen:F0} deg");
            m.ExpectFree("after phone");
            _eye.Probe = null; _eye.Flush();
            UnityEngine.Object.Destroy(d.gameObject);
            yield return Frames(0.1f);
        }

        private static float ScreenOff(Animator a, Transform phone)
        {
            Vector3 eyes = a.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * 0.08f * a.transform.lossyScale.y;
            return Vector3.Angle(-phone.forward, eyes - phone.position);
        }

        private static IEnumerator DailyPhoto(string key, float scale, bool high)
        {
            _context = $"daily photo {(high ? "high" : "level")} {key}";
            MindDriver d = AnimMind(key, AnimSpot, Quaternion.Euler(0f, 140f, 0f), scale);
            yield return Frames(0.6f);
            WatchBody(d.Hum, d.transform, new Vector3(1.15f, 0.25f, 1.45f));
            DailyMeter m = new DailyMeter(d.Hum, d.transform) { Settled = t => t > 2.3f && t < 4.8f };
            Vector3 subject = d.transform.position + (high ? new Vector3(0f, 14f, 15f) : new Vector3(0f, 2f, 30f));
            SortedSet<string> fingers = new SortedSet<string>(); int covered = 0, held = 0; float early = 0f, frame = 0f;
            _eye.Probe = t =>
            {
                m.Tick(t);
                Transform phone = m.Prop;
                if (phone == null) return;
                float off = Vector3.Angle(d.transform.forward, Vector3.ProjectOnPlane(subject - d.transform.position, Vector3.up));
                if (phone.position.y - d.transform.position.y > 1.25f * scale) early = Mathf.Max(early, off);
                if (t < 2.3f || t > 4.8f) return;
                held++;
                frame = Mathf.Max(frame, Vector3.Angle(phone.forward, subject - phone.position));
                bool over = false;
                for (HumanBodyBones b = HumanBodyBones.LeftThumbProximal; b <= HumanBodyBones.LeftLittleDistal; b++)
                {
                    Vector3 p = phone.InverseTransformPoint(_eye.Body.GetBoneTransform(b).position);
                    if (p.z < -0.004f && p.z > -0.12f && Mathf.Abs(p.x) < 0.028f && Mathf.Abs(p.y) < 0.056f) { over = true; fingers.Add($"{b.ToString().Substring(4)} {(0.033f - Mathf.Abs(p.x)) * 1000f:F0} mm in"); }
                }
                if (over) covered++;
            };
            _eye.Begin($"daily_photo_{(high ? "high" : "level")}_{key}", 0.6f, 10);
            StartMind(d.Mind, NpcDailyMind.Doing.Photo, 5.6f, subject);
            yield return Frames(6.2f);
            Note(m + $"; left fingers over the screen {(held > 0 ? 100 * covered / held : 0)}% ({string.Join(", ", fingers.Take(4))}); camera raised while still {early:F0} deg off; aim error {frame:F0} deg");
            m.ExpectFree("after photo");
            _eye.Probe = null; _eye.Flush();
            UnityEngine.Object.Destroy(d.gameObject);
            yield return Frames(0.1f);
        }

        private static IEnumerator DailyBench(string key, float scale)
        {
            _context = "daily bench " + key;
            GameObject bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.transform.position = AnimSpot + new Vector3(0f, 0.2f, 0f);
            bench.transform.localScale = new Vector3(1.6f, 0.42f, 0.42f);
            GameObject slot = new GameObject("AnimQA_Seat");
            slot.transform.position = AnimSpot + new Vector3(0f, 0.43f, 0.02f);
            SeatInteractable seat = slot.AddComponent<SeatInteractable>();
            Physics.SyncTransforms();
            MindDriver d = AnimMind(key, AnimSpot + new Vector3(0.25f, 0f, 1.15f), Quaternion.Euler(0f, 200f, 0f), scale);
            yield return Frames(0.6f);
            WatchBody(d.Hum, slot.transform, new Vector3(1.25f, 0.2f, 1.5f));
            bool found = (bool)typeof(NpcDailyMind).GetMethod("FindBench", Hidden).Invoke(d.Mind, new object[] { Time.time, d.transform.position });
            Expect(found, "bench found");
            SetMind(d.Mind, "_phoneSeated", true);
            SetMind(d.Mind, "_length", 13f);
            DailyMeter m = new DailyMeter(d.Hum, d.transform);
            float seatedAt = -1f, footLow = 9f, footSlide = 0f, came = 0f; Vector3 foot = Vector3.zero;
            _eye.Probe = t =>
            {
                m.Tick(t);
                float l = Mathf.Min(_eye.Body.GetBoneTransform(HumanBodyBones.LeftToes).position.y, _eye.Body.GetBoneTransform(HumanBodyBones.RightToes).position.y) - AnimSpot.y;
                footLow = Mathf.Min(footLow, l);
                Vector3 f = _eye.Body.GetBoneTransform(HumanBodyBones.LeftToes).position; f.y = 0f;
                if (d.Mind.Now == NpcDailyMind.Doing.SittingDown || d.Mind.Now == NpcDailyMind.Doing.StandingUp) footSlide += (f - foot).magnitude;
                foot = f;
            };
            _eye.Begin("daily_bench_" + key, 0.24f, 14);
            for (float until = Time.time + 8f; d.Mind.Now != NpcDailyMind.Doing.Seated && Time.time < until;) yield return NextFrame();
            Expect(d.Mind.Now == NpcDailyMind.Doing.Seated, "sat down");
            seatedAt = Time.time;
            Note($"sit: {m}; feet moved {footSlide * 100f:F0} cm; lowest toe {footLow * 1000f:F0} mm");
            _eye.Flush(); footSlide = 0f;
            _eye.Begin("daily_benchphone_" + key, 0.5f, 14);
            m = new DailyMeter(d.Hum, d.transform) { Settled = t => t > 3.2f && t < 4.8f };
            while (Time.time < seatedAt + 5f) yield return NextFrame();
            bool had = m.Prop != null;
            Expect(had, "phone in hand on the bench");
            DailyMeter cut = new DailyMeter(d.Hum, d.transform);
            Note("seated phone: " + m);
            m = cut;
            d.Player = slot.transform.position + Vector3.forward * 2.2f; came = Time.time;
            yield return NextFrame();
            yield return NextFrame();
            Note($"player arrives: phone {(m.Prop != null ? "still in hand" : "gone at once")}");
            while (Time.time < came + 1.2f) yield return NextFrame();
            Note("putting it away: " + m);
            m.ExpectFree("1.2 s after the player came");
            // Standing right on the limit must not make the arm go up and down.
            int flips = 0; bool was = m.Prop != null;
            for (float until = Time.time + 1.5f; Time.time < until;)
            {
                d.Player = slot.transform.position + Vector3.forward * (Time.frameCount / 6 % 2 == 0 ? 2.96f : 3.04f);
                yield return NextFrame();
                bool now = m.Prop != null;
                if (now != was) flips++;
                was = now;
            }
            Expect(flips <= 1, $"no flicker at the edge of three metres ({flips} changes)");
            d.Player = slot.transform.position + Vector3.back * 12f;
            _eye.Flush();
            for (float until = Time.time + 9f; d.Mind.Now == NpcDailyMind.Doing.Seated && Time.time < until;) yield return NextFrame();
            m = new DailyMeter(d.Hum, d.transform); footSlide = 0f; footLow = 9f;
            _eye.Begin("daily_stand_" + key, 0.12f, 12);
            for (float until = Time.time + 4f; d.Mind.Now != NpcDailyMind.Doing.Nothing && Time.time < until;) yield return NextFrame();
            yield return Frames(0.5f);
            Note($"stand: {m}; feet moved {footSlide * 100f:F0} cm; lowest toe {footLow * 1000f:F0} mm");
            m.ExpectFree("after the bench");
            // Town people look for benches too: what counts is that this one let go of it.
            FieldInfo mine = typeof(NpcDailyMind).GetField("_seat", Hidden);
            bool other = ((IEnumerable)typeof(NpcDailyMind).GetField("Minds", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).Cast<NpcDailyMind>().Any(x => x != d.Mind && (UnityEngine.Object)mine.GetValue(x) == seat);
            Expect((UnityEngine.Object)mine.GetValue(d.Mind) == null && (!seat.IsOccupied || other), $"bench is free again{(other ? " (a passer-by took it at once)" : "")}");
            _eye.Probe = null; _eye.Flush();
            UnityEngine.Object.Destroy(d.gameObject); UnityEngine.Object.Destroy(bench); UnityEngine.Object.Destroy(slot);
            yield return Frames(0.1f);
        }

        private static TownPedestrian AnimWorker(string key, float scale, out ProceduralHumanoid h)
        {
            h = AnimCitizen(key, Vector3.zero, scale);
            TownPedestrian ped = new GameObject("AnimQA Worker").AddComponent<TownPedestrian>();
            ped.transform.position = AnimSpot;
            h.transform.SetParent(ped.transform, false);
            h.transform.localPosition = Vector3.zero;
            ped.ConfigureSchedule(null, null, h);
            foreach (string cooldown in new[] { "_socialChatCooldown", "_curiosityCooldown", "_playerGreetCooldown" })
                typeof(TownPedestrian).GetField(cooldown, Hidden)?.SetValue(ped, 9999f);
            return ped;
        }

        private static IEnumerator StartWork(TownPedestrian ped, CitizenWorkPose pose, float seconds)
        {
            NeighborhoodWeatherSystem.Instance?.SetWeather(NeighborhoodWeatherState.Clear);
            bool started = false;
            for (float until = Time.time + 30f; !started && Time.time < until;)
            {
                ped.transform.SetPositionAndRotation(AnimSpot, Quaternion.identity);
                started = ped.BeginWorkActivity(AnimSpot + Vector3.forward * 2f, seconds, pose, null);
                if (!started) yield return NextFrame();
            }
            Expect(started, $"{pose} started");
        }

        /// <summary>Bristles against the real floor: flat, cross fall, long fall and a kerb running through the swept strip.</summary>
        private static IEnumerator DailyGround()
        {
            foreach (string key in new[] { "Emre", "Elif", "Kaan" })
                foreach (string ground in new[] { "flat", "cross", "along", "kerb" })
                {
                    if (!DailyWanted("ground", key)) continue;
                    _context = $"daily ground {ground} {key}";
                    GameObject block = null;
                    if (ground != "flat")
                    {
                        block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        block.transform.localScale = ground == "kerb" ? new Vector3(3f, 0.26f, 6f) : new Vector3(6f, 0.5f, 6f);
                        block.transform.rotation = Quaternion.Euler(ground == "along" ? -7f : 0f, 0f, ground == "cross" ? 7f : 0f);
                        block.transform.position = ground == "kerb" ? AnimSpot + new Vector3(1.62f, 0f, 0f) : AnimSpot - block.transform.up * 0.25f + Vector3.up * 0.02f;
                        Physics.SyncTransforms();
                    }
                    TownPedestrian ped = AnimWorker(key, AnimScale(Array.IndexOf(AnimSkins, key)), out ProceduralHumanoid h);
                    yield return Frames(0.6f);
                    WatchBody(h, ped.transform, new Vector3(1.15f, 0.25f, 1.45f));
                    yield return StartWork(ped, CitizenWorkPose.Sweep, 5f);
                    DailyMeter m = new DailyMeter(h, ped.transform) { Settled = t => t > 0.7f && t < 4.4f };
                    float sink = 0f, air = 0f, lifted = 0f; FieldInfo clock = typeof(TownPedestrian).GetField("_workClock", Hidden);
                    MethodInfo sample = typeof(TownPedestrian).Assembly.GetType("OurWorld.World.SweepLane").GetMethod("Sample", BindingFlags.Public | BindingFlags.Static);
                    _eye.Probe = t =>
                    {
                        m.Tick(t);
                        Transform broom = m.Prop;
                        if (broom == null || t < 0.7f || t > 4.4f) return;
                        object[] wave = { (float)clock.GetValue(ped), 0f, 0f };
                        sample.Invoke(null, wave);
                        float lift = (float)wave[2];
                        Transform head = broom.Find("Brush");
                        float low = 9f;
                        for (int i = 0; i < 9; i++)
                        {
                            Vector3 p = head.TransformPoint(new Vector3(-0.48f + i * 0.12f, -0.5f, 0f));
                            if (Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore)) low = Mathf.Min(low, p.y - hit.point.y);
                        }
                        if (low > 8f) return;
                        sink = Mathf.Min(sink, low);
                        if (lift <= 0f) air = Mathf.Max(air, low); else lifted = Mathf.Max(lifted, low);
                    };
                    _eye.Begin($"daily_ground_{ground}_{key}", 0.33f, 12);
                    yield return Frames(5.5f);
                    Note($"{m}; brush sinks {-sink * 1000f:F0} mm, off the ground on the stroke {air * 1000f:F0} mm, lift on the way back {lifted * 1000f:F0} mm{(sink < -0.03f || air > 0.03f ? " <-- BRUSH" : "")}");
                    m.ExpectFree("after sweeping");
                    _eye.Probe = null; _eye.Flush();
                    UnityEngine.Object.Destroy(ped.gameObject);
                    if (block != null) UnityEngine.Object.Destroy(block);
                    yield return Frames(0.15f);
                }
        }

        /// <summary>The street sweepers of IslandCitizensPopulator have their own broom and their own loop.</summary>
        private static IEnumerator DailyMunicipal()
        {
            _context = "daily municipal";
            IslandCitizensPopulator pop = UnityEngine.Object.FindAnyObjectByType<IslandCitizensPopulator>();
            if (pop == null) { Note("BUG: no IslandCitizensPopulator"); yield break; }
            IEnumerable list = typeof(IslandCitizensPopulator).GetFields(Hidden).Select(f => f.GetValue(pop)).OfType<IList>().FirstOrDefault(l => l.Count > 0 && l[0]?.GetType().Name == "DiverseCitizen");
            if (list == null) { Note("BUG: no citizens"); yield break; }
            object who = null;
            foreach (object c in list)
                if (c.GetType().GetField("Archetype").GetValue(c).ToString() == "Sweeper") { who = c; break; }
            if (who == null) { Note("BUG: no sweeper in the town"); yield break; }
            GameObject root = (GameObject)who.GetType().GetField("Root").GetValue(who);
            ProceduralHumanoid h = (ProceduralHumanoid)who.GetType().GetField("Humanoid").GetValue(who);
            FieldInfo pause = who.GetType().GetField("PauseTimer");
            Mode.FootController.TeleportTo(root.transform.position + new Vector3(6f, 0.2f, 0f), Quaternion.identity);
            yield return Frames(1.5f);
            Mode.FootController.TeleportTo(root.transform.position - root.transform.forward * 6f + Vector3.up * 0.2f, Quaternion.identity);
            yield return Frames(0.6f);
            WatchBody(h, root.transform, new Vector3(1.15f, 0.25f, 1.45f));
            Transform Broom() => root.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "Acc_StreetBroom" || t.name.StartsWith("Sweep_"));
            DailyMeter m = new DailyMeter(h, root.transform);
            float l = 0f, r = 0f; int seen = 0; float low = 0f, high = 0f;
            _eye.Probe = t =>
            {
                m.Tick(t);
                Transform broom = Broom();
                if (broom == null || t < 1f || t > 4f) return;
                seen++; l = Mathf.Max(l, m.ToProp(broom, true)); r = Mathf.Max(r, m.ToProp(broom, false));
                Transform head = broom.Find("BristleHead") ?? broom.Find("Brush");
                Vector3 p = head.position;
                if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore)) { float c = p.y - hit.point.y - 0.05f; low = Mathf.Min(low, c); high = Mathf.Max(high, c); }
            };
            pause.SetValue(who, 4.6f);
            _eye.Begin("daily_municipal", 0.5f, 12);
            yield return Frames(6f);
            Note($"{seen} frames; broom from left palm {l * 1000f:F0} mm, right palm {r * 1000f:F0} mm{(l > 0.03f || r > 0.03f ? " <-- FAR" : "")}; brush over the ground {low * 1000f:F0}..{high * 1000f:F0} mm; {m}");
            _eye.Probe = null; _eye.Flush();

            // On the round, broom in one hand.
            _context = "daily municipal walk";
            pause.SetValue(who, 0f);
            m = new DailyMeter(h, root.transform); _eye.Probe = m.Tick;
            _eye.Begin("daily_municipal_walk", 0.25f, 12);
            for (float until = Time.time + 3f; Time.time < until;)
            {
                pause.SetValue(who, 0f);
                Mode.FootController.TeleportTo(root.transform.position - root.transform.forward * 6f + Vector3.up * 0.2f, Quaternion.identity);
                yield return NextFrame();
            }
            Note(m.ToString());
            _eye.Probe = null; _eye.Flush();

            // The shift worker of CityLifeOrchestrator: broom, crate and torch by the hour.
            CityLifeOrchestrator life = UnityEngine.Object.FindAnyObjectByType<CityLifeOrchestrator>();
            GameObject worker = life == null ? null : (GameObject)typeof(CityLifeOrchestrator).GetField("_workerRoot", Hidden).GetValue(life);
            if (worker == null) { Note("BUG: no shift worker"); yield break; }
            ProceduralHumanoid wh = worker.GetComponent<ProceduralHumanoid>();
            foreach ((float hour, string name) in new[] { (9f, "broom"), (15f, "crate"), (23f, "torch") })
            {
                _context = "daily shift " + name;
                DayNightCycle.Instance?.SetTimeOfDay(hour);
                yield return Frames(3f);        // the shift changes on its own slow clock and starts at another corner
                Mode.FootController.TeleportTo(worker.transform.position - worker.transform.forward * 6f + Vector3.up * 0.2f, Quaternion.identity);
                yield return Frames(1.5f);
                DayNightCycle.Instance?.SetTimeOfDay(hour);
                WatchBody(wh, worker.transform, new Vector3(1.15f, 0.25f, 1.45f));
                m = new DailyMeter(wh, worker.transform); _eye.Probe = m.Tick;
                _eye.Begin("daily_shift_" + name, 0.3f, 12);
                yield return Frames(3.7f);
                Expect(m.Prop != null, "tool in hand");
                Note(m.ToString());
                _eye.Probe = null; _eye.Flush();
            }
            DayNightCycle.Instance?.SetTimeOfDay(12f);
            Mode.FootController.TeleportTo(AnimSpot + new Vector3(0f, 0f, -9f), Quaternion.identity);
            yield return Frames(1f);
        }

        private static IEnumerator DailyCuts()
        {
            // --- the mind
            int turn = 0;
            foreach (bool photo in new[] { false, true })
                foreach (string cut in new[] { "cancel", "talk", "rain", "hidden" })
                {
                    string key = AnimSkins[turn++ % AnimSkins.Length];
                    _context = $"cut {(photo ? "photo" : "phone")} {cut} {key}";
                    MindDriver d = AnimMind(key, AnimSpot, Quaternion.identity, 1f);
                    yield return Frames(0.6f);
                    WatchBody(d.Hum, d.transform, new Vector3(1.15f, 0.25f, 1.45f));
                    DailyMeter m = new DailyMeter(d.Hum, d.transform);
                    _eye.Probe = m.Tick;
                    StartMind(d.Mind, photo ? NpcDailyMind.Doing.Photo : NpcDailyMind.Doing.Phone, 9f, d.transform.position + new Vector3(0f, 3f, 20f));
                    _eye.Begin(_context.Replace(' ', '_'), 0.1f, 14);
                    _eye.Next = 1.9f;
                    yield return Frames(2f);
                    Expect(m.Prop != null, "phone is out");
                    m = new DailyMeter(d.Hum, d.transform); _eye.Probe = m.Tick;
                    if (cut == "cancel") d.Mind.Cancel();
                    else if (cut == "talk") d.Mind.Interrupt();
                    else if (cut == "rain") d.Rain = true;
                    else { d.gameObject.SetActive(false); yield return Frames(0.3f); d.gameObject.SetActive(true); d.Mind.Cancel(); }
                    yield return Frames(0.75f);
                    m.ExpectFree("0.75 s later");
                    yield return Frames(0.6f);
                    Note(m.ToString());
                    _eye.Probe = null; _eye.Flush();
                    UnityEngine.Object.Destroy(d.gameObject);
                    yield return Frames(0.1f);
                }

            // --- the town worker, next to a real wall for the hammer
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(2.4f, 2.2f, 0.12f);
            foreach (CitizenWorkPose pose in new[] { CitizenWorkPose.Sweep, CitizenWorkPose.Carry, CitizenWorkPose.Hammer, CitizenWorkPose.Phone })
                foreach (string cut in new[] { "horn", "talk", "bump", "rain", "punch", "hidden", "far" })
                {
                    string key = AnimSkins[turn++ % AnimSkins.Length];
                    _context = $"cut {pose} {cut} {key}";
                    wall.transform.position = AnimSpot + new Vector3(0f, 1.1f, pose == CitizenWorkPose.Hammer ? 1.15f : 60f);
                    Physics.SyncTransforms();
                    TownPedestrian ped = AnimWorker(key, 1f, out ProceduralHumanoid h);
                    yield return Frames(0.6f);
                    WatchBody(h, ped.transform, pose == CitizenWorkPose.Hammer ? new Vector3(1.7f, 0.35f, -0.35f) : new Vector3(1.15f, 0.25f, 1.45f));
                    yield return StartWork(ped, pose, 9f);
                    yield return Frames(pose == CitizenWorkPose.Hammer ? 3.2f : 2f);
                    DailyMeter m = new DailyMeter(h, ped.transform);
                    Expect(m.Prop != null, "tool is out");
                    _eye.Probe = m.Tick;
                    _eye.Begin(_context.Replace(' ', '_'), 0.1f, 14);
                    yield return NextFrame();
                    bool stops = true;
                    Vector3 at = ped.transform.position;
                    switch (cut)
                    {
                        case "horn": NpcWorldAwareness.NotifyHorn(at - ped.transform.right * 6f, ped.transform.right); break;
                        case "talk": ped.TalkToPlayer(at + new Vector3(1.2f, 0f, 1f)); break;
                        case "bump": ped.OnBumpedByPlayer(at + Vector3.left * 0.5f, Vector3.right * 3f); break;
                        case "rain": NeighborhoodWeatherSystem.Instance?.SetWeather(NeighborhoodWeatherState.SummerShower); break;
                        case "punch": ped.OnPunchedByPlayer(at + Vector3.left, Vector3.right, 2); break;
                        case "hidden": ped.gameObject.SetActive(false); yield return Frames(0.4f); ped.gameObject.SetActive(true); stops = false; break;
                        case "far":
                            stops = false;
                            Mode.FootController.TeleportTo(AnimSpot + new Vector3(0f, 0f, -58f), Quaternion.identity);
                            ped.transform.position += Vector3.forward * 20f;
                            yield return Frames(0.6f);
                            Note($"while far: prop {(m.Prop != null ? m.Prop.name : "none")}");
                            ped.transform.position -= Vector3.forward * 20f;
                            Mode.FootController.TeleportTo(AnimSpot + new Vector3(0f, 0f, -9f), Quaternion.identity);
                            break;
                    }
                    if (stops)
                    {
                        yield return Frames(0.45f);
                        m.ExpectFree("0.45 s later");
                        yield return Frames(0.9f);
                        m.ExpectFree("1.35 s later");
                    }
                    else
                    {
                        // Coming back is not a stop: the work goes on, with the tool in the hands.
                        m = new DailyMeter(h, ped.transform); _eye.Probe = m.Tick;
                        yield return Frames(1.3f);
                    }
                    Note(m.ToString());
                    _eye.Probe = null; _eye.Flush();
                    UnityEngine.Object.Destroy(ped.gameObject);
                    NeighborhoodWeatherSystem.Instance?.SetWeather(NeighborhoodWeatherState.Clear);
                    if (cut == "talk") yield return CloseEverything();
                    yield return Frames(0.2f);
                }
            UnityEngine.Object.Destroy(wall);
        }
    }
}
#endif
