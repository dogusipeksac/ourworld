#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// "solidwalk" mode: the player's own capsule is pushed into things that must stop it, stands on steps and pavements
    /// (feet at the visible surface) and walks up entrance steps. Pictures: Logs/Walk_*.png.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_solidwalk()
        {
            yield return FishBoot();
            yield return 6f;
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            float Feet() => cc.transform.position.y + cc.center.y - cc.height * .5f - cc.skinWidth;
            void SetHour(float h) => Object.FindAnyObjectByType<DayNightCycle>().SetTimeOfDay(h);

            _context = "blocks";
            foreach (var (name, from, dir, far) in new (string, Vector3, Vector3, float)[]
            {
                ("lounger", new Vector3(10.6f, .2f, -51.6f), Vector3.forward, 1.7f), ("parasol", new Vector3(9.05f, .2f, -51.6f), Vector3.forward, 2f),
                ("bleacher", new Vector3(-26.2f, .2f, -29f), Vector3.left, 2.1f), ("dugout", new Vector3(-25.6f, .2f, -38.5f), Vector3.left, 1.5f),
                ("ballrack", new Vector3(47.4f, .2f, -26.5f), Vector3.right, 1.8f), ("floodmast", new Vector3(31.5f, .2f, -41.6f), Vector3.back, 1.8f),
                ("planter", new Vector3(5f, .2f, -47.4f), Vector3.back, 1.6f)
            })
            {
                Mode.FootController.TeleportTo(from, Quaternion.LookRotation(dir));
                yield return 3f; // the game's own sweep has to notice the place
                Vector3 a = cc.transform.position;
                Mode.FootController.enabled = false;
                for (int i = 0; i < 80; i++) { cc.Move(dir * .05f + Vector3.down * .04f); if (i % 8 == 0) yield return 0f; }
                float went = Vector3.Dot(cc.transform.position - a, dir);
                Mode.FootController.enabled = true;
                Expect(went < far && went > .1f, $"{name}: stopped after {went:0.00} m (limit {far:0.0})");
                FishShot("Walk_" + name, cc.transform.position - dir * 2.4f + Vector3.up * 2.4f + Vector3.Cross(dir, Vector3.up) * 1.6f, cc.transform.position + Vector3.up * .8f);
            }

            _context = "stairs";
            {
                // the shop with the striped awning beside the pool: every visible step there must carry the feet
                Mode.FootController.TeleportTo(new Vector3(17f, .3f, -52.5f), Quaternion.identity);
                yield return 4f;
                foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.bounds.size.y > 2.5f && r.bounds.size.x < 40f && (r.bounds.ClosestPoint(cc.transform.position) - cc.transform.position).sqrMagnitude < 14f * 14f && r.name.Contains("LOD0")))
                    Note($"near pool: {r.name} {r.bounds.center:0.0} {r.bounds.size:0.0} low boxes {string.Join(" ", r.GetComponents<BoxCollider>().Where(c => c.bounds.max.y < .8f).Select(c => $"{c.bounds.center.x:0.0}/{c.bounds.center.z:0.0} top {c.bounds.max.y:0.00}"))}");
                Mode.FootController.TeleportTo(new Vector3(18f, .3f, -56f), Quaternion.Euler(0, 180, 0));
                yield return 1f;
                Mode.FootController.enabled = false;
                var heights = new System.Collections.Generic.List<string>();
                for (int i = 0; i < 70; i++)
                {
                    cc.Move(Vector3.back * .05f + Vector3.down * .06f);
                    if (i % 7 == 0) { yield return 0f; heights.Add($"{cc.transform.position.z:0.0}:{Feet():0.00}"); }
                    if (i == 42) FishShot("Walk_poolshop_step", cc.transform.position + new Vector3(2f, 1.6f, 1.6f), cc.transform.position + Vector3.up * .3f);
                }
                Mode.FootController.enabled = true;
                Expect(Feet() > .4f, "shop steps climbed, feet by z " + string.Join(" ", heights));
                FishShot("Walk_poolshop", new Vector3(13f, 2.4f, -50.5f), new Vector3(18f, .6f, -56f));
            }

            _context = "surfaces";
            foreach (var (name, at) in new (string, Vector3)[]
            {
                ("kilitparke", new Vector3(20f, .6f, -4.9f)), ("avenue_pavement", new Vector3(-79.6f, .6f, -166.5f)),
                ("flat3B", new Vector3(452.7f, .5f, -54.3f)), ("aptB4", new Vector3(268f, .5f, -168f)), ("commercial", new Vector3(124f, .5f, 199.5f)),
                ("shop", new Vector3(-826f, .5f, 223.6f)), ("hotel", new Vector3(-108f, .5f, 30.4f)), ("metro", new Vector3(-25.3f, .5f, 256f)), ("workshop", new Vector3(-393.5f, .5f, 420.7f))
            })
            {
                bool flat = name.Contains("p") && !WorldHasSteps(at, out _, out _);
                if (flat) Mode.FootController.TeleportTo(at, Quaternion.identity);
                else Mode.FootController.TeleportTo(at + new Vector3(16f, 1f, 16f), Quaternion.identity);
                yield return 3.5f;
                if (WorldHasSteps(at, out Bounds step, out Vector3 outward))
                {
                    // walk in from the street, straight at the building
                    Mode.FootController.TeleportTo(new Vector3(step.center.x, .4f, step.center.z) + outward * 2.6f, Quaternion.LookRotation(-outward));
                    yield return 1f;
                    Mode.FootController.enabled = false;
                    float top = 0, before = Feet();
                    for (int i = 0; i < 46; i++) { cc.Move(-outward * .05f + Vector3.down * .05f); top = Mathf.Max(top, Feet()); if (i % 6 == 0) yield return 0f; }
                    Mode.FootController.enabled = true;
                    Expect(top > step.max.y - .05f, $"{name}: climbed {top - before:0.00} m, step top {step.max.y:0.00}");
                    yield return .4f;
                    FishShot("Walk_" + name, cc.transform.position + outward * 3.2f + Vector3.up * 2.2f + Vector3.Cross(outward, Vector3.up) * 1.8f, cc.transform.position + Vector3.up * .5f);
                }
                else
                {
                    yield return .5f;
                    Note($"{name}: feet {Feet():0.000}, no steps");
                    FishShot("Walk_" + name, cc.transform.position + new Vector3(1.6f, 1.2f, 1.6f), cc.transform.position + Vector3.up * .2f);
                }
            }

            _context = "night";
            SetHour(22f);
            Mode.FootController.TeleportTo(new Vector3(600f, 1.2f, 0f), Quaternion.Euler(0, 90, 0));
            yield return 3f;
            GameObject islet = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.name.StartsWith("Nat_Islet_LOD0")).OrderBy(r => (r.bounds.center - cc.transform.position).sqrMagnitude).First().gameObject;
            Vector3 rock = islet.GetComponent<MeshRenderer>().bounds.center;
            FishShot("Walk_sea_night", cc.transform.position + new Vector3(-6f, 2.6f, 0f), new Vector3(rock.x, 3f, rock.z));
            Expect(islet.TryGetComponent(out MeshCollider mc) && mc.enabled, "sea rock is solid");
            Mode.FootController.TeleportTo(new Vector3(16f, 1.2f, -47f), Quaternion.identity);
            yield return 2f;
            FishShot("Walk_pool_night", new Vector3(16f, 3.4f, -53.5f), new Vector3(14f, .5f, -45f));
            SetHour(12f);
            Mode.FootController.TeleportTo(new Vector3(600f, 1.2f, 0f), Quaternion.Euler(0, 90, 0));
            yield return 3f;
            FishShot("Walk_sea_day", cc.transform.position + new Vector3(-6f, 2.6f, 0f), new Vector3(rock.x, 3f, rock.z));
            FishShot("Walk_rock_day", Vector3.MoveTowards(new Vector3(rock.x, 6f, rock.z), new Vector3(600f, 6f, 0f), 62f), rock);
            Mode.FootController.TeleportTo(new Vector3(-176f, 1.2f, -10f), Quaternion.identity);
            yield return 2.5f;
            FishShot("Walk_lake_day", new Vector3(-176f, 2.6f, -14f), new Vector3(-190f, .3f, -20f));
            Mode.FootController.TeleportTo(new Vector3(92f, 1.2f, -7f), Quaternion.identity);
            yield return 2.5f;
            foreach (var (c, d) in new[] { (new Vector3(91f, .8f, -6f), 2.5f), (new Vector3(-22f, 3f, -29f), 5f), (new Vector3(31.5f, 4f, -43.5f), 5f) })
                Note("zz near " + c + ": " + string.Join(" | ", Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => (r.bounds.ClosestPoint(c) - c).magnitude < d && r.bounds.size.magnitude < 60f).Take(25).Select(r => $"{r.name}<{r.transform.parent?.name} {r.bounds.size:0.0} {r.sharedMaterial?.name}")));
            FishShot("Walk_arch_day", new Vector3(94f, 2.6f, -4f), new Vector3(88f, 1.8f, -11f));
        }

        private static bool WorldHasSteps(Vector3 at, out Bounds step, out Vector3 outward)
        {
            step = default; outward = Vector3.forward;
            MeshRenderer near = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.name.EndsWith("_LOD0") || r.name.StartsWith("OW_M5"))
                .Where(r => r.bounds.size.y > 3f && r.GetComponents<BoxCollider>().Any(c => c.bounds.max.y < .4f && c.bounds.min.y < .12f)).OrderBy(r => (r.bounds.center - at).sqrMagnitude).FirstOrDefault();
            if (near == null || (near.bounds.center - at).magnitude > 14f) return false;
            Bounds best = near.GetComponents<BoxCollider>().Where(c => c.bounds.max.y < .4f && c.bounds.min.y < .12f).OrderByDescending(c => c.bounds.size.x * c.bounds.size.z).First().bounds;
            step = best;
            Vector3 d = best.center - near.bounds.center;
            outward = Mathf.Abs(d.x) / near.bounds.size.x > Mathf.Abs(d.z) / near.bounds.size.z ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
            return true;
        }
    }
}
#endif
