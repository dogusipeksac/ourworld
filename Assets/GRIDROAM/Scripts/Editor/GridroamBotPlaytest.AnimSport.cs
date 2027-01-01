#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Jump and landing of the player, and hand or foot against the ball in the three live matches.
    /// -botMode animsport -animOut DIR [-animFilter landing,basketball,football,volleyball]
    /// Read only: it watches the ball the match itself moves and never changes physics or timing.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_animsport()
        {
            yield return AnimBoot();
            string[] f = Arg("-animFilter", "").Split(',').Where(x => x.Length > 0).ToArray();
            bool Wanted(string part) => f.Length == 0 || f.Contains(part);
            if (Wanted("landing")) yield return SportLanding();
            if (Wanted("basketball")) yield return SportBall<LiveBasketballMatch>("basketball", 0.135f, m => m.TriggerPrimaryAction(), m => m.TriggerPrimaryRelease(0.7f));
            if (Wanted("football")) yield return SportBall<LiveFootballMatch>("football", 0.13f, m => m.TriggerPrimaryAction(), null);
            if (Wanted("volleyball")) yield return SportBall<LiveVolleyballMatch>("volleyball", 0.11f, m => m.TriggerPrimaryAction(), null);
        }

        private static IEnumerator SportLanding()
        {
            foreach (string kind in new[] { "stand", "run", "drop" })
            {
                _context = "landing " + kind;
                GameObject step = null;
                Vector3 at = AnimSpot;
                if (kind == "drop")
                {
                    step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    step.transform.localScale = new Vector3(2f, 2.4f, 2f);
                    step.transform.position = at + new Vector3(0f, 1.2f, -1f);
                    Physics.SyncTransforms();
                    at += new Vector3(0f, 2.45f, -0.6f);
                }
                Mode.FootController.TeleportTo(at, Quaternion.identity);
                yield return Frames(0.7f);
                AimEyeAtPlayer();
                _eye.Body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _eye.Side = new Vector3(2.0f, 0.1f, 0.15f);
                _eye.FrameHands = false;
                Transform l = _eye.Body.GetBoneTransform(HumanBodyBones.LeftToes), r = _eye.Body.GetBoneTransform(HumanBodyBones.RightToes), hips = _eye.Body.GetBoneTransform(HumanBodyBones.Hips);
                float ground = AnimSpot.y, rest = hips.position.y - Mathf.Min(l.position.y, r.position.y), toeRest = Mathf.Min(l.position.y, r.position.y) - at.y;
                float top = 0f, sink = 9f, dip = 9f, hipsV = 0f, landed = -1f; Vector3 lastHips = hips.position - _eye.Root.position;
                _eye.Probe = t =>
                {
                    float toe = Mathf.Min(l.position.y, r.position.y);
                    top = Mathf.Max(top, _eye.Root.position.y - at.y);
                    Vector3 hp = hips.position - _eye.Root.position;
                    float v = Mathf.Abs(hp.y - lastHips.y) / Mathf.Max(0.008f, Time.deltaTime); lastHips = hp;
                    bool down = t > 0.25f && _eye.Root.position.y - ground < 0.03f;
                    if (down && landed < 0f) landed = t;
                    if (landed < 0f) return;
                    hipsV = Mathf.Max(hipsV, v);
                    sink = Mathf.Min(sink, toe - ground - toeRest);
                    dip = Mathf.Min(dip, hips.position.y - ground);
                };
                _eye.Begin("land_" + kind, 0.07f, 16);
                if (kind != "stand") Hub.SetTouchMove(new Vector2(0f, 1f));
                if (kind == "run") yield return Walk(new Vector2(0f, 1f), 0.5f);
                if (kind != "drop") { Hub.SetTouchJumpHeld(true); yield return Frames(0.12f); Hub.SetTouchJumpHeld(false); }
                else yield return Walk(new Vector2(0f, 1f), 0.45f);
                if (kind == "drop") Hub.SetTouchMove(Vector2.zero);
                yield return Frames(1.5f);
                Hub.SetTouchMove(Vector2.zero);
                _eye.Probe = null; _eye.Flush();
                Note($"peak {top * 100f:F0} cm, landed at {landed:F2}s; toes {sink * 1000f:F0} mm against the ground at worst; hips down to {dip / Mathf.Max(0.01f, rest + toeRest) * 100f:F0}% of standing height, fastest {hipsV:F1} m/s{(sink < -0.04f ? " <-- SINKS" : "")}");
                if (step != null) UnityEngine.Object.Destroy(step);
                yield return Frames(0.5f);
            }
        }

        private static readonly HumanBodyBones[] Strikers =
        {
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.Head
        };

        /// <summary>Every sudden change of the ball's path off the floor is a touch: how far was the closest hand, foot or forearm from its skin?</summary>
        private static IEnumerator SportBall<T>(string name, float radius, Action<T> press, Action<T> release) where T : MonoBehaviour, IPlayableSportArena
        {
            _context = "ball " + name;
            T match = UnityEngine.Object.FindAnyObjectByType<T>();
            if (match == null) { Note("BUG: no match in the world"); yield break; }
            Mode.StartArenaSport(match);
            yield return Frames(1.5f);
            Transform ball = (Transform)typeof(T).GetField("_ball", Hidden).GetValue(match);
            List<Animator> people = new List<Animator>();
            foreach (MixamoPoseRetargeter p in UnityEngine.Object.FindObjectsByType<MixamoPoseRetargeter>(FindObjectsSortMode.None))
                if ((p.transform.position - ball.position).sqrMagnitude < 40f * 40f && p.GetComponentInChildren<Animator>() is Animator a && a.isHuman) people.Add(a);
            foreach (Animator a in people) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            List<float> touch = new List<float>(), carried = new List<float>();
            Dictionary<string, int> with = new Dictionary<string, int>();
            Vector3 last = ball.position, lastV = Vector3.zero; float quiet = 0f; int seen = 0;
            List<string> log = new List<string>();
            Dictionary<string, Vector2> sunk = new Dictionary<string, Vector2>();
            string who = "";
            string Doing(Animator a)
            {
                ProceduralHumanoid h = a.GetComponentInParent<ProceduralHumanoid>();
                if (h == null) h = Mode.FootController.Humanoid;
                return h == null ? "?" : typeof(ProceduralHumanoid).GetField("_sportAnimKind", Hidden).GetValue(h).ToString();
            }
            float Nearest(Vector3 at, out string bone)
            {
                float best = 9f; bone = "-"; who = "";
                foreach (Animator a in people)
                {
                    if (a == null || !a.gameObject.activeInHierarchy || (a.transform.position - at).sqrMagnitude > 12f) continue;
                    foreach (HumanBodyBones b in Strikers)
                    {
                        Transform tb = a.GetBoneTransform(b);
                        if (tb == null) continue;
                        float d = Mathf.Max(0f, Vector3.Distance(tb.position, at) - radius);
                        if (d < best) { best = d; bone = b.ToString(); who = (a == Mode.FootController.CharacterAnimator ? "player" : a.transform.parent != null ? a.transform.parent.name : a.name) + " " + Doing(a); }
                    }
                }
                return best;
            }
            _eye.Probe = t =>
            {
                float dt = Mathf.Max(0.008f, Time.deltaTime);
                Vector3 p = ball.position, v = (p - last) / dt;
                quiet -= Time.deltaTime;
                float floor = match.transform.position.y;
                bool jump = (p - last).sqrMagnitude > 1f;
                if (seen > 2 && !jump && quiet <= 0f && (v - lastV).magnitude > 3.5f && last.y - floor > radius + (name == "football" ? -0.05f : 0.25f))
                {
                    float d2 = Nearest(p, out string b2), d = Nearest(last, out string b);
                    if (d2 < d) { d = d2; b = b2; }
                    if (d < 2.2f)       // otherwise it met a fence, the net or a post
                    {
                        touch.Add(d);
                        with[b] = with.TryGetValue(b, out int n) ? n + 1 : 1;
                        if (log.Count < 40) log.Add($"{last.y - floor:F2} m high, {d * 100f:F0} cm from {b} of {who}, {lastV.magnitude:F0}->{v.magnitude:F0} m/s");
                    }
                    quiet = 0.2f;
                }
                // Top of a dribble: the ball is on its way from up to down in the hand.
                if (name == "basketball" && lastV.y > 0f && v.y <= 0f && p.y - floor > 0.7f && p.y - floor < 1.3f) carried.Add(Nearest(p, out _));
                foreach (Animator a in people)
                {
                    if (a == null || !a.gameObject.activeInHierarchy || (a.transform.position - match.transform.position).sqrMagnitude > 15f * 15f) continue;
                    float y = Mathf.Min(a.GetBoneTransform(HumanBodyBones.LeftToes).position.y, a.GetBoneTransform(HumanBodyBones.RightToes).position.y) - a.transform.position.y;
                    if (y > -0.05f) continue;
                    string k = (a == Mode.FootController.CharacterAnimator ? "player " : "npc ") + Doing(a);
                    Vector2 s = sunk.TryGetValue(k, out Vector2 old) ? old : Vector2.zero;
                    sunk[k] = new Vector2(s.x + 1f, Mathf.Min(s.y, y));
                }
                last = p; lastV = jump ? Vector3.zero : v; seen++;
            };
            AimEyeAtPlayer();
            _eye.Side = new Vector3(1.6f, 0.3f, 1.8f);
            for (int round = 0; round < 12; round++)
            {
                _eye.Begin($"ball_{name}_{round}", 0.12f, 14);
                Hub.SetTouchMove(new Vector2(round % 3 == 1 ? 0.5f : 0f, round % 2 == 0 ? 0.8f : 0f));
                yield return Frames(1.3f);
                Hub.SetTouchMove(Vector2.zero);
                press(match);
                yield return Frames(0.4f);
                release?.Invoke(match);
                yield return Frames(1.6f);
                if (round < 4) _eye.Flush(); else _eye.File = null;
            }
            _eye.Probe = null; _eye.Flush();
            string Stats(List<float> x) { if (x.Count == 0) return "none"; x.Sort(); return $"{x.Count}, median {x[x.Count / 2] * 100f:F0} cm, 90% within {x[(int)(x.Count * 0.9f)] * 100f:F0} cm, worst {x[x.Count - 1] * 100f:F0} cm"; }
            Note($"{people.Count} bodies; touches {Stats(touch)}{(carried.Count > 0 ? "; top of the dribble " + Stats(carried) : "")}; by {string.Join(", ", with.OrderByDescending(k => k.Value).Take(5).Select(k => k.Key + " " + k.Value))}");
            foreach (KeyValuePair<string, Vector2> k in sunk) Note($"toes under the floor: {k.Key}, {k.Value.x:F0} frames, {k.Value.y * 100f:F0} cm at worst");
            foreach (string line in log) Note(line);
            match.EndPlayerMatch();
            Mode.SetOnFootMode(snapCamera: false);
            yield return Frames(1f);
            yield return CloseEverything();
            Mode.FootController.TeleportTo(AnimSpot, Quaternion.identity);
            yield return Frames(0.5f);
        }
    }
}
#endif
