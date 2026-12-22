using System.Collections.Generic;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.IslandRules
{
    // Both directions share one signal phase. Five combined meshes, no extra lights.
    // Includes zero-GC pedestrian/player/animal occupancy probing for StreetRules.ApproachSpeed.
    public sealed class SelmanCrossing : MonoBehaviour
    {
        public static SelmanCrossing Instance { get; private set; }
        public TrafficLightCycler Signal { get; private set; }
        public bool IsOccupied { get; private set; }
        public bool IsBuilt => _built;

        private readonly List<Mesh> meshes = new List<Mesh>(5);
        private readonly List<CombineInstance> parts = new List<CombineInstance>(16);
        private readonly Collider[] _probeHits = new Collider[24];
        private bool _built;
        private float _nextProbeTime;
        private float _releaseUntil;
        private bool _forceOccupiedForTest;

        private static readonly Vector3 ProbeHalfExtents = new Vector3(2.45f, 1.25f, 3.85f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void SetTestOccupancyOverride(bool? forced)
        {
            _forceOccupiedForTest = forced.HasValue && forced.Value;
            if (!forced.HasValue)
            {
                _nextProbeTime = 0f;
                _releaseUntil = 0f;
            }
            else
            {
                IsOccupied = _forceOccupiedForTest;
            }
        }

        public bool OwnsStopLine(TrafficStopLine line)
        {
            return line != null && Signal != null && line.trafficLight == Signal;
        }

        public bool SampleOccupied()
        {
            if (_forceOccupiedForTest)
            {
                IsOccupied = true;
                return true;
            }

            float now = Time.time;
            if (now >= _nextProbeTime)
            {
                _nextProbeTime = now + 0.08f;
                Vector3 center = transform.position + Vector3.up * 1.15f;
                int count = Physics.OverlapBoxNonAlloc(
                    center,
                    ProbeHalfExtents,
                    _probeHits,
                    transform.rotation,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);

                bool foundPed = false;
                for (int i = 0; i < count; i++)
                {
                    Collider col = _probeHits[i];
                    if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                    Transform t = col.transform;
                    if (t.IsChildOf(transform)) continue;

                    // Only real pedestrians, player, cyclists, or animals occupy the zebra crossing.
                    // Roads, poles, static buildings, and vehicles are explicitly excluded.
                    if (t.GetComponentInParent<PlayerFootController>() != null ||
                        t.GetComponentInParent<BicycleController>() != null ||
                        t.GetComponentInParent<TownPedestrian>() != null ||
                        t.GetComponentInParent<LivingNpcColliderBridge>() != null ||
                        t.GetComponentInParent<StreetCatController>() != null ||
                        t.GetComponentInParent<OurWorld.Agro.AgroAnimalActor>() != null)
                    {
                        // Ignore player when seated inside a vehicle
                        if (PlayerModeController.Instance != null && PlayerModeController.Instance.IsDriving &&
                            t.GetComponentInParent<PlayerFootController>() != null)
                        {
                            continue;
                        }
                        foundPed = true;
                        break;
                    }
                }

                if (foundPed)
                {
                    _releaseUntil = now + 0.35f;
                }
                IsOccupied = now < _releaseUntil;
            }
            return IsOccupied;
        }

        private void Part(Mesh mesh, Vector3 centre, Vector3 size)
        {
            parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(centre, Quaternion.identity, size) });
        }

        private Renderer Finish(string label, Material mat)
        {
            var mesh = new Mesh { name = label };
            mesh.CombineMeshes(parts.ToArray());
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
            parts.Clear();
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        public void Build(List<TrafficStopLine> lines, Material paint, Material metal, Material lens)
        {
            if (_built) return;
            _built = true;

            transform.position = new Vector3(38.75f, 0.024f, 0f);
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            box.SetActive(false);
            lamp.SetActive(false);
            Mesh cube = box.GetComponent<MeshFilter>().sharedMesh;
            Mesh sphere = lamp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(box);
            Destroy(lamp);

            for (int i = -5; i <= 5; i++)
                Part(cube, new Vector3(0f, 0.009f, i * 0.66f), new Vector3(2.7f, 0.006f, 0.34f));
            for (int side = -1; side <= 1; side += 2)
                Part(cube, new Vector3(side * 2.7f, 0.009f, side * 1.88f), new Vector3(0.3f, 0.006f, 3.4f));
            Finish("Selman zebra", paint);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 origin = new Vector3(side * 1.8f, 0f, side * 4.05f);
                Part(cube, origin + Vector3.up * 1.65f, new Vector3(0.095f, 3.3f, 0.095f));
                Part(cube, origin + Vector3.up * 0.24f, new Vector3(0.17f, 0.48f, 0.17f));
                Part(cube, origin + Vector3.up * 3.25f, new Vector3(0.28f, 1.06f, 0.39f));
                for (int i = -1; i <= 1; i++)
                    Part(cube, origin + new Vector3(side * 0.2f, 3.4f + i * 0.32f, 0f), new Vector3(0.18f, 0.03f, 0.35f));

                // Individual thin pole collider so only the metal post blocks — never a giant combined BoxCollider across the crosswalk.
                var postColGo = new GameObject(side < 0 ? "SignalPost_Collider_S" : "SignalPost_Collider_N");
                postColGo.transform.SetParent(transform, false);
                postColGo.transform.localPosition = origin + Vector3.up * 1.65f;
                var cap = postColGo.AddComponent<CapsuleCollider>();
                cap.radius = 0.14f;
                cap.height = 3.3f;
                cap.direction = 1;
            }
            Finish("Signal posts", metal);

            Renderer Pair(string label, float height)
            {
                for (int side = -1; side <= 1; side += 2)
                    Part(sphere, new Vector3(side * 1.95f, height, side * 4.05f), new Vector3(0.10f, 0.245f, 0.245f));
                return Finish(label, lens);
            }
            Signal = gameObject.AddComponent<TrafficLightCycler>();
            Signal.Configure(Pair("Red", 3.57f), Pair("Amber", 3.25f), Pair("Green", 2.93f));
            for (int side = -1; side <= 1; side += 2)
                lines.Add(new TrafficStopLine
                {
                    stopPosition = transform.position + new Vector3(side * 2.7f, 0f, side * 1.2f),
                    approachDirection = Vector3.left * side,
                    trafficLight = Signal
                });
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            for (int i = 0; i < meshes.Count; i++) Destroy(meshes[i]);
        }
    }
}
