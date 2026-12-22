using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Fishing
{
    /// <summary>One castable stretch of water: where the angler stands and how simulation space maps to the world.</summary>
    public sealed class FishingSpot
    {
        public LocationDef Loc;
        public Vector3 Stand;
        public float Yaw, SurfaceY, BedY, EdgeM;
        public bool Boat;
        public InteractableTrigger Trigger;

        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        public Vector3 Right => Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;

        /// <summary>Simulation (lateral, real depth, forward) to world. Real depth is squeezed into the visible basin.</summary>
        public Vector3 ToWorld(Vector3 p)
        {
            Vector3 w = Stand + Right * p.x + Forward * Mathf.Max(p.z, EdgeM);
            float bed = Loc.DepthAt(p.z);
            float visible = (SurfaceY - BedY) * Mathf.Clamp01(.3f + p.z / 10f);
            // Shallow fish keep their true depth near the surface; deep ones compress toward the bed.
            float y = p.y <= 0f ? p.y : Mathf.Min(p.y, Mathf.Lerp(Mathf.Min(p.y, visible), visible * (p.y / bed), .6f));
            w.y = SurfaceY - y;
            return w;
        }

        public Vector3 ToLocal(Vector3 w)
        {
            Vector3 d = w - Stand;
            return new Vector3(Vector3.Dot(d, Right), SurfaceY - w.y, Vector3.Dot(d, Forward));
        }
    }

    /// <summary>Places every fishing location in the world and keeps the nearest water alive.</summary>
    public sealed class FishingSpots : MonoBehaviour
    {
        public static FishingSpots Instance { get; private set; }
        public readonly List<FishingSpot> Spots = new List<FishingSpot>();

        public static readonly Vector3 LakePierTip = new Vector3(-182f, .44f, 0f);
        /// <summary>Upstream end and footbridge of Çamtepe Stream.</summary>
        private static readonly Vector3 StreamSource = new Vector3(163f, 0f, 291f), StreamBridge = new Vector3(205f, 0f, 291f);
        private const float StreamWater = .36f;

        private readonly List<Object> _owned = new List<Object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            var go = new GameObject("OurWorld_Fishing");
            go.AddComponent<FishingSpots>();
            go.AddComponent<FishingSession>();
            go.AddComponent<FishingSkiff>();
        }

        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            foreach (Object o in _owned) Destroy(o);
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            Spot("lake_pier", LakePierTip, 270f, .08f, -3.5f, 1.5f, "Sultanbeyli_FishingPierSpot", LakePierTip);
            WorldPlacementValidator.AuditBuilt("FishingPier", GameObject.Find("Sultanbeyli_FishingPierSpot").transform);
            BuildStream();
            // Lake bank, strait quay and marina are placed on ground other builders create during start-up.
            yield return null;
            yield return null;
            Physics.SyncTransforms();
            Spot("lake_reeds", new Vector3(-205f, 0f, 20.9f), 172f, .08f, -3.5f, 2.6f);
            BuildQuayStage(new Vector3(-573.7f, 0f, 60f));
            Spot("strait_quay", default, 270f, .08f, -2.3f, 1.5f, null, new Vector3(-574.5f, .86f, 60f));
            // The marina deck is switched off while nobody is near, so its height is given. Solid ground lies just under the cove.
            Spot("marina_cove", default, 270f, .07f, -.03f, 1.3f, null, new Vector3(-383.7f, .31f, -391f));
            float ocean = IslandDesertedOceanBuilder.OceanSurfaceY;
            Vector2 east = IslandDesertedOceanBuilder.CoastPointAtAngle(0f, 10f), north = IslandDesertedOceanBuilder.CoastPointAtAngle(Mathf.PI * .5f, 10f);
            Spot("ocean_pier_east", new Vector3(east.x + 13.1f, 0f, east.y), 90f, ocean, -3.15f, 1.5f);
            Spot("ocean_pier_north", new Vector3(north.x, 0f, north.y + 13.1f), 0f, ocean, -3.15f, 1.5f);
            const float beachAngle = .3f;
            const float dry = -4.5f;   // the wash runs about three metres up the sand
            Vector2 b0 = IslandDesertedOceanBuilder.CoastPointAtAngle(beachAngle, dry);
            Vector2 b1 = IslandDesertedOceanBuilder.CoastPointAtAngle(beachAngle, 30f);
            Spot("beach_surf", new Vector3(b0.x, 0f, b0.y), Mathf.Atan2(b1.x - b0.x, b1.y - b0.y) * Mathf.Rad2Deg, ocean, -3.15f, 4f - dry);
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private FishingSpot Spot(string id, Vector3 pos, float yaw, float surface, float bed, float edge, string objectName = null, Vector3? exact = null)
        {
            var spot = new FishingSpot { Loc = FishingCatalog.Location(id), Yaw = yaw, SurfaceY = surface, BedY = bed, EdgeM = edge };
            spot.Stand = exact ?? OnGround(pos);
            Spots.Add(spot);
            var root = new GameObject(objectName ?? "FishingSpot_" + id);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(spot.Stand, Quaternion.Euler(0f, yaw, 0f));
            Transform tackle = FishingProps.Tackle(root.transform).transform;
            tackle.localPosition = new Vector3(1.05f, 0f, -.55f);
            tackle.localRotation = Quaternion.Euler(0f, -24f, 0f);
            spot.Trigger = root.AddComponent<InteractableTrigger>();
            spot.Trigger.Configure(InteractableKind.FishingPier, id == "lake_pier" ? "sultanbeyli_lake_fishing_pier" : "fishing_" + id, "ui.btn.talk", id == "lake_pier" ? 3.8f : 3f);
            SetPrompt(spot, false);
            return spot;
        }

        public static void SetPrompt(FishingSpot spot, bool rodWaiting)
        {
            if (spot.Trigger == null) return;
            if (rodWaiting) spot.Trigger.SetCustomPrompt("Oltanı Eline Al", "Pick Up Your Rod");
            else spot.Trigger.SetCustomPrompt("Balık Tut · " + spot.Loc.nameTr, "Go Fishing · " + spot.Loc.nameEn);
        }

        private static Vector3 OnGround(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 6f, p.z), Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            return p;
        }

        public FishingSpot Find(string id) => Spots.Find(s => s.Loc.id == id);

        public FishingSpot Nearest(Vector3 p, float within)
        {
            FishingSpot best = null;
            float d = within * within;
            foreach (FishingSpot s in Spots)
            {
                float k = (s.Stand - p).sqrMagnitude;
                if (k < d) { d = k; best = s; }
            }
            return best;
        }

        /// <summary>Small timber stage over the quay wall, with steps on the land side.</summary>
        private void BuildQuayStage(Vector3 c)
        {
            var wood = new SceneryMesh();
            Color plank = new Color(.6f, .46f, .31f), dark = new Color(.34f, .25f, .18f);
            for (int i = 0; i < 12; i++) wood.Box(c + new Vector3(0f, .82f, -1.76f + i * .32f), new Vector3(3.5f, .07f, .29f), plank * (.88f + (i * 7 % 5) * .05f));
            for (int i = 0; i < 3; i++) wood.Box(c + new Vector3(1.95f + i * .36f, .6f - i * .22f, 0f), new Vector3(.38f, .1f, 1.7f), plank * .92f);
            foreach (float z in new[] { -1.7f, 1.7f }) foreach (float x in new[] { -1.55f, 1.6f })
                wood.Box(c + new Vector3(x, .42f, z), new Vector3(.12f, .8f, .12f), dark);
            GameObject go = FishingProps.Make("QuayFishingStage", transform, wood);
            _owned.Add(go.GetComponent<MeshFilter>().sharedMesh);
            Collider(go, c + new Vector3(0f, .81f, 0f), new Vector3(3.5f, .1f, 3.84f));
            var ramp = new GameObject("Ramp");
            ramp.transform.SetParent(go.transform, false);
            ramp.transform.localPosition = c + new Vector3(2.35f, .37f, 0f);
            ramp.transform.localRotation = Quaternion.Euler(0f, 0f, -37f);
            Collider(ramp, Vector3.zero, new Vector3(1.5f, .08f, 1.7f));
        }

        // --- Çamtepe Stream ----------------------------------------------------------

        private void BuildStream()
        {
            var root = new GameObject("CamtepeStream");
            root.transform.SetParent(transform, false);
            var land = new SceneryMesh(); var water = new SceneryMesh(); var plants = new SceneryMesh(); var wood = new SceneryMesh();
            var rng = new System.Random(4411);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            const int n = 34;
            float x0 = StreamSource.x, x1 = StreamBridge.x + 5f;
            float Mid(float x) => StreamSource.z + Mathf.Sin((x - StreamBridge.x) * .16f) * 1.1f * Mathf.Clamp01((StreamBridge.x - 19f - x) / 9f);
            float Taper(float x) => Mathf.SmoothStep(.35f, 1f, Mathf.Clamp01((x - x0) / 5f));
            // Bank cross-section: distance from the middle, height, colour.
            var section = new[] { (6.6f, -.12f, new Color(.12f, .2f, .08f)), (4.9f, .46f, new Color(.17f, .28f, .1f)), (3.9f, .5f, new Color(.2f, .31f, .12f)), (3.1f, .3f, new Color(.34f, .29f, .19f)), (2.1f, .0f, new Color(.36f, .36f, .28f)), (0f, -.03f, new Color(.27f, .3f, .24f)) };
            int row = section.Length * 2 - 1;
            for (int i = 0; i <= n; i++)
            {
                float x = Mathf.Lerp(x0, x1, i / (float)n), z = Mid(x), t = Taper(x), end = i == 0 || i == n ? .25f : 1f;
                for (int k = 0; k < row; k++)
                {
                    bool left = k < section.Length;
                    var s = section[left ? k : row - 1 - k];
                    float h = s.Item2 > .2f ? Mathf.Max(-.06f, (s.Item2 + R(-.05f, .06f)) * end) : s.Item2;
                    land.Point(new Vector3(x, h, z + (left ? -1f : 1f) * s.Item1 * (k == 0 || k == row - 1 ? 1f : t)), s.Item3 * R(.9f, 1.08f));
                    if (i > 0 && k > 0) land.Quad((i - 1) * row + k - 1, (i - 1) * row + k, i * row + k, i * row + k - 1);
                }
                water.Point(new Vector3(x, StreamWater, z - 3.25f * t), Color.white, Vector2.right);
                water.Point(new Vector3(x, StreamWater, z), Color.white, new Vector2(.45f, 0));
                water.Point(new Vector3(x, StreamWater, z + 3.25f * t), Color.white, Vector2.right);
                if (i > 0) for (int k = 0; k < 2; k++) { int a = (i - 1) * 3 + k; water.Quad(a, a + 1, a + 4, a + 3); }
            }
            void Rock(Vector3 p, float r)
            {
                Color c = new Color(.5f, .52f, .52f) * R(.7f, 1.1f);
                int top = land.Point(p + Vector3.up * r * .75f, c);
                for (int k = 0; k <= 7; k++)
                {
                    float a = -k / 7f * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r * (k == 7 ? 1f : .8f + .2f * Mathf.Sin(k * 2.7f + p.x));
                    land.Point(p + d * .72f + Vector3.up * r * .42f, c * .9f);
                    land.Point(p + d - Vector3.up * .12f, c * .55f);
                    if (k == 0) continue;
                    int q = top + 1 + k * 2;
                    land.Tri(top, q - 2, q);
                    land.Quad(q - 2, q - 1, q + 1, q);
                }
            }
            for (int i = 0; i < 46; i++)
            {
                float x = R(x0 + 1f, x1 - 1f), s = R(0, 1) < .5f ? -1f : 1f;
                if (Mathf.Abs(x - StreamBridge.x) < 2.2f) continue;
                Rock(new Vector3(x, .2f, Mid(x) + s * R(2.7f, 3.5f) * Taper(x)), R(.16f, .5f));
            }
            // Spring: stacked boulders the water comes out of.
            for (int i = 0; i < 13; i++) Rock(new Vector3(x0 + R(-1.4f, .9f), R(.0f, .5f), StreamSource.z + R(-2.6f, 2.6f)), R(.5f, 1.05f));
            for (int i = 0; i < 9; i++) Rock(new Vector3(x1 + R(-.3f, .7f), R(-.05f, .2f), Mid(x1) + R(-2.8f, 2.8f)), R(.45f, .8f));
            for (int i = 0; i < 52; i++)
            {
                float x = R(x0 + 2f, x1 - 1f), s = R(0, 1) < .5f ? -1f : 1f;
                if (Mathf.Abs(x - StreamBridge.x) < 2.5f) continue;
                var p = new Vector3(x, .4f, Mid(x) + s * R(3.2f, 4.4f) * Taper(x));
                float h = R(.35f, 1.05f);
                for (int k = 0; k < 9; k++)
                {
                    float a = k * 2.4f;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var side = Vector3.Cross(d, Vector3.up) * R(.02f, .045f);
                    Vector3 root0 = p + d * R(.02f, .2f), tip = root0 + Vector3.up * h * R(.6f, 1.1f) + d * R(.08f, .32f);
                    Color c = Color.Lerp(new Color(.29f, .45f, .16f), new Color(.7f, .7f, .32f), R(0, 1));
                    foreach (int sg in new[] { -1, 1 }) plants.Tri(plants.Point(root0 + side * sg, c * .45f), plants.Point(root0 - side * sg, c * .45f), plants.Point(tip, c));
                }
            }
            // Footbridge: planks on two beams with a rail on the downstream side only, leaving the casting side open.
            Vector3 b = new Vector3(StreamBridge.x, 0f, Mid(StreamBridge.x));
            Color plank = new Color(.62f, .47f, .31f), dark = new Color(.36f, .26f, .18f);
            for (int i = 0; i < 27; i++) wood.Box(b + new Vector3(0, .74f, -3.9f + i * .3f), new Vector3(1.9f, .07f, .27f), plank * R(.86f, 1.08f));
            foreach (float x in new[] { -.7f, .7f }) wood.Box(b + new Vector3(x, .63f, 0), new Vector3(.14f, .16f, 8.1f), dark);
            for (int i = 0; i < 5; i++) wood.Box(b + new Vector3(.88f, 1.2f, -3.8f + i * 1.9f), new Vector3(.09f, .95f, .09f), dark);
            wood.Box(b + new Vector3(.88f, 1.66f, 0), new Vector3(.08f, .08f, 7.8f), plank);
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 3; i++) wood.Box(b + new Vector3(0, .56f - i * .2f, s * (4.2f + i * .34f)), new Vector3(1.8f, .1f, .36f), plank * .92f);

            Mesh ground = land.CopySurface(0, 0);
            _owned.Add(ground);
            var groundGo = new GameObject("StreamGround");
            groundGo.transform.SetParent(root.transform, false);
            groundGo.AddComponent<MeshCollider>().sharedMesh = ground;
            _owned.Add(Publish(root.transform, "StreamBanks", land));
            _owned.Add(Publish(root.transform, "StreamPlants", plants));
            _owned.Add(Publish(root.transform, "StreamBridge", wood));
            GameObject waterGo = FishingProps.Make("StreamWater", root.transform, water);
            _owned.Add(waterGo.GetComponent<MeshFilter>().sharedMesh);
            StartCoroutine(UseLakeWater(waterGo.GetComponent<MeshRenderer>()));

            var deck = new GameObject("StreamBridgeDeck");
            deck.transform.SetParent(root.transform, false);
            deck.transform.position = b;
            Collider(deck, new Vector3(0, .73f, 0), new Vector3(1.9f, .1f, 8.1f));
            Collider(deck, new Vector3(.88f, 1.25f, 0), new Vector3(.12f, 1f, 7.8f));
            foreach (float s in new[] { -1f, 1f })
            {
                var ramp = new GameObject("Ramp");
                ramp.transform.SetParent(deck.transform, false);
                ramp.transform.localPosition = new Vector3(0, .33f, s * 4.72f);
                ramp.transform.localRotation = Quaternion.Euler(s * 34f, 0, 0);
                Collider(ramp, Vector3.zero, new Vector3(1.9f, .08f, 1.5f));
            }
            Spot("stream", b, 270f, StreamWater, .0f, 1.5f, null, b + new Vector3(-.35f, .78f, 0f));
            // A few trees along the banks so the stream reads from a distance.
            string[] kinds = { "OW_PlaneTree", "OW_AydosPineTree", "OW_BushCluster" };
            for (int i = 0; i < 15; i++)
            {
                float x = Mathf.Lerp(x0 + 1f, x1 - 13f, i / 14f) + R(-1f, 1f), side = i % 2 == 0 ? -1f : 1f;
                string kind = kinds[i % 5 < 2 ? 2 : i % 5 == 2 ? 1 : 0];
                OurWorldModelLibrary.InstantiateModel(kind, root.transform, new Vector3(x, -.05f, Mid(x) + side * R(8f, 10.5f)), Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * R(.8f, 1.1f));
            }
            WorldPlacementValidator.AuditBuilt("CamtepeStream", root.transform);
        }

        private static void Collider(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center; c.size = size;
        }

        private static Mesh Publish(Transform parent, string name, SceneryMesh m) => FishingProps.Make(name, parent, m).GetComponent<MeshFilter>().sharedMesh;

        /// <summary>The lake builds its rippled surface material at start-up; share it.</summary>
        private IEnumerator UseLakeWater(MeshRenderer r)
        {
            r.enabled = false;
            for (int i = 0; i < 40; i++)
            {
                GameObject lake = GameObject.Find("LakeWater");
                if (lake != null && lake.TryGetComponent(out MeshRenderer src) && src.sharedMaterial != null) { r.sharedMaterial = src.sharedMaterial; r.enabled = true; yield break; }
                yield return new WaitForSeconds(.5f);
            }
            var m = new Material(Resources.Load<Shader>("LakeSurface")) { name = "StreamWater" };
            _owned.Add(m);
            r.sharedMaterial = m;
            r.enabled = true;
        }
    }
}
