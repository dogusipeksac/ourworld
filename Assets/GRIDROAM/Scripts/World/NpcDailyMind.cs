using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// What a passer-by does besides walking from one point to the next: stops to chat with somebody they meet, sits down on a free bench,
    /// looks into a shop window, checks the phone, takes a picture of the view and nods to people going the other way.
    /// One small object per person; the owner calls <see cref="Tick"/> and walks on by itself whenever that returns false.
    /// </summary>
    public sealed class NpcDailyMind
    {
        public enum Doing { Nothing, GoingToChat, Listening, Chatting, Phone, Photo, WatchingEvent, GoingToWindow, Window, GoingToBench, TurningToSit, SittingDown, Seated, StandingUp }

        private static readonly List<NpcDailyMind> Minds = new List<NpcDailyMind>(128);
        private static readonly List<Vector3> Shops = new List<Vector3>(96);
        private static readonly Vector3[] Views = { new Vector3(0f, 9f, 142f), new Vector3(-192f, .5f, 0f) };
        private static readonly Dictionary<int, float> BadBench = new Dictionary<int, float>();
        private static float _shopsAt, _lineAt;
        private static int _sweep;

        private readonly Transform _self;
        private readonly Rigidbody _rb;
        private readonly ProceduralHumanoid _hum;
        private readonly string _name;
        private readonly float _speed, _bubble, _social, _tired, _phoneLove;
        private readonly bool _short;                                            // joggers and children only greet

        private Doing _doing;
        private float _clock, _length, _nextIdea, _nextGreet, _greetClock, _speedNow, _turnAt, _chatAgain, _lookAgain;
        private NpcDailyMind _with;
        private bool _leads, _phoneSeated, _dirty;
        private int _turn;
        private int _seenEvent = -1;
        private float _nextEventCheck;
        private string _answer;
        private Vector3 _goal, _look, _seatFrom, _standAt, _closeMark;
        private float _closeMarkAt;
        private Quaternion _seatTurn;
        private SeatInteractable _seat;
        private float _seatFloor;
        private HandTool _phone;
        private float _phoneElapsed, _phoneLeft, _phoneAgain;
        private bool _photoOut;

        public Doing Now => _doing;
        public bool Seated => _doing >= Doing.TurningToSit;
        /// <summary>The head is following somebody or something this mind chose.</summary>
        public bool Looking => _greetClock > 0f || _doing != Doing.Nothing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Minds.Clear(); Shops.Clear(); BadBench.Clear(); _shopsAt = _lineAt = 0f; _sweep = 0; }

        public NpcDailyMind(Transform self, Rigidbody rb, ProceduralHumanoid hum, string name, float speed, float bubbleHeight, bool elder, bool greetOnly)
        {
            _self = self; _rb = rb; _hum = hum; _name = name; _speed = speed; _bubble = bubbleHeight; _short = greetOnly;
            // Everybody has a character: some talk to the whole street, some live in their phone, some need every bench.
            var dice = new System.Random((name ?? "").GetHashCode() * 31 + Minds.Count);
            _social = .5f + (float)dice.NextDouble() * (elder ? 1.6f : 1f);
            _tired = (elder ? 1.5f : .35f) + (float)dice.NextDouble() * .7f;
            _phoneLove = elder ? .15f : .3f + (float)dice.NextDouble();
            _nextIdea = 3f + (float)dice.NextDouble() * 14f;
            Minds.Add(this);
        }

        /// <summary>The mind of this body, if it has one.</summary>
        public static NpcDailyMind Of(Transform body) => Minds.Find(m => m._self == body);

        /// <summary>True while this mind moves or poses the body itself.</summary>
        public bool Tick(float dt, Vector3 player, float playerSq, bool raining)
        {
            Sweep();
            float now = Time.time;
            if (_greetClock > 0f && (_greetClock -= dt) <= 0f && _doing == Doing.Nothing) _hum.SetLookAtPoint(false, Vector3.zero);
            if (_doing == Doing.Nothing)
            {
                if (now > _nextGreet) Greet(now);
                if (_short || raining || playerSq > 50f * 50f) return false;
                if (now >= _nextEventCheck)
                {
                    _nextEventCheck = now + 1.2f;
                    if (NoticeGathering()) return true;
                }
                if ((_nextIdea -= dt) > 0f) return false;
                _nextIdea = Random.Range(7f, 17f);
                if (!HaveIdea(now)) return false;
            }
            else if (raining) { if (!Seated) { Cancel(); return false; } if (_doing == Doing.Seated) _length = 0f; }

            _clock += dt;
            switch (_doing)
            {
                case Doing.GoingToChat: GoToChat(dt); break;
                case Doing.Listening:                                             // the other one is on the way here
                    if (_with == null || _with._with != this || _clock > 9f) { Cancel(); break; }
                    Stand(dt, _with._self.position);
                    break;
                case Doing.Chatting: Chat(dt, player, playerSq); break;
                case Doing.Phone:
                case Doing.Photo:
                    if (_clock > _length) { Cancel(); break; }
                    // Turn first, then raise it: nobody films the scenery on the way round.
                    if (Stand(dt, _look) && !_dirty && _clock < 2.5f) { _length += dt; break; }
                    HoldPhone(dt, _length - _clock);
                    break;
                case Doing.WatchingEvent:
                    var gathering = DynamicStreetEventManager.Instance;
                    if (gathering == null || !gathering.Gathering || gathering.EventNumber != _seenEvent || _clock >= _length)
                    {
                        Cancel();
                        break;
                    }
                    Stand(dt, _look);
                    _hum.SetLookAtPoint(true, _look + Vector3.up * 1.3f);
                    break;
                case Doing.GoingToWindow:
                    if (_clock > 12f) Cancel();
                    else if (Walk(dt, _goal, .4f, out bool shut)) { _doing = Doing.Window; _clock = 0f; }
                    else if (shut) Cancel();
                    break;
                case Doing.Window:
                    if (_clock > _length) { Cancel(); break; }
                    Stand(dt, _look);
                    if (_clock > _turnAt) { _turnAt = _clock + Random.Range(1.4f, 2.8f); _goal = _look + _self.right * Random.Range(-.9f, .9f) + Vector3.up * Random.Range(-.4f, .3f); }
                    _hum.SetLookAtPoint(true, _goal);
                    break;
                default: Sit(dt, player, playerSq); break;
            }
            return _doing != Doing.Nothing;
        }

        /// <summary>Somebody speaks to this person: stop what they do, but nobody has to get up from a bench for it.</summary>
        public void Interrupt()
        {
            if (_doing == Doing.Seated) { _length = Mathf.Max(_length, _clock + 8f); PutPhoneAway(); return; }
            if (!Seated) Cancel();
        }

        /// <summary>Drops everything at once: a blow, a car, the rain, or the owner switching the body off.</summary>
        public void Cancel()
        {
            if (_doing == Doing.Nothing) return;
            NpcDailyMind other = _with;
            _with = null;
            if (_seat != null)
            {
                if (_doing > Doing.TurningToSit)
                {
                    if (_hum != null && _hum.IsSitting) _hum.SetSitting(false);
                    _self.position = _standAt;
                }
                _seat.SetOccupied(false);
                _seat = null;
            }
            _doing = Doing.Nothing; _speedNow = 0f; _closeMarkAt = 0f;
            _nextIdea = Mathf.Max(_nextIdea, Random.Range(6f, 14f));
            PutPhoneAway();
            if (_hum != null) _hum.SetLookAtPoint(false, Vector3.zero);
            if (other != null && other._with == this) other.Cancel();
        }

        // Bodies are switched off when the player walks away; whoever was on a bench then must not keep it for ever.
        private static void Sweep()
        {
            if (Minds.Count == 0) return;
            _sweep = (_sweep + 1) % Minds.Count;
            NpcDailyMind m = Minds[_sweep];
            if (m._self == null) { Minds.RemoveAt(_sweep); return; }
            if (m._doing != Doing.Nothing && !m._self.gameObject.activeInHierarchy) m.Cancel();
        }

        private void Begin(Doing what, float seconds)
        {
            _doing = what; _clock = 0f; _length = seconds; _turnAt = 0f; _turn = 0; _closeMarkAt = 0f;
        }

        // --- What to do next ---------------------------------------------------------------------

        private bool NoticeGathering()
        {
            var events = DynamicStreetEventManager.Instance;
            if (events == null || !events.Gathering || events.EventNumber == _seenEvent) return false;
            Vector3 pos = _self.position;
            Vector3 offset = events.ActiveEventTargetPos - pos;
            bool music = events.ActiveKind == StreetEventKind.StreetMusician;
            if (offset.sqrMagnitude > (music ? 144f : 64f) || offset.sqrMagnitude < 4f ||
                Mathf.Abs(offset.y) > 2f || (!music && Vector3.Dot(_self.forward, offset) <= 0f)) return false;
            if (NpcSmartNavigation.IsOnVehicleRoadway(pos, out _, out _, .5f) ||
                NpcSmartNavigation.IsInsideSportsCourt(pos, .45f) ||
                !NpcPathPlanner.LineFree(_self, pos, events.ActiveEventTargetPos, out _)) return false;
            _seenEvent = events.EventNumber;
            if (Random.value > Mathf.Clamp01(.25f + _social * .45f)) return false;
            _look = events.ActiveEventTargetPos;
            Begin(Doing.WatchingEvent, music ? Random.Range(5f, 11f) : Random.Range(2f, 5f));
            return true;
        }

        private bool HaveIdea(float now)
        {
            Vector3 pos = _self.position;
            if (NpcSmartNavigation.IsOnVehicleRoadway(pos, out _, out _, .4f) ||
                NpcPathPlanner.OverWater(pos) ||
                NpcSmartNavigation.IsInsideSportsCourt(pos, .45f)) return false;
            float chat = now > _chatAgain ? _social : 0f, bench = _tired * .8f, phone = _phoneLove * .45f, window = .8f;
            for (int tries = 0; tries < 3; tries++)
            {
                float pick = Random.value * (chat + bench + phone + window);
                if (pick < chat) { if (FindCompany(now, pos)) return true; chat = 0f; }
                else if (pick < chat + bench) { if (FindBench(now, pos)) return true; bench = 0f; }
                else if (pick < chat + bench + window) { if (FindWindow(pos)) return true; window = 0f; }
                else return TakePhone(pos);
            }
            return false;
        }

        private bool WaitingForBag => DynamicStreetEventManager.Instance != null &&
            DynamicStreetEventManager.Instance.WaitingForBag(_self);

        private bool FindCompany(float now, Vector3 pos)
        {
            NpcDailyMind best = null;
            float bestSq = 81f;
            foreach (NpcDailyMind m in Minds)
            {
                if (m == this || m._short || m._doing != Doing.Nothing || now < m._chatAgain || m._self == null || !m._self.gameObject.activeInHierarchy || !m._hum.isActiveAndEnabled) continue;
                if (m.WaitingForBag) continue;
                Vector3 to = m._self.position - pos;
                if (Mathf.Abs(to.y) > .6f || to.sqrMagnitude > bestSq || to.sqrMagnitude < .3f) continue;
                if (NpcSmartNavigation.IsOnVehicleRoadway(m._self.position, out _, out _, .4f) ||
                    NpcSmartNavigation.IsInsideSportsCourt(m._self.position, .45f) ||
                    !NpcPathPlanner.LineFree(_self, pos, m._self.position, out _)) continue;
                // Do not invite someone across a traffic lane just because there is no wall.
                bool crossesRoad = false;
                float distance = to.magnitude;
                for (float d = 1f; d < distance; d += 1f)
                {
                    if (!NpcSmartNavigation.IsOnVehicleRoadway(pos + to * (d / distance), out _, out _)) continue;
                    crossesRoad = true;
                    break;
                }
                if (crossesRoad) continue;
                best = m;
                bestSq = to.sqrMagnitude;
            }
            if (best == null) return false;
            _with = best; best._with = this; _leads = true; best._leads = false;
            float seconds = Random.Range(11f, 24f);
            Begin(Doing.GoingToChat, seconds); best.Begin(Doing.Listening, seconds);
            _hum.PlayWave();
            return true;
        }

        private bool FindBench(float now, Vector3 pos)
        {
            SeatInteractable best = null; float near = 12f * 12f;
            foreach (SeatInteractable s in SeatInteractable.All)
            {
                if (s == null || s.IsOccupied) continue;
                Vector3 p = s.SitPoint.position;
                float d = (p - pos).sqrMagnitude, up = p.y - pos.y;
                if (d >= near || up < .2f || up > .85f) continue;
                if (BadBench.TryGetValue(s.GetInstanceID(), out float until) && now < until) continue;
                if (s.GetComponentInParent<Rigidbody>() != null) continue;            // a seat in a car or on a bus
                near = d; best = s;
            }
            if (best == null) return false;
            // Sofas indoors are seats too: only what stands in the open belongs to everybody.
            if (Physics.Raycast(best.SitPoint.position + Vector3.up * .5f, Vector3.up, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { BadBench[best.GetInstanceID()] = now + 9999f; return false; }
            _seat = best;
            _seat.SetOccupied(true);
            Vector3 f = Forward(best.SitPoint);
            _goal = best.SitPoint.position + f * .55f;
            _goal.y = pos.y;
            _seatFloor = pos.y;
            if (Physics.Raycast(best.SitPoint.position + f * .47f + Vector3.up * .2f, Vector3.down, out RaycastHit hit, 1.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.point.y < best.SitPoint.position.y - .15f) _seatFloor = hit.point.y;
            _phoneSeated = Random.value < _phoneLove * .5f;
            Begin(Doing.GoingToBench, Random.Range(16f, 38f));
            return true;
        }

        private bool FindWindow(Vector3 pos)
        {
            if (Time.time > _shopsAt)
            {
                _shopsAt = Time.time + 180f;
                Shops.Clear();
                foreach (InteractableTrigger t in Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    string id = t.InteractableId;
                    if (!string.IsNullOrEmpty(id) && (id.StartsWith("shop_") || id.StartsWith("vendor_") || id.StartsWith("store_"))) Shops.Add(t.transform.position);
                }
            }
            foreach (Vector3 at in Shops)
            {
                Vector3 to = at - pos; float up = to.y; to.y = 0f;
                float d = to.magnitude;
                if (d > 11f || d < 1.4f || Mathf.Abs(up) > 2.2f || Vector3.Dot(to / d, _self.forward) < -.5f) continue;
                NpcPathPlanner.LineFree(_self, pos, pos + to, out float free);
                float walk = Mathf.Min(free, d) - .65f;
                if (d - free > 4f || walk < -.2f) continue;                              // something else stands between
                _goal = pos + to / d * Mathf.Max(0f, walk);
                if (NpcSmartNavigation.IsOnVehicleRoadway(_goal, out _, out _, .3f)) continue;
                _look = at; _look.y = pos.y + 1.3f;
                Begin(Doing.GoingToWindow, Random.Range(5f, 11f));
                return true;
            }
            return false;
        }

        private bool TakePhone(Vector3 pos)
        {
            foreach (Vector3 v in Views)
            {
                Vector3 to = v - pos; to.y = 0f;
                if (to.sqrMagnitude > 46f * 46f || to.sqrMagnitude < 36f) continue;
                _look = v;
                Begin(Doing.Photo, Random.Range(4f, 7f));
                return true;
            }
            _look = pos + _self.forward * 3f;
            Begin(Doing.Phone, Random.Range(5f, 12f));
            return true;
        }

        private void Greet(float now)
        {
            _nextGreet = now + .4f;
            Vector3 pos = _self.position;
            foreach (NpcDailyMind m in Minds)
            {
                if (m == this || m._self == null || m._doing != Doing.Nothing || m._greetClock > 0f || m._nextGreet > now + .4f || !m._self.gameObject.activeInHierarchy) continue;
                if (m.WaitingForBag) continue;
                Vector3 to = m._self.position - pos;
                if (to.sqrMagnitude > 3.2f * 3.2f || Mathf.Abs(to.y) > 1f || Vector3.Dot(to.normalized, _self.forward) < .55f || Vector3.Dot(m._self.forward, _self.forward) > .2f) continue;
                if (!NpcPathPlanner.LineFree(_self, pos, m._self.position, out _)) continue;
                _greetClock = m._greetClock = 1.7f;
                _nextGreet = now + 22f; m._nextGreet = now + 22f;
                _hum.SetLookAtPoint(true, m._self.position + Vector3.up * 1.5f);
                m._hum.SetLookAtPoint(true, pos + Vector3.up * 1.5f);
                if (_social > .9f) _hum.PlayWave();
                return;
            }
        }

        // --- Doing it --------------------------------------------------------------------------------

        private void GoToChat(float dt)
        {
            if (_with == null || _with._with != this || _clock > 9f) { Cancel(); return; }
            if (!Walk(dt, _with._self.position, 1.25f, out bool shut)) { if (shut) Cancel(); return; }
            float seconds = _length;
            Begin(Doing.Chatting, seconds); _with.Begin(Doing.Chatting, seconds);
        }

        private void Chat(float dt, Vector3 player, float playerSq)
        {
            if (_with == null || _with._with != this) { Cancel(); return; }
            if (NpcSmartNavigation.IsInsideSportsCourt(_self.position, .25f) || NpcSmartNavigation.IsInsideSportsCourt(_with._self.position, .25f)) { Cancel(); return; }
            Stand(dt, _with._self.position);
            // Somebody standing right next to them gets a look now and then; otherwise eyes stay on each other.
            bool glance = playerSq < 2.6f * 2.6f && Mathf.Repeat(_clock + (_leads ? 0f : 2.3f), 5f) < 1.2f;
            _hum.SetLookAtPoint(true, glance ? player + Vector3.up * 1.5f : _with._self.position + Vector3.up * 1.52f);
            if (!_leads) return;
            if (_clock > _length)
            {
                NpcDailyMind other = _with;
                float again = Time.time + Random.Range(45f, 90f);
                _chatAgain = again; other._chatAgain = again;
                (Random.value < .5f ? _hum : other._hum).PlayWave();
                Cancel();
                return;
            }
            if (_clock < _turnAt) return;
            NpcDailyMind speaker = (_turn & 1) == 0 ? this : _with;
            float time = Random.Range(2.4f, 3.8f);
            _turnAt = _clock + time + .35f;
            speaker._hum.SetTalking(true, time);
            if (playerSq < 15f * 15f)
            {
                bool en = LocalizationService.IsEnglish;
                if ((_turn & 1) == 0)
                {
                    _answer = null;
                    if (Time.time > _lineAt && NpcDialogueBrain.TryPickConversation(_self, en, null, out string a, out string b))
                    {
                        _answer = b; _lineAt = Time.time + 7f;
                        NpcSpeechBubbleManager.Say(_self, _name, a, time, NpcBubbleMood.Friendly, _bubble);
                    }
                }
                else if (!string.IsNullOrEmpty(_answer)) { NpcSpeechBubbleManager.Say(_with._self, _with._name, _answer, time, NpcBubbleMood.Friendly, _with._bubble); _answer = null; }
            }
            _turn++;
        }

        private void Sit(float dt, Vector3 player, float playerSq)
        {
            if (_seat == null) { Cancel(); return; }
            Transform sit = _seat.SitPoint;
            Vector3 f = Forward(sit);
            switch (_doing)
            {
                case Doing.GoingToBench:
                    if (_clock > 16f) { BadBench[_seat.GetInstanceID()] = Time.time + 60f; Cancel(); return; }
                    if (Walk(dt, _goal, .16f, out bool shut)) { _doing = Doing.TurningToSit; _clock = 0f; _seatTurn = _self.rotation; _standAt = _self.position; }
                    else if (shut) { BadBench[_seat.GetInstanceID()] = Time.time + 60f; Cancel(); }
                    return;
                case Doing.TurningToSit:
                    float t = Mathf.Clamp01(_clock / .5f);
                    _self.rotation = Quaternion.Slerp(_seatTurn, Quaternion.LookRotation(f), Mathf.SmoothStep(0f, 1f, t));
                    _hum.SetLocomotion(.6f * (1f - t), true, 0f);
                    if (t < 1f) return;
                    _doing = Doing.SittingDown; _clock = 0f; _seatFrom = _self.position; _seatTurn = _self.rotation;
                    _hum.SetLookAtPoint(false, Vector3.zero);
                    _hum.BeginSeatTransition(_seatFloor, true, .9f);
                    return;
                case Doing.SittingDown:
                    float d = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_clock / .9f));
                    _self.SetPositionAndRotation(Vector3.Lerp(_seatFrom, sit.position, d), Quaternion.Slerp(_seatTurn, sit.rotation, d));
                    _hum.SetLocomotion(0f, true, 0f);
                    if (_clock < .9f) return;
                    _doing = Doing.Seated; _clock = 0f; _turnAt = 1.5f; _lookAgain = 0f; _phoneAgain = 2f;
                    return;
                case Doing.Seated:
                    _hum.SetLocomotion(0f, true, 0f);
                    if (_clock > _length)
                    {
                        PutPhoneAway();
                        _hum.SetLookAtPoint(false, Vector3.zero);
                        _doing = Doing.StandingUp; _clock = 0f; _seatFrom = _self.position;
                        _hum.BeginSeatTransition(_seatFloor, false, .85f);
                        return;
                    }
                    // Somebody comes up: the phone goes back to the pocket and stays there until they have really left.
                    if (playerSq < (_dirty ? 9f : 16f)) _phoneAgain = _clock + 1.5f;
                    if (_phoneSeated && _clock > _phoneAgain && _clock < _length - 2f) { HoldPhone(dt, _length - 2f - _clock); return; }
                    if (_dirty) PutPhoneAway();
                    if (playerSq < 16f) { _hum.SetLookAtPoint(true, player + Vector3.up * 1.4f); return; }
                    if (_clock < _lookAgain) return;
                    _lookAgain = _clock + Random.Range(2f, 5f);                        // watches the street
                    _hum.SetLookAtPoint(true, _self.position + Vector3.up * Random.Range(.4f, 1.2f) + f * 6f + _self.right * Random.Range(-5f, 5f));
                    return;
                case Doing.StandingUp:
                    _self.position = Vector3.Lerp(_seatFrom, _standAt, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_clock / .85f)));
                    _hum.SetLocomotion(0f, true, 0f);
                    if (_clock < .85f || (_hum.IsSeatTransitionActive && _clock < 1.4f)) return;
                    Cancel();
                    _nextIdea = Random.Range(25f, 45f);
                    return;
            }
        }

        /// <summary>True when the place is reached.</summary>
        private bool Walk(float dt, Vector3 goal, float reach, out bool shut)
        {
            shut = false;
            Vector3 to = goal - _self.position; to.y = 0f;
            float left = to.magnitude;
            if (left < reach) { _speedNow = 0f; _hum.SetLocomotion(0f, true, 0f); return true; }
            Vector3 dir = to / left;
            if (left > .8f)
            {
                _closeMarkAt = 0f;
                NpcWay way = NpcPathPlanner.Steer(_self, goal, out dir, true, left > 2.2f);
                if (way == NpcWay.Blocked) { shut = true; _speedNow = 0f; NpcPathPlanner.ResetMotion(_self); _hum.SetLocomotion(0f, true, 0f); return false; }
                if (way == NpcWay.Thinking) { _speedNow = 0f; NpcPathPlanner.ResetMotion(_self); _hum.SetLocomotion(0f, true, 0f); return false; }
            }
            else
            {
                float now = Time.time;
                if (_closeMarkAt <= 0f) { _closeMark = _self.position; _closeMarkAt = now + 1.3f; }
                else if (now >= _closeMarkAt)
                {
                    Vector3 movedSince = _self.position - _closeMark; movedSince.y = 0f;
                    if (movedSince.sqrMagnitude < .06f) { shut = true; _speedNow = 0f; NpcPathPlanner.ResetMotion(_self); _hum.SetLocomotion(0f, true, 0f); return false; }
                    _closeMark = _self.position; _closeMarkAt = now + 1.3f;
                }
            }
            _speedNow = Mathf.MoveTowards(_speedNow, Mathf.Min(_speed, .5f + left), 4f * dt);
            Vector3 keep = dir;
            bool moved = NpcSmartNavigation.MoveActorSafely(_self, _rb, dir * Mathf.Min(left, _speedNow * dt), ref keep, false, left > .8f ? .29f : .2f);
            if (!moved)
            {
                _speedNow = 0f;
                NpcPathPlanner.ResetMotion(_self);
                _hum.SetLocomotion(0f, true, 0f);
                return false;
            }
            NpcPathPlanner.SettleOnGround(_self, dt);
            _self.rotation = Quaternion.Slerp(_self.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-8f * dt));
            _hum.SetLocomotion(NpcPathPlanner.ShownSpeed(_self, _speedNow, dt), true, 0f, dir);
            return false;
        }

        /// <summary>True while the body is still turning to <paramref name="face"/>.</summary>
        private bool Stand(float dt, Vector3 face)
        {
            _speedNow = 0f;
            NpcPathPlanner.SettleOnGround(_self, dt);
            Vector3 to = face - _self.position; to.y = 0f;
            bool turning = false;
            if (to.sqrMagnitude > .04f)
            {
                Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
                turning = Quaternion.Angle(_self.rotation, want) > 12f;
                _self.rotation = Quaternion.Slerp(_self.rotation, want, 1f - Mathf.Exp(-6f * dt));
            }
            _hum.SetLocomotion(turning ? .45f : 0f, true, 0f);
            return turning;
        }

        /// <summary>Seconds before the end at which the phone, or the phone and the second hand, start on their way down.</summary>
        internal const float PhoneDown = .45f, PhotoDown = .96f;

        private void HoldPhone(float dt, float remaining)
        {
            if (_phone == null)
            {
                Transform body = new GameObject("Mind_Phone").transform;
                body.SetParent(_self, false);
                ShopPropFactory.WorkPart(body, "Phone", Vector3.zero, new Vector3(.075f, .15f, .014f), new Color(.12f, .16f, .21f));
                ShopPropFactory.WorkPart(body, "Screen", Vector3.back * .008f, new Vector3(.066f, .128f, .003f), new Color(.40f, .74f, .85f));
                _phone = HandTool.On(body);
            }
            _phone.Hold();
            _dirty = true;
            _phoneElapsed += dt;
            _phoneLeft = remaining;
            _photoOut = _doing == Doing.Photo;
            PosePhone(_hum, _self, _phone, _phoneElapsed, remaining, _doing == Doing.Seated, _photoOut, _look);
        }

        // Both neighbourhood populations use the same local trajectory and palm contacts.
        internal static void PosePhone(ProceduralHumanoid hum, Transform body, HandTool tool,
            float elapsed, float remaining, bool seated, bool photo, Vector3 subject, bool watch = true)
        {
            Transform phone = tool.transform;
            float scale = Mathf.Max(.3f, hum.transform.lossyScale.y), elevation = 0f;
            if (photo)
            {
                // Camera, eye and landmark on one line, as far up as the arms and the neck go comfortably.
                Vector3 delta = subject - (body.position + Vector3.up * (1.54f * scale));
                elevation = Mathf.Clamp(Mathf.Atan2(delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg, -14f, 34f);
            }
            SamplePhone(elapsed, remaining, seated, photo, elevation, out Vector3 local, out float pitch, out float raised);
            Vector3 at = body.position + body.rotation * (local * scale);
            phone.SetPositionAndRotation(at, body.rotation * Quaternion.Euler(pitch, 0f, 0f));
            // The hand reaches the pocket empty and comes back with it.
            tool.Draw(Mathf.Clamp01((elapsed - .13f) / .08f) * Mathf.Clamp01((remaining - .05f) / .07f), Vector3.zero);
            float reach = Mathf.SmoothStep(0f, 1f, elapsed / .24f) * Mathf.SmoothStep(0f, 1f, remaining / .1f);

            // The second hand comes up once the screen clears the torso and leaves before the phone goes down.
            float support = photo ? Mathf.SmoothStep(0f, 1f, (elapsed - .45f) / .45f) * Mathf.SmoothStep(0f, 1f, (remaining - .5f) / (PhotoDown - .5f)) : 0f;
            Vector3 right = new Vector3(.018f * support, -.02f, 0f);
            Vector3 left = new Vector3(-.018f, -.030f, 0f);
            hum.SetDualHandAction(true, phone.TransformPoint(left), phone.TransformPoint(right),
                support, reach, (photo ? 2f : seated ? 7f : 10f) * raised, seated ? 17f * raised : 0f, 0f);
            hum.Grip?.Hold(false, HandHold.Rod(phone, right, Vector3.up, .028f, .01f, 1).Carried());
            if (support > .01f) hum.Grip?.Hold(true, HandHold.Rod(phone, left, Vector3.up, .028f, 0f, 1));
            if (watch) hum.SetLookAtPoint(true, at);
        }

        internal static void SamplePhone(float elapsed, float remaining, bool seated, bool photo, float elevation,
            out Vector3 position, out float pitch, out float raised)
        {
            raised = Mathf.SmoothStep(0f, 1f, (elapsed - .1f) / (photo ? .76f : .53f)) *
                     Mathf.SmoothStep(0f, 1f, (remaining - .05f) / (photo ? .6f : PhoneDown - .05f));
            float up = elevation * Mathf.Deg2Rad;
            Vector3 rest = seated ? new Vector3(.21f, .24f, .22f) : new Vector3(.23f, .84f, .10f);
            Vector3 target = photo ? new Vector3(.025f, 1.49f + .39f * Mathf.Sin(up), .06f + .39f * Mathf.Cos(up)) :
                seated ? new Vector3(.07f, .41f, .32f) : new Vector3(.08f, 1.18f, .34f);
            float breath = Mathf.Sin(elapsed * 1.65f);
            position = Vector3.Lerp(rest, target, raised);
            position.z += .075f * 4f * raised * (1f - raised);
            position.y += breath * (photo ? .002f : .005f) * raised;
            pitch = Mathf.Lerp(60f, (photo ? -elevation : seated ? 42f : 32f) + breath * .85f, raised);
        }

        private void PutPhoneAway()
        {
            if (!_dirty) return;
            _dirty = false;
            _phone.StowPhone(_hum, _self, _phoneElapsed, _phoneLeft, _hum != null && _hum.IsSitting, _photoOut, _look);
            _phoneElapsed = 0f;
        }

        private static Vector3 Forward(Transform t)
        {
            Vector3 f = t.forward; f.y = 0f;
            return f.sqrMagnitude > .001f ? f.normalized : Vector3.forward;
        }
    }
}
