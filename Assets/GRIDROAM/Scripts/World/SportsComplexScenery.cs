using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Architectural dressing for the Hamidiye Sports Complex (Halı Saha Football Stadium,
    /// Streetball Basketball Court, and Hamidiye Olympic Swimming Pool) using multi-LOD,
    /// ray-cast AO WorldKit models (WK_Shared SRP-batched single material + shape colliders).
    /// </summary>
    public sealed class SportsComplexScenery : MonoBehaviour
    {
        public static SportsComplexScenery Instance { get; private set; }

        private static readonly Vector3 ComplexCenter = new Vector3(14f, 0f, -35f);
        private GameObject _root;
        private float _cullTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_SportsComplexScenery");
            go.AddComponent<SportsComplexScenery>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildAll();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            _cullTimer -= Time.unscaledDeltaTime;
            if (_cullTimer > 0f) return;
            _cullTimer = 0.6f;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || _root == null) return;
            bool show = SoftCull.Show(_root, ComplexCenter, mode.ViewDistanceSq(ComplexCenter), 125f);
            if (_root.activeSelf != show) _root.SetActive(show);
        }

        private void BuildAll()
        {
            _root = new GameObject("SportsComplex_WorldKitScenery");
            _root.transform.SetParent(transform, false);
            Transform t = _root.transform;

            // 1. HALI SAHA FOOTBALL STADIUM (-14, 0, -29)
            (Vector3 pos, float yaw)[] fbMasts =
            {
                (new Vector3(-26.5f, 0f, -45.2f),   45f),
                (new Vector3(  0.2f, 0f, -47.6f),  -45f),
                (new Vector3(-25.2f, 0f, -18.2f),  135f),
                (new Vector3( -2.6f, 0f, -18.4f), -135f)
            };
            for (int i = 0; i < fbMasts.Length; i++)
            {
                PlaceSolid("Race_Flood", t, fbMasts[i].pos, fbMasts[i].yaw, new Vector3(0.72f, 0.62f, 0.72f));
            }

            // 3-Tier Spectator Bleacher & Red/Blue Pro Team Dugouts on West sideline (facing East = yaw 90)
            PlaceSolid("Sport_Bleacher3Tier", t, new Vector3(-28.6f, 0.03f, -29.0f), 90f, new Vector3(1.15f, 1f, 1f));
            PlaceSolid("Sport_TeamDugout", t, new Vector3(-27.3f, 0.03f, -38.5f), 90f, Vector3.one, WorldKit.Accent(0)); // Crimson Home
            PlaceSolid("Sport_TeamDugout", t, new Vector3(-27.3f, 0.03f, -19.5f), 90f, Vector3.one, WorldKit.Accent(1)); // Navy Away

            // 2. STREETBALL BASKETBALL COURT (41, 0, -33.2)
            PlaceSolid("Race_Flood", t, new Vector3(31.0f, 0f, -42.2f), 45f, new Vector3(0.68f, 0.56f, 0.68f));
            PlaceSolid("Race_Flood", t, new Vector3(50.5f, 0f, -23.0f), -135f, new Vector3(0.68f, 0.56f, 0.68f));
            PlaceSolid("Sport_Bleacher3Tier", t, new Vector3(51.2f, 0.03f, -31.2f), -90f, new Vector3(0.76f, 1f, 1f));
            PlaceSolid("Sport_BallRack", t, new Vector3(49.2f, 0.03f, -25.4f), -90f, Vector3.one);

            // 3. HAMİDİYE OLYMPIC SWIMMING POOL DECK (16, 0, -40)
            PlaceSolid("Beach_Tower", t, new Vector3(24.6f, 0.03f, -50.6f), 0f, new Vector3(0.82f, 0.82f, 0.82f));
            for (int i = 0; i < 6; i++)
            {
                float lx = 7.2f + i * 3.05f;
                PlaceSolid("Beach_Lounger", t, new Vector3(lx, 0.05f, -49.0f), 0f, Vector3.one, WorldKit.Accent(5));
                if (i % 2 == 0)
                {
                    PlaceSolid("Prop_Parasol", t, new Vector3(lx + 1.52f, 0.05f, -50.35f), i * 30f, Vector3.one, WorldKit.Accent(5));
                }
            }
            PlaceSolid("Park_FlowerBed", t, new Vector3( 4.8f, 0.03f, -49.5f), 0f, new Vector3(0.65f, 1f, 1f));
            PlaceSolid("Park_FlowerBed", t, new Vector3(28.4f, 0.03f, -50.6f), 0f, new Vector3(0.65f, 1f, 1f));
        }

        private static void PlaceSolid(string model, Transform parent, Vector3 pos, float yaw, Vector3 scale, uint tint = 0u)
        {
            GameObject go = WorldKit.Place(model, parent, pos, Quaternion.Euler(0f, yaw, 0f), scale, tint);
            if (go != null) WorldKit.AddShapeColliders(go, model);
        }
    }
}
