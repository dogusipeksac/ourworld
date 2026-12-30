using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// "Mahalle istekleri": somebody in every part of the map needs a hand. Some lost things in their own streets, others send something to a
    /// neighbour in another district, so helping people leads the player all over the island and to the west side.
    /// Only the people near the player have a body; the places themselves are plain data on the phone map.
    /// </summary>
    public sealed class DistrictErrands : MonoBehaviour
    {
        public sealed class Errand
        {
            public string Id, AreaTr, AreaEn, Name, AskTr, AskEn, ItemTr, ItemEn, ThanksTr, ThanksEn, Model;
            public Vector3 Place;
            public CharacterArchetype Look;
            public int Count;                  // things to find around the place; 0 when something has to be brought to somebody
            public string To;
            internal bool Settled;
            internal float ReadyAt;
        }

        public const int FirstTimeBonusTl = 100, EverybodyBonusTl = 1500;
        private const float BodyRange = 80f, AgainSeconds = 300f;

        public static readonly Errand[] All =
        {
            Find("meydan", "Büyük Meydan", "Büyük Meydan", "Şefika Teyze", CharacterArchetype.ElderFemale, 172f, 184f, 3, "Food_Simit",
                "Meydandaki kuşlara simit dağıtacaktım, poşet yırtıldı. Üç simidi bulur musun yavrum?", "I was going to share simits with the birds and the bag tore. Can you find the three simits, dear?", "simit", "simit", "Kuşların duası seninle olsun!", "The birds will thank you!"),
            Send("ruzgarli", "Rüzgarlı", "Rüzgarlı", "Haluk Usta", CharacterArchetype.CasualMale, -12f, 268f, "Service_PartBox", "zeytinlik",
                "İstasyonun yedek parçası yanlış yere gelmiş. Zeytinlik'teki Nermin'e götürür müsün?", "A spare part for the station came to the wrong place. Could you take it to Nermin in Zeytinlik?", "yedek parça", "spare part"),
            Find("zeytinlik", "Zeytinlik", "Zeytinlik", "Nermin", CharacterArchetype.CasualFemale, -178f, 190f, 4, "Farm_Crate",
                "Zeytin kasalarım parkın çevresine dağıldı. Dördünü de toplar mısın?", "My olive crates got scattered around the park. Can you collect all four?", "zeytin kasası", "olive crate", "Eline sağlık, bu yılın yağı senden!", "Bless you, the first oil is yours!"),
            Send("taskopru", "Taşköprü", "Taşköprü", "Pazarcı Dursun", CharacterArchetype.CasualMale, -186f, -176f, "Farm_Crate", "defne",
                "Defne'deki Mualla Hanım taze sebze bekliyor. Kasayı ona yetiştirir misin?", "Mrs. Mualla in Defne is waiting for fresh vegetables. Can you take her this crate?", "sebze kasası", "vegetable crate"),
            Find("defne", "Defne", "Defne", "Mualla Hanım", CharacterArchetype.ElderFemale, -48f, -270f, 3, "Food_Tea",
                "Çeşme başında çay dağıttım, bardaklarım kaldı. Üçünü toplar mısın?", "I served tea by the fountain and left my glasses. Can you pick up the three of them?", "çay bardağı", "tea glass", "Sağ ol evladım, çayın benden!", "Thank you, your tea is on me!"),
            Send("fenerburnu", "Fenerburnu", "Fenerburnu", "Fenerci Rıza", CharacterArchetype.ElderMale, 234f, -142f, "Service_ToolChest", "ciftlik",
                "Fenerin takımlarını çiftlikten ödünç almıştım. Kahraman'a geri götürür müsün?", "I borrowed these lighthouse tools from the farm. Would you take them back to Kahraman?", "takım çantası", "tool chest"),
            Find("ciftlik", "Çamtepe Vadisi", "Çamtepe Valley", "Çiftçi Kahraman", CharacterArchetype.CasualMale, 146f, 6f, 4, "Farm_Crate",
                "Traktörden dört kasa düşmüş, yol boyunda kalmış. Toplar mısın?", "Four crates fell off the tractor along the road. Can you gather them?", "kasa", "crate", "Bereketli olsun, eyvallah!", "Much obliged, may it bring you luck!"),
            Send("golet", "Zümrüt Göleti", "Emerald Lake", "Balıkçı Sabri", CharacterArchetype.ElderMale, -154f, 6f, "Farm_Crate", "kadife",
                "Kadife Sokağı'ndaki kıraathaneye balık sözüm var. Kasayı Vahit Amca'ya bırakır mısın?", "I promised fish to the tea house on Kadife Street. Can you leave the crate with Uncle Vahit?", "balık kasası", "fish crate"),
            Find("camli", "Çamlı Mavi Evler", "Pine Blue Houses", "Zerrin", CharacterArchetype.CasualFemale, 30f, -151f, 3, "Service_PartBox",
                "Taşınırken üç kutum yolda düştü. Bulmama yardım eder misin?", "I dropped three boxes while moving in. Could you help me find them?", "kutu", "box", "Yeni komşuma bak, çok yaşa!", "What a neighbour, thank you!"),
            Send("kadife", "Kadife Sokağı", "Kadife Street", "Vahit Amca", CharacterArchetype.ElderMale, 44f, -191f, "Food_Tea", "camli",
                "Zerrin yeni taşındı, bir hoş geldin çayı götürür müsün?", "Zerrin has just moved in. Would you take her a welcome tea?", "çay", "tea"),
            Find("havadis", "Havadis Sokağı", "Havadis Street", "Fırıncı Yaşar", CharacterArchetype.CasualMale, 34f, 181f, 4, "Food_Simit",
                "Tezgâh devrildi, dört simit tepsisi sokağa saçıldı. Toplar mısın?", "The stand tipped over and four simit trays went down the street. Can you collect them?", "simit tepsisi", "simit tray", "Fırından sana taze simit!", "A fresh simit for you!"),
            Send("kordon", "Kordon Yolu", "Kordon Road", "Büfeci Leman", CharacterArchetype.CasualFemale, -90f, 66f, "Food_Ayran", "golet",
                "Gölette balık tutan Sabri Amca'ya ayran götürür müsün? Bütün gün güneşte.", "Would you take some ayran to old Sabri fishing at the lake? He's been in the sun all day.", "ayran", "ayran"),
            Send("seyir", "Seyir Tepesi", "Viewpoint Hill", "Korucu İlyas", CharacterArchetype.CasualMale, 366f, 352f, "Service_ToolChest", "meydan",
                "Kent Meydanı'ndaki Şefika Teyze'nin çeşmesi bozulmuş. Takımları ona götürür müsün?", "Mrs. Şefika's tap at Kent Square is broken. Can you take her these tools?", "takım çantası", "tool chest"),
            Find("sanayi", "Sanayi & Drift Pisti", "Industry & Drift Track", "Tamirci Orçun", CharacterArchetype.CasualMale, -356f, 354f, 3, "Service_TyreStack",
                "Pistten fırlayan lastikler etrafa saçıldı. Üç yığını bulur musun?", "Tyres flew off the track. Can you find the three stacks?", "lastik yığını", "tyre stack", "Usta işi! Sağ ol.", "Like a pro! Thanks."),
            Send("marina", "Marina", "Marina", "Kaptan Zeki", CharacterArchetype.ElderMale, -368f, -358f, "Farm_Crate", "taskopru",
                "Sabahın avı Taşköprü pazarına yetişmeli. Dursun'a götürür müsün?", "This morning's catch has to reach the Taşköprü market. Can you take it to Dursun?", "balık kasası", "fish crate"),
            Send("fuar", "Fuar Alanı", "Fairground", "Palyaço Neşe", CharacterArchetype.CasualFemale, 374f, -364f, "Service_PartBox", "fenerburnu",
                "Fenerci Rıza çekilişten hediye kazandı! Kutusunu ona götürür müsün?", "Rıza the lighthouse keeper won a prize! Will you bring him his box?", "hediye kutusu", "prize box"),
            Find("yelkenli", "Yelkenli", "Yelkenli", "Çiçekçi Sevim", CharacterArchetype.CasualFemale, -520f, 196f, 3, "Farm_Crate",
                "Rüzgâr çiçek kasalarımı uçurdu. Üçünü getirir misin?", "The wind blew my flower crates away. Can you bring the three back?", "çiçek kasası", "flower crate", "Bu karanfil senin!", "This carnation is yours!"),
            Send("moda", "Kumsal", "Kumsal", "Kitapçı Tan", CharacterArchetype.CasualMale, -542f, 266f, "Service_PartBox", "yelkenli",
                "Sevim Abla'nın kitap siparişi geldi. Meydana götürür müsün?", "Sevim's book order has arrived. Can you take it to the square?", "kitap kolisi", "box of books"),
            Find("sazlik", "Sazlık İskelesi", "Sazlık Pier", "Çaycı Muzaffer", CharacterArchetype.ElderMale, -534f, -160f, 4, "Food_Tea",
                "Vapur kalktı, bardaklarım sahilde kaldı. Dört bardak, toplar mısın?", "The ferry left and my glasses stayed on the shore. Four of them, can you collect them?", "çay bardağı", "tea glass", "İki şekerli mi olsun?", "Two sugars for you?"),
            Send("marti", "Martı Limanı", "Martı Harbour", "Börekçi Nurhan", CharacterArchetype.CasualFemale, -806f, 90f, "Service_PartBox", "gozcu",
                "Gözcü'deki Aras sıcak börek istedi. Soğumadan götürür müsün?", "Aras in Gözcü ordered warm börek. Can you get it there before it cools?", "börek kutusu", "box of börek"),
            Find("gozcu", "Gözcü", "Gözcü", "Ressam Aras", CharacterArchetype.CasualMale, -846f, 200f, 3, "Service_PartBox",
                "Boya kutularım yokuştan aşağı yuvarlandı. Üçünü bulur musun?", "My paint boxes rolled down the street. Can you find all three?", "boya kutusu", "paint box", "Seni de resme çizeceğim!", "I'll put you in the painting!"),
            Send("carsi", "Kemerli Çarşı", "Arched Bazaar", "Halıcı Kemal", CharacterArchetype.ElderMale, -916f, -190f, "Farm_Crate", "sazlik",
                "Muzaffer'in çay ocağına bir kilim ayırdım. Sazlık İskelesi'ne götürür müsün?", "I kept a rug for Muzaffer's tea house. Can you take it to Sazlık Pier?", "kilim", "rug")
        };

        private static Errand Find(string id, string areaTr, string areaEn, string name, CharacterArchetype look, float x, float z, int count, string model, string askTr, string askEn, string itemTr, string itemEn, string thanksTr, string thanksEn) =>
            new Errand { Id = id, AreaTr = areaTr, AreaEn = areaEn, Name = name, Look = look, Place = new Vector3(x, .1f, z), Count = count, Model = model, AskTr = askTr, AskEn = askEn, ItemTr = itemTr, ItemEn = itemEn, ThanksTr = thanksTr, ThanksEn = thanksEn };

        private static Errand Send(string id, string areaTr, string areaEn, string name, CharacterArchetype look, float x, float z, string model, string to, string askTr, string askEn, string itemTr, string itemEn) =>
            new Errand { Id = id, AreaTr = areaTr, AreaEn = areaEn, Name = name, Look = look, Place = new Vector3(x, .1f, z), To = to, Model = model, AskTr = askTr, AskEn = askEn, ItemTr = itemTr, ItemEn = itemEn, ThanksTr = "Tam vaktinde! Çok teşekkür ederim.", ThanksEn = "Right on time! Thank you so much." };

        private sealed class Body
        {
            public Errand Who;
            public GameObject Root, Mark;
            public ProceduralHumanoid Hum;
            public InteractableTrigger Trigger;
            public float WaveAt;
        }

        public static DistrictErrands Instance { get; private set; }

        public Errand Active { get; private set; }
        /// <summary>Where the player has to go now: the nearest lost thing, or whoever is waiting.</summary>
        public Vector3 Target { get; private set; }
        public int Left => _things.Count;

        private readonly List<GameObject> _things = new List<GameObject>(4);
        private readonly Dictionary<CharacterArchetype, Body> _bodies = new Dictionary<CharacterArchetype, Body>();
        private readonly List<Material> _owned = new List<Material>(2);
        private GameObject _beam;
        private Material _gold;
        private float _look;
        private bool _subscribed;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            foreach (Errand e in All) { e.Settled = false; e.ReadyAt = 0f; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_DistrictErrands").AddComponent<DistrictErrands>();
        }

        public static Errand Get(string id) => System.Array.Find(All, e => e.Id == id);

        public static bool HelpedBefore(string id) => SaveManager.Instance?.Data?.helpedDistrictIds?.Contains(id) == true;

        public static int PayFor(Errand e)
        {
            if (e.Count > 0) return 90 + e.Count * 20;
            Errand to = Get(e.To);
            float far = to != null ? Vector3.Distance(e.Place, to.Place) : 0f;
            return Mathf.Clamp(Mathf.RoundToInt((70f + far * .3f) / 5f) * 5, 90, 330);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _gold = new Material(lit) { color = new Color(1f, .76f, .18f) };
            if (_gold.HasProperty("_BaseColor")) _gold.SetColor("_BaseColor", _gold.color);
            _gold.EnableKeyword("_EMISSION");
            if (_gold.HasProperty("_EmissionColor")) _gold.SetColor("_EmissionColor", new Color(1f, .66f, .1f) * 1.5f);
            _owned.Add(_gold);
            _beam = new GameObject("ErrandTarget");
            _beam.transform.SetParent(transform, false);
            Shape(PrimitiveType.Cylinder, _beam.transform, new Vector3(0f, .04f, 0f), new Vector3(1.9f, .015f, 1.9f));
            Shape(PrimitiveType.Cylinder, _beam.transform, new Vector3(0f, 3.4f, 0f), new Vector3(.12f, 1.2f, .12f));
            _beam.SetActive(false);
            if (PlayerModeController.Instance != null) { PlayerModeController.Instance.OnInteracted += Talk; _subscribed = true; }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted -= Talk;
            foreach (Material m in _owned) if (m != null) Destroy(m);
            if (Instance == this) Instance = null;
        }

        private GameObject Shape(PrimitiveType type, Transform parent, Vector3 at, Vector3 size)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            Renderer r = g.GetComponent<Renderer>();
            r.sharedMaterial = _gold;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        private void Update()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || MainMenuController.IsMenuActive) return;
            Vector3 me = mode.ActiveWorldPosition;
            _look -= Time.deltaTime;
            if (_look <= 0f) { _look = .8f; ShowBodies(me); }
            foreach (Body b in _bodies.Values) if (b.Root.activeSelf) Live(b, me);
            if (Active != null) Follow(mode, me);
        }

        // --- The people --------------------------------------------------------------------

        private void ShowBodies(Vector3 me)
        {
            foreach (Body b in _bodies.Values)
                if (b.Root.activeSelf && Flat(b.Who.Place - me) > BodyRange * 1.15f) b.Root.SetActive(false);
            foreach (Errand e in All)
            {
                if (Flat(e.Place - me) > BodyRange) continue;
                if (_bodies.TryGetValue(e.Look, out Body b) && b.Root.activeSelf && (b.Who == e || Flat(b.Who.Place - me) <= Flat(e.Place - me))) { Mark(b); continue; }
                if (!e.Settled)
                {
                    // The streets round the place are there now: stand where there is room and where people can come to.
                    e.Settled = true;
                    InteractableTrigger[] others = FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude);
                    bool ok = false;
                    for (int t = 0; t < 18 && !ok; t++)
                        if (ok = NpcPathPlanner.OpenSpot(transform, e.Place, 0f, 5f + t * 1.5f, out Vector3 at) && (t > 10 || AwayFrom(others, at)) && (t > 14 || !(Physics.Raycast(at + Vector3.up * 2f, Vector3.up, out RaycastHit roof, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !(roof.collider is CharacterController)))) e.Place = at;
                    if (!ok && NpcPathPlanner.NearestFree(e.Place, 8f, out Vector3 near)) e.Place = near;
                    ActivityDirectory.Invalidate();
                }
                if (b == null) b = Make(e);
                if (b == null) return;
                b.Who = e;
                b.Root.transform.position = e.Place;
                b.Trigger.Configure(InteractableKind.InspectObject, "errand_" + e.Id, "ui.btn.talk", 3f);
                b.Trigger.SetCustomPrompt("Konuş: " + e.Name, "Talk: " + e.Name);
                b.WaveAt = 0f;
                b.Root.SetActive(true);
                Mark(b);
            }
        }

        /// <summary>Not next to a stall or a kiosk: two things to press at one place are one too many.</summary>
        private static bool AwayFrom(InteractableTrigger[] others, Vector3 at)
        {
            foreach (InteractableTrigger t in others)
                if (t != null && t.Kind != InteractableKind.TownCitizen && t.Kind != InteractableKind.Npc && Flat(t.transform.position - at) < t.InteractionRadius + 2f) return false;
            return true;
        }

        private void Mark(Body b)
        {
            bool on = Active == null ? Time.time >= b.Who.ReadyAt : Active == b.Who;
            if (b.Mark.activeSelf != on) b.Mark.SetActive(on);
            b.Trigger.IsPriorityTarget = on || (Active != null && Active.To == b.Who.Id);
        }

        private Body Make(Errand e)
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return null;
            ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, transform);
            hum.name = "ErrandNPC_" + e.Look;
            foreach (Collider c in hum.GetComponentsInChildren<Collider>(true)) Destroy(c);
            CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = .3f; cap.height = 1.76f; cap.center = new Vector3(0f, .88f, 0f);
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);
            Color shirt = e.Look == CharacterArchetype.ElderFemale ? new Color(.62f, .34f, .44f) : e.Look == CharacterArchetype.ElderMale ? new Color(.44f, .40f, .32f)
                : e.Look == CharacterArchetype.CasualFemale ? new Color(.88f, .60f, .28f) : new Color(.26f, .46f, .58f);
            MixamoNpcSkin.TryAttach(hum, e.Look, shirt, leatherCoat: false, tintStrength: .8f);
            var b = new Body { Who = e, Hum = hum, Root = hum.gameObject, Trigger = hum.gameObject.AddComponent<InteractableTrigger>() };
            b.Trigger.MovesAtRuntime = true;
            b.Mark = new GameObject("ErrandMark");                                 // an exclamation mark over the head
            b.Mark.transform.SetParent(hum.transform, false);
            b.Mark.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            Shape(PrimitiveType.Capsule, b.Mark.transform, new Vector3(0f, .24f, 0f), new Vector3(.1f, .13f, .1f));
            Shape(PrimitiveType.Sphere, b.Mark.transform, Vector3.zero, new Vector3(.11f, .11f, .11f));
            _bodies[e.Look] = b;
            PlayerModeController.Instance.RefreshInteractablesCache();
            return b;
        }

        private static void Live(Body b, Vector3 me)
        {
            Vector3 to = me - b.Root.transform.position; to.y = 0f;
            float d = to.magnitude;
            if (d < 14f && d > .3f) b.Root.transform.rotation = Quaternion.Slerp(b.Root.transform.rotation, Quaternion.LookRotation(to / d), 1f - Mathf.Exp(-4f * Time.deltaTime));
            b.Hum.SetLocomotion(0f, true, 0f);
            if (b.Mark.activeSelf) b.Mark.transform.localPosition = new Vector3(0f, 2.2f + Mathf.Sin(Time.time * 2.6f) * .05f, 0f);
            if (d < 11f && b.Mark.activeSelf && Time.time > b.WaveAt) { b.WaveAt = Time.time + 16f; b.Hum.PlayWave(); }
        }

        // --- The errand ----------------------------------------------------------------------

        private void Talk(InteractableTrigger t)
        {
            if (t == null) return;
            foreach (Body b in _bodies.Values)
                if (t == b.Trigger) { TalkTo(b.Who, b.Root.transform); return; }
        }

        private void TalkTo(Errand e, Transform body)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || (MissionManager.Instance != null && MissionManager.Instance.IsDialoguePlaying)) return;
            if (Active == e)
            {
                Say(body, e, En ? e.AskEn : e.AskTr);
                PointTheWay();
                return;
            }
            if (Active != null)
            {
                if (Active.To == e.Id) { Finish(e, body); return; }
                mode.RaiseStatusMessage(En ? $"{Active.Name} is still waiting for your help." : $"Önce {Active.Name} için aldığın işi bitir.");
                PointTheWay();
                return;
            }
            if (Time.time < e.ReadyAt) { Say(body, e, En ? "Thanks again! I'm fine for now." : "Tekrar sağ ol! Şimdilik işim yok."); return; }
            if (OpenWorldMissionGate.OtherShiftActive(OpenWorldMissionGate.Shift.Errand)) return;
            Begin(e);
            if (Active == e) Say(body, e, En ? e.AskEn : e.AskTr);
        }

        /// <summary>Takes the job on (also for the test bots).</summary>
        public bool Begin(Errand e)
        {
            Clear();
            if (e.Count > 0)
            {
                for (int i = 0; i < e.Count; i++)
                {
                    Vector3 at = Vector3.zero;
                    bool ok = false;
                    for (int t = 0; t < 8 && !ok; t++)
                        ok = NpcPathPlanner.OpenSpot(transform, e.Place, 14f, 48f, out at) && _things.TrueForAll(o => Flat(o.transform.position - at) > 9f);
                    if (ok) _things.Add(Thing(e, at));
                }
                if (_things.Count == 0) { PlayerModeController.Instance?.RaiseStatusMessage(En ? "Not right now — come back in a moment." : "Şu an olmaz, birazdan tekrar gel."); return false; }
            }
            Active = e;
            _look = 0f;
            string what = En ? e.ItemEn : e.ItemTr;
            Errand to = Get(e.To);
            Toast(e.Count > 0
                ? (En ? $"🤝 {e.Name}: find {_things.Count}× {what} nearby (+{PayFor(e)} ₺)" : $"🤝 {e.Name}: yakındaki {_things.Count} {what} topla (+{PayFor(e)} ₺)")
                : (En ? $"🤝 Take the {what} to {to.Name} in {to.AreaEn} (+{PayFor(e)} ₺)" : $"🤝 Teslimat: {what} → {to.Name}, {to.AreaTr} (+{PayFor(e)} ₺)"));
            GameFeelAudio.PlayUiClick();
            PointTheWay();
            return true;
        }

        private GameObject Thing(Errand e, Vector3 at)
        {
            GameObject g = new GameObject("ErrandThing_" + e.Id);
            g.transform.SetParent(transform, false);
            g.transform.position = at;
            Shape(PrimitiveType.Cylinder, g.transform, new Vector3(0f, .03f, 0f), new Vector3(1.1f, .012f, 1.1f));
            GameObject m = WorldKit.Place(e.Model, g.transform, new Vector3(0f, .05f, 0f));
            if (m == null) return g;
            // Small things have to be seen from across the street, big ones must not fill the pavement.
            Bounds box = new Bounds(m.transform.position, Vector3.zero);
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) box.Encapsulate(r.bounds);
            float size = Mathf.Max(box.size.x, box.size.y, box.size.z);
            if (size > .01f) m.transform.localScale *= Mathf.Clamp(size, .42f, .85f) / size;
            foreach (Collider c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            return g;
        }

        private void Follow(PlayerModeController mode, Vector3 me)
        {
            if (Active.Count > 0)
            {
                for (int i = _things.Count - 1; i >= 0; i--)
                {
                    if (Flat(_things[i].transform.position - me) > (mode.IsDriving ? 3f : 1.7f)) continue;
                    GameFeelAudio.PlayCoinChime();
                    GameFeelAudio.SpawnBurst(_things[i].transform.position + Vector3.up * .5f, new Color(1f, .8f, .22f), 10, .5f);
                    Destroy(_things[i]);
                    _things.RemoveAt(i);
                    if (_things.Count > 0) Toast(En ? $"{Active.Count - _things.Count}/{Active.Count} found" : $"{Active.Count - _things.Count}/{Active.Count} bulundu");
                    else Toast(En ? $"All found! Bring them back to {Active.Name}." : $"Hepsi tamam! {Active.Name} seni bekliyor.");
                    PointTheWay();
                    return;
                }
                if (_things.Count == 0 && Flat(Active.Place - me) < 3.2f) { Finish(Active, BodyOf(Active)); return; }
            }
            else
            {
                Errand to = Get(Active.To);
                if (Flat(to.Place - me) < (mode.IsDriving ? 6f : 3.2f)) { Finish(to, BodyOf(to)); return; }
            }
            Vector3 goal = Goal(me);
            if (Flat(goal - Target) > .5f) { Target = goal; _beam.transform.position = goal; }
            if (!_beam.activeSelf) _beam.SetActive(true);
        }

        private Vector3 Goal(Vector3 me)
        {
            if (Active.Count == 0) return Get(Active.To).Place;
            Vector3 best = Active.Place;
            float near = float.MaxValue;
            foreach (GameObject g in _things)
            {
                float d = Flat(g.transform.position - me);
                if (d < near) { near = d; best = g.transform.position; }
            }
            return best;
        }

        private void PointTheWay()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || Active == null) return;
            Target = Goal(mode.ActiveWorldPosition);
            _beam.transform.position = Target;
            _beam.SetActive(true);
            PhonePanelController.Instance?.SetCustomWaypoint(Target, En ? "Help: " + Active.Name : "Yardım: " + Active.Name);
        }

        private void Finish(Errand at, Transform body)
        {
            Errand e = Active;
            int pay = PayFor(e);
            Clear();
            Active = null;
            e.ReadyAt = Time.time + AgainSeconds;
            _look = 0f;
            PhonePanelController.Instance?.ClearCustomWaypoint();
            if (body != null) Say(body, at, En ? e.ThanksEn : e.ThanksTr);
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return;
            List<string> helped = sm.Data.helpedDistrictIds ??= new List<string>();
            string more = "";
            if (!helped.Contains(e.Id))
            {
                helped.Add(e.Id);
                pay += FirstTimeBonusTl;
                more = En ? $" · {helped.Count}/{All.Length} districts helped" : $" · {helped.Count}/{All.Length} mahalleye yardım";
                if (helped.Count == All.Length) { pay += EverybodyBonusTl; more += En ? " · THE WHOLE ISLAND KNOWS YOU!" : " · BÜTÜN ADA SENİ TANIYOR!"; }
            }
            sm.AddMoney(pay);                                                       // also writes the save
            NeighborhoodReputation.AddReputation(20);
            GameFeelAudio.PlayCoinChime();
            Toast((En ? $"🤝 Thank you! +{pay} ₺" : $"🤝 Teşekkürler! +{pay} ₺") + more);
            ActivityDirectory.Invalidate();
        }

        private void Clear()
        {
            foreach (GameObject g in _things) if (g != null) Destroy(g);
            _things.Clear();
            if (_beam != null) _beam.SetActive(false);
        }

        private Transform BodyOf(Errand e) => _bodies.TryGetValue(e.Look, out Body b) && b.Who == e && b.Root.activeSelf ? b.Root.transform : null;

        private static void Say(Transform body, Errand e, string line) => NpcSpeechBubbleManager.Say(body, e.Name, line, 6f, NpcBubbleMood.Mission, 2.08f);

        private static void Toast(string text) => PlayerModeController.Instance?.RaiseStatusMessage(text);

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
