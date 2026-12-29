using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace OurWorld.Diving
{
    /// <summary>
    /// Diver's kit and speargun. The spear is a real projectile slowed by the water and tied to the gun; a hit fish
    /// fights on the line and has to be reeled in while it rests, or it tears free.
    /// </summary>
    [DefaultExecutionOrder(230)]
    public sealed class DiveHarpoon : MonoBehaviour
    {
        public enum State { Loaded, Flying, Fighting, Returning, Reloading }
        public State Now { get; private set; }
        public DiveFish Target { get; private set; }
        public DiveFish Hooked { get; private set; }
        public float TargetDistance { get; private set; }
        /// <summary>0 slack .. 1 tearing.</summary>
        public float Strain { get; private set; }
        public float LineOut => Vector3.Distance(_tip, Muzzle);
        public bool Surging => Now == State.Fighting && _surge;
        public Vector3? AimPoint { get; private set; }
        public float Range => FishingSimulationEconomy.CurrentHarpoonRange;
        public bool ReelHeld;

        private static DiveTuning T => DiveTuning.Get;
        private static bool En => LocalizationService.IsEnglish;

        private Transform _gun, _spear;
        private LineRenderer _line;
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<GameObject> _gear = new List<GameObject>();
        private Material _mat, _lineMat;
        private Vector3 _tip, _dir;
        private float _speed, _flown, _clock, _surgeClock, _tear, _fightTime;
        private bool _surge, _returnReel;
        private int _gearLevel = -1;
        private bool _gearSpecial;
        private ProceduralHumanoid _body;

        private Vector3 Muzzle => _gun != null ? _gun.TransformPoint(new Vector3(0f, .035f, .82f)) : transform.position;

        private void Start()
        {
            _mat = new Material(Resources.Load<Shader>("Diving/DiveCreature")) { name = "DiveGear" };
            _lineMat = new Material(Resources.Load<Shader>("Diving/DiveCreature")) { name = "SpearLine" };
            _owned.Add(_mat); _owned.Add(_lineMat);
            var g = new DiveMesh();
            Color dark = new Color(.10f, .11f, .13f), steel = new Color(.62f, .65f, .68f), accent = new Color(.92f, .45f, .12f);
            g.Branch(new[] { new Vector3(0f, .012f, -.22f), new Vector3(0f, .012f, .2f), new Vector3(0f, .012f, .8f) }, .019f, .015f, dark, dark, 8);
            g.Box(new Vector3(0f, -.055f, -.02f), new Vector3(.026f, .11f, .042f), dark);
            g.Box(new Vector3(0f, -.03f, .05f), new Vector3(.01f, .04f, .05f), steel);
            g.Box(new Vector3(0f, .012f, .81f), new Vector3(.07f, .035f, .035f), accent);
            foreach (float s in new[] { -1f, 1f }) g.Branch(new[] { new Vector3(s * .032f, .014f, .81f), new Vector3(s * .02f, .04f, .4f), new Vector3(0f, .042f, .08f) }, .009f, .008f, accent, accent * .7f, 5);
            g.Branch(new[] { new Vector3(0f, -.05f, .15f), new Vector3(0f, -.05f, .2f) }, .035f, .035f, steel, dark, 10);
            _gun = Make("Speargun", null, g);
            var sp = new DiveMesh();
            sp.Branch(new[] { new Vector3(0f, 0f, -.95f), new Vector3(0f, 0f, -.4f), new Vector3(0f, 0f, -.03f), Vector3.zero }, .0045f, .0045f, steel, steel * 1.2f, 5);
            sp.Branch(new[] { new Vector3(0f, .002f, -.05f), new Vector3(0f, .02f, -.13f) }, .003f, .002f, steel, steel, 4);
            _spear = Make("Spear", null, sp);
            _line = new GameObject("SpearLine").AddComponent<LineRenderer>();
            _line.transform.SetParent(transform, false);
            _line.sharedMaterial = _lineMat; _line.positionCount = 12; _line.widthMultiplier = .008f; _line.startColor = _line.endColor = new Color(.9f, .85f, .5f);
            _line.shadowCastingMode = ShadowCastingMode.Off; _line.useWorldSpace = true; _line.enabled = false;
            _gun.gameObject.SetActive(false); _spear.gameObject.SetActive(false);
        }

        private Transform Make(string name, Transform parent, DiveMesh mesh)
        {
            Mesh m = mesh.Build(name); _owned.Add(m);
            var go = new GameObject(name); go.transform.SetParent(parent != null ? parent : transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }

        private void OnDestroy() { foreach (Object o in _owned) if (o != null) Destroy(o); }

        // --- Mask, snorkel, fins, tank ---------------------------------------------------

        private void Dress(ProceduralHumanoid h)
        {
            int level = FishingSimulationEconomy.ScubaLevel;
            bool special = FishingSimulationEconomy.HasSpecialTank;
            if (_gearLevel == level && _gearSpecial == special && _body == h && _gear.Count > 0) return;
            Undress();
            _gearLevel = level; _gearSpecial = special; _body = h;
            bool hasTank = special || level >= T.firstTankLevel;
            Color rubber = new Color(.06f, .065f, .075f), glass = new Color(.45f, .75f, .85f), accent = special ? new Color(.98f, .78f, .14f) : level >= 3 ? new Color(.95f, .75f, .1f) : new Color(.1f, .55f, .75f);
            var mask = new DiveMesh();
            mask.Box(new Vector3(0f, .125f, .118f), new Vector3(.17f, .085f, .035f), rubber);
            mask.Box(new Vector3(0f, .13f, .137f), new Vector3(.145f, .058f, .006f), glass);
            foreach (float s in new[] { -1f, 1f }) mask.Box(new Vector3(s * .092f, .13f, .04f), new Vector3(.01f, .024f, .17f), rubber);
            mask.Box(new Vector3(0f, .13f, -.05f), new Vector3(.17f, .024f, .01f), rubber);
            if (!hasTank) mask.Branch(new[] { new Vector3(.03f, .045f, .13f), new Vector3(.105f, .05f, .1f), new Vector3(.125f, .16f, .03f), new Vector3(.12f, .36f, -.02f) }, .011f, .012f, rubber, accent, 7);
            else { mask.Blob(new Vector3(0f, .045f, .145f), new Vector3(.036f, .03f, .03f), accent, rubber, 0f, 1, 6, 9); mask.Branch(new[] { new Vector3(.03f, .045f, .14f), new Vector3(.15f, .02f, .06f), new Vector3(.12f, -.06f, -.14f) }, .011f, .011f, rubber, rubber, 6); }
            Wear(Make("DiveMask", h.HeadPivot, mask), HumanBodyBones.Head);
            if (level >= 2 || special)
                foreach (Transform foot in new[] { h.LeftAnklePivot, h.RightAnklePivot })
                {
                    if (foot == null) continue;
                    var fin = new DiveMesh();
                    fin.Blob(new Vector3(0f, -.055f, .06f), new Vector3(.055f, .045f, .14f), rubber, rubber, 0f, 1, 6, 9);
                    float len = level == 4 || special ? .48f : .38f; Color c = accent;
                    int a = fin.V(new Vector3(-.05f, -.06f, .14f), rubber), b = fin.V(new Vector3(.05f, -.06f, .14f), rubber), e = fin.V(new Vector3(.115f, -.065f, .14f + len), c), d = fin.V(new Vector3(-.115f, -.065f, .14f + len), c);
                    fin.Q(a, b, e, d);
                    foreach (float s in new[] { -1f, 1f }) fin.Branch(new[] { new Vector3(s * .05f, -.058f, .12f), new Vector3(s * .115f, -.062f, .14f + len) }, .009f, .005f, rubber, rubber, 4);
                    Wear(Make("Fin", foot, fin), foot == h.LeftAnklePivot ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                }
            if (special && h.SpinePivot != null)
            {
                GameObject tankPrefab = Resources.Load<GameObject>("Diving/SpecialScubaTank");
                if (tankPrefab != null)
                {
                    GameObject tankGo = Instantiate(tankPrefab, h.SpinePivot, false);
                    tankGo.name = "SpecialScubaTank";
                    tankGo.transform.localPosition = Vector3.zero;
                    tankGo.transform.localRotation = Quaternion.identity;
                    foreach (MeshRenderer mr in tankGo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.sharedMaterial = _mat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                    Wear(tankGo.transform, HumanBodyBones.Spine);
                    return;
                }
            }
            if (hasTank && h.SpinePivot != null)
            {
                var tank = new DiveMesh();
                foreach (float s in level == 4 || special ? new[] { -.085f, .085f } : new[] { 0f })
                {
                    tank.At = Matrix4x4.Translate(new Vector3(s, .02f, -.235f));
                    tank.Lathe(new[] { new Vector2(.001f, -.02f), new Vector2(.07f, 0f), new Vector2(.078f, .04f), new Vector2(.078f, .42f), new Vector2(.05f, .48f), new Vector2(.02f, .5f), new Vector2(.02f, .54f), new Vector2(.001f, .54f) }, accent, 14, new Color(.85f, .87f, .88f));
                }
                tank.At = Matrix4x4.identity;
                foreach (float y in new[] { .14f, .32f }) tank.Box(new Vector3(0f, y, -.15f), new Vector3(.27f, .035f, .03f), rubber);
                foreach (float s in new[] { -1f, 1f }) tank.Branch(new[] { new Vector3(s * .11f, .46f, -.14f), new Vector3(s * .12f, .5f, 0f), new Vector3(s * .12f, .36f, .135f), new Vector3(s * .13f, .12f, .12f) }, .02f, .018f, rubber, rubber, 5);
                Wear(Make("Tank", h.SpinePivot, tank), HumanBodyBones.Spine);
            }
        }

        /// <summary>The old rig's pivots do not follow the skinned body's own swim clips, so the gear floated beside the diver.</summary>
        private void Wear(Transform gear, HumanBodyBones joint)
        {
            _gear.Add(gear.gameObject);
            MixamoPoseRetargeter skin = Skin();
            if (skin != null && skin.isActiveAndEnabled) skin.Wear(gear, joint);
        }

        private MixamoPoseRetargeter Skin()
        {
            if (_skin == null && _body != null) _skin = _body.GetComponentInParent<MixamoPoseRetargeter>() ?? _body.GetComponentInChildren<MixamoPoseRetargeter>() ?? DiveSystem.Instance.Foot.GetComponentInChildren<MixamoPoseRetargeter>();
            return _skin;
        }

        private void Undress() { foreach (GameObject g in _gear) if (g != null) Destroy(g); _gear.Clear(); _gearLevel = -1; _gearSpecial = false; }

        // --- Shooting ----------------------------------------------------------------------

        public void Fire()
        {
            DiveSystem d = DiveSystem.Instance;
            Camera cam = Camera.main;
            if (Now != State.Loaded || d == null || !d.IsDiving || cam == null || _gun == null) return;
            Vector3 from = Muzzle;
            Vector3 aim = Target != null ? Target.Pos : cam.transform.position + cam.transform.forward * AimDistance(cam);
            _dir = (aim - from).normalized;
            _tip = from; _flown = 0f; _speed = DiveTuning.At(T.spearSpeed, FishingSimulationEconomy.HarpoonLevel) * (FishingSimulationEconomy.HasSpecialTank ? 1.25f : 1f);
            Now = State.Flying;
            DiveAudio.Shot();
            d.View.Bubbles(from, 6, .1f);
            d.Life.Startle(from, T.scareRadius * .8f, 1.2f);
        }

        private float AimDistance(Camera cam)
        {
            Vector3 o = cam.transform.position;
            float start = Vector3.Distance(o, DiveSystem.Instance.Centre) + .6f;
            return Physics.Raycast(o + cam.transform.forward * start, cam.transform.forward, out RaycastHit h, Range, ~0, QueryTriggerInteraction.Ignore) ? start + h.distance : start + Range * .8f;
        }

        public void Cancel()
        {
            if (Hooked != null) { DiveSystem.Instance.Life.Remove(Hooked); Hooked = null; }
            Target = null; Strain = 0f; Now = State.Loaded; ReelHeld = false; AimPoint = null;
            if (_line != null) _line.enabled = false;
        }

        private void FindTarget(DiveSystem d, Camera cam)
        {
            Target = null;
            float best = float.MaxValue;
            Vector3 o = cam.transform.position, f = cam.transform.forward;
            foreach (DiveFish fish in d.Life.Fish)
            {
                Vector3 to = fish.Pos - o;
                float along = Vector3.Dot(to, f), range = Vector3.Distance(fish.Pos, Muzzle);
                if (along < 1f || range > Range || Vector3.Dot(fish.Pos - d.Centre, f) < .4f) continue;
                float miss = (to - f * along).magnitude - fish.LengthCm * .004f - along * Mathf.Tan(T.aimAssistDegrees * Mathf.Deg2Rad);
                if (miss > 0f || range + miss * 4f > best) continue;
                if (Physics.Linecast(Muzzle, fish.Pos, ~0, QueryTriggerInteraction.Ignore)) continue;
                best = range + miss * 4f; Target = fish; TargetDistance = range;
            }
        }

        private void Update()
        {
            DiveSystem d = DiveSystem.Instance;
            if (d == null || _gun == null) return;
            bool on = d.IsDiving;
            DiveAudio.Tick(on, d.HasTank, d.Air01, on ? Mathf.Clamp01(d.Velocity.magnitude / 4f) : 0f);
            bool wet = d.Foot != null && d.Foot.IsSwimming && (on || d.AtSurface);
            if (wet) Dress(d.Foot.Humanoid); else if (_gear.Count > 0) Undress();
            if (_gun.gameObject.activeSelf != on) { _gun.gameObject.SetActive(on); _spear.gameObject.SetActive(on); }
            if (!on) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            InputHub input = InputHub.Instance;
            Keyboard kb = Keyboard.current;
            PlayerModeController mode = PlayerModeController.Instance;
            bool free = mode != null && !mode.IsModalLocked;
            if (free && kb != null && kb.fKey.wasPressedThisFrame) Fire();
            bool reel = free && (ReelHeld || input != null && input.AttackHeld || kb != null && kb.fKey.isPressed);
            Camera cam = Camera.main;
            if (cam == null) return;
            if (Now == State.Loaded) FindTarget(d, cam); else Target = null;
            AimPoint = Hooked != null ? Hooked.Pos : Now == State.Flying ? _tip : cam.transform.position + cam.transform.forward * (Vector3.Distance(cam.transform.position, d.Centre) + 7f);
            d.LinePull = Vector3.zero;
            switch (Now)
            {
                case State.Flying: Fly(d, dt); break;
                case State.Fighting: Fight(d, reel, dt); break;
                case State.Returning:
                    Vector3 home = Muzzle - _tip;
                    float step = 11f * dt;
                    if (home.magnitude <= step) { Now = State.Reloading; _clock = T.reloadSeconds * (FishingSimulationEconomy.HasSpecialTank ? 0.55f : 1f); DiveAudio.Reload(); } else _tip += home.normalized * step;
                    break;
                case State.Reloading:
                    _clock -= dt;
                    if (_clock <= 0f) Now = State.Loaded;
                    break;
            }
        }

        private void Fly(DiveSystem d, float dt)
        {
            _speed *= Mathf.Exp(-T.spearDrag * dt * (1f + _speed * .04f));
            Vector3 next = _tip + _dir * (_speed * dt) + Vector3.down * (.35f * dt * Mathf.Clamp01(_flown / 8f));
            float step = Vector3.Distance(_tip, next);
            DiveFish hit = null; float at = float.MaxValue;
            foreach (DiveFish f in d.Life.Fish)
            {
                if (!Touch(_tip, next, f.Tail, f.Nose, f.Radius, out float s) || s >= at) continue;
                at = s; hit = f;
            }
            bool wall = Physics.Raycast(_tip, _dir, out RaycastHit rock, step, ~0, QueryTriggerInteraction.Ignore) && (d.Foot == null || !rock.transform.IsChildOf(d.Foot.transform));
            if (hit != null && (!wall || at * step < rock.distance)) { _tip = Vector3.Lerp(_tip, next, at); Strike(d, hit); return; }
            if (wall)
            {
                _tip = rock.point;
                DiveAudio.Hit(); d.View.Silt(rock.point);
                d.Life.Startle(rock.point, T.scareRadius, 2.2f);
                Now = State.Returning;
                return;
            }
            _tip = next; _flown += step;
            if (_flown >= Range || _speed < 3f) { d.Life.Startle(_tip, T.scareRadius * .7f, 1.6f); Now = State.Returning; }
        }

        /// <summary>Closest approach of the spear's step to a fish's spine.</summary>
        public static bool Touch(Vector3 a, Vector3 b, Vector3 c, Vector3 e, float radius, out float at)
        {
            at = 0f;
            float best = float.MaxValue;
            for (int i = 0; i <= 4; i++)
            {
                Vector3 p = Vector3.Lerp(c, e, i / 4f), ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)), m = (a + ab * t - p).sqrMagnitude;
                if (m < best) { best = m; at = t; }
            }
            return best <= radius * radius;
        }

        private void Strike(DiveSystem d, DiveFish f)
        {
            Hooked = f;
            f.Speared = true;
            bool head = Vector3.Distance(_tip, f.Nose) < f.LengthCm * .0028f;
            // A shot behind the gills stops the fish at once.
            f.Dead = head || f.Kg < 1.2f;
            f.Stamina = f.Dead ? 0f : 1f;
            Strain = 0f; _tear = 0f; _surge = !f.Dead; _surgeClock = 1.2f; _fightTime = 0f;
            Now = State.Fighting;
            DiveAudio.Hit();
            d.View.Bubbles(f.Pos, 8, .2f);
            d.Life.Startle(f.Pos, T.scareRadius * 1.3f, 2.6f);
            Camera.main?.GetComponent<OurWorld.CameraSystem.ThirdPersonCameraRig>()?.AddShake(.05f, .15f);
            if (!f.Dead && f.Kg > 3f) PlayerModeController.Instance?.RaiseStatusMessage(En ? "Fish on! Reel while it rests, let it run when it pulls." : "Balık vuruldu! Çekerken bırak, dinlenirken ip topla.");
        }

        private void Fight(DiveSystem d, bool reel, float dt)
        {
            DiveFish f = Hooked;
            _fightTime += dt;
            float hold = DiveTuning.At(T.spearHoldKg, FishingSimulationEconomy.HarpoonLevel), heavy = Mathf.Clamp(f.Kg / hold, .05f, 3f);
            _surgeClock -= dt;
            if (_surgeClock <= 0f) { _surge = !_surge && f.Stamina > .05f; _surgeClock = _surge ? Random.Range(.8f, 1.9f) : Random.Range(1.2f, 2.4f); }
            f.Stamina = Mathf.Max(0f, f.Stamina - dt * (_surge ? .14f : .05f) / Mathf.Clamp(heavy + .35f, .5f, 2.2f));
            float force = _surge ? Mathf.Lerp(.35f, 1f, f.Stamina) : .15f * f.Stamina;
            Vector3 toGun = Muzzle - f.Pos;
            float dist = toGun.magnitude;
            Vector3 away = (-toGun.normalized + new Vector3(Mathf.Sin(Time.time * 2.3f), Mathf.Sin(Time.time * 1.7f) * .4f, Mathf.Cos(Time.time * 1.9f)) * .7f).normalized;
            Vector3 v = away * (force * Mathf.Lerp(2.2f, 4.4f, Mathf.Clamp01(f.Speed / 3.5f)));
            if (reel) v += toGun.normalized * (T.reelSpeed * Mathf.Clamp(1.2f - heavy * .3f - force * .5f, .3f, 1.2f));
            // End of the line: the diver is towed instead.
            if (dist > Range && Vector3.Dot(v, toGun) < 0f) v = Vector3.ProjectOnPlane(v, toGun.normalized) + toGun.normalized * .4f;
            bool taut = reel || dist > Range * .96f;
            float load = taut ? force * heavy * (reel ? 1.35f : .9f) : force * heavy * .15f;
            Strain = Mathf.MoveTowards(Strain, Mathf.Clamp01(load), (load > Strain ? 1.4f : 1.9f) * dt);
            if (taut && force > .2f) d.LinePull = -toGun.normalized * Mathf.Min(5.5f, force * f.Kg * .22f);
            _tear = Strain > .92f ? _tear + dt : Mathf.Max(0f, _tear - dt * .7f);
            f.Vel = Vector3.Lerp(f.Vel, v, 1f - Mathf.Exp(-5f * dt));
            Vector3 np = f.Pos + f.Vel * dt;
            np.y = Mathf.Clamp(np.y, f.Floor + .15f, d.SurfaceY - .4f);
            f.Pos = np;
            Quaternion keep = f.Tr.rotation;
            d.Life.Pose(f, 0f, f.Dead ? 0f : .25f + force * .75f, dt);
            if (f.Dead) f.Tr.rotation = Quaternion.Slerp(keep, Quaternion.LookRotation(toGun.sqrMagnitude > .01f ? toGun : Vector3.forward) * Quaternion.Euler(0f, 0f, 80f), 1f - Mathf.Exp(-2f * dt));
            _tip = f.Pos + f.Tr.forward * (f.LengthCm * .0012f);
            if (_tear > T.tearSeconds)
            {
                f.Speared = false; f.Fear = 4f; f.Flee = away; Hooked = null; Strain = 0f; Now = State.Returning;
                PlayerModeController.Instance?.RaiseStatusMessage(En ? "The spear tore out. Slack off while the fish pulls." : "Zıpkın sıyrıldı. Balık asılırken ipi boşla.");
                return;
            }
            if (dist > 1.15f) return;
            Hooked = null; Strain = 0f;
            Now = State.Reloading; _clock = T.reloadSeconds;
            DiveAudio.Reload();
            d.Caught(f);
            d.Life.Remove(f);
        }

        private void LateUpdate()
        {
            DiveSystem d = DiveSystem.Instance;
            if (d == null || !d.IsDiving || _gun == null || _body == null) return;
            Transform arm = _body.RightForearm;
            MixamoPoseRetargeter skin = Skin();
            Transform hand = skin != null && skin.isActiveAndEnabled ? _skin.MixamoRightHand : null;
            Vector3 palm = hand != null ? hand.position + (hand.position - hand.parent.position).normalized * .085f : arm != null ? arm.TransformPoint(Vector3.down * .3f) : d.Centre;
            Vector3 aim = AimPoint.HasValue ? AimPoint.Value - palm : d.Foot.transform.forward;
            if (aim.sqrMagnitude < .01f) aim = d.Foot.transform.forward;
            _gun.SetPositionAndRotation(palm, Quaternion.LookRotation(aim) * Quaternion.Euler(_kick, 0f, 0f));
            _kick = Mathf.Lerp(_kick, Now == State.Flying ? -9f : 0f, 1f - Mathf.Exp(-14f * Time.deltaTime));
            Vector3 muzzle = Muzzle;
            bool loose = Now == State.Flying || Now == State.Fighting || Now == State.Returning;
            if (loose) _spear.SetPositionAndRotation(_tip, Quaternion.LookRotation(Now == State.Returning ? _tip - muzzle + _gun.forward * .01f : Now == State.Fighting ? (_tip - muzzle).normalized + _gun.forward * .01f : _dir));
            else
            {
                float slide = Now == State.Reloading ? Mathf.Clamp01(_clock / T.reloadSeconds) * .4f : 0f;
                _spear.SetPositionAndRotation(muzzle + _gun.forward * (.12f + slide), _gun.rotation);
            }
            _line.enabled = loose;
            if (!loose) return;
            Vector3 end = _spear.TransformPoint(new Vector3(0f, 0f, -.95f));
            if (Now == State.Fighting) end = _tip;
            float sag = Now == State.Fighting && Strain > .15f ? .02f : Mathf.Min(1.1f, Vector3.Distance(muzzle, end) * .12f);
            for (int i = 0; i < 12; i++)
            {
                float k = i / 11f;
                _line.SetPosition(i, Vector3.Lerp(muzzle, end, k) + (Vector3.down * sag + _gun.right * (Mathf.Sin(k * 9f + Time.time * 2f) * sag * .25f)) * (4f * k * (1f - k)));
            }
        }
        private float _kick;
        private MixamoPoseRetargeter _skin;
    }
}
