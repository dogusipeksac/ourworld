using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Eliminates idle Canvas overhead from the ~93 baked World-Space SignText Canvases in the scene
    /// without changing visuals or draw distance:
    /// - Strips unused GraphicRaycaster components from non-interactive SignText world signs.
    /// - Disables world-space SignText Canvases strictly outside the active camera frustum, running in
    ///   LateUpdate (before PlayerUpdateCanvases) and expanding the frustum margin dynamically with camera
    ///   angular velocity so rapid turns (e.g. 90 deg/s) never pop signs in late.
    /// - Provides SetPanelActive so toggled UI panels always enable Canvas/GraphicRaycaster BEFORE
    ///   activating child panels (ensuring immediate first-open GraphicRegistry registration & raycasting).
    /// </summary>
    public sealed class UiCanvasOptimizer : MonoBehaviour
    {
        public static UiCanvasOptimizer Instance { get; private set; }

        private const float PollIntervalSec = 0.25f;
        private const float FrustumPadMeters = 6f;
        private const float ReevalAngleDeg = 2.5f;
        private const float ReevalMoveSq = 9f; // 3 m
        private const float MaxLookAheadDeg = 40f;
        private const float AngularSpeedDecayRate = 6f;

        private struct SignCanvasEntry
        {
            public Canvas Canvas;
            public Transform Transform;
            public Vector3 BoundsExtents;
        }

        private readonly List<SignCanvasEntry> _signCanvases = new List<SignCanvasEntry>(128);
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private static readonly Vector3[] WorldCornerBuf = new Vector3[4];
        private Camera _cachedCam;
        private Vector3 _lastEvalPos;
        private Quaternion _lastEvalRot = Quaternion.identity;
        private Quaternion _prevFrameRot = Quaternion.identity;
        private float _smoothedAngularSpeedDeg;
        private float _lastEvalAngularSpeedDeg;
        private bool _hasLastCamPose;
        private float _timer;
        private bool _ready;
        private Coroutine _collectRoutine;

        /// <summary>
        /// Safely toggles a panel under a Canvas that is disabled while closed.
        /// Always enables Canvas and GraphicRaycaster BEFORE activating panelRoot so uGUI's
        /// Graphic.OnEnable sees Canvas.isActiveAndEnabled == true and registers every Button/Graphic
        /// in GraphicRegistry on the very first open.
        /// </summary>
        public static void SetPanelActive(
            Canvas canvas,
            GraphicRaycaster raycaster,
            GameObject panelRoot,
            bool active,
            bool keepCanvasEnabledWhenHidden = false)
        {
            if (active)
            {
                if (canvas != null && !canvas.enabled) canvas.enabled = true;
                if (raycaster != null && !raycaster.enabled) raycaster.enabled = true;
                if (panelRoot != null && !panelRoot.activeSelf) panelRoot.SetActive(true);
            }
            else
            {
                if (panelRoot != null && panelRoot.activeSelf) panelRoot.SetActive(false);
                if (!keepCanvasEnabledWhenHidden)
                {
                    if (canvas != null && canvas.enabled) canvas.enabled = false;
                    if (raycaster != null && raycaster.enabled) raycaster.enabled = false;
                }
            }
        }

        /// <summary>
        /// Computes extra frustum AABB padding (in meters) for a sign at distanceMeters given the camera's
        /// angular speed in deg/s, ensuring signs well ahead of a 90+ deg/s sweep are enabled before entering view.
        /// </summary>
        public static float ComputeAngularPadMeters(float distanceMeters, float angularSpeedDegPerSec)
        {
            if (distanceMeters <= 0f || angularSpeedDegPerSec <= 1f) return 0f;
            float lookAheadDeg = Mathf.Clamp(angularSpeedDegPerSec * PollIntervalSec + 2f, 0f, MaxLookAheadDeg);
            return distanceMeters * Mathf.Tan(lookAheadDeg * Mathf.Deg2Rad);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_UiCanvasOptimizer");
            DontDestroyOnLoad(go);
            go.AddComponent<UiCanvasOptimizer>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            ScheduleCollectWorldSigns();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ScheduleCollectWorldSigns();
        }

        private void ScheduleCollectWorldSigns()
        {
            _ready = false;
            _cachedCam = null;
            _hasLastCamPose = false;
            _signCanvases.Clear();
            if (_collectRoutine != null) StopCoroutine(_collectRoutine);
            _collectRoutine = StartCoroutine(CollectAfterSceneLoad());
        }

        private IEnumerator CollectAfterSceneLoad()
        {
            // Wait 1.2s so KuzeyyakaStreetNetworkBuilder's sign text pass finishes first.
            yield return new WaitForSeconds(1.2f);
            CollectWorldSignCanvases();
            _ready = true;
            _collectRoutine = null;
            UpdateSignCanvasCulling(force: true);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private void CollectWorldSignCanvases()
        {
            _signCanvases.Clear();
            Canvas[] all = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Canvas c = all[i];
                if (c == null || c.renderMode != RenderMode.WorldSpace) continue;
                string nm = c.gameObject.name;
                if (!nm.StartsWith("SignText", StringComparison.OrdinalIgnoreCase)) continue;

                // World-space shop/street signs are purely visual; strip/disable GraphicRaycaster if present.
                if (c.TryGetComponent(out GraphicRaycaster gr))
                {
                    gr.enabled = false;
                }

                Vector3 ext = new Vector3(FrustumPadMeters, FrustumPadMeters, FrustumPadMeters);
                if (c.TryGetComponent(out RectTransform rt))
                {
                    rt.GetWorldCorners(WorldCornerBuf);
                    Vector3 pos = rt.position;
                    float maxDx = 0f, maxDy = 0f, maxDz = 0f;
                    for (int ci = 0; ci < 4; ci++)
                    {
                        Vector3 d = WorldCornerBuf[ci] - pos;
                        float ax = Mathf.Abs(d.x);
                        float ay = Mathf.Abs(d.y);
                        float az = Mathf.Abs(d.z);
                        if (ax > maxDx) maxDx = ax;
                        if (ay > maxDy) maxDy = ay;
                        if (az > maxDz) maxDz = az;
                    }
                    ext = new Vector3(
                        maxDx + FrustumPadMeters,
                        maxDy + FrustumPadMeters,
                        maxDz + FrustumPadMeters);
                }

                _signCanvases.Add(new SignCanvasEntry
                {
                    Canvas = c,
                    Transform = c.transform,
                    BoundsExtents = ext
                });
            }
        }

        private void LateUpdate()
        {
            if (!_ready || _signCanvases.Count == 0) return;

            if (_cachedCam == null || !_cachedCam.isActiveAndEnabled)
            {
                _cachedCam = Camera.main;
                _hasLastCamPose = false;
            }
            if (_cachedCam == null) return;

            Transform camTr = _cachedCam.transform;
            Vector3 camPos = camTr.position;
            Quaternion camRot = camTr.rotation;
            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);

            if (_hasLastCamPose)
            {
                float frameAngleDeg = Quaternion.Angle(_prevFrameRot, camRot);
                float instAngSpeed = frameAngleDeg / dt;
                _smoothedAngularSpeedDeg = Mathf.Max(instAngSpeed, _smoothedAngularSpeedDeg * Mathf.Exp(-AngularSpeedDecayRate * dt));
            }
            else
            {
                _smoothedAngularSpeedDeg = 0f;
            }
            _prevFrameRot = camRot;

            _timer -= dt;
            bool needEval = !_hasLastCamPose || _timer <= 0f;
            if (!needEval)
            {
                float angleSinceEval = Quaternion.Angle(_lastEvalRot, camRot);
                float moveSqSinceEval = (camPos - _lastEvalPos).sqrMagnitude;
                bool angSpeedJumped = _smoothedAngularSpeedDeg - _lastEvalAngularSpeedDeg >= 20f;
                if (angleSinceEval >= ReevalAngleDeg || moveSqSinceEval >= ReevalMoveSq || angSpeedJumped)
                {
                    needEval = true;
                }
            }

            if (!needEval) return;

            _timer = PollIntervalSec;
            _lastEvalPos = camPos;
            _lastEvalRot = camRot;
            _lastEvalAngularSpeedDeg = _smoothedAngularSpeedDeg;
            _hasLastCamPose = true;
            UpdateSignCanvasCulling(force: false);
        }

        private void UpdateSignCanvasCulling(bool force)
        {
            if (_cachedCam == null || !_cachedCam.isActiveAndEnabled)
            {
                _cachedCam = Camera.main;
            }
            if (_cachedCam == null) return;

            GeometryUtility.CalculateFrustumPlanes(_cachedCam, _frustumPlanes);
            Vector3 camPos = _cachedCam.transform.position;
            float farSq = _cachedCam.farClipPlane * _cachedCam.farClipPlane;
            float angSpeed = _smoothedAngularSpeedDeg;
            float tanLookAhead = angSpeed > 1f
                ? Mathf.Tan(Mathf.Clamp(angSpeed * PollIntervalSec + 2f, 0f, MaxLookAheadDeg) * Mathf.Deg2Rad)
                : 0f;

            for (int i = 0; i < _signCanvases.Count; i++)
            {
                SignCanvasEntry e = _signCanvases[i];
                if (e.Canvas == null || e.Transform == null) continue;
                if (!e.Canvas.gameObject.activeInHierarchy) continue;

                Vector3 pos = e.Transform.position;
                float distSq = (pos - camPos).sqrMagnitude;
                bool visible = false;
                if (distSq <= farSq)
                {
                    Vector3 ext = e.BoundsExtents;
                    if (tanLookAhead > 0f)
                    {
                        float extra = Mathf.Sqrt(distSq) * tanLookAhead;
                        ext.x += extra;
                        ext.y += extra;
                        ext.z += extra;
                    }
                    visible = GeometryUtility.TestPlanesAABB(_frustumPlanes, new Bounds(pos, ext * 2f));
                }
                if (force || e.Canvas.enabled != visible)
                {
                    e.Canvas.enabled = visible;
                }
            }
        }
    }
}
