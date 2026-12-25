#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private sealed class WalkTrack { public Transform Root; public ProceduralHumanoid Hum; public Vector3 From, Last; public float Walked, Clock, Ground, Life, Still; public int Windows, Stuck; public string Wall; }

        // The streets, squares, parks and shores where people walk.
        private static readonly Vector2[] WalkSites =
        {
            new Vector2(0f, 4.5f), new Vector2(-60f, 4.5f), new Vector2(60f, -4.5f), new Vector2(-20f, 68f), new Vector2(0f, 132f), new Vector2(-100f, 132f), new Vector2(110f, 95f),
            new Vector2(-90f, 51f), new Vector2(60f, -72f), new Vector2(-100f, -84f), new Vector2(-16f, -112f), new Vector2(90f, -148f), new Vector2(-153f, 90f), new Vector2(93f, 20f),
            new Vector2(-164f, 5f), new Vector2(200f, 3f), new Vector2(-60f, 183f), new Vector2(80f, 188f), new Vector2(-60f, -183f), new Vector2(180f, 196f), new Vector2(22f, 304f),
            new Vector2(-185f, 208f), new Vector2(-165f, -200f), new Vector2(-50f, -284f), new Vector2(232f, -120f), new Vector2(-116f, -56f)
        };

        /// <summary>-botMode npcwalk [-part 0|1]: do people walk into walls? Compares the walking animation with the ground really covered.</summary>
        private static IEnumerator Play_npcwalk()
        {
            yield return FishBoot();
            _context = "npc walk";
            Random.InitState(11);
            DayNightCycle.Instance?.SetTimeOfDay(17f);
            int part = int.Parse(Arg("-part", "-1"));
            int windows = 0, stuck = 0, people = 0, stuckPeople = 0, frames = 0; float ground2 = 0f, life = 0f, still = 0f, clock = 0f;
            var walls = new Dictionary<string, int>();
            var doing = new Dictionary<string, int>();
            for (int site = 0; site < WalkSites.Length; site++)
            {
                if (part >= 0 && site % 2 != part) continue;
                Vector2 at = WalkSites[site];
                _context = $"npc walk {at.x:0},{at.y:0}";
                float ground = Physics.Raycast(new Vector3(at.x, 6f, at.y), Vector3.down, out RaycastHit g, 12f, ~0, QueryTriggerInteraction.Ignore) ? g.point.y : .06f;
                Mode.FootController.TeleportTo(new Vector3(at.x, ground + .1f, at.y), Quaternion.identity);
                yield return 2.5f;
                var tracks = new Dictionary<int, WalkTrack>();
                float last = Time.time, scan = 0f, end = Time.time + 24f;
                while (Time.time < end)
                {
                    float dt = Time.time - last; last = Time.time; scan -= dt; frames++; clock += Time.unscaledDeltaTime;
                    if (scan <= 0f)
                    {
                        scan = 1f;
                        foreach (ProceduralHumanoid h in Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                        {
                            TownPedestrian ped = h.GetComponentInParent<TownPedestrian>();
                            if (ped == null && !h.name.StartsWith("LivingNPC") && !h.name.StartsWith("DiverseCitizen")) continue;
                            if (!tracks.ContainsKey(h.GetInstanceID())) { Transform r = ped != null ? ped.transform : h.transform; tracks[h.GetInstanceID()] = new WalkTrack { Root = r, Hum = h, From = r.position, Last = r.position }; }
                            string mind = NpcDoing(h);
                            if (mind != null) { doing.TryGetValue(mind, out int n); doing[mind] = n + 1; }
                        }
                    }
                    foreach (WalkTrack t in tracks.Values)
                    {
                        if (t.Root == null || !t.Hum.isActiveAndEnabled) { t.Clock = t.Walked = 0f; if (t.Root != null) t.From = t.Root.position; continue; }
                        t.Walked += t.Hum.BridgeSpeed * dt; t.Clock += dt; t.Life += dt;
                        if (t.Hum.BridgeSpeed < .1f) t.Still += dt;
                        if (t.Clock < 2f) continue;
                        Vector3 net = t.Root.position - t.From; net.y = 0f;
                        if (net.magnitude < 12f) t.Ground += net.magnitude;
                        if (t.Walked > 1.4f)
                        {
                            t.Windows++;
                            if (net.magnitude < t.Walked * .35f)
                            {
                                t.Stuck++;
                                string w = Physics.SphereCastAll(t.Root.position + Vector3.up * .8f, .25f, t.Root.forward, 1.1f, ~0, QueryTriggerInteraction.Ignore).Where(x => x.collider.GetComponentInParent<ProceduralHumanoid>() == null && x.collider.GetComponentInParent<TownPedestrian>() == null && x.normal.y < .6f).OrderBy(x => x.distance).Select(x => x.collider.name).FirstOrDefault() ?? "(open ground)";
                                t.Wall = w; walls.TryGetValue(w, out int n); walls[w] = n + 1;
                            }
                        }
                        t.From = t.Root.position; t.Walked = t.Clock = 0f;
                    }
                    yield return null;
                }
                int sw = tracks.Values.Sum(t => t.Windows), ss = tracks.Values.Sum(t => t.Stuck), sp = tracks.Values.Count(t => t.Stuck >= 2);
                windows += sw; stuck += ss; people += tracks.Count; stuckPeople += sp; ground2 += tracks.Values.Sum(t => t.Ground); life += tracks.Values.Sum(t => t.Life); still += tracks.Values.Sum(t => t.Still);
                Note($"{tracks.Count} people, {ss}/{sw} walking spells going nowhere, {sp} people stuck");
                foreach (WalkTrack t in tracks.Values.Where(t => t.Stuck >= 2).Take(6)) if (t.Root != null) Note($"  stuck: {t.Root.name} at {t.Root.position:0.0} {t.Stuck}/{t.Windows} against {t.Wall}");
            }
            _context = "npc walk total";
            Note($"TOTAL {people} people, {stuck}/{windows} walking spells going nowhere ({100f * stuck / Mathf.Max(1, windows):0.0}%), {stuckPeople} people stuck twice or more");
            Note($"covered {ground2 / Mathf.Max(1f, life) * 60f:0.0} m per person per minute, standing {100f * still / Mathf.Max(1f, life):0}% of the time, {1000f * clock / Mathf.Max(1, frames):0.0} ms per frame");
            Note("walls: " + string.Join(", ", walls.OrderByDescending(x => x.Value).Take(25).Select(x => $"{x.Key}×{x.Value}")));
            if (doing.Count > 0) Note("doing: " + string.Join(", ", doing.OrderByDescending(x => x.Value).Select(x => $"{x.Key}×{x.Value}")));
        }

        /// <summary>-botMode npclife: one picture of every thing people do when they are not on their way.</summary>
        private static IEnumerator Play_npclife()
        {
            yield return FishBoot();
            _context = "npc life";
            Random.InitState(5);
            DayNightCycle.Instance?.SetTimeOfDay(13f);
            var shots = new Dictionary<NpcDailyMind.Doing, int>();
            var wanted = new[] { NpcDailyMind.Doing.Chatting, NpcDailyMind.Doing.Seated, NpcDailyMind.Doing.Phone, NpcDailyMind.Doing.Photo, NpcDailyMind.Doing.Window };
            foreach (int site in new[] { 0, 3, 1, 8, 13, 4 })
            {
                Vector2 at = WalkSites[site];
                Mode.FootController.TeleportTo(new Vector3(at.x, .3f, at.y), Quaternion.identity);
                yield return 6f;
                for (float t = 0f; t < 26f; t += 1f)
                {
                    foreach (ProceduralHumanoid h in Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        NpcDailyMind m = NpcDailyMind.Of(h.transform) ?? (h.GetComponentInParent<TownPedestrian>() is TownPedestrian p ? NpcDailyMind.Of(p.transform) : null);
                        if (m == null || !wanted.Contains(m.Now)) continue;
                        shots.TryGetValue(m.Now, out int n);
                        if (n >= (m.Now == NpcDailyMind.Doing.Seated ? 4 : 2)) continue;
                        Vector3 c = h.transform.position + Vector3.up * 1.1f, eye = c + (h.transform.forward * 2.6f + h.transform.right * 2f + Vector3.up * .5f);
                        if (m.Now != NpcDailyMind.Doing.Seated && Physics.Linecast(eye, c + h.transform.forward * .7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        shots[m.Now] = n + 1;
                        FishShot($"NpcL_{m.Now}_{n}", eye, c, 1200, 800);
                        Note($"{m.Now}: {h.name} at {h.transform.position:0.0}");
                    }
                    if (wanted.All(w => shots.TryGetValue(w, out int n) && n >= 2)) yield break;
                    yield return 1f;
                }
            }
            foreach (NpcDailyMind.Doing w in wanted) Expect(shots.ContainsKey(w), $"somebody seen: {w}");
        }

        private static string NpcDoing(ProceduralHumanoid h) => NpcDailyMind.Of(h.transform)?.Now.ToString();
    }
}
#endif
