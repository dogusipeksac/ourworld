using System.Collections;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// The scene still holds the first street lamps and pylons (chrome shaft, striped lattice). Their objects, colliders and
    /// night lights stay; only the picture is replaced by the WorldKit model with the same light and wire points.
    /// </summary>
    public sealed class LegacyModelSwap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => new GameObject("LegacyModelSwap").AddComponent<LegacyModelSwap>();

        // The power line of Selman Sokağı was put up down the middle of the street: cars met a pylon at both ends.
        private static readonly Vector3 WestPylon = new Vector3(-118f, 0f, 8.6f), EastPylon = new Vector3(112f, 0f, -9f);
        private const float OldWestX = -118f, OldEastX = 122f;

        private static Vector3 BesideStreet(Vector3 p)
        {
            Vector3 at = Vector3.LerpUnclamped(WestPylon, EastPylon, (p.x - OldWestX) / (OldEastX - OldWestX));
            return new Vector3(at.x, p.y, p.z + at.z);
        }

        private static void MovePowerLine()
        {
            GameObject line = GameObject.Find("Selman_UtilityPoles_And_HighVoltagePylon");
            if (line == null) return;
            foreach (Transform t in line.transform)
            {
                if (t.name.EndsWith("HighVoltagePylon")) t.position = BesideStreet(t.position);
                else if (t.name.StartsWith("HVLine_"))
                {
                    Vector3 half = t.up * t.localScale.y, a = BesideStreet(t.position - half), b = BesideStreet(t.position + half);
                    t.position = (a + b) * .5f;
                    t.up = (b - a).normalized;
                    t.localScale = new Vector3(t.localScale.x, (b - a).magnitude * .5f, t.localScale.z);
                }
            }
        }

        /// <summary>Blocks of the scene that stood with a corner, or all of it, on a street.</summary>
        private static readonly (string name, float x, float z)[] OffTheRoad =
        {
            ("Havadis_NorthBlock_3", 20.2f, 0f),
            ("Eyyubi_EastApt_1", 4.1f, 0f), ("Eyyubi_EastApt_6", 3.7f, 0f), ("Eyyubi_EastApt_7", 4.1f, -5f),
            ("Kadife_SouthBlock_1", 0f, 1.6f),
        };

        private static void MoveBlocksOffTheRoad()
        {
            foreach (var m in OffTheRoad)
            {
                GameObject block = GameObject.Find(m.name);
                if (block != null) block.transform.position += new Vector3(m.x, 0f, m.z);
            }
            Physics.SyncTransforms();
        }

        private IEnumerator Start()
        {
            MovePowerLine();
            MoveBlocksOffTheRoad();
            foreach (MeshFilter f in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                if (f.sharedMesh == null) continue;
                string n = f.sharedMesh.name;
                if (n == "Lamp_Shaft") SwapLamp(f.transform);
                else if (n == "Sultanbeyli_HighVoltagePylon") SwapPylon(f.transform);
                else if (n.StartsWith("GardenHedge")) SwapHedge(f.transform);
                else if (f.name.StartsWith("fire_hydrant")) OneHydrant(f);
            }
            yield return null;
            Destroy(gameObject);
        }

        private static void SwapLamp(Transform shaft)
        {
            Transform root = shaft.parent;
            if (root == null) return;
            Transform lens = root.Find("Lamp_HeadLens");
            if (lens == null) return;
            Vector3 foot = shaft.GetComponent<MeshRenderer>().bounds.center, head = lens.GetComponent<MeshRenderer>().bounds.center;
            Vector3 arm = Vector3.ProjectOnPlane(head - foot, Vector3.up);
            if (arm.sqrMagnitude < .01f) return;
            Show("Street_AvenueLamp", root, new Vector3(foot.x, head.y - 6.07f, foot.z), Quaternion.LookRotation(arm));
        }

        /// <summary>The hydrant model holds a new and a rusty one side by side: one is enough, and the collision belongs to it.</summary>
        private static void OneHydrant(MeshFilter f)
        {
            if (f.name.Contains("_LOD")) return; // already replaced by centered single WorldKit fire_hydrant_1k
            if (f.name.EndsWith("_aged")) { f.gameObject.SetActive(false); return; }
            if (f.name != "fire_hydrant") return;
            BoxCollider box = f.GetComponentInParent<BoxCollider>();
            if (box == null) return;
            Vector3 c = box.transform.InverseTransformPoint(f.GetComponent<MeshRenderer>().bounds.center);
            box.center = new Vector3(c.x, box.center.y, c.z);
        }

        private static void SwapPylon(Transform old)
        {
            Bounds b = old.GetComponent<MeshRenderer>().bounds;
            Vector3 arm = Vector3.ProjectOnPlane(old.TransformDirection(Vector3.right), Vector3.up);
            // One solid block 5.8 m wide stood around it, an invisible wall between the legs: the measured legs block now.
            foreach (BoxCollider block in old.GetComponentsInParent<BoxCollider>(true))
                if (!block.isTrigger && block.size.y > 15f) { block.enabled = false; Destroy(block); }
            GameObject kit = Show("Street_Pylon", old, new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.LookRotation(Vector3.Cross(arm, Vector3.up)));
            if (kit != null) WorldKit.AddShapeColliders(kit, "Street_Pylon");
        }

        /// <summary>A clipped row of leafy shrubs in place of the green box; the box keeps the collision.</summary>
        private static void SwapHedge(Transform old)
        {
            MeshRenderer box = old.GetComponent<MeshRenderer>();
            Bounds b = box.bounds;
            bool alongX = b.size.x > b.size.z;
            float length = Mathf.Max(b.size.x, b.size.z), thick = Mathf.Min(b.size.x, b.size.z);
            int n = Mathf.Max(2, Mathf.RoundToInt(length / .62f));
            Transform row = new GameObject("HedgeRow").transform;
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f) / n - .5f;
                Vector3 at = new Vector3(b.center.x + (alongX ? t * length : 0f), b.min.y, b.center.z + (alongX ? 0f : t * length));
                GameObject shrub = RealisticTreeUpgrader.MakeShrub("HedgeShrub", false, row, at, Quaternion.Euler(0f, i * 137f, 0f), Vector3.one);
                if (shrub == null) { Destroy(row.gameObject); return; }
                Renderer[] looks = shrub.GetComponentsInChildren<Renderer>(true);
                Vector3 size = looks[0].bounds.size;
                shrub.transform.rotation = Quaternion.Euler(0f, (i % 2) * 180f, 0f);
                shrub.transform.localScale = new Vector3((alongX ? length / n * 1.35f : thick * 1.3f) / size.x, b.size.y * 1.05f / size.y, (alongX ? thick * 1.3f : length / n * 1.35f) / size.z);
            }
            row.SetParent(old.parent, true);
            box.enabled = false;
        }

        private static GameObject Show(string model, Transform root, Vector3 at, Quaternion facing)
        {
            MeshRenderer[] old = root.GetComponentsInChildren<MeshRenderer>(true);
            GameObject kit = WorldKit.Place(model, null, at, facing);
            if (kit == null) return null;
            foreach (MeshRenderer r in old)
                if (r.name.StartsWith("Lamp_") || r.transform == root) r.enabled = false;
            LODGroup group = root.GetComponent<LODGroup>(); // it would switch the old renderers back on
            if (group != null) group.enabled = false;
            kit.transform.SetParent(root, true);
            return kit;
        }
    }
}
