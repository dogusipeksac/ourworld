using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace OurWorld.Fishing
{
    // Everything you see: rod, line, float, fish, chair, net and the angler's hands. Reads the simulation, never drives it.
    public sealed partial class FishingSession
    {
        private const int LineNodes = 18;

        private Transform _view;
        private FishingRodRig _rod;
        private LineRenderer _line;
        private readonly LineRope _rope = new LineRope(LineNodes);
        private GameObject _float, _baitProp, _sinker, _stand, _chair, _net;
        private Transform _lamp;
        private Material _lampMaterial, _lineMaterial, _rippleMaterial;
        private string _builtRig;
        private readonly Dictionary<FishAgent, FishVisual> _fish = new Dictionary<FishAgent, FishVisual>(), _ambientFish = new Dictionary<FishAgent, FishVisual>();
        private readonly Stack<FishVisual> _pool = new Stack<FishVisual>();
        private readonly List<FishAgent> _stale = new List<FishAgent>();
        private FishVisual _heldFish;
        private Vector3 _heldFrom;
        private float _releaseT = -1f;
        private Vector3 _releaseFrom;

        private float _strikeKick, _lineTwitch, _dip, _dipVel, _splashClock, _rodPitch = 40f, _rodYaw, _crank, _load, _flash, _bubbleClock;
        private Vector3 _lineEnd, _handR, _handL;
        private float _lean, _head, _drop;
        private bool _handsReady;

        private sealed class Ripple { public LineRenderer Line; public Vector3 At; public float T, Size; }
        private readonly List<Ripple> _ripples = new List<Ripple>();

        public bool Seated { get; private set; }
        private Vector3 RodTip => _rod != null ? _rod.TipPosition : Spot.Stand + Vector3.up * 2.4f;
        public Vector3 LineEndWorld => _lineEnd;
        public Transform CaughtVisual => _heldFish != null ? _heldFish.transform : null;

        // --- Construction --------------------------------------------------------------

        private void BuildView()
        {
            if (_view == null)
            {
                _view = new GameObject("FishingView").transform;
                _view.SetParent(transform, false);
                _rod = FishingRodRig.Create(_view);
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _lineMaterial = new Material(Shader.Find("Sprites/Default") ?? unlit) { name = "FishingLine" };
                _rippleMaterial = new Material(_lineMaterial) { name = "WaterRipple" };
                _line = NewLine("Line", _lineMaterial, LineNodes);
                _stand = FishingProps.Stand(_view, out _lamp);
                _lampMaterial = _lamp.GetComponent<Renderer>().sharedMaterial;
                _sinker = FishingProps.Sinker(_view);
                for (int i = 0; i < 7; i++)
                {
                    var r = new Ripple { Line = NewLine("Ripple", _rippleMaterial, 25), T = 9f };
                    r.Line.loop = false;
                    r.Line.enabled = false;
                    _ripples.Add(r);
                }
                FishingAudio.Attach(gameObject);
            }
            _view.gameObject.SetActive(true);
            _rope.Reset();
            _handsReady = false;
            RefreshViewRig();
            Vector3 f = Spot.Forward, r0 = Spot.Right;
            _stand.transform.SetPositionAndRotation(Spot.Stand + r0 * (Spot.Boat ? .78f : .62f) + f * (Spot.Boat ? .55f : .3f) - Vector3.up * (Spot.Boat ? .1f : 0f), Quaternion.Euler(0f, Spot.Yaw, 0f));
        }

        private LineRenderer NewLine(string name, Material m, int count)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_view, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = m;
            l.positionCount = count;
            l.shadowCastingMode = ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.useWorldSpace = true;
            l.textureMode = LineTextureMode.Stretch;
            return l;
        }

        private void RefreshViewRig()
        {
            if (_view == null || Rig == null) return;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _rod.Build(Rig.Rod, Rig.Reel, d != null && d.ownsIapFishingCaptainRod);
            string key = Rig.Float.id + Rig.Bait.id + Rig.Chair.id + Rig.Net.id;
            if (key == _builtRig) return;
            _builtRig = key;
            DestroyProp(ref _float); DestroyProp(ref _baitProp); DestroyProp(ref _chair); DestroyProp(ref _net);
            if (Rig.UsesFloat) _float = FishingProps.Float(_view, Rig.Float);
            _baitProp = FishingProps.Bait(_view, Rig.Bait);
            if (Rig.Chair.comfort > 0f) { _chair = FishingProps.Chair(_view, Rig.Chair); _chair.SetActive(false); }
            if (Rig.Net.id != "net_none") { _net = FishingProps.Net(_view, Rig.Net); _net.SetActive(false); }
        }

        private static void DestroyProp(ref GameObject go)
        {
            if (go == null) return;
            if (go.TryGetComponent(out MeshFilter f)) Destroy(f.sharedMesh);
            Destroy(go);
            go = null;
        }

        private void HideView()
        {
            if (_view == null) return;
            foreach (FishVisual v in _fish.Values) Recycle(v);
            _fish.Clear();
            if (_heldFish != null) { Recycle(_heldFish); _heldFish = null; }
            _releaseT = -1f;
            FishingAudio.Reel(0f, false);
            _view.gameObject.SetActive(false);
        }

        private void DestroyView()
        {
            DestroyProp(ref _float); DestroyProp(ref _baitProp); DestroyProp(ref _chair); DestroyProp(ref _net); DestroyProp(ref _sinker); DestroyProp(ref _stand);
            Destroy(_lineMaterial); Destroy(_rippleMaterial); Destroy(_lampMaterial);
        }

        // --- Seat ------------------------------------------------------------------------

        private void Sit(bool on)
        {
            if (Seated == on || _player == null || _player.FootController == null || Spot == null || Spot.Boat) return;
            Seated = on;
            PlayerFootController foot = _player.FootController;
            Vector3 seat = Spot.Stand - Spot.Forward * .15f;
            Quaternion rot = Quaternion.Euler(0f, Spot.Yaw, 0f);
            if (_chair != null) { _chair.SetActive(on); _chair.transform.SetPositionAndRotation(seat - Spot.Forward * .04f, rot); }
            if (on)
            {
                foot.SetSeatedState(true);
                foot.Humanoid?.SetSitting(true, driving: false);
                foot.Humanoid?.SetSeatContact(Spot.Stand.y, 1f);
                foot.TeleportTo(seat + Vector3.up * .48f, rot);
            }
            else
            {
                foot.Humanoid?.SetSitting(false);
                foot.SetSeatedState(false);
                foot.TeleportTo(Spot.Stand + Vector3.up * .04f, rot);
                foot.SetMovementEnabled(!InHand);
            }
        }

        // --- Per-frame -----------------------------------------------------------------------

        private void TickView(float dt)
        {
            if (InHand && !Seated && _chair != null && State == FishingState.Waiting && _stateTime > 1.4f && !Rig.Bait.IsLure && !ReelHeld && !Bite && !Spot.Boat) Sit(true);
            else if (Seated && (State != FishingState.Waiting || Bite && _biteAge > .05f && _strikeKick > .5f)) Sit(false);

            _strikeKick = Mathf.MoveTowards(_strikeKick, 0f, dt * 2.8f);
            _lineTwitch = Mathf.MoveTowards(_lineTwitch, 0f, dt * 1.6f);
            // Float: damped spring, pulled right under while a fish carries the bait away.
            float under = Bite && Rig.UsesFloat ? Mathf.Min(.55f, _biteAge * 1.1f) : 0f;
            _dipVel += ((under - _dip) * 60f - _dipVel * 7f) * dt;
            _dip += _dipVel * dt;

            float windSpeed = State == FishingState.Fight ? Mathf.Max(0f, Fight.Reel01) * Rig.Reel.retrieve : _retrieve;
            _crank += windSpeed * dt * 460f;
            _rod.Crank(windSpeed * dt * 460f);
            FishingAudio.Reel(State == FishingState.Fight && Fight.DragSlipping ? Fight.SlipSpeed : windSpeed, State == FishingState.Fight && Fight.DragSlipping);

            if (InHand) PoseHands(dt); else _handsReady = false;
            DrawFish(Water, Spot, _fish, dt);
            if (State == FishingState.Fight && Fight != null && Fight.Bursting && Fight.Fish.Pos.y < .9f)
            {
                _splashClock -= dt;
                if (_splashClock <= 0f) { _splashClock = Random.Range(.25f, .6f); Splash(Fight.Fish.Pos, false); }
            }
            // Bottom feeders betray themselves with bubbles.
            _bubbleClock -= dt;
            if (_bubbleClock <= 0f)
            {
                _bubbleClock = Random.Range(1.2f, 4f);
                FishAgent b = Water.Fish.Find(x => (x.State == FishState.Forage || x.State == FishState.Inspect) && x.Species.feeding == "bottom" && x.Pos.y < 3.5f);
                if (b != null) { Vector3 at = Spot.ToWorld(b.Pos); at.y = Spot.SurfaceY; Ring(at, .16f); Ring(at + new Vector3(Random.Range(-.3f, .3f), 0, Random.Range(-.3f, .3f)), .1f); }
            }
            foreach (Ripple r in _ripples) DrawRipple(r, dt);
            Color lamp = Bite && !InHand ? (Mathf.Repeat(Time.time, .3f) < .15f ? new Color(1f, .16f, .08f) * 3f : new Color(.3f, .02f, .02f)) : InHand ? new Color(.05f, .07f, .06f) : new Color(.1f, .8f, .35f);
            _lampMaterial.color = lamp;
            if (_lampMaterial.HasProperty("_BaseColor")) _lampMaterial.SetColor("_BaseColor", lamp);
            TickShowcase(dt);
        }

        private void LateUpdate()
        {
            if (!RodOut || _view == null || !_view.gameObject.activeSelf || Time.deltaTime <= 0f) return;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            PlaceRod(dt);
            PlaceLine(dt);
        }

        private void PlaceRod(float dt)
        {
            ProceduralHumanoid hum = InHand ? _player?.FootController?.Humanoid : null;
            bool shelved = !InHand || State == FishingState.Catch;
            _stand.SetActive(!Spot.Boat || shelved);
            if (shelved)
            {
                Vector3 s = _stand.transform.position;
                _rod.transform.SetPositionAndRotation(s + Vector3.up * .67f - Spot.Forward * .1f, Quaternion.Euler(-16f, Spot.Yaw, 0f));
            }
            else
            {
                Vector3 palm = hum != null && hum.RightForearm != null ? hum.RightForearm.TransformPoint(new Vector3(0f, -.28f, 0f)) : _handR;
                _rod.transform.SetPositionAndRotation(palm, Quaternion.Euler(-_rodPitch, Spot.Yaw + _rodYaw, 0f));
                HandGripLayer grip = hum != null ? hum.Grip : null;
                if (grip != null)
                {
                    grip.Hold(false, HandHold.Rod(_rod.transform, Vector3.zero, Vector3.forward, .015f, .04f, 1));
                    bool winding = _retrieve > .06f || (State == FishingState.Fight && Fight.Reel01 > .05f);
                    if (_net != null && _net.activeSelf) grip.Hold(true, HandHold.Rod(_net.transform, Vector3.forward * .1f, Vector3.forward, .015f, .04f, 1));
                    else if (winding) grip.Hold(true, HandHold.Rod(null, _rod.HandlePosition, _rod.transform.right, .011f));
                    else grip.Hold(true, HandHold.Rod(_rod.transform, Vector3.forward * (State == FishingState.Charging || State == FishingState.Flying ? -.24f : .24f), Vector3.forward, .014f, .04f));
                }
            }
            float load; Vector3 toward;
            if (State == FishingState.Fight) { load = Mathf.Max(.05f, Fight.RodLoad * 1.1f + (Fight.Bursting ? .02f * Mathf.Sin(Time.time * 31f) : 0f)); toward = _lineEnd; }
            else if (State == FishingState.Flying && !_launched) { load = .55f * Charge; toward = _rod.transform.position - Spot.Forward * 6f + Vector3.up; }
            else if (State == FishingState.Waiting) { load = .035f + _lineTwitch * .09f * (1f + Mathf.Sin(Time.time * 37f) * .6f) + _strikeKick * .28f + _retrieve * .05f + (Bite ? .07f : 0f); toward = _lineEnd; }
            else { load = .03f + _strikeKick * .1f; toward = _rod.TipPosition + Vector3.down * 3f; }
            _rod.SetLoad(load, toward, dt);
        }

        private void PlaceLine(float dt)
        {
            Vector3 tip = _rod.TipPosition;
            float slack = .15f, tension = .2f;
            bool show = true, floatOn = false, baitOn = true;
            Vector3 baitPos = _lineEnd;
            switch (State)
            {
                case FishingState.Flying when _launched:
                    _lineEnd = _shot.Pos;
                    slack = .5f;
                    baitPos = _lineEnd;
                    break;
                case FishingState.Waiting:
                {
                    Vector3 bait = Spot.ToWorld(_bait);
                    Vector3 surface = bait; surface.y = Spot.SurfaceY;
                    if (Rig.UsesFloat)
                    {
                        float wave = Mathf.Sin(Time.time * 1.9f) * .012f + Mathf.Sin(Time.time * 3.3f) * .006f;
                        Vector3 at = surface + Vector3.up * (wave - _dip * .5f);
                        if (Bite) at += Spot.Forward * Mathf.Min(1.5f, _biteAge * .5f);
                        _float.transform.position = at;
                        _float.transform.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * 5f + _dip * 60f, 0f, Mathf.Cos(Time.time * 1.7f) * 5f + _retrieve * 22f);
                        _lineEnd = at + Vector3.up * .05f;
                        floatOn = true;
                        slack = _retrieve > .1f ? .02f : .1f;
                    }
                    else
                    {
                        // The line meets the water short of the bait it runs down to.
                        float d = Mathf.Max(.02f, Spot.SurfaceY - bait.y);
                        _lineEnd = Vector3.Lerp(surface, new Vector3(tip.x, Spot.SurfaceY, tip.z), Mathf.Clamp01(d / Mathf.Max(1f, tip.y - bait.y)));
                        slack = Bite || _retrieve > .1f ? .01f : .06f;
                    }
                    tension = Mathf.Clamp01(.15f + _retrieve * .4f + _lineTwitch * .4f + _strikeKick);
                    baitPos = bait;
                    baitOn = BaitOn && (Rig.Bait.runDepth <= .01f && Rig.Bait.IsLure || _bait.y < .5f);
                    if (Rig.Bait.IsLure && _retrieve > .05f && _bait.y < .4f && Random.value < dt * 3f) Ring(surface, .22f);
                    if (_retrieve > .3f && Rig.UsesFloat && Random.value < dt * 2.5f) Ring(surface, .25f);
                    break;
                }
                case FishingState.Fight:
                {
                    Vector3 fish = Spot.ToWorld(Fight.Fish.Pos) + Quaternion.Euler(0f, Spot.Yaw + Fight.Fish.Yaw * Mathf.Rad2Deg, 0f) * Vector3.forward * (Fight.Fish.LengthCm * .0045f);
                    if (fish.y < Spot.SurfaceY)
                    {
                        float d = Spot.SurfaceY - fish.y;
                        fish = Vector3.Lerp(new Vector3(fish.x, Spot.SurfaceY, fish.z), new Vector3(tip.x, Spot.SurfaceY, tip.z), Mathf.Clamp01(d / Mathf.Max(1f, tip.y - fish.y)));
                    }
                    _lineEnd = Vector3.Lerp(_lineEnd, fish, 1f - Mathf.Exp(-22f * dt));
                    tension = Mathf.Clamp01(Fight.Tension01 * 2.5f + .1f);
                    slack = Fight.Tension < 1f ? .7f : .01f;
                    baitOn = false;
                    break;
                }
                case FishingState.Catch: show = false; baitOn = false; break;
                default:
                    // Rig hanging from the tip, ready to cast.
                    Vector3 hang = tip + Vector3.down * Mathf.Min(1.1f, Mathf.Max(.4f, tip.y - Spot.SurfaceY - .3f));
                    _lineEnd = Vector3.Lerp(_lineEnd, hang, (_lineEnd - hang).sqrMagnitude > 40f ? 1f : 1f - Mathf.Exp(-7f * dt));
                    baitPos = _lineEnd - Vector3.up * .12f;
                    if (_float != null) { _float.transform.SetPositionAndRotation(_lineEnd + Vector3.up * .2f, Quaternion.identity); floatOn = true; }
                    slack = .02f;
                    tension = .5f;
                    break;
            }
            _line.enabled = show;
            if (!show && _heldFish != null && CaughtFish != null && CaughtFish.LengthCm < 42f && _player?.FootController?.Humanoid?.RightForearm != null)
            {
                // A small fish dangles on a short length of line from the hand.
                Vector3 palm = _player.FootController.Humanoid.RightForearm.TransformPoint(new Vector3(0f, -.3f, 0f));
                Vector3 mouth = _heldFish.transform.TransformPoint(new Vector3(0f, 0f, .5f));
                for (int i = 0; i < LineNodes; i++) _line.SetPosition(i, Vector3.Lerp(palm, mouth, i / (LineNodes - 1f)));
                _line.startWidth = _line.endWidth = .0035f;
                _line.enabled = true;
            }
            if (_float != null) _float.SetActive(floatOn);
            _baitProp.SetActive(baitOn && show);
            if (baitOn) { _baitProp.transform.position = baitPos; _baitProp.transform.rotation = Quaternion.Euler(Rig.Bait.IsLure && State == FishingState.Waiting ? 80f : 0f, Spot.Yaw + 180f, _crank); }
            bool lead = show && !Rig.Bait.IsLure && State != FishingState.Waiting && State != FishingState.Fight;
            _sinker.SetActive(lead);
            if (lead) _sinker.transform.position = _lineEnd;
            if (!show) return;
            var wind = new Vector3(Conditions.CurrentDir.x, 0f, Conditions.CurrentDir.y) * Conditions.Wind;
            _rope.Simulate(tip, _lineEnd, slack, tension, Spot.SurfaceY, wind, dt);
            _line.SetPositions(_rope.Nodes);
            // Keep the hair-thin line a pixel or so wide at any distance.
            Camera cam = Camera.main;
            float w0 = .003f, w1 = .003f;
            if (cam != null)
            {
                float px = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * 2f / Screen.height * .95f;
                w0 = Mathf.Max(w0, Vector3.Distance(cam.transform.position, tip) * px);
                w1 = Mathf.Max(w1, Vector3.Distance(cam.transform.position, _lineEnd) * px);
            }
            _line.startWidth = w0; _line.endWidth = w1;
            float hot = State == FishingState.Fight ? Mathf.InverseLerp(.65f, 1f, Fight.Tension01) : 0f;
            Color c = Color.Lerp(new Color(.93f, .96f, .98f, .42f), new Color(1f, .5f, .38f, .85f), hot);
            _line.startColor = _line.endColor = c;
        }

        // --- Hands -------------------------------------------------------------------------------

        private void PoseHands(float dt)
        {
            ProceduralHumanoid hum = _player?.FootController?.Humanoid;
            if (hum == null) return;
            Transform body = _player.FootController.transform;
            Vector3 b = body.position, f = Spot.Forward, r = Spot.Right, u = Vector3.up;
            float seat = Seated || Spot.Boat ? -.42f : 0f;
            Vector3 rh = b + u * (1.06f + seat) + r * .17f + f * .36f, lh;
            float pitch = 24f, yaw = 0f, lean = 5f, head = 7f, drop = .03f, rate = 13f;
            float breath = Mathf.Sin(Time.time * 1.7f);
            switch (State)
            {
                case FishingState.Ready: pitch = 46f + breath * .8f; yaw = AimOffset; break;
                case FishingState.Charging:
                {
                    // The rod loads back over the shoulder as the cast is wound up.
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, .35f + Charge * .65f));
                    pitch = Mathf.Lerp(46f, 142f, k); yaw = AimOffset;
                    rh = b + u * (Mathf.Lerp(1.06f, 1.62f, k) + seat) + r * .25f + f * Mathf.Lerp(.36f, -.06f, k);
                    lean = Mathf.Lerp(4f, -11f, k); head = -5f * k; drop = .05f;
                    break;
                }
                case FishingState.Flying:
                {
                    float k = Mathf.Clamp01(_whip / .2f), after = Mathf.Clamp01((_whip - .2f) / .7f);
                    pitch = _whip < .2f ? Mathf.Lerp(142f, 28f, k * k) : Mathf.Lerp(28f, 40f, after);
                    yaw = AimOffset;
                    rh = b + u * (Mathf.Lerp(1.62f, 1.16f, k) + seat) + r * .2f + f * Mathf.Lerp(-.06f, .52f, k);
                    lean = Mathf.Lerp(-11f, 17f, k) * (1f - after * .7f); head = 9f; drop = .07f; rate = 34f;
                    break;
                }
                case FishingState.Waiting:
                    pitch = 26f + breath * .6f + _strikeKick * 42f - _lineTwitch * 2f;
                    yaw = Mathf.Atan2(_bait.x, Mathf.Max(2f, _bait.z)) * Mathf.Rad2Deg;
                    // Lures are worked with small rod twitches.
                    if (Rig.Bait.IsLure) { pitch = 34f + _retrieve * Mathf.Max(0f, Mathf.Sin(Time.time * 4.2f)) * 9f + _strikeKick * 40f; }
                    rh += u * (_strikeKick * .22f) - f * (_strikeKick * .12f);
                    lean = 5f - _strikeKick * 14f; if (_strikeKick > .1f) rate = 30f;
                    break;
                case FishingState.Fight:
                {
                    float load = Mathf.Clamp01(Fight.RodLoad * 1.2f), jerk = Fight.Bursting ? Mathf.PerlinNoise(Time.time * 7f, 2f) - .5f : 0f;
                    pitch = Mathf.Lerp(58f, 40f, load) + jerk * 10f;
                    yaw = Mathf.Atan2(Fight.Fish.Pos.x, Mathf.Max(1.5f, Fight.Fish.Pos.z)) * Mathf.Rad2Deg * .8f + Fight.Side * 38f;
                    rh = b + u * (1.12f + seat + jerk * .05f) + r * (.16f + Fight.Side * .12f) + f * (.31f + load * .06f);
                    lean = Mathf.Lerp(-3f, -15f, load); head = 5f; drop = .05f + load * .08f;
                    break;
                }
                case FishingState.Catch: ShowcaseHands(b, f, r, hum, dt); return;
            }
            // Left hand turns the handle while winding, otherwise steadies the fore-grip.
            bool winding = _retrieve > .06f || (State == FishingState.Fight && Fight.Reel01 > .05f);
            float twoHanded = State == FishingState.Charging || State == FishingState.Flying ? 1f : 0f;
            lh = winding && _rod != null ? _rod.HandlePosition
                : twoHanded > 0f ? rh - _rod.transform.forward * .24f - r * .02f
                : rh + _rod.transform.forward * .24f - u * .03f;

            if (!_handsReady) { _handR = rh; _handL = lh; _lean = lean; _head = head; _drop = drop; _rodPitch = pitch; _rodYaw = yaw; _handsReady = true; }
            float q = 1f - Mathf.Exp(-rate * dt);
            _handR = Vector3.Lerp(_handR, rh, q);
            _handL = Vector3.Lerp(_handL, lh, winding ? 1f - Mathf.Exp(-28f * dt) : q);
            _lean = Mathf.Lerp(_lean, lean, q); _head = Mathf.Lerp(_head, head, q); _drop = Mathf.Lerp(_drop, Seated || Spot.Boat ? 0f : drop, q);
            _rodPitch = Mathf.Lerp(_rodPitch, pitch, State == FishingState.Flying ? 1f - Mathf.Exp(-42f * dt) : 1f - Mathf.Exp(-10f * dt));
            _rodYaw = Mathf.LerpAngle(_rodYaw, yaw, 1f - Mathf.Exp(-7f * dt));
            hum.SetDualHandAction(true, _handL, _handR, .92f, 1f, _lean, _head, _drop);
            if (!Seated && !Spot.Boat) hum.SetLocomotion(0f, true, 0f, f);
            // The net goes out as the beaten fish comes within reach.
            bool netting = State == FishingState.Fight && _net != null && Fight.InNetRange(T) && (Fight.Beaten(T) || _netClock > 0f);
            if (_net != null)
            {
                _net.SetActive(netting);
                if (netting)
                {
                    Vector3 grip = b + u * (.86f + seat) - r * .3f + f * .42f;
                    Vector3 fish = Spot.ToWorld(Fight.Fish.Pos); fish.y = Spot.SurfaceY + .05f;
                    _net.transform.SetPositionAndRotation(grip, Quaternion.LookRotation(fish - grip, u));
                    hum.SetDualHandAction(true, grip + _net.transform.forward * .1f, _handR, 1f, 1f, 9f, 12f, .16f);
                }
            }
        }

        // --- Fish ----------------------------------------------------------------------------------

        private FishVisual Take()
        {
            FishVisual v = _pool.Count > 0 ? _pool.Pop() : FishVisual.Create(transform);
            return v;
        }

        private void Recycle(FishVisual v) { if (v == null) return; v.gameObject.SetActive(false); _pool.Push(v); }

        private void DrawFish(FishPopulation water, FishingSpot spot, Dictionary<FishAgent, FishVisual> map, float dt)
        {
            float clarity = Mathf.Max(.15f, water.Conditions.Clarity), range = T.visibleDepthM * clarity;
            for (int i = 0; i < water.Fish.Count; i++)
            {
                FishAgent f = water.Fish[i];
                bool known = map.TryGetValue(f, out FishVisual v);
                // Big shapes show deeper than small ones.
                float fade = f.Pos.y <= 0f ? 1f : .92f * Mathf.Exp(-Mathf.Max(0f, f.Pos.y - .1f) / (range * Mathf.Clamp(.5f + f.LengthCm / 90f, .5f, 1.6f)));
                if (!known)
                {
                    if (map.Count >= T.maxVisibleFish || fade < .03f) continue;
                    v = map[f] = Take();
                    v.Show(f.Species, f.LengthCm, f.Golden);
                    v.transform.position = spot.ToWorld(f.Pos);
                }
                Vector3 p = spot.ToWorld(f.Pos);
                bool hooked = f.State == FishState.Hooked;
                bool jump = hooked && Fight != null && Fight.Fish == f && Fight.Jumping;
                if (!jump) p.y = Mathf.Min(p.y, spot.SurfaceY - f.LengthCm * .01f * f.Species.bodyHeight * .28f);
                v.transform.position = Vector3.Lerp(v.transform.position, p, 1f - Mathf.Exp(-(hooked ? 24f : 14f) * dt));
                float climb = jump ? Mathf.Sin(Time.time * 9f) * 38f : Mathf.Clamp(-f.Vel.y * 25f, -30f, 30f);
                float roll = jump ? Mathf.Sin(Time.time * 17f) * 55f : hooked && Fight != null && Fight.Fish == f ? Mathf.Lerp(62f, 0f, Mathf.Clamp01(Fight.Stamina * 3f)) : 0f;
                v.transform.rotation = Quaternion.Euler(0f, spot.Yaw + f.Yaw * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-climb, 0f, roll);
                float effort = jump ? 1f : hooked && Fight != null && Fight.Fish == f ? (Fight.Bursting ? .95f : .3f + .3f * Fight.Stamina) : Mathf.Clamp01(f.Vel.magnitude / Mathf.Max(.2f, f.Species.speed));
                v.Animate(effort, 0f, spot.SurfaceY, fade, dt);
            }
            _stale.Clear();
            foreach (KeyValuePair<FishAgent, FishVisual> kv in map) if (!water.Fish.Contains(kv.Key)) _stale.Add(kv.Key);
            foreach (FishAgent f in _stale) { Recycle(map[f]); map.Remove(f); }
        }

        private void TickAmbientView(FishPopulation w, FishingSpot spot, float dt)
        {
            _ambientEnv -= dt;
            if (_ambientEnv <= 0f) { _ambientEnv = 3f; w.Conditions = FishingEnvironment.Sample(spot.Loc); }
            DrawFish(w, spot, _ambientFish, dt);
        }
        private float _ambientEnv;

        private void ClearAmbientView()
        {
            foreach (FishVisual v in _ambientFish.Values) Recycle(v);
            _ambientFish.Clear();
        }

        // --- Catch showcase ---------------------------------------------------------------------------

        private void BeginShowcase()
        {
            if (_net != null) _net.SetActive(false);
            _heldFish = Take();
            _heldFish.Show(CaughtFish.Species, CaughtFish.LengthCm, CaughtFish.Golden);
            _heldFrom = Spot.ToWorld(CaughtFish.Pos);
            _heldFish.transform.position = _heldFrom;
            _releaseT = -1f;
            Splash(CaughtFish.Pos, CaughtFish.Kg > 1f);
            float big = Mathf.InverseLerp(40f, 200f, CaughtFish.LengthCm);
            Cam?.SetSportCameraOverride(true, Mathf.Lerp(2.1f, 4.4f, big), 9f, 46f, Spot.Yaw + 156f);
            _handsReady = false;
        }

        private void ShowcaseHands(Vector3 b, Vector3 f, Vector3 r, ProceduralHumanoid hum, float dt)
        {
            if (_heldFish == null) return;
            float len = CaughtFish.LengthCm * .01f, seat = Spot.Boat ? -.42f : 0f;
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stateTime / .8f));
            if (len < .42f) { HoldSmall(b, f, r, hum, len, seat, lift, dt); return; }
            // Big fish lie across both arms.
            float reach = Mathf.Clamp(len * .3f, .15f, .34f), body = len * CaughtFish.Species.bodyHeight * .5f;
            Vector3 hold = b + Vector3.up * (1.24f + seat + Mathf.Sin(Time.time * 1.8f) * .008f - Mathf.Min(.16f, len * .08f)) + f * (.46f + body * .4f);
            Vector3 at = Vector3.Lerp(_heldFrom, hold, lift) + Vector3.up * Mathf.Sin(lift * Mathf.PI) * .35f;
            _heldFish.transform.position = at;
            Quaternion across = Quaternion.LookRotation(r + Vector3.up * .08f, Vector3.up);
            _heldFish.transform.rotation = Quaternion.Slerp(Quaternion.LookRotation(-f, Vector3.up), across, lift) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 11f) * 4f * Mathf.Exp(-_stateTime * .4f));
            Vector3 under = Vector3.down * (body * .9f + .05f);
            Vector3 rh = hold + r * reach + under, lh = hold - r * reach + under;
            if (!_handsReady) { _handR = rh; _handL = lh; _handsReady = true; }
            float q = 1f - Mathf.Exp(-10f * dt);
            _handR = Vector3.Lerp(_handR, rh, q); _handL = Vector3.Lerp(_handL, lh, q);
            hum.SetDualHandAction(true, _handL, _handR, 1f, 1f, Mathf.Lerp(12f, -4f, lift), 6f, 0f);
            if (lift > .7f && hum.Grip != null)
            {
                // The fish lies on two open palms.
                hum.Grip.Hold(true, HandHold.Face(null, _handL + Vector3.up * .03f, Vector3.down));
                hum.Grip.Hold(false, HandHold.Face(null, _handR + Vector3.up * .03f, Vector3.down));
            }
            if (!Spot.Boat) hum.SetLocomotion(0f, true, 0f, f);
        }

        /// <summary>A small fish hangs from the raised right hand, side-on to the camera.</summary>
        private void HoldSmall(Vector3 b, Vector3 f, Vector3 r, ProceduralHumanoid hum, float len, float seat, float lift, float dt)
        {
            Vector3 hand = b + Vector3.up * (1.38f + seat + Mathf.Sin(Time.time * 1.8f) * .008f) + r * .27f + f * .42f;
            Vector3 centre = hand - Vector3.up * (len * .5f + .035f) + f * .02f;
            _heldFish.transform.position = Vector3.Lerp(_heldFrom, centre, lift) + Vector3.up * Mathf.Sin(lift * Mathf.PI) * .3f;
            float sway = Mathf.Sin(Time.time * 3.1f) * 5f + Mathf.Sin(Time.time * 13f) * 9f * Mathf.Exp(-_stateTime * .5f);
            _heldFish.transform.rotation = Quaternion.AngleAxis(sway, f) * Quaternion.LookRotation(Vector3.up, r);
            if (!_handsReady) { _handR = hand; _handL = b; _handsReady = true; }
            _handR = Vector3.Lerp(_handR, hand, 1f - Mathf.Exp(-10f * dt));
            hum.SetDualHandAction(true, b + Vector3.up * (.9f + seat) - r * .3f, _handR, 0f, 1f, -2f, 4f, 0f);
            hum.Grip?.Hold(false, HandHold.Fingers(.016f));
            if (!Spot.Boat) hum.SetLocomotion(0f, true, 0f, f);
        }

        private void EndShowcase(bool released)
        {
            if (Cam != null) { FrameAngler(Cam); Cam.SetSportCameraOverride(true, CamDistance, CamPitch, CamFov); }
            _handsReady = false;
            if (_heldFish == null) return;
            if (released) { _releaseT = 0f; _releaseFrom = _heldFish.transform.position; }
            else { Recycle(_heldFish); _heldFish = null; }
        }

        private void TickShowcase(float dt)
        {
            if (_heldFish == null) return;
            if (State == FishingState.Catch) { _heldFish.Animate(Mathf.Lerp(.7f, .12f, _stateTime / 4f), Mathf.Sin(Time.time * 5f) * .12f * Mathf.Exp(-_stateTime * .5f), Spot.SurfaceY, 1f, dt); return; }
            if (_releaseT < 0f) return;
            // Lowered to the water, then it kicks away.
            _releaseT += dt;
            float t = Mathf.Clamp01(_releaseT / .7f);
            Vector3 entry = Spot.Stand + Spot.Forward * (Spot.EdgeM + .5f); entry.y = Spot.SurfaceY - .1f;
            Vector3 p = Vector3.Lerp(_releaseFrom, entry, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * .3f;
            if (_releaseT > .7f) { float k = _releaseT - .7f; p = entry + Spot.Forward * (k * k * 2.4f + k * .5f) - Vector3.up * (k * .5f); }
            if (_releaseT - dt < .7f && _releaseT >= .7f) { GameFeelAudio.PlayWaterSplash(); Ring(entry, .8f); }
            _heldFish.transform.position = p;
            _heldFish.transform.rotation = Quaternion.Slerp(_heldFish.transform.rotation, Quaternion.LookRotation(Spot.Forward - Vector3.up * .3f), 1f - Mathf.Exp(-6f * dt));
            _heldFish.Animate(.8f, 0f, Spot.SurfaceY, Mathf.Clamp01(2.2f - _releaseT), dt);
            if (_releaseT > 2.2f) { Recycle(_heldFish); _heldFish = null; _releaseT = -1f; }
        }

        // --- Water effects --------------------------------------------------------------------------------

        private void Dip(float strength) => _dipVel += strength * 2.2f;

        private void Splash(Vector3 local, bool big)
        {
            if (Spot == null) return;
            Vector3 w = Spot.ToWorld(local);
            w.y = Spot.SurfaceY;
            Ring(w, big ? 1.5f : .7f);
            if (big) { Ring(w, .8f); VisualEffectsManager.SpawnWaterSplash(w, bigDive: false); GameFeelAudio.PlayWaterSplash(); }
            else GameFeelAudio.SpawnBurst(w + Vector3.up * .05f, new Color(.82f, .92f, .96f), 4, .22f);
        }

        private void Ring(Vector3 at, float size)
        {
            Ripple oldest = null;
            foreach (Ripple r in _ripples) if (oldest == null || r.T > oldest.T) oldest = r;
            if (oldest == null) return;
            oldest.At = at; oldest.T = 0f; oldest.Size = size;
        }

        private void DrawRipple(Ripple r, float dt)
        {
            r.T += dt;
            float life = 1.1f + r.Size * .7f, k = r.T / life;
            r.Line.enabled = k < 1f;
            if (k >= 1f) return;
            float radius = r.Size * Mathf.Sqrt(k) + .03f;
            for (int i = 0; i < 25; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                r.Line.SetPosition(i, new Vector3(r.At.x + Mathf.Cos(a) * radius, Spot.SurfaceY + .012f, r.At.z + Mathf.Sin(a) * radius));
            }
            r.Line.startWidth = r.Line.endWidth = Mathf.Lerp(.03f, .012f, k) * (1f + r.Size * .5f);
            var c = new Color(.88f, .95f, .97f, .42f * (1f - k));
            r.Line.startColor = r.Line.endColor = c;
        }

        private void RingBell()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            float d = pm != null ? Vector3.Distance(pm.ActiveWorldPosition, Spot.Stand) : 99f;
            FishingAudio.Bell(Mathf.Lerp(1f, .12f, d / 60f));
        }

        // --- Keyboard ------------------------------------------------------------------------------------------

        private bool _keyHold;

        private void ReadKeyboard()
        {
            Keyboard k = Keyboard.current;
            if (k == null || FishingPanel.IsOpen) return;
            bool space = k.spaceKey.isPressed;
            if (space != _keyHold)
            {
                _keyHold = space;
                if (State == FishingState.Ready || State == FishingState.Charging) ChargeHeld = space;
                if (!space) ReelHeld = ChargeHeld = false;
            }
            if (space && (State == FishingState.Waiting || State == FishingState.Fight)) { ReelHeld = true; ChargeHeld = false; }
            if (k.eKey.wasPressedThisFrame || k.fKey.wasPressedThisFrame) { if (State == FishingState.Fight) TryNet(); else if (State == FishingState.Waiting) Strike(); }
            if (k.rKey.wasPressedThisFrame && State == FishingState.Waiting) PutDown();
            if (k.xKey.isPressed) ChangeDrag(Time.deltaTime * .5f);
            if (k.zKey.isPressed) ChangeDrag(-Time.deltaTime * .5f);
            float side = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            if (side != 0f || _keySide) { SideInput = side; _keySide = side != 0f; }
            if (State == FishingState.Catch && _stateTime > .8f)
            {
                if (k.digit1Key.wasPressedThisFrame) Decide(CatchDecision.Keep);
                else if (k.digit2Key.wasPressedThisFrame) Decide(CatchDecision.Freeze);
                else if (k.digit3Key.wasPressedThisFrame) Decide(CatchDecision.Release);
            }
        }
        private bool _keySide;
    }
}
