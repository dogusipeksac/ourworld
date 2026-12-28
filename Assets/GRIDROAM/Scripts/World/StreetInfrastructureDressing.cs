using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Dresses urban streets, avenue intersections, and sidewalks with flush cast-iron municipal
    /// manhole covers, curb-side storm drains, utility-cut asphalt repair patches, and accessible
    /// tactile blister sidewalk ramps using single-material SRP-batched WorldKit models.
    /// Zero colliders are added so vehicle WheelColliders and pedestrian capsules stay 100% smooth.
    /// </summary>
    public sealed class StreetInfrastructureDressing : MonoBehaviour
    {
        public static StreetInfrastructureDressing Instance { get; private set; }

        private Transform _downtownGroup;
        private Transform _westShoreGroup;
        private float _cullTimer;

        private static readonly Vector3 DowntownCenter = new Vector3(0f, 0f, 18f);
        private static readonly Vector3 WestShoreCenter = new Vector3(-795f, 0f, 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_StreetInfrastructureDressing");
            go.AddComponent<StreetInfrastructureDressing>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildUrbanRoadDetails();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            _cullTimer -= Time.unscaledDeltaTime;
            if (_cullTimer > 0f) return;
            _cullTimer = 0.75f;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (_downtownGroup != null)
            {
                bool show = SoftCull.Show(_downtownGroup.gameObject, DowntownCenter, mode.ViewDistanceSq(DowntownCenter), 165f);
                if (_downtownGroup.gameObject.activeSelf != show) _downtownGroup.gameObject.SetActive(show);
            }
            if (_westShoreGroup != null)
            {
                bool show = SoftCull.Show(_westShoreGroup.gameObject, WestShoreCenter, mode.ViewDistanceSq(WestShoreCenter), 210f);
                if (_westShoreGroup.gameObject.activeSelf != show) _westShoreGroup.gameObject.SetActive(show);
            }
        }

        private void BuildUrbanRoadDetails()
        {
            _downtownGroup = new GameObject("Downtown_RoadDetails").transform;
            _downtownGroup.SetParent(transform, false);

            // 1. Selman Sokağı & Main Avenue Intersections: flush manholes, curb storm drains, asphalt patches & tactile ramps
            const float roadY = 0.056f;
            float[] selmanX = { -36f, -18f, -2f, 16f, 34f, 54f };
            for (int i = 0; i < selmanX.Length; i++)
            {
                float x = selmanX[i];
                WorldKit.Place("Road_ManholeCover", _downtownGroup, new Vector3(x, roadY, (i % 2 == 0) ? 1.15f : -1.05f), i * 37f, shadows: false);
                WorldKit.Place("Road_StormDrain", _downtownGroup, new Vector3(x + 4.5f, roadY - 0.004f,  3.65f),   0f, shadows: false);
                WorldKit.Place("Road_StormDrain", _downtownGroup, new Vector3(x - 4.5f, roadY - 0.004f, -3.65f), 180f, shadows: false);
                if (i % 2 == 1)
                {
                    WorldKit.Place("Road_AsphaltPatch", _downtownGroup, new Vector3(x + 2.2f, roadY - 0.003f, (i % 4 == 1) ? -1.4f : 1.5f), (i * 19f) % 180f, shadows: false);
                }
            }

            // Clock Square, Mall Forecourt, Dealership & Auto-Service avenue nodes
            Vector3[] avenueNodes =
            {
                new Vector3(0f, roadY, 44f),
                new Vector3(0f, roadY, 72f),
                new Vector3(-76f, roadY, 0f),
                new Vector3(-115f, roadY, 54f),
                new Vector3(-115f, roadY, -12f),
                new Vector3(92f, roadY, 0f),
                new Vector3(128f, roadY, 18f)
            };
            for (int i = 0; i < avenueNodes.Length; i++)
            {
                Vector3 p = avenueNodes[i];
                WorldKit.Place("Road_ManholeCover", _downtownGroup, p + new Vector3(1.2f, 0f, 0.8f), i * 53f, shadows: false);
                WorldKit.Place("Road_StormDrain", _downtownGroup, p + new Vector3(4.2f, -0.004f, 3.8f), 0f, shadows: false);
                WorldKit.Place("Road_AsphaltPatch", _downtownGroup, p + new Vector3(-2.4f, -0.003f, -1.3f), i * 90f, shadows: false);
            }

            // 2. West Shore European & Asian Coastal Boulevards
            _westShoreGroup = new GameObject("WestShore_RoadDetails").transform;
            _westShoreGroup.SetParent(transform, false);
            float[] coastZ = { -180f, -110f, -35f, 35f, 100f, 185f };
            for (int i = 0; i < coastZ.Length; i++)
            {
                float z = coastZ[i];
                WorldKit.Place("Road_ManholeCover", _westShoreGroup, new Vector3(-530f, 0.034f, z), i * 41f, shadows: false);
                WorldKit.Place("Road_StormDrain", _westShoreGroup, new Vector3(-524.6f, 0.032f, z + 6f), 90f, shadows: false);
                WorldKit.Place("Road_ManholeCover", _westShoreGroup, new Vector3(-785f, 0.034f, z), i * 29f, shadows: false);
                WorldKit.Place("Road_StormDrain", _westShoreGroup, new Vector3(-779.6f, 0.032f, z - 6f), 90f, shadows: false);
                if (i % 2 == 0)
                {
                    WorldKit.Place("Road_TactileRamp", _westShoreGroup, new Vector3(-790.4f, 0.042f, z + 2f), 90f, shadows: false);
                }
            }
        }
    }
}
