#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>-botMode probe: lists every solid collider around given points (diagnosing "car gets stuck here").</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator ProbePoints()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 6f;
            _context = "probe";
            Vector3[] pts =
            {
                new Vector3(170f, 0f, 180f), new Vector3(162f, 0f, 168f), new Vector3(-140f, 0f, 118f), new Vector3(-130f, 0f, 120f), new Vector3(138f, 0f, 72f), new Vector3(-140f, 0f, 42f),
            };
            foreach (Vector3 p in pts)
            {
                var cols = Physics.OverlapBox(p + Vector3.up * 1.2f, new Vector3(3f, 1.1f, 3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => c.bounds.size.x < 300f && c.bounds.size.z < 300f).ToList();
                Note($"@{p:F1}: " + string.Join(" || ", cols.Select(c => $"{HierPath(c.transform, 4)} [{c.GetType().Name}] b={c.bounds.min:F1}..{c.bounds.max:F1} rend={(c.GetComponentInChildren<Renderer>() != null && c.GetComponentInChildren<Renderer>().enabled)} layer={LayerMask.LayerToName(c.gameObject.layer)}")));
                for (float dx = -4f; dx <= 4.01f; dx += 2f)
                {
                    Vector3 o = p + new Vector3(dx, 3f, 0f);
                    if (Physics.Raycast(o, Vector3.down, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore))
                        Note($"   down x{dx:+0;-0}: {HierPath(h.collider.transform, 3)} y={h.point.y:F2} n={h.normal:F2}");
                }
            }
            // race lane: from (70,0,130) east to (135,0,132)
            for (float x = 70f; x <= 135f; x += 3f)
            {
                Vector3 o = new Vector3(x, 0.6f, 131f);
                if (Physics.Raycast(o, Vector3.right, out RaycastHit h, 3f, ~0, QueryTriggerInteraction.Ignore))
                    Note($"race lane blocked at x={x:F0}: {HierPath(h.collider.transform, 4)} [{h.collider.GetType().Name}] b={h.collider.bounds.min:F1}..{h.collider.bounds.max:F1} rend={(h.collider.GetComponentInChildren<Renderer>() != null)}");
                if (Physics.Raycast(new Vector3(x, 3f, 131f), Vector3.down, out RaycastHit d, 6f, ~0, QueryTriggerInteraction.Ignore))
                    if (d.point.y > 0.25f) Note($"race lane ground x={x:F0}: {HierPath(d.collider.transform, 3)} y={d.point.y:F2}");
            }
        }
    }
}
#endif
