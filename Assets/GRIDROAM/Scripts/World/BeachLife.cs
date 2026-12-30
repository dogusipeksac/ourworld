using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Five public beaches on every side of the island: sand, loungers, a lifeguard, a snack bar, a swimming line, and people who swim,
    /// lie in the sun and stroll along the water. One set of people serves the beach the player is at.
    /// </summary>
    public sealed class BeachLife : MonoBehaviour
    {
        public sealed class Beach
        {
            public string Id, NameTr, NameEn;
            public float Angle;
            public GameObject Root;
            public Vector3 Centre => On(0f, -9f);
            /// <summary>Metres along the shore and out to sea, at y 0.</summary>
            public Vector3 On(float along, float off)
            {
                // Follows the curve of the coast.
                Vector2 a = IslandDesertedOceanBuilder.CoastPointAtAngle(Angle - .01f), b = IslandDesertedOceanBuilder.CoastPointAtAngle(Angle + .01f);
                return SeaWrecks.ShoreAt(Angle + along * .02f / (b - a).magnitude, 0f, off);
            }
            public Quaternion ToSea(float along) => Quaternion.LookRotation(SeaWrecks.Outward(Angle + along * .0012f));
        }

        private static Beach New(string id, string tr, string en, float degrees) => new Beach { Id = id, NameTr = tr, NameEn = en, Angle = degrees * Mathf.Deg2Rad };

        public static readonly Beach[] Beaches =
        {
            New("altinkum", "Altınkum", "Golden Sands", 346f), New("poyraz", "Poyraz Koyu", "North Wind Bay", 71f), New("gunbatimi", "Gün Batımı Plajı", "Sunset Beach", 177f),
            New("yelken", "Yelken Koyu", "Sail Bay", 140f), New("mercan", "Mercan Plajı", "Coral Beach", 274f)
        };

        private enum Role { Lounger, Towel, Swimmer, Guard, Stroller, Child }
        private sealed class Guest { public Role Role; public ProceduralHumanoid Hum; public float Phase, Speed; public int Slot; public Vector3 Last; }

        private const float Along = 38f;
        private static readonly float[] LoungerAt = { -13.2f, -10.8f, -5.2f, -2.8f, 2.8f, 5.2f, 10.8f, 13.2f };
        private static readonly float[] TowelAt = { -20f, -17f, 17.5f, 25.5f };
        private const int FreeLounger = 4;                                        // stays empty for the player

        private readonly List<Guest> _guests = new List<Guest>();
        private readonly List<Object> _owned = new List<Object>();
        private Beach _here;
        private float _clock, _restAt;
        private bool _making, _night, _subscribed, _resting;
        private InteractableTrigger _bar, _rest;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { foreach (Beach b in Beaches) b.Root = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_BeachLife").AddComponent<BeachLife>();
        }

        private IEnumerator Start()
        {
            while (IslandDesertedOceanBuilder.Instance == null || IslandDesertedOceanBuilder.Instance.Sand == null) yield return null;
            for (int i = 0; i < Beaches.Length; i++) { Build(Beaches[i], i); yield return null; }
            _bar = Trigger("beach_bar", "Büfeden Soğuk İçecek Al (15 ₺)", "Buy a Cold Drink (15 ₺)");
            _rest = Trigger("beach_rest", "Şezlonga Uzan", "Lie on the Lounger");
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null) { pm.OnInteracted += Interacted; _subscribed = true; }
        }

        private InteractableTrigger Trigger(string id, string tr, string en)
        {
            var go = new GameObject("Beach_" + id);
            go.transform.SetParent(transform, false);
            var t = go.AddComponent<InteractableTrigger>();
            t.Configure(InteractableKind.InspectObject, id, "ui.btn.talk", 2.6f);
            t.MovesAtRuntime = true;
            t.SetCustomPrompt(tr, en);
            go.SetActive(false);
            return t;
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted -= Interacted;
            foreach (Object o in _owned) if (o != null) Destroy(o);
        }

        // --- The place ---------------------------------------------------------------------

        private void Build(Beach b, int n)
        {
            b.Root = new GameObject("Beach_" + b.Id);
            b.Root.transform.SetParent(transform, false);
            Transform t = b.Root.transform;
            Ground(b, n);

            void Put(string model, float along, float off, float turn = 0f, float y = 0f, uint tint = 0u, Vector3 solid = default)
            {
                Vector3 at = b.On(along, off) + Vector3.up * y;
                Quaternion q = b.ToSea(along) * Quaternion.Euler(0f, turn, 0f);
                WorldKit.Place(model, t, at, q, null, tint);
                if (solid == default) return;
                WorldKit.Solid(model + "_Solid", t, at + Vector3.up * solid.y * .5f, solid).transform.rotation = q;
            }

            for (int i = 0; i < LoungerAt.Length; i++) Put("Beach_Lounger", LoungerAt[i], -11f, 180f, 0f, WorldKit.Accent(n + i / 2), new Vector3(.7f, .42f, 1.9f));
            for (int i = 0; i < 4; i++) Put("Prop_Parasol", (LoungerAt[i * 2] + LoungerAt[i * 2 + 1]) * .5f, -11.6f, i * 40f, 0f, WorldKit.Accent(n + i));
            for (int i = 0; i < TowelAt.Length; i++) Put("Beach_Towel", TowelAt[i], -9f, 180f + i * 11f, .005f, WorldKit.Accent(n + i + 3));
            Put("Beach_Tower", 21.5f, -9.5f, 0f, 0f, 0u, new Vector3(2.2f, 2.1f, 2.1f));
            Put("Beach_Cabin", -22f, -24f, 0f, 0f, 0u, new Vector3(4.8f, 2.6f, 1.6f));
            Put("Beach_Bar", 6f, -23f, 0f, 0f, WorldKit.Accent(n), new Vector3(4.4f, 2.6f, 3f));
            Put("Beach_Castle", -7.6f, -7f);
            Put("Beach_Ring", -15f, -7.4f, 0f, 0f, WorldKit.Accent(n + 1));
            {
                Vector3 skiffAt = b.On(30f, -9f) + Vector3.up * .16f;
                Quaternion skiffRot = b.ToSea(30f) * Quaternion.Euler(0f, 24f, 0f);
                Color[] skiffHulls = { new Color(0.16f, 0.42f, 0.62f), new Color(0.64f, 0.20f, 0.14f), new Color(0.16f, 0.48f, 0.40f) };
                OurWorld.Vehicle.VehicleRig.Marine(t, OurWorld.Vehicle.MarineStyle.Skiff, skiffHulls[n % skiffHulls.Length], skiffAt, skiffRot);
                WorldKit.Solid("Ship_Rowboat_Solid", t, skiffAt + Vector3.up * .3f, new Vector3(1.4f, .6f, 4f)).transform.rotation = skiffRot;
            }
            Put("Beach_Pedalo", 27f, 7f, 20f, IslandDesertedOceanBuilder.OceanSurfaceY, WorldKit.Accent(n + 3));
            Put("Beach_Pedalo", 30.5f, 6.5f, -8f, IslandDesertedOceanBuilder.OceanSurfaceY, WorldKit.Accent(n));
            for (int i = -2; i <= 2; i++) Put("Beach_Buoys", i * 10f, 27f, 0f, IslandDesertedOceanBuilder.OceanSurfaceY);
            b.Root.SetActive(false);
        }

        /// <summary>Sand over the grass behind the shore, with an uneven edge.</summary>
        private void Ground(Beach b, int n)
        {
            var sand = new SceneryMesh();
            const int cols = 26, rows = 6;
            var id = new int[cols + 1, rows + 1];
            for (int i = 0; i <= cols; i++)
            {
                float u = Mathf.Lerp(-Along, Along, i / (float)cols), end = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(u) / Along, 4f)));
                float deep = Mathf.Lerp(7.6f, 27f + Mathf.PerlinNoise(u * .16f + n * 9f, 3f) * 5f, end);
                for (int j = 0; j <= rows; j++)
                {
                    float f = j / (float)rows;
                    // Over the wet strip (3 cm a metre) up to the dry sand, then flat.
                    float off = j < 3 ? -2.5f - j * 2.4f : -Mathf.Lerp(7.6f, deep, (j - 2f) / (rows - 2f));
                    Vector3 p = b.On(u, off);
                    p.y = j == 0 ? -.2f : -.02f - Mathf.Max(0f, 7f + off) * .03f + .025f;
                    if (j == rows) p.y = -.03f;
                    id[i, j] = sand.Point(p, Color.white, new Vector2(p.x, p.z) * .14f);
                }
            }
            // Same way round as the coast: the angle grows with i, j runs inland.
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++) sand.Quad(id[i, j + 1], id[i + 1, j + 1], id[i + 1, j], id[i, j]);
            Mesh body = sand.CopySurface(0, 0), drawn = sand.Finish("BeachSand_" + b.Id);
            _owned.Add(body); _owned.Add(drawn);
            var go = new GameObject("BeachSand");
            go.transform.SetParent(transform, false);                               // stays: it keeps the near grass off the beach
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = body;                                               // a new MeshCollider takes the mesh of the filter
            go.AddComponent<MeshCollider>().sharedMesh = body;
            filter.sharedMesh = drawn;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = IslandDesertedOceanBuilder.Instance.Sand;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // --- The people ----------------------------------------------------------------------

        private void Update()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || _bar == null) return;
            _clock -= Time.deltaTime;
            if (_clock <= 0f)
            {
                _clock = .7f;
                Vector3 me = pm.ActiveWorldPosition;
                Beach near = null;
                float best = 130f;
                foreach (Beach b in Beaches)
                {
                    float d = (b.Centre - me).magnitude;
                    bool on = d < (b.Root.activeSelf ? 340f : 310f);
                    if (b.Root.activeSelf != on) b.Root.SetActive(on);
                    if (d < best) { best = d; near = b; }
                }
                bool night = DayNightCycle.Instance != null && (DayNightCycle.Instance.CurrentHour < 7.5f || DayNightCycle.Instance.CurrentHour > 20f);
                if (near != _here && !(near == null && _here != null && (_here.Centre - me).magnitude < 150f) || night != _night)
                {
                    if (near != null) _here = near; else if (_here != null && (_here.Centre - me).magnitude >= 150f) _here = null;
                    _night = night;
                    Settle();
                }
                if (_here != null && _guests.Count == 0 && !_making) StartCoroutine(MakeGuests());
            }
            if (_here == null) return;
            float dt = Time.deltaTime;
            foreach (Guest g in _guests) if (g.Hum.gameObject.activeSelf) Live(g, dt);
        }

        private IEnumerator MakeGuests()
        {
            _making = true;
            bool low = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == GraphicsTier.Low;
            var plan = new List<(Role, CharacterArchetype, Color)>
            {
                (Role.Swimmer, CharacterArchetype.SportyYouth, new Color(.16f, .42f, .62f)), (Role.Lounger, CharacterArchetype.CasualFemale, new Color(.90f, .52f, .36f)), (Role.Guard, CharacterArchetype.CasualMale, new Color(.82f, .16f, .12f)),
                (Role.Swimmer, CharacterArchetype.CasualFemale, new Color(.20f, .56f, .52f)), (Role.Stroller, CharacterArchetype.CasualMale, new Color(.86f, .82f, .70f)), (Role.Towel, CharacterArchetype.CasualMale, new Color(.30f, .50f, .70f)),
                (Role.Swimmer, CharacterArchetype.CasualMale, new Color(.78f, .30f, .22f))
            };
            if (!low)
                plan.AddRange(new[]
                {
                    (Role.Lounger, CharacterArchetype.ElderMale, new Color(.62f, .70f, .74f)), (Role.Child, CharacterArchetype.Child, new Color(.95f, .74f, .22f)), (Role.Swimmer, CharacterArchetype.SportyYouth, new Color(.85f, .62f, .18f)),
                    (Role.Lounger, CharacterArchetype.CasualMale, new Color(.40f, .60f, .44f)), (Role.Stroller, CharacterArchetype.CasualFemale, new Color(.86f, .44f, .54f)), (Role.Towel, CharacterArchetype.CasualFemale, new Color(.96f, .86f, .54f))
                });
            var slots = new Dictionary<Role, int>();
            foreach ((Role role, CharacterArchetype look, Color shirt) in plan)
            {
                ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
                if (template == null) break;
                ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, transform);
                if (role == Role.Child) hum.transform.localScale = Vector3.one * .7f;
                hum.name = "BeachGuest_" + role;
                foreach (Collider c in hum.GetComponentsInChildren<Collider>(true)) Destroy(c);
                if (role == Role.Stroller || role == Role.Child)
                {
                    CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
                    cap.radius = .3f; cap.height = role == Role.Child ? 1.2f : 1.76f; cap.center = new Vector3(0f, cap.height * .5f, 0f);
                    WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);
                }
                MixamoNpcSkin.TryAttach(hum, look, shirt, leatherCoat: false, tintStrength: .8f);
                slots.TryGetValue(role, out int slot);
                slots[role] = slot + 1;
                _guests.Add(new Guest { Role = role, Hum = hum, Slot = slot, Phase = slot * 1.7f + (int)role, Speed = role == Role.Swimmer ? 1f + slot * .17f : 1.05f + slot * .2f });
                Settle();
                yield return null;
                yield return null;
            }
            _making = false;
        }

        /// <summary>Puts everybody in their place at the current beach.</summary>
        private void Settle()
        {
            bool open = _here != null;
            _bar.gameObject.SetActive(open && !_night);
            _rest.gameObject.SetActive(open);
            if (open)
            {
                _bar.transform.position = _here.On(6f, -20.6f) + Vector3.up * .5f;
                _rest.transform.position = _here.On(LoungerAt[FreeLounger], -9.6f) + Vector3.up * .3f;
                PlayerModeController.Instance.RefreshInteractablesCache();
            }
            foreach (Guest g in _guests)
            {
                bool on = open && (!_night || g.Role == Role.Stroller);
                g.Hum.gameObject.SetActive(on);
                if (!on) continue;
                Transform t = g.Hum.transform;
                switch (g.Role)
                {
                    case Role.Lounger:
                        float at = LoungerAt[g.Slot * 2 + 1 == FreeLounger ? 6 : g.Slot * 2 + 1];
                        t.SetPositionAndRotation(_here.On(at, -11f) + Vector3.up * .3f, _here.ToSea(at));
                        g.Hum.SetLyingDown(true, 0f);
                        break;
                    case Role.Towel:
                        t.SetPositionAndRotation(_here.On(TowelAt[g.Slot], -9f) + Vector3.up * -.05f, _here.ToSea(TowelAt[g.Slot]) * Quaternion.Euler(0f, g.Slot * 11f, 0f));
                        g.Hum.SetLyingDown(true, 0f);
                        break;
                    case Role.Guard:
                        t.SetPositionAndRotation(_here.On(21.5f, -9f) + Vector3.up * 2.1f, _here.ToSea(21.5f));
                        break;
                    case Role.Child:
                        t.SetPositionAndRotation(_here.On(-7.4f, -8.5f), _here.ToSea(-7f));
                        break;
                    default:
                        Live(g, 0f);
                        g.Last = t.position;
                        break;
                }
            }
        }

        private void Live(Guest g, float dt)
        {
            Transform t = g.Hum.transform;
            switch (g.Role)
            {
                case Role.Lounger:
                case Role.Towel:
                    return;
                case Role.Guard:
                    // Looks along the swimming line.
                    t.rotation = _here.ToSea(21.5f) * Quaternion.Euler(0f, -30f + Mathf.Sin(Time.time * .22f) * 48f, 0f);
                    g.Hum.SetLocomotion(0f, true, 0f);
                    return;
                case Role.Child:
                    g.Hum.SetKneel(1f);
                    g.Hum.SetLocomotion(0f, true, 0f);
                    return;
                case Role.Swimmer:
                {
                    // Long laps inside the line, everybody on a lane of their own.
                    const float reach = 15f;
                    g.Phase += dt * g.Speed / reach;
                    float u = Mathf.Sin(g.Phase) * reach + (g.Slot % 2 == 0 ? -5f : 5f), v = 11.5f + g.Slot * 3.6f + Mathf.Cos(g.Phase) * 1.5f;
                    Vector3 p = _here.On(u, v);
                    p.y = IslandDesertedOceanBuilder.OceanSurfaceY - .96f + Mathf.Sin(Time.time * 1.3f + g.Slot) * .04f;
                    Vector3 way = p - g.Last; way.y = 0f;
                    float speed = dt > 0f ? way.magnitude / dt : 0f;
                    if (way.sqrMagnitude > 1e-6f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-3f * dt));
                    t.position = p;
                    g.Last = p;
                    g.Hum.SetSwimming(true, Mathf.Clamp(speed * 1.5f, .5f, 1.8f), g.Slot % 2 == 1);
                    return;
                }
                default:
                {
                    const float reach = 27f;
                    g.Phase += dt * g.Speed;
                    float lap = Mathf.PingPong(g.Phase + g.Slot * 19f, reach * 2f), u = lap - reach;
                    Vector3 p = _here.On(u, -4.2f - g.Slot * 1.1f);
                    p.y = -.02f - Mathf.Max(0f, 7f - 4.2f - g.Slot * 1.1f) * .03f;             // the wet strip slopes 3 cm a metre
                    Vector3 way = p - g.Last; way.y = 0f;
                    if (way.sqrMagnitude > 1e-6f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-6f * dt));
                    t.position = p;
                    g.Last = p;
                    g.Hum.SetLocomotion(dt > 0f ? g.Speed : 0f, true, 0f);
                    return;
                }
            }
        }

        // --- What the player can do ------------------------------------------------------------

        private void Interacted(InteractableTrigger t)
        {
            if (t == null || _here == null) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (t == _bar)
            {
                SaveManager sm = SaveManager.Instance;
                if (sm == null || sm.Data == null) return;
                if (!sm.TrySpend(15)) { pm.RaiseStatusMessage(En ? "Not enough money (15 ₺)." : "Paran yetmiyor (15 ₺)."); return; }
                sm.Save();
                PlayerNeedsController.Instance?.RestoreEnergy(20f);
                GameFeelAudio.PlayCoinChime();
                pm.RaiseStatusMessage(En ? "Ice-cold lemonade! +20 energy" : "Buz gibi limonata! +20 enerji");
            }
            else if (t == _rest && !_resting) StartCoroutine(Rest(pm));
        }

        private IEnumerator Rest(PlayerModeController pm)
        {
            if (pm.FootController == null || pm.CurrentMode != ControlMode.OnFoot) yield break;
            _resting = true;
            yield return new WaitForSeconds(.9f);                                     // the reach animation still holds the player
            Beach b = _here;
            if (b != null && pm.CurrentMode == ControlMode.OnFoot)
            {
                PlayerFootController foot = pm.FootController;
                foot.SetSeatedState(true);
                foot.TeleportTo(b.On(LoungerAt[FreeLounger], -11f) + Vector3.up * .3f, b.ToSea(LoungerAt[FreeLounger]));
                foot.Humanoid?.SetLyingDown(true, .6f);
                yield return new WaitForSeconds(5f);
                foot.Humanoid?.SetLyingDown(false, 0f);
                foot.SetSeatedState(false);
                foot.TeleportTo(b.On(LoungerAt[FreeLounger], -8.6f) + Vector3.up * .15f, b.ToSea(LoungerAt[FreeLounger]));
                if (Time.time >= _restAt)
                {
                    _restAt = Time.time + 180f;
                    PlayerNeedsController.Instance?.RestoreEnergy(30f);
                    pm.RaiseStatusMessage(En ? "Sun and the sound of the sea: +30 energy" : "Güneş, deniz sesi, mis: +30 enerji");
                }
                else pm.RaiseStatusMessage(En ? "You are already rested." : "Zaten dinlenmiş durumdasın.");
            }
            _resting = false;
        }
    }
}
