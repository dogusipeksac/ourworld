using System;
using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Live 3D Auto Service Choreographer:
    /// Instead of instant menu-click edits, minimizes the panel so the player watches Deniz
    /// physically walk to the exact part of the car, animate working with both hands
    /// (wrenching, spraying paint/foam/water, crouching at wheels) with live 3D particles
    /// and a sleek dark-glass progress pill, then applies the visual change right in front of them!
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class AutoServiceLiveActionRunner : MonoBehaviour
    {
        public static AutoServiceLiveActionRunner Instance { get; private set; }
        public bool IsRunning => _activeRoutine != null;
        /// <summary>Bay outside the service complex whose surroundings the walking route should know.</summary>
        public Vector3? ExtraBay { get; set; }

        private Coroutine _activeRoutine;
        private GameObject _hudCanvas;
        private GameObject _hudPill;
        private Text _hudLabel;
        private Image _hudFill;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static AutoServiceLiveActionRunner EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_AutoServiceLiveAction");
            return go.AddComponent<AutoServiceLiveActionRunner>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildProgressHud();
        }

        private void OnDestroy()
        {
            if (_droplets) Destroy(_droplets);
            if (_bead) Destroy(_bead);
            if (Instance == this) Instance = null;
        }

        public void RunAction(
            Vector3 standWorldPos,
            Vector3 lookTargetPos,
            string labelText,
            Color fxColor,
            bool crouchForLowWork,
            float workDuration,
            int reopenTabAfter,
            Action onComplete,
            ServiceTool tool = ServiceTool.Ratchet,
            bool hood = false, bool torque = false)
        {
            if (IsRunning || !isActiveAndEnabled) return;
            _kind = tool;
            _timed = torque;
            Torque = .5f;
            _activeRoutine = StartCoroutine(Guard(ActionRoutine(
                standWorldPos, lookTargetPos, labelText, fxColor,
                crouchForLowWork, Mathf.Clamp(workDuration, 1.2f, 3.2f), reopenTabAfter, onComplete, hood)));
        }

        private IEnumerator Guard(IEnumerator work)
        {
            // Let StartCoroutine assign its handle before a path failure can release the lock.
            yield return null;
            try
            {
                while (work.MoveNext()) yield return work.Current;
            }
            finally
            {
                if (_activeRoutine != null) ReleaseWork();
            }
        }

        // Garage corners, post clearances and the open apron form a small visibility graph.
        // Evaluate only at action start, including the parked vehicles and the divider wall.
        private readonly Vector3[] nodes = new Vector3[48];
        private readonly int[] previous = new int[48];
        private readonly float[] cost = new float[48];
        private readonly bool[] visited = new bool[48];
        private readonly Vector3[] route = new Vector3[48];

        private static bool ClearLane(Vector3 from, Vector3 to, float radius)
        {
            Vector3 delta = to - from;
            if (delta.sqrMagnitude < .0025f) return true;
            return !Physics.CapsuleCast(from + Vector3.up * (.24f+radius), from + Vector3.up * 1.35f,
                radius, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private int Route(Vector3 from, Vector3 to, CharacterController controller)
        {
            from.y = to.y = 0;
            float radius = controller.radius + .04f;
            if (ClearLane(from,to,radius)) { route[0] = to; return 1; }
            nodes[0] = from;
            nodes[1] = to;
            int count = 2;
            for (int bay=0;bay<3;bay++)
            {
                Vector3 center = bay==0 ? KuzeyyakaAutoServiceComplex.Bay1Pos : bay==1 ? KuzeyyakaAutoServiceComplex.Bay2Pos : ExtraBay ?? OurWorld.Automotive.OwnCarBay.Position;
                for (int side=-1;side<=1;side+=2)
                {
                    float lane = side*1.72f;
                    nodes[count++] = center + new Vector3(lane,0,-7.6f);
                    nodes[count++] = center + new Vector3(lane,0,-2.82f);
                    nodes[count++] = center + new Vector3(lane,0,2.82f);
                    for (int end=-1;end<=1;end+=2)
                    {
                        nodes[count++] = center + new Vector3(lane,0,end*1.16f);
                        nodes[count++] = center + new Vector3(side*3.83f,0,end*1.16f);
                    }
                }
            }
            // The player sedan sits east of the lift entrance.
            nodes[count++] = KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(4.85f,0,-7.55f);
            nodes[count++] = KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(4.85f,0,-1.64f);
            for (int i=0;i<count;i++)
            {
                visited[i] = false;
                cost[i] = float.PositiveInfinity;
            }
            cost[0] = 0;
            while (true)
            {
                int next = -1;
                float best = float.PositiveInfinity;
                for (int i=0;i<count;i++)
                {
                    if (visited[i]) continue;
                    float estimate = cost[i]+Vector3.Distance(nodes[i],to);
                    if (estimate < best) { next=i; best=estimate; }
                }
                if (next<0) return 0;
                if (next==1) break;
                visited[next] = true;
                for (int i=1;i<count;i++)
                {
                    if (visited[i]) continue;
                    float distance = cost[next]+Vector3.Distance(nodes[next],nodes[i]);
                    if (distance>=cost[i] || !ClearLane(nodes[next],nodes[i],radius)) continue;
                    previous[i] = next;
                    cost[i] = distance;
                }
            }
            int length = 0;
            for (int i=1;i!=0;i=previous[i]) route[length++] = nodes[i];
            Array.Reverse(route,0,length);
            return length;
        }

        /// <summary>
        /// Contact tools must touch the part: step the stand spot toward the part until it is within arm + tool reach,
        /// keeping the first position where Deniz's capsule is free of the car, posts and walls.
        /// </summary>
        private static Vector3 WithinReach(Vector3 stand, Vector3 look, bool crouch, CharacterController cc)
        {
            Vector3 toward = look-stand;
            toward.y = 0;
            float d = toward.magnitude;
            float want = crouch ? .62f : .7f;
            if (d <= want) return stand;
            toward /= d;
            float radius = cc.radius+.06f;
            Vector3 flat = new Vector3(stand.x,0,stand.z);
            for (float step = d-want; step > .02f; step -= .05f)
            {
                Vector3 c = stand+toward*step;
                // Must stay walkable from the designed spot with the same margin Route() uses.
                if (!ClearLane(flat,new Vector3(c.x,0,c.z),cc.radius+.04f)) continue;
                bool blocked = false;
                foreach (var hit in Physics.OverlapCapsule(c+Vector3.up*(.1f+radius),c+Vector3.up*1.6f,radius,
                             Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    if (hit != cc) { blocked = true; break; }
                if (!blocked) return c;
            }
            return stand;
        }

        private static bool AtSpot(PlayerFootController foot, Vector3 spot)
        {
            if (!foot || !foot.isActiveAndEnabled) return false;
            Vector3 d = foot.transform.position - spot;
            return d.x*d.x+d.z*d.z <= .18f*.18f && Mathf.Abs(d.y)<.65f;
        }

        private static void PathBlocked(PlayerModeController mode)
        {
            if (!mode) return;
            mode.RaiseStatusMessage(LocalizationService.IsEnglish
                ? "Path blocked. Move closer to the vehicle and try again."
                : "Yol kapalı. Aracın yanına yaklaşıp tekrar dene.");
        }


        private IEnumerator ActionRoutine(
            Vector3 standPos,
            Vector3 lookPos,
            string labelText,
            Color fxColor,
            bool crouchLow,
            float workDuration,
            int reopenTabAfter,
            Action onComplete, bool hood)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            PlayerFootController foot = mode != null ? mode.FootController : null;
            ProceduralHumanoid hum = foot != null ? foot.Humanoid : null;

            // Minimize modal panel so player watches the full 3D garage action!
            if (AutoServiceSimPanel.Instance != null && AutoServiceSimPanel.Instance.IsOpen)
                AutoServiceSimPanel.Instance.Close();

            if (mode != null)
            {
                if (mode.CurrentMode != ControlMode.OnFoot) mode.TryExitVehicle();
                mode.SetModalLock(this, true);
            }

            if (_hudPill != null) _hudPill.SetActive(true);
            if (_hudLabel != null) _hudLabel.text = labelText;
            if (_hudFill != null) { _hudFill.rectTransform.anchorMax = new Vector2(0.02f, 1f); _hudFill.color = fxColor; }

            // Phase 1: Physically walk Deniz smoothly to the exact spot beside the car!
            if (!mode || mode.CurrentMode != ControlMode.OnFoot || !foot || !foot.isActiveAndEnabled ||
                !foot.TryGetComponent<CharacterController>(out var cc) || !cc.enabled)
            {
                PathBlocked(mode);
                yield break;
            }
            if (!IsJet && _kind != ServiceTool.Lift) standPos = WithinReach(standPos,lookPos,crouchLow,cc);
            _actor = hum;
            if (!AtSpot(foot,standPos))
            {
                int count = Route(foot.transform.position,standPos,cc);
                int waypoint = 0;
                float stalled = 0;
                float remaining = 2f;
                Vector3 last = foot.transform.position;
                for (int i=0;i<count;i++)
                {
                    remaining += Vector3.Distance(last,route[i])/3.6f;
                    last = route[i];
                }
                while (waypoint < count && remaining > 0 && stalled < .65f && cc && cc.enabled)
                {
                    Vector3 cur = foot.transform.position;
                    Vector3 delta = route[waypoint] - cur;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist <= .085f)
                    {
                        waypoint++;
                        stalled = 0;
                        continue;
                    }

                    float dt = Time.deltaTime;
                    remaining -= dt;
                    Vector3 dir = delta / dist;
                    cc.Move(dir * Mathf.Min(dist, 4.2f * dt));
                    float progress = Vector3.Dot(foot.transform.position-cur,dir);
                    stalled = progress < .12f*dt ? stalled + dt : 0f;
                    Quaternion wantRot = Quaternion.LookRotation(dir,Vector3.up);
                    foot.transform.rotation = Quaternion.Slerp(foot.transform.rotation,wantRot,1-Mathf.Exp(-10*dt));
                    if (hum) hum.SetLocomotion(stalled>0 ? 0 : 3.6f,true,0,dir);
                    yield return null;
                }
                if (!cc || !cc.enabled || !AtSpot(foot,standPos))
                {
                    PathBlocked(mode);
                    yield break;
                }

            }

            // Also face the part when the player starts within reach.
            Vector3 faceDir = lookPos - foot.transform.position;
            faceDir.y = 0;
            if (faceDir.sqrMagnitude > .001f)
                foot.transform.rotation = Quaternion.LookRotation(faceDir,Vector3.up);
            if (hum) hum.SetLocomotion(0,true,0);

            var svc = KuzeyyakaAutoServiceComplex.Instance;
            _palm = hum ? hum.RightForearm : null;
            _camera = Camera.main;
            _tool = svc ? svc.GetTool(_kind) : null;
            _nozzle = _tool && IsJet ? _tool.Find("Nozzle") : null;
            Vector3 origin = foot.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(lookPos-origin,Vector3.up).normalized;
            if (forward.sqrMagnitude<.1f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up,forward);
            bool lift = _kind == ServiceTool.Lift;
            bool inspect = _kind == ServiceTool.Inspection && !hood && (lookPos-OurWorld.Automotive.OwnCarBay.Position).sqrMagnitude >= 36f;
            _focus = Vector3.Lerp(origin+Vector3.up*(crouchLow?.78f:1.26f),lookPos,.62f);
            _head = origin+Vector3.up*(crouchLow ? 1.05f : 1.62f);
            _view = origin-forward*.68f+right*1.34f+Vector3.up*(crouchLow?1.1f:2.03f);
            _overrideView = inspect || lift;
            if (inspect || lift)
            {
                bool own = (lookPos-OurWorld.Automotive.OwnCarBay.Position).sqrMagnitude < 36f;
                Vector3 bay = own ? OurWorld.Automotive.OwnCarBay.Position : KuzeyyakaAutoServiceComplex.Bay1Pos;
                _focus = bay+Vector3.up*(lift ? 1.46f : 1.38f);
                _view = bay+ (lift ? new Vector3(-1.85f,1.68f,-5.9f) : new Vector3(-.42f,.56f,-3.32f));
                _head = _view;
            }
            if (IsJet) PrepareJet(fxColor);
            if (_kind == ServiceTool.Water && svc)
            {
                _foamPatch = svc.FoamAt(lookPos);
                if (_foamPatch) _foamScale = _foamPatch.localScale;
            }
            GameFeelAudio.PlayUiClick();
            float elapsed = 0;
            float lead = hood ? .55f : .36f;
            bool started = false;
            int percent = -1;
            while (elapsed < lead+workDuration)
            {
                if (!AtSpot(foot,standPos)) { PathBlocked(mode); yield break; }
                elapsed += Time.deltaTime;
                _blend = Mathf.SmoothStep(0,1,elapsed/lead);
                if (hood && svc) svc.SetCover(Mathf.Max(svc.CoverRest,_blend));
                if (elapsed<lead) { yield return null; continue; }
                if (!started)
                {
                    started = true;
                    if (_tool) _tool.gameObject.SetActive(true);
                    if (lift) onComplete?.Invoke();
                    if (svc && (_kind == ServiceTool.Water || _kind == ServiceTool.Foam))
                    {
                        svc.WetPaint(true);
                        GameFeelAudio.PlayWaterSplash();
                    }
                }
                float p = Mathf.Clamp01((elapsed-lead)/workDuration);
                _hudFill.rectTransform.anchorMax = new Vector2(Mathf.Max(.03f,p),1);
                int tick = Mathf.RoundToInt(p*20)*5;
                if (tick != percent)
                {
                    percent = tick;
                    _hudLabel.text = $"{labelText}  %{tick}";
                }
                if (_foamPatch)
                    _foamPatch.localScale = _foamScale * Mathf.Lerp(1,.09f,Mathf.SmoothStep(0,1,p));
                float stroke = Mathf.Sin(p*4*Mathf.PI);
                float twist = Mathf.Sin(p*8*Mathf.PI);
                _aim = lookPos+right*(IsJet ? stroke*.34f : .025f*twist)+Vector3.up*(IsJet ? .075f*Mathf.Cos(p*6.28f) : 0);
                float height = Mathf.Clamp(lookPos.y-origin.y+.08f,crouchLow?.52f:1.01f,crouchLow?.82f:1.55f);
                _hand = origin+right*(.16f+stroke*(IsJet?.12f:.04f))+forward*(IsJet?.32f:.49f)
                    +Vector3.up*(height+twist*.047f);
                if (!IsJet)
                {
                    // Contact tools: the tool tip sits on the part (wiping pads slide across the panel).
                    _contact = lookPos+right*(_kind == ServiceTool.Pad ? stroke*.11f : .012f*twist);
                    Vector3 shoulder = origin+right*.19f+Vector3.up*(crouchLow ? .98f : 1.38f);
                    if (_kind == ServiceTool.Pad || _kind == ServiceTool.Inspection)
                    {
                        // Wipe the nearest body surface within arm's reach (roof centre / far panel edges
                        // are out of reach): the pad stays on the paint instead of floating off the hand.
                        Vector3 toward = _contact-shoulder;
                        float max = .48f+TipLength(_kind);
                        if (toward.magnitude>max)
                        {
                            _contact = Physics.Raycast(shoulder,toward.normalized,out var body,max,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                                ? body.point : shoulder+toward.normalized*max;
                        }
                    }
                    Vector3 reachDir = (_contact-shoulder).normalized;
                    _hand = _contact-reachDir*TipLength(_kind);
                }
                _grip = Quaternion.LookRotation(forward)*Quaternion.Euler(_kind == ServiceTool.Ratchet ? twist*19 : 0,0,0);
                Vector3 support = origin-right*.14f+forward*.44f+Vector3.up*(height-.05f);
                if (IsJet) support = _hand+(_aim-_hand).normalized*.14f-right*.055f;
                // Lean over the fender / into the door for far parts, like a mechanic does, so the arm reaches.
                float lean = crouchLow ? 23 : 12;
                if (!IsJet && !crouchLow)
                {
                    Vector3 span = _contact-origin;
                    span.y = 0;
                    lean = Mathf.Clamp(12+(span.magnitude-.5f)*75,12,40);
                }
                if (hum) hum.SetDualHandAction(true,support,_hand,1,1,lean,9,crouchLow?.28f:0);
                yield return null;
            }
            if (_tool && !_timed) _tool.gameObject.SetActive(false);
            if (hum && !_timed) hum.SetDualHandAction(false,default,default,0,0);
            if (_timed)
            {
                _pressed = false;
                _lockButton.enabled = true;
                _hudLabel.text = LocalizationService.IsEnglish ? "Tap here in green" : "Yeşilde buraya dokun";
                for (float t=0;t<10 && !_pressed;t+=Time.deltaTime)
                {
                    Torque = Mathf.PingPong(t*1.9f,1);
                    _hudFill.rectTransform.anchorMax = new Vector2(Torque,1);
                    _hudFill.color = Torque>=.37f && Torque<=.63f ? Color.green : Color.red;
                    yield return null;
                }
                _lockButton.enabled = false;
                if (_tool) _tool.gameObject.SetActive(false);
                if (hum) hum.SetDualHandAction(false,default,default,0,0);
            }
            RestorePatch();
            if (!AtSpot(foot,standPos)) { PathBlocked(mode); yield break; }
            if (!lift && (!_timed || _pressed)) onComplete?.Invoke();
            for (float t=0;t<.72f;t+=Time.deltaTime)
            {
                _blend = 1-Mathf.SmoothStep(0,1,(t-.16f)/.56f);
                if (hood && svc) svc.SetCover(Mathf.Max(svc.CoverRest,1-Mathf.SmoothStep(0,1,t/.48f)));
                yield return null;
            }
            ReleaseWork();
            if (reopenTabAfter >= 0 && AutoServiceSimPanel.Instance != null)
                AutoServiceSimPanel.Instance.Open(reopenTabAfter);
        }

        public float Torque { get; private set; }
        private bool _timed, _pressed;
        private Button _lockButton;

        private Transform _tool, _palm, _nozzle, _foamPatch;
        private Vector3 _contact;

        /// <summary>Distance from the grip point to the working tip, along the tool's forward axis.</summary>
        internal static float TipLength(ServiceTool kind) => kind switch
        {
            ServiceTool.Ratchet => .34f,
            ServiceTool.Pad => .07f,
            ServiceTool.Scanner or ServiceTool.Inspection => .13f,
            _ => 0f
        };

        /// <summary>Last tool-tip-to-part gap and hand-to-grip gap while a contact tool was in use (play-mode verification).</summary>
        public float LastTipGap { get; private set; }
        public float LastGripGap { get; private set; }
        public Vector3 LastCameraEye { get; private set; }
        private Vector3 _foamScale;
        private ProceduralHumanoid _actor;
        private Camera _camera;
        private Vector3 _rigPosition, _view, _focus, _aim, _hand, _head;
        private Quaternion _rigRotation, _grip;
        private float _blend, _rigFov, _nextSpray;
        private bool _overridden, _overrideView;
        private ParticleSystem _spray;
        private Material _droplets;
        private Mesh _bead;
        private ServiceTool _kind;
        private bool IsJet => _kind == ServiceTool.Foam || _kind == ServiceTool.Water || _kind == ServiceTool.Paint;

        private void Update() => RestoreCamera();

        private void RestoreCamera()
        {
            if (_overridden && _camera)
            {
                _camera.transform.SetPositionAndRotation(_rigPosition,_rigRotation);
                _camera.fieldOfView = _rigFov;
            }
            _overridden = false;
        }

        // Read the animated palm and the normal follow rig after both LateUpdates.
        private void LateUpdate()
        {
            if (_tool && _tool.gameObject.activeSelf)
            {
                Vector3 palm = _palm ? _palm.TransformPoint(Vector3.down*.305f) : _hand;
                if (IsJet)
                {
                    Vector3 direction = _aim-palm;
                    Quaternion rotation = direction.sqrMagnitude>.001f ? Quaternion.LookRotation(direction) : _grip;
                    _tool.SetPositionAndRotation(palm,rotation);
                }
                else
                {
                    // Seat the tool so its tip touches the part, held at the hand's grip.
                    float reach = TipLength(_kind);
                    Vector3 toPart = _contact-palm;
                    Vector3 axis = toPart.sqrMagnitude>.0004f ? toPart.normalized : _grip*Vector3.forward;
                    Vector3 grip = _contact-axis*reach;
                    _tool.SetPositionAndRotation(grip,Quaternion.LookRotation(axis));
                    LastTipGap = Vector3.Distance(grip+axis*reach,_contact);
                    LastGripGap = Vector3.Distance(grip,palm);
                }
                if (_nozzle && Time.time >= _nextSpray)
                {
                    _nextSpray = Time.time+.025f;
                    EmitJet(_nozzle.position,_aim);
                }
            }
            if (!_camera || _blend<=0) return;
            _rigPosition = _camera.transform.position;
            _rigRotation = _camera.transform.rotation;
            _rigFov = _camera.fieldOfView;
            _overridden = true;
            // Cast from Deniz's head (always free space; the focus can sit inside the car body) toward the
            // framing spot and stop in front of any wall, post or car, then back off toward the head while overlapping.
            Vector3 origin = _overrideView ? _focus : _head;
            Vector3 offset = _view-origin;
            Vector3 eye = _view;
            if (offset.sqrMagnitude>.0001f && Physics.SphereCast(origin,.14f,offset.normalized,out var hit,offset.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                eye = origin+offset.normalized*Mathf.Max(.05f,hit.distance-.06f);
            for (int i=0;i<8 && Physics.CheckSphere(eye,.1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);i++)
                eye = Vector3.Lerp(eye,origin,.4f);
            if (Physics.CheckSphere(eye,.1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) eye = origin;
            LastCameraEye = eye;
            // The blend in/out from the gameplay camera must not sweep through arches, posts or Deniz.
            Vector3 cameraPos = Vector3.Lerp(_rigPosition,eye,_blend);
            if (_blend<.999f && Physics.CheckSphere(cameraPos,.1f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                Vector3 back = cameraPos-eye;
                cameraPos = back.sqrMagnitude>.0001f && Physics.SphereCast(eye,.1f,back.normalized,out var block,back.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    ? eye+back.normalized*Mathf.Max(0,block.distance-.04f) : eye;
            }
            _camera.transform.SetPositionAndRotation(cameraPos,
                Quaternion.Slerp(_rigRotation,Quaternion.LookRotation(_focus-eye),_blend));
            _camera.fieldOfView = Mathf.Lerp(_rigFov,51,_blend);
        }

        private void PrepareJet(Color color)
        {
            if (!_spray)
            {
                var go = new GameObject("Spray droplets");
                go.transform.SetParent(transform,false);
                _spray = go.AddComponent<ParticleSystem>();
                _spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _spray.main;
                main.maxParticles = 128;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = .46f;
                main.playOnAwake = false;
                var emission = _spray.emission;
                emission.enabled = false;
                var shape = _spray.shape;
                shape.enabled = false;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                _droplets = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                // Eight triangles per droplet instead of a full primitive sphere.
                _bead = new Mesh { name = "Droplet" };
                _bead.vertices = new[] { Vector3.up*.5f,Vector3.down*.5f,Vector3.left*.5f,
                    Vector3.forward*.5f,Vector3.right*.5f,Vector3.back*.5f };
                _bead.triangles = new[] { 0,2,3, 0,3,4, 0,4,5, 0,5,2, 1,3,2, 1,4,3, 1,5,4, 1,2,5 };
                _bead.RecalculateNormals();
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = _bead;
                renderer.sharedMaterial = _droplets;
            }
            _droplets.color = _kind == ServiceTool.Water ? new Color(.48f,.84f,1f) : color;
            _droplets.SetFloat("_Smoothness",.95f);
            _spray.transform.position = _focus;
            _spray.Play();
        }

        private void EmitJet(Vector3 from, Vector3 target)
        {
            Vector3 delta = target-from;
            if (delta.sqrMagnitude < .001f) return;
            float time = Mathf.Clamp(delta.magnitude/9f,.045f,.22f);
            float spread = _kind == ServiceTool.Paint ? .12f : _kind == ServiceTool.Foam ? .068f : .024f;
            for (int i=0;i<10;i++)
            {
                float t = i*.1f;
                Vector3 jitter = UnityEngine.Random.insideUnitSphere*spread;
                var drop = new ParticleSystem.EmitParams {
                    position = from+delta*t+jitter*t,
                    velocity = (delta+jitter)/time,
                    startSize = _kind == ServiceTool.Foam ? .052f : .024f,
                    startLifetime = time*(1-t)
                };
                if (i>=8)
                {
                    drop.position = target+jitter;
                    drop.velocity = UnityEngine.Random.insideUnitSphere*.83f-delta.normalized*.38f;
                    drop.startLifetime = .22f;
                }
                _spray.Emit(drop,1);
            }
        }

        private void OnDisable()
        {
            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            ReleaseWork();
        }

        private void RestorePatch()
        {
            if (_foamPatch) _foamPatch.localScale = _foamScale;
            _foamPatch = null;
        }

        private void ReleaseWork()
        {
            RestorePatch();
            _blend = 0;
            RestoreCamera();
            if (_actor)
            {
                _actor.SetDualHandAction(false,default,default,0,0);
                _actor.SetLocomotion(0,true,0);
            }
            _actor = null;
            if (_tool) _tool.gameObject.SetActive(false);
            if (_spray) _spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var svc = KuzeyyakaAutoServiceComplex.Instance;
            if (svc && _activeRoutine != null)
            {
                svc.SetCover(svc.CoverRest);
                if (_kind == ServiceTool.Water || _kind == ServiceTool.Foam) svc.WetPaint(false);
            }
            if (_lockButton) _lockButton.enabled = false;
            if (_hudPill) _hudPill.SetActive(false);
            if (PlayerModeController.Instance) PlayerModeController.Instance.SetModalLock(this,false);
            _activeRoutine = null;
        }

        private void BuildProgressHud()
        {
            OurWorldUiKit.EnsureInitialized();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Font.CreateDynamicFontFromOSFont("Arial", 20);

            _hudCanvas = new GameObject("Canvas_AutoServiceLiveAction");
            _hudCanvas.layer = LayerMask.NameToLayer("UI");
            _hudCanvas.transform.SetParent(transform, false);
            Canvas c = _hudCanvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 185;
            CanvasScaler cs = _hudCanvas.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _hudPill = new GameObject("LiveWorkPill", typeof(RectTransform), typeof(Image));
            _hudPill.transform.SetParent(_hudCanvas.transform, false);
            RectTransform rt = (RectTransform)_hudPill.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 128f);
            rt.sizeDelta = new Vector2(540f, 68f);
            Image bg = _hudPill.GetComponent<Image>();
            bg.sprite = OurWorldUiKit.PillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.05f, 0.09f, 0.14f, 0.90f);
            OurWorldUiKit.AddHairlineBorder(_hudPill.transform, OurWorldUiKit.PillOutlineSprite, new Color(0.98f, 0.72f, 0.24f, 0.65f));

            GameObject lblGo = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(_hudPill.transform, false);
            RectTransform lrt = (RectTransform)lblGo.transform;
            lrt.anchorMin = new Vector2(0f, 0.42f); lrt.anchorMax = new Vector2(1f, 0.95f);
            lrt.offsetMin = new Vector2(18f, 0f); lrt.offsetMax = new Vector2(-18f, 0f);
            _hudLabel = lblGo.GetComponent<Text>();
            _hudLabel.font = font;
            _hudLabel.fontSize = 23;
            _hudLabel.resizeTextForBestFit = true;
            _hudLabel.resizeTextMinSize = 15;
            _hudLabel.resizeTextMaxSize = 23;
            _hudLabel.fontStyle = FontStyle.Bold;
            _hudLabel.color = new Color(0.96f, 0.98f, 1f);
            _hudLabel.alignment = TextAnchor.MiddleCenter;

            GameObject trk = new GameObject("Track", typeof(RectTransform), typeof(Image));
            trk.transform.SetParent(_hudPill.transform, false);
            RectTransform trt = (RectTransform)trk.transform;
            trt.anchorMin = new Vector2(0.06f, 0.14f); trt.anchorMax = new Vector2(0.94f, 0.34f);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            trk.GetComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f, 0.96f);

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(trk.transform, false);
            RectTransform frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(0.05f, 1f);
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            _hudFill = fill.GetComponent<Image>();
            _hudFill.color = new Color(0.98f, 0.72f, 0.24f, 1f);

            _hudCanvas.AddComponent<GraphicRaycaster>();
            _lockButton = _hudPill.AddComponent<Button>();
            _lockButton.targetGraphic = bg;
            _lockButton.onClick.AddListener(()=>_pressed=true);
            _lockButton.enabled = false;
            _hudPill.SetActive(false);
        }
    }
}
