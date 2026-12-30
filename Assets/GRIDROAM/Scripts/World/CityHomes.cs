using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Every apartment block and corner shop of the city can be entered. The blocks are shells; when the player goes through a door the rooms of
    /// that one house are built behind its own windows (see CityHomes.Rooms.cs) and taken away again when the player leaves.
    /// </summary>
    public sealed partial class CityHomes : MonoBehaviour
    {
        /// <summary>A door to the street and the part of the ground floor behind it, in the axes of the house: x along the front, +z to the street.</summary>
        private struct Unit
        {
            public Vector3 Origin;
            public float Yaw, X0, X1, Depth, DoorX, High;
            /// <summary>Panes in the front: left edge, right edge, bottom, top. The door of a shop is one of them.</summary>
            public Vector4[] Panes;
            public float PaneDepth;
            /// <summary>Middle of the window in the back wall, 0 without one.</summary>
            public float BackWindow;
            public string Trade;
            /// <summary>What the sign over the door says, where the caller wrote it.</summary>
            public string Sign;
            public int Hash;
            public Vector3 At(float x, float y, float z) => Origin + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(x, y, z);
        }

        public static CityHomes Instance { get; private set; }
        private static readonly List<Unit> Units = new List<Unit>(1200);
        private const float DoorReach = 2.3f;

        private InteractableTrigger _door, _exit;
        private int _near = -1, _inside = -1;
        private float _look;
        private bool _busy;
        private GameObject _rooms;
        private Vector3 _street;
        private float _streetYaw;
        private readonly List<Collider> _opened = new List<Collider>();
        private CanvasGroup _black;

        public static int DoorCount => Units.Count;
        /// <summary>For checks: where a door is, which way it faces and what is behind it (null for a home).</summary>
        public static (Vector3 at, float yaw, string trade) DoorAt(int i) => (Threshold(i), Units[i].Yaw, Units[i].Trade);
        public bool IsInside => _inside >= 0;
        public string InsideTrade => _inside >= 0 ? Units[_inside].Trade ?? "HOME" : null;
        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; Units.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_CityHomes").AddComponent<CityHomes>();
        }

        private void Awake()
        {
            Instance = this;
            _door = NewDoor(transform, "city_door", DoorReach);
            _door.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Restore();
            foreach (Object o in _owned) if (o != null) Destroy(o);
            if (Instance == this) Instance = null;
        }

        private static InteractableTrigger NewDoor(Transform parent, string id, float radius)
        {
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            InteractableTrigger t = go.AddComponent<InteractableTrigger>();
            t.Configure(InteractableKind.Door, id, "ui.btn.open", radius);
            t.MovesAtRuntime = true;
            return t;
        }

        // --- The doors ---------------------------------------------------------------------

        // The words on the signs are part of the models: right shop, left shop.
        private static readonly Dictionary<string, (string right, string left)> Signs = new Dictionary<string, (string, string)>
        {
            { "City_3AS", ("BERBER", "TUHAFIYE") }, { "City_3BS", ("OPTIK", "PASTANE") }, { "City_3CS", ("OPTIK", "KASAP") }, { "City_3DS", ("MARKET", "KAFE") }, { "City_3ES", ("BAKKAL", "BERBER") },
            { "City_4AS", ("TUHAFIYE", "MARKET") }, { "City_4BS", ("EMLAK", "MANAV") }, { "City_4CS", ("LOKANTA", "FIRIN") }, { "City_4DS", ("LOKANTA", "LOKANTA") }, { "City_4ES", ("KASAP", "KURUYEMIS") },
            { "City_5AS", ("TERZI", "KURUYEMIS") }, { "City_5BS", ("MANAV", "KASAP") }, { "City_5CS", ("KAFE", "KURUYEMIS") }, { "City_5DS", ("TERZI", "EMLAK") }, { "City_5ES", ("OPTIK", "MANAV") },
            { "Dist_AptA4", (null, "MARKET") }, { "Dist_AptA5", (null, "KASAP") }, { "Dist_AptB4", (null, "KAFE") }, { "Dist_AptB5", (null, "OPTIK") }, { "Dist_AptC4", (null, "MARKET") }, { "Dist_AptC5", (null, "LOKANTA") }
        };

        /// <summary>Called for every block that is placed. <paramref name="sign"/>: the name written over the right shop by the caller.</summary>
        public static void Register(string model, Vector3 pos, float yaw, float w, float d, Vector3 scale, string sign)
        {
            int hash = (int)(((uint)Mathf.RoundToInt(pos.x * 10f) * 73856093u ^ (uint)Mathf.RoundToInt(pos.z * 10f) * 19349663u) >> 5) & 0xFFFFFF;
            float half = w * .5f;
            var u = new Unit { Origin = pos, Yaw = yaw, Depth = d, Hash = hash, High = Mathf.Clamp(3.05f * scale.y, 2.75f, 3.3f) };
            if (model.StartsWith("Dist_Apt", System.StringComparison.Ordinal))
            {
                u.Sign = sign;
                Shop(u, scale, 3.9f, 6.6f, .2f, 2.95f, -.2f, half, Trade(sign) ?? "MARKET");
                u.Sign = null;
                Shop(u, scale, -4.3f, 5.8f, .7f, 2.95f, -half, -1.35f, Signs[model].left);
            }
            else if (Signs.TryGetValue(model, out var words))
            {
                Shop(u, scale, 2.45f, 4.6f, .25f, 2.6f, -.06f, half, words.right);
                Shop(u, scale, -3.15f, 3.3f, .6f, 2.6f, -half, -1.4f, words.left);
            }
            else
            {
                u.X0 = -half; u.X1 = half; u.DoorX = 0f; u.PaneDepth = .16f; u.BackWindow = 3f * scale.x;
                u.Panes = new[] { Pane(-3.3f, 1.6f, scale), Pane(3.3f, 1.6f, scale) };
                Units.Add(u);
            }

            static Vector4 Pane(float at, float wide, Vector3 s) => new Vector4((at - wide * .5f) * s.x, (at + wide * .5f) * s.x, 1.1f * s.y, 2.55f * s.y);
        }

        private static void Shop(Unit u, Vector3 s, float at, float wide, float door, float top, float x0, float x1, string trade)
        {
            float a = at - wide * .5f, dw = Mathf.Min(1f, wide * .36f), dc = a + wide * door;
            u.X0 = x0 * (Mathf.Abs(x0) > 3.9f ? 1f : s.x); u.X1 = x1 * (Mathf.Abs(x1) > 3.9f ? 1f : s.x);
            u.DoorX = dc * s.x; u.PaneDepth = .26f; u.Trade = trade; u.Hash = u.Hash * 31 + (int)(at * 7f) & 0xFFFFFF;
            var panes = new List<Vector4> { new Vector4((dc - dw * .5f) * s.x, (dc + dw * .5f) * s.x, 0f, top * s.y - .1f) };
            if (dc - dw * .5f - a > .5f) panes.Add(new Vector4((a + .1f) * s.x, (dc - dw * .5f - .04f) * s.x, .46f * s.y, top * s.y - .1f));
            if (a + wide - dc - dw * .5f > .5f) panes.Add(new Vector4((dc + dw * .5f + .04f) * s.x, (a + wide - .1f) * s.x, .46f * s.y, top * s.y - .1f));
            u.Panes = panes.ToArray();
            Units.Add(u);
        }

        private static string Trade(string sign)
        {
            if (string.IsNullOrEmpty(sign)) return null;
            string s = sign.ToUpperInvariant().Replace('İ', 'I').Replace('Ş', 'S').Replace('Ç', 'C').Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ğ', 'G');
            foreach (string t in Stock.Keys) if (s.Contains(t)) return t;
            if (s.Contains("BUFE") || s.Contains("CAY") || s.Contains("KAHVE") || s.Contains("SIMIT")) return "KAFE";
            if (s.Contains("KIRTASIYE")) return "KITAPEVI";
            if (s.Contains("BOREK")) return "FIRIN";
            if (s.Contains("OTO")) return "NALBUR";
            if (s.Contains("KONUT") || s.Contains("REZIDANS") || s.Contains("APARTMAN")) return "EMLAK";
            if (s.Contains("DONER") || s.Contains("KEBAP") || s.Contains("PIDE") || s.Contains("BALIK") || s.Contains("SOFRA")) return "LOKANTA";
            if (s.Contains("GIYIM") || s.Contains("BUTIK") || s.Contains("MODA")) return "TERZI";
            return "MARKET";
        }

        /// <summary>True on the ground floor of a block.</summary>
        public static bool Covers(float x, float z, float margin)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                Unit u = Units[i];
                float dx = x - u.Origin.x, dz = z - u.Origin.z;
                if (dx > 13f || dx < -13f || dz > 13f || dz < -13f) continue;
                float a = u.Yaw * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a), lx = dx * c - dz * s, lz = dx * s + dz * c;
                if (lx > u.X0 - margin && lx < u.X1 + margin && Mathf.Abs(lz) < u.Depth * .5f + margin) return true;
            }
            return false;
        }

        private void Update()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.FootController == null || _busy) return;
            if (IsInside)
            {
                // Taken elsewhere by a taxi, an arrest or a job
                Unit u = Units[_inside];
                Vector3 off = mode.ActiveWorldPosition - u.Origin; off.y = 0f;
                if (mode.IsDriving || off.sqrMagnitude > 18f * 18f) TakeAway();
                return;
            }
            if ((_look -= Time.deltaTime) > 0f) return;
            _look = .2f;
            int best = -1; float bestAt = DoorReach * DoorReach;
            if (!mode.IsDriving && !mode.IsSeated)
            {
                Vector3 p = mode.FootController.transform.position;
                for (int i = 0; i < Units.Count; i++)
                {
                    Vector3 o = Units[i].Origin;
                    if (Mathf.Abs(o.x - p.x) > 14f || Mathf.Abs(o.z - p.z) > 14f || Mathf.Abs(o.y - p.y) > 1.6f) continue;
                    float at = (Threshold(i) - p).sqrMagnitude;
                    if (at < bestAt) { bestAt = at; best = i; }
                }
            }
            if (best == _near) return;
            _near = best;
            if (best >= 0)
            {
                Unit u = Units[best];
                _door.transform.position = Threshold(best);
                if (u.Trade == null) _door.SetCustomPrompt("Kapıyı çal, içeri gir", "Knock and go in");
                else { Goods g = Stock[u.Trade]; _door.SetCustomPrompt($"{u.Sign ?? g.Tr} · İçeri gir", $"{u.Sign ?? g.En} · Go in"); }
            }
            _door.gameObject.SetActive(best >= 0);
        }

        private static Vector3 Threshold(int i) { Unit u = Units[i]; return u.At(u.DoorX, .1f, u.Depth * .5f + .35f); }

        /// <summary>Where the player goes back to; saved instead of the place in the rooms.</summary>
        public bool TryGetStreet(out Vector3 pos, out float yaw)
        {
            pos = _street; yaw = _streetYaw;
            return IsInside;
        }

        public bool HandleDoor(InteractableTrigger t)
        {
            if (t == null) return false;
            if (t == _door) { if (!_busy && _near >= 0) StartCoroutine(GoIn(_near)); return true; }
            if (t == _exit) { if (!_busy && IsInside) StartCoroutine(GoOut()); return true; }
            return false;
        }

        // --- In and out --------------------------------------------------------------------

        private IEnumerator GoIn(int index)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            _busy = true;
            _door.gameObject.SetActive(false); _near = -1;
            GameFeelAudio.PlayUiClick();
            yield return Fade(1f, .16f);
            if (mode == null || mode.CurrentMode != ControlMode.OnFoot) { yield return Fade(0f, .1f); _busy = false; yield break; }

            Unit u = Units[index];
            _street = mode.FootController.transform.position; _streetYaw = mode.FootController.transform.eulerAngles.y + 180f;
            // The block is one solid box (and any low sill/step boxes on the same LOD0 object); open all of them while somebody is in.
            foreach (Collider c in Physics.OverlapBox(u.At((u.X0 + u.X1) * .5f, 1.7f, 0f), new Vector3((u.X1 - u.X0) * .5f - .3f, 1f, u.Depth * .5f - .7f), Quaternion.Euler(0f, u.Yaw, 0f), Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (c.bounds.size.y > 4.5f && c.attachedRigidbody == null)
                    foreach (Collider part in c.gameObject.GetComponents<Collider>())
                        if (part.enabled && !part.isTrigger) { part.enabled = false; _opened.Add(part); }
            _rooms = BuildRooms(u);
            _inside = index;
            Physics.SyncTransforms();
            mode.RefreshInteractablesCache();
            mode.FootController.TeleportTo(u.At(u.DoorX, FloorTop + .03f, u.Depth * .5f - 1.35f), Quaternion.Euler(0f, u.Yaw + 180f, 0f));
            yield return null;
            yield return Fade(0f, .24f);
            _busy = false;
        }

        private IEnumerator GoOut()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            _busy = true;
            if (PlayerShoppingCart.HasActiveItems) PlayerShoppingCart.ClearAndRevertOnTeleport();
            GameFeelAudio.PlayUiClick();
            yield return Fade(1f, .16f);
            if (mode != null && mode.FootController != null) mode.FootController.TeleportTo(_street + Vector3.up * .03f, Quaternion.Euler(0f, _streetYaw, 0f));
            TakeAway();
            yield return null;
            yield return Fade(0f, .24f);
            _busy = false;
        }

        private void TakeAway()
        {
            Restore();
            if (_rooms != null) { _rooms.SetActive(false); Destroy(_rooms); }
            _rooms = null; _exit = null; _inside = -1; _look = .4f;
        }

        private void Restore()
        {
            foreach (Collider c in _opened) if (c != null) c.enabled = true;
            _opened.Clear();
        }

        private IEnumerator Fade(float to, float seconds)
        {
            if (_black == null)
            {
                var go = new GameObject("DoorFade", typeof(Canvas), typeof(CanvasGroup));
                go.transform.SetParent(transform, false);
                Canvas canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 900;
                _black = go.GetComponent<CanvasGroup>();
                _black.blocksRaycasts = false; _black.interactable = false; _black.alpha = 0f;
                var image = new GameObject("Black", typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(go.transform, false);
                image.color = Color.black; image.raycastTarget = false;
                image.rectTransform.anchorMin = Vector2.zero; image.rectTransform.anchorMax = Vector2.one;
                image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            }
            _black.gameObject.SetActive(true);
            float from = _black.alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { _black.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
            _black.alpha = to;
            if (to <= 0f) _black.gameObject.SetActive(false);
        }
    }
}
