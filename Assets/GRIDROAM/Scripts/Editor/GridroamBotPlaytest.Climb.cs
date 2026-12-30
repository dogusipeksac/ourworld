#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode climb: walks up Aydos Castle from the ramp and from every side, and ashore at the Maiden's Tower.</summary>
        private static IEnumerator Play_climb()
        {
            yield return RaceBoot();
            if (Arg("-botTier", "") == "low") OurWorld.Core.GraphicsProfileManager.Instance.PerfApplyFixedProfile(OurWorld.Core.GraphicsTier.Low, true);
            yield return 4f;
            GameObject castle = GameObject.Find("Aydos_Kalesi_HistoricFortress");
            if (castle == null) { Note("BUG: no Aydos castle"); yield break; }
            Vector3 c = castle.transform.position;
            foreach (var (name, from, to, minRise) in new[]
            {
                ("ramp", new Vector3(-28f, 0f, 0f), new Vector3(-8f, 0f, 0f), 2.6f),
                ("ramp_side", new Vector3(-22f, 0f, 10f), new Vector3(-22f, 0f, 0f), .5f),
                ("south", new Vector3(6f, 0f, -24f), new Vector3(6f, 0f, -14f), 1.2f),
                ("north", new Vector3(6f, 0f, 24f), new Vector3(6f, 0f, 14f), 1.2f),
                ("east", new Vector3(26f, 0f, 5f), new Vector3(16f, 0f, 5f), 1.2f),
            })
            {
                _context = "aydos " + name;
                Vector3 a = c + from, b = c + to;
                a.y = c.y + .5f;
                Vector3 dir = b - a; dir.y = 0f;
                Mode.FootController.TeleportTo(a, Quaternion.LookRotation(dir));
                yield return 2f;
                float low = Mode.FootController.transform.position.y;
                for (float t = Time.time; Time.time < t + dir.magnitude / 2f + 6f;)
                {
                    Vector3 left = b - Mode.FootController.transform.position; left.y = 0f;
                    if (left.magnitude < 1f) break;
                    Vector3 f = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
                    left.Normalize();
                    Hub.SetTouchMove(new Vector2(Vector3.Dot(left, r), Vector3.Dot(left, f)));
                    yield return null;
                }
                Hub.SetTouchMove(Vector2.zero);
                yield return .5f;
                Vector3 p = Mode.FootController.transform.position;
                float short_ = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(b.x, b.z));
                Expect(p.y - low > minRise && short_ < 2f, $"climbed {p.y - low:0.0} m, stops {short_:0.0} m short");
                FishShot("Climb_" + name, c + from * 1.35f + Vector3.up * 7f, c + Vector3.up * 2f);
            }
            GameObject tower = GameObject.Find("Land_KizKulesi");
            if (tower != null) FishShot("Climb_kizkulesi", tower.transform.position + new Vector3(-30f, 9f, -24f), tower.transform.position + Vector3.up * 5f);
        }
    }
}
#endif
