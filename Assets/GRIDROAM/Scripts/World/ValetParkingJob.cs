using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Hamidiye Atlas AVM valet shift. Customers drop their cars at the entrance; the player parks each one in a
    /// lit bay, and brings it back to the entrance when the owner asks for it.
    ///   • Fee per car depends on the car's class: Economy 10–35 ₺, Family 40–80 ₺, Premium 85–140 ₺, Luxury 150–200 ₺.
    ///     It is paid when the car is parked.
    ///   • Tip is paid when the car is handed back: fast parking, a centred & straight park, a fast return and a car
    ///     without a scratch all raise it. Bumping the car cuts the tip; real damage costs the player money instead.
    ///   • Joyriding a customer's car out of the mall area loses that customer and costs a penalty.
    /// Start / end the shift at the valet kiosk next to the mall entrance (also on the phone map as "🅿️ Vale").
    /// </summary>
    public sealed class ValetParkingJob : MonoBehaviour
    {
        // ---------------------------------------------------------------- layout (world space)
        private static readonly Vector3 Mall = new Vector3(-116f, 0f, -34f);
        /// <summary>Valet kiosk beside the AVM entrance driveway.</summary>
        public static readonly Vector3 StandPosition = new Vector3(-106f, 0.1f, -69.0f);
        // Separate inbound and handover lanes, so an arriving customer can't block a return.
        private static readonly Vector3 Arrival = Mall + new Vector3(3.32f, .09f, -35.6f);
        private static readonly Vector3 DropOff = Mall + new Vector3(-3.32f, .09f, -35.6f);
        private static readonly float[] BayOffsetsX = { -17.35f, -14.45f, -11.55f, -8.65f, 8.65f, 11.55f, 14.45f, 17.35f };
        private const float BayZ = -58.5f;
        private const float StopSpeed = 1.5f;
        private const float LeashWarnMeters = 70f;
        private const float LeashLoseMeters = 130f;
        private const float LotSpeedLimitKmh = 30f;

        private enum Tier { Economy, Family, Premium, Luxury }
        private enum CarState { Approaching, WaitingPark, Parked, Requested, Delivered }

        private static readonly string[] ArrivalLinesTr =
        {
            "Anahtarlar sizde usta, çiziksiz park edelim!",
            "AVM'de kısa toplantım var, güzel bir yere alır mısın?",
            "Aracı yeni yıkattım, kaldırıma sürtmesin lütfen!",
            "Kolay gelsin, dönüşte hızlı alabilirsem harika olur!"
        };

        private static readonly string[] ArrivalLinesEn =
        {
            "Keys are yours — please keep it scratch-free!",
            "Quick meeting inside the mall, take good care of her!",
            "Just had it detailed, watch the curbs please!",
            "Appreciate it! I'll need a quick pickup on my way out."
        };

        private sealed class ValetCar
        {
            public int Id;
            public BoxCollider Body;
            public Rigidbody Rb;
            public InteractableTrigger Trigger;
            public bool FeePaid;
            public Tier Tier;
            public int Fee;
            public string NameTr, NameEn;
            public string OwnerName;
            public SedanVehicleController Car;
            public ValetImpactProbe Probe;
            public VehicleDamageSystem Damage;
            public float HealthAtStart = 1f;
            public bool Accepted;
            public CarState State;
            public int Bay = -1;
            public float ArrivedAt, ParkedAt, RequestAt;
            public float ReturnAfter;
            public float ParkPrecision; // 0..1
            public float MaxLotSpeed;
            public TextMesh Label;
            public float DespawnAt = -1f;
            public float SettleCheckAt = -1f; // player stepped out: judge the park once the car has settled
            public GameObject CustomerNpcObj;
            public ProceduralHumanoid CustomerHum;
            public Vector3 NpcTargetPos;
            public bool NpcWalkingToMall;
            public bool NpcBoardingCar;
        }

        public static ValetParkingJob Instance { get; private set; }
        public bool IsShiftActive { get; private set; }

        public static void GetValetCareerLevel(out int level, out int curXp, out int nextXp)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int xp = d != null ? Mathf.Max(0, d.valetCareerXp) : 0;
            level = 1; nextXp = 100;
            while (level < 10 && xp >= nextXp) { xp -= nextXp; level++; nextXp += 65; }
            curXp = level >= 10 ? nextXp : xp;
        }

        private readonly List<ValetCar> _cars = new List<ValetCar>(8);
        private readonly ValetCar[] _bayOwner = new ValetCar[8];
        private readonly GameObject[] _bayMarkers = new GameObject[8];
        private readonly List<Material> _mats = new List<Material>(6);
        private Material _bayTargetMat, _dropMat;
        private float _nextGuide, _nextBayCheck;
        private Camera _labelCamera;
        private Mesh _bayOutline, _returnOutline;
        private GameObject _dropMarker;
        private InteractableTrigger _kioskTrigger;
        private SimulationHostNpc _valetChiefNpc;
        private bool _subscribed;
        private float _nextArrival;
        private int _carCounter;
        private float _endConfirmUntil;
        private float _leashWarnCooldown;
        private ValetCar _lastExited;

        // shift stats
        private int _shiftParked, _shiftDelivered, _shiftFees, _shiftTips, _shiftPenalties;
        private int _flawlessStreak;
        private float _shiftStarSum;

        // HUD & Dynamic Props
        private GameObject _hud;
        private Text _hudText;
        private Image _hudAlignFill;
        private Button _careerHudBtn;
        private Text _careerHudBtnText;
        private GameObject _redCarpetGroup;
        private float _nextSensorBeep;

        private static readonly string[] OwnerNames =
        {
            "Kaan Bey", "Selin Hanım", "Murat Bey", "Defne Hanım", "Kerem Bey", "Zeynep Hanım", "Emre Bey", "Ece Hanım"
        };

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null || Instance != null) return;
            new GameObject("AVM_ValetParkingJob").AddComponent<ValetParkingJob>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildKioskAndMarkers();
            BuildHud();
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.OnInteracted += HandleInteracted;
                mode.OnExitedVehicle += HandleExitedVehicle;
                mode.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_bayOutline) Destroy(_bayOutline);
            if (_returnOutline) Destroy(_returnOutline);
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
                PlayerModeController.Instance.OnExitedVehicle -= HandleExitedVehicle;
            }
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        // ================================================================= world build
        private Material MakeMat(Color c, float emit)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = "MAT_RuntimeValet" };
            m.SetColor("_BaseColor", c);
            m.color = c;
            if (emit > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emit);
            }
            _mats.Add(m);
            return m;
        }

        private static GameObject Box(string name, Transform parent, Vector3 worldPos, Vector3 size, Material mat, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static TextMesh Label(Transform parent, Vector3 localPos, string text, float size, Color col)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = size;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            return tm;
        }

        // One thin frame per destination. Nothing covers the asphalt or painted numbers.
        static Mesh Outline(float width,float length)
        {
            var m = new SceneryMesh();
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(Vector3.right*(side*width*.5f),new(.095f,.018f,length),Color.white);
                m.Box(Vector3.forward*(side*length*.5f),new(width,.018f,.095f),Color.white);
            }
            return m.Finish("Valet target");
        }

        GameObject Marker(string label,Vector3 at,Mesh mesh,Material mat)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform,false);
            go.transform.position = new Vector3(at.x,.104f,at.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go;
        }

        private Material MakePbrMat(string name, Color c, float smooth, string albedoTex, Vector2 tile, string normalTex, float metallic = 0f)
        {
            Material m = MakeMat(c, 0f);
            m.name = name;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (!string.IsNullOrEmpty(albedoTex))
            {
                Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albedoTex);
                if (alb != null)
                {
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", tile); }
                    if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", alb); m.SetTextureScale("_MainTex", tile); }
                }
            }
            if (!string.IsNullOrEmpty(normalTex))
            {
                Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalTex);
                if (nrm != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", nrm);
                    m.SetTextureScale("_BumpMap", tile);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            return m;
        }

        private void BuildKioskAndMarkers()
        {
            _bayTargetMat = MakeMat(new Color(0.20f, 0.95f, 0.45f, 1f), 1.8f);
            _dropMat = MakeMat(new Color(1.0f, 0.72f, 0.18f, 1f), 1.6f);

            // Realistic PBR Valet Podium, Stone Plinth, Linen Canopy, Brass Stanchions & Bay Curbs!
            Material woodPbr  = MakePbrMat("MAT_ValetOak", new Color(0.42f, 0.28f, 0.17f), 0.36f, "wood_oak_albedo", new Vector2(2f, 2f), "wood_oak_normal");
            Material stonePbr = MakePbrMat("MAT_ValetStone", new Color(0.76f, 0.74f, 0.70f), 0.24f, "gr_ashlar_albedo", new Vector2(3f, 2f), "gr_ashlar_normal");
            Material canopyPbr= MakePbrMat("MAT_ValetCanopy", new Color(0.58f, 0.08f, 0.12f), 0.18f, "fabric_linen_albedo", new Vector2(3f, 2f), "fabric_linen_normal");
            Material carpetPbr= MakePbrMat("MAT_ValetRedCarpet", new Color(0.72f, 0.07f, 0.11f), 0.16f, "fabric_linen_albedo", new Vector2(2f, 6f), "fabric_linen_normal");
            Material curbPbr  = MakePbrMat("MAT_ValetCurb", new Color(0.88f, 0.72f, 0.18f), 0.25f, "hamidiye_concrete_slab_albedo", new Vector2(2f, 1f), "ph_plaster_normal");
            Material brassMat = MakePbrMat("MAT_ValetBrass", new Color(0.92f, 0.76f, 0.30f), 0.82f, "", Vector2.one, "metal_brushed_normal", metallic: 0.85f);
            Material darkSteel= MakePbrMat("MAT_ValetDarkSteel", new Color(0.12f, 0.15f, 0.20f), 0.52f, "", Vector2.one, "metal_brushed_normal", metallic: 0.65f);

            Transform root = transform;
            // The desk with its canopy belongs to the prompt: as a stranger it counted as a wall in front of it.
            GameObject stand = new GameObject("ValetStand");
            stand.transform.SetParent(root, false);
            stand.transform.position = StandPosition + new Vector3(0f, 0.64f, 0f);
            WorldKit.Place("Prop_ValetDesk", stand.transform, stand.transform.InverseTransformPoint(StandPosition));
            GameObject kiosk = Box("ValetKiosk", stand.transform, StandPosition + new Vector3(0f, 0.64f, 0f), new Vector3(1.04f, 1.16f, 0.68f), woodPbr, collider: true);
            Destroy(kiosk.GetComponent<MeshRenderer>());


            TextMesh sign = Label(root, Vector3.zero, "VIP VALE", .074f, new Color(1f, .86f, .42f));
            sign.transform.position = StandPosition + new Vector3(0f, 2.42f, -1.03f);

            for (int s = 0; s < 3; s++)
            {
                Vector3 sp = StandPosition + new Vector3(-1.45f, 0f, -0.85f + s * 1.15f);
                WorldKit.Place("Prop_Stanchion", root, root.InverseTransformPoint(sp));
                if (s < 2)
                    Box($"ValetVelvetRope_{s}", root, sp + new Vector3(0f, 0.78f, 0.575f), new Vector3(0.045f, 0.045f, 1.12f), canopyPbr, false);
            }

            _redCarpetGroup = new GameObject("ValetVipRedCarpet");
            _redCarpetGroup.transform.SetParent(root, false);
            Vector3 carpetCenter = new Vector3((StandPosition.x + Arrival.x) * 0.5f, 0.058f, Arrival.z);
            float carpetW = Mathf.Abs(Arrival.x - StandPosition.x) + 1.2f;
            Box("RedCarpetRunner", _redCarpetGroup.transform, carpetCenter, new Vector3(carpetW, 0.016f, 2.6f), carpetPbr, false);
            Box("RedCarpetGoldEdgeF", _redCarpetGroup.transform, carpetCenter + new Vector3(0f, 0.002f, 1.26f), new Vector3(carpetW, 0.018f, 0.08f), brassMat, false);
            Box("RedCarpetGoldEdgeB", _redCarpetGroup.transform, carpetCenter + new Vector3(0f, 0.002f, -1.26f), new Vector3(carpetW, 0.018f, 0.08f), brassMat, false);
            SyncRedCarpetVisual();

            for (int i = 0; i < BayOffsetsX.Length; i++)
            {
                Vector3 bc = BayCenter(i);
                Box($"ValetWheelStop_{i + 1}", root, bc + new Vector3(0f, 0.06f, 2.35f), new Vector3(1.85f, 0.11f, 0.22f), curbPbr, false);
                TextMesh bayNum = Label(root, Vector3.zero, $"P{i + 1}", 0.085f, new Color(0.92f, 0.94f, 0.98f, 0.85f));
                bayNum.transform.position = bc + new Vector3(0f, 0.065f, -2.15f);
                bayNum.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            _kioskTrigger = stand.AddComponent<InteractableTrigger>();
            _kioskTrigger.Configure(InteractableKind.TownCitizen, "valet_kiosk", "ui.btn.talk", 3.2f);
            _valetChiefNpc = SimulationHostNpc.Spawn(
                root,
                "ValetChiefNpc_Cenk",
                StandPosition + new Vector3(0.82f, 0f, -0.45f),
                340f,
                "Cenk Şef",
                CharacterArchetype.Shopkeeper,
                new Color(0.58f, 0.09f, 0.14f),
                new Color(0.10f, 0.11f, 0.14f),
                paletteSeed: 2,
                ambientGreetingTr: "Selam Deniz! Vale vardiyasına geçmek istersen yanıma uğra!",
                ambientGreetingEn: "Hey Deniz! Come talk to me if you want to take a valet shift!");
            RefreshKioskPrompt();

            _bayOutline = Outline(2.76f, 5.28f);
            _returnOutline = Outline(3.4f, 5.8f);
            for (int i = 0; i < BayOffsetsX.Length; i++)
                _bayMarkers[i] = Marker($"ValetBay_{i + 1}", BayCenter(i), _bayOutline, _bayTargetMat);
            _dropMarker = Marker("ValetDropOff", DropOff, _returnOutline, _dropMat);
        }

        private void SyncRedCarpetVisual()
        {
            if (_redCarpetGroup == null) return;
            bool owned = SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.hasValetRedCarpet;
            if (_redCarpetGroup.activeSelf != owned) _redCarpetGroup.SetActive(owned);
        }

        private static Vector3 BayCenter(int i) => new Vector3(Mall.x + BayOffsetsX[i], 0.05f, BayZ);

        private void BuildHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_ValetHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cGo.transform.SetParent(transform, false);
            Canvas canvas = cGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();

            _hud = new GameObject("ValetHud", typeof(RectTransform), typeof(Image));
            _hud.transform.SetParent(cGo.transform, false);
            RectTransform rt = (RectTransform)_hud.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -128f);
            rt.sizeDelta = new Vector2(720f, 92f);
            Image bg = _hud.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.13f, 0.90f));
            OurWorldUiKit.AddHairlineBorder(_hud.transform, OurWorldUiKit.PillOutlineSprite, new Color(0.98f, 0.78f, 0.28f, 0.48f));
            bg.raycastTarget = false;
            _hudText = OurWorldUiKit.CreateStretchText("Text", _hud.transform, "", 18, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _hudText.rectTransform.offsetMin = new Vector2(18f, 14f);
            _hudText.rectTransform.offsetMax = new Vector2(-168f, -6f);
            _hudText.raycastTarget = false;
            _hudText.lineSpacing = 1.1f;

            GameObject cBtnGo = new GameObject("BtnValetCareer", typeof(RectTransform), typeof(Image), typeof(Button));
            cBtnGo.transform.SetParent(_hud.transform, false);
            RectTransform cBtnRt = (RectTransform)cBtnGo.transform;
            cBtnRt.anchorMin = cBtnRt.anchorMax = new Vector2(1f, 0.5f);
            cBtnRt.pivot = new Vector2(1f, 0.5f);
            cBtnRt.anchoredPosition = new Vector2(-16f, 4f);
            cBtnRt.sizeDelta = new Vector2(142f, 52f);
            Image cBtnImg = cBtnGo.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(cBtnImg, OurWorldUiKit.PillSprite, new Color(0.32f, 0.20f, 0.54f, 0.95f));
            _careerHudBtn = cBtnGo.GetComponent<Button>();
            _careerHudBtn.targetGraphic = cBtnImg;
            _careerHudBtn.onClick.AddListener(() => ValetCareerHubPanel.EnsureInstance().Open());
            _careerHudBtnText = OurWorldUiKit.CreateStretchText("Lbl", cBtnGo.transform, "📋 Ekipman", 15, FontStyle.Bold, new Color(0.98f, 0.86f, 0.36f), TextAnchor.MiddleCenter);

            // Live parking alignment / precision gauge along bottom edge of Valet HUD
            GameObject aBg = new GameObject("AlignBg", typeof(RectTransform), typeof(Image));
            aBg.transform.SetParent(_hud.transform, false);
            RectTransform aBgRt = (RectTransform)aBg.transform;
            aBgRt.anchorMin = new Vector2(0.06f, 0.06f); aBgRt.anchorMax = new Vector2(0.94f, 0.14f);
            aBgRt.offsetMin = Vector2.zero; aBgRt.offsetMax = Vector2.zero;
            aBg.GetComponent<Image>().color = new Color(0.10f, 0.14f, 0.22f, 0.90f);
            aBg.GetComponent<Image>().raycastTarget = false;

            GameObject aFill = new GameObject("AlignFill", typeof(RectTransform), typeof(Image));
            aFill.transform.SetParent(aBg.transform, false);
            RectTransform aFillRt = (RectTransform)aFill.transform;
            aFillRt.anchorMin = Vector2.zero; aFillRt.anchorMax = new Vector2(0f, 1f);
            aFillRt.offsetMin = Vector2.zero; aFillRt.offsetMax = Vector2.zero;
            _hudAlignFill = aFill.GetComponent<Image>();
            _hudAlignFill.color = new Color(0.24f, 0.90f, 0.56f, 1f);
            _hudAlignFill.raycastTarget = false;

            _hud.SetActive(false);
        }

        // ================================================================= shift control
        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || trig != _kioskTrigger) return;
            OpenValetChiefConversation();
        }

        private void OpenValetChiefConversation()
        {
            int inCustody = 0;
            foreach (ValetCar v in _cars) if (v.State != CarState.Delivered) inCustody++;

            string custodyWarnTr = inCustody > 0
                ? $" Dikkat et, şu an içeride {inCustody} müşteri aracı var; şimdi kapatırsak bahşişleri yanar."
                : string.Empty;
            string custodyWarnEn = inCustody > 0
                ? $" Heads up: {inCustody} customer car(s) are still parked, so ending now forfeits their tips."
                : string.Empty;

            SimulationHostDialoguePanel.OpenConversation(new SimulationHostConversationSpec
            {
                HostNpc = _valetChiefNpc,
                FallbackSpeaker = _kioskTrigger != null ? _kioskTrigger.transform : transform,
                NpcName = "Cenk Şef",
                RoleTr = "VIP Vale Sorumlusu  ·  Hamidiye Atlas AVM",
                RoleEn = "Head VIP Valet  ·  Hamidiye Atlas Mall",
                BadgeTr = "10–200 ₺ + Bahşiş",
                BadgeEn = "10–200 ₺ + Tips",
                AccentColor = new Color(0.98f, 0.78f, 0.24f, 1f),
                IsCurrentlyActive = IsShiftActive,

                GreetingTr = "Hoş geldin Deniz! AVM girişi bugün bayağı hareketli, direksiyonuna güvenen bir vale arıyordum. Ne dersin, çalışmaya mı geldin?",
                GreetingEn = "Welcome, Deniz! The mall driveway is busy today and I need a sharp valet behind the wheel. Here to work a shift?",
                WantStartChoiceTr = "1. Merhaba şef, vale işine başlamak istiyorum",
                WantStartChoiceEn = "1. Hi Chief, I'd like to start working as a valet",
                PlayerWantStartLineTr = "Merhaba şef, vale işine başlamak istiyorum. Kısaca ne yapmam gerekiyor?",
                PlayerWantStartLineEn = "Hi Chief, I want to start the valet job. What do I need to do?",
                AskHowChoiceTr = "2. Vale işi nasıl yürüyor, kısaca anlatır mısın?",
                AskHowChoiceEn = "2. How does the valet shift work? Explain briefly",
                PlayerAskHowLineTr = "Burada işler nasıl yürüyor şef, ne yapmam gerekiyor?",
                PlayerAskHowLineEn = "How do things work here, Chief? What's my job?",
                BriefingTr = "Kısaca anlatayım: Müşteri girişe yanaşıp anahtarı bırakınca araca bin, hız sınırını aşmadan ve hiçbir yere sürtmeden yeşil ışıklı perona (P1–P8) düzgünce park et. Sahibi AVM'den çıkıp çağırınca da aracı alıp sarı teslim alanına geri getir. Hazır mısın?",
                BriefingEn = "Here's the drill: When a customer drops off their keys at the entrance, hop in and park the car cleanly inside the lit green bay (P1–P8) without scratching it. When the owner calls from the mall, bring it back to the amber handover lane. Ready to start?",
                ConfirmStartChoiceTr = "1. Anlaştık şef, vardiyayı başlat! ▶",
                ConfirmStartChoiceEn = "1. Got it Chief, start my shift! ▶",
                PlayerConfirmLineTr = "Anlaştık şef, anahtarları alabilirim!",
                PlayerConfirmLineEn = "Deal, Chief — hand me the keys!",
                StartSendOffTr = "Haydi kolay gelsin Deniz! Çiziksiz, ortalı parklar en yüksek bahşişi bırakır!",
                StartSendOffEn = "You're on, Deniz! Centered, scratch-free parks bring the biggest tips!",

                AskTipChoiceTr = "2. Yüksek bahşiş için püf noktası nedir?",
                AskTipChoiceEn = "2. What's the secret to getting big tips?",
                PlayerAskTipLineTr = "Bahşişi yüksek tutmak için neye dikkat edeyim?",
                PlayerAskTipLineEn = "What should I watch out for to get top tips?",
                TipReplyTr = "Otopark içinde 30 km/s'yi geçme, aracı çizgilerin tam ortasına düz yerleştir ve sahibi çağırdığında bekletmeden teslim et. Lüks araçlar 200 ₺'ye kadar ücret + dolgun bahşiş bırakır!",
                TipReplyEn = "Stay under 30 km/h in the lot, align straight in the center of the bay, and return the car promptly when requested. Luxury cars pay up to 200 ₺ plus hefty tips!",

                SecondaryChoiceTr = "3. Vale Ekipmanları & Kariyerim",
                SecondaryChoiceEn = "3. Valet Gear & Career Hub",
                OnSecondaryAction = () => ValetCareerHubPanel.EnsureInstance().Open(),
                OnStartConfirmed = StartShift,

                ActiveGreetingTr = $"Vardiya nasıl gidiyor Deniz? Şu ana kadar {_shiftParked} araç park ettin, {_shiftDelivered} teslim yaptın (Ücret {_shiftFees} ₺ · Bahşiş {_shiftTips} ₺).{custodyWarnTr}",
                ActiveGreetingEn = $"How's the shift going, Deniz? So far you've parked {_shiftParked} and returned {_shiftDelivered} (Fees {_shiftFees} ₺ · Tips {_shiftTips} ₺).{custodyWarnEn}",
                EndActiveChoiceTr = "1. Şef, vardiyayı bitirmek istiyorum",
                EndActiveChoiceEn = "1. Chief, I'd like to end my shift now",
                PlayerEndActiveLineTr = "Şef, bugünkü vale vardiyamı kapatabiliriz.",
                PlayerEndActiveLineEn = "Chief, let's wrap up my valet shift for now.",
                ActiveFarewellTr = "Eline sağlık Deniz, hesabını kapattım. Ne zaman çalışmak istersen AVM girişindeyim!",
                ActiveFarewellEn = "Great job out there, Deniz! Settled your sheet — come by anytime you want another shift!",
                OnEndActive = EndShift
            });
        }

        private void RefreshKioskPrompt()
        {
            if (_kioskTrigger == null) return;
            if (IsShiftActive) _kioskTrigger.SetCustomPrompt("💬 Cenk Şef · Vale Vardiyası", "💬 Chief Cenk · Valet Shift");
            else _kioskTrigger.SetCustomPrompt("💬 Cenk Şef ile konuş · VIP Vale (10–200 ₺)", "💬 Talk to Chief Cenk · VIP Valet (10–200 ₺)");
        }

        public void StartShift()
        {
            if (IsShiftActive) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            if (OpenWorldMissionGate.OtherShiftActive(OpenWorldMissionGate.Shift.Valet)) return;
            if (AmbientTrafficManager.Instance == null || AmbientTrafficManager.Instance.DrivableCarPrefab == null)
            {
                mode.RaiseStatusMessage(En ? "Valet desk is closed right now." : "Vale masası şu an kapalı.");
                return;
            }
            _labelCamera = Camera.main;
            IsShiftActive = true;
            _shiftParked = _shiftDelivered = _shiftFees = _shiftTips = _shiftPenalties = 0;
            _flawlessStreak = 0;
            _shiftStarSum = 0f;
            _nextGuide = _nextBayCheck = 0f;
            _nextArrival = Time.time + 1.2f;
            SyncRedCarpetVisual();
            _hud.SetActive(true);
            RefreshKioskPrompt();
            GameFeelAudio.PlayCoinChime();
            mode.RaiseStatusMessage(En
                ? "🅿️ Valet shift started! Park customers' cars in the green bay, bring them back when the owner calls. Gentle & fast = big tips!"
                : "🅿️ Vale vardiyası başladı! Müşteri arabalarını yeşil park yerine bırak, sahibi isteyince girişe getir. Dikkatli ve hızlı ol, bahşiş büyür!");
        }

        private void TryEndShift()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            int inCustody = 0;
            foreach (ValetCar v in _cars) if (v.State != CarState.Delivered) inCustody++;
            if (inCustody > 0 && Time.time > _endConfirmUntil)
            {
                _endConfirmUntil = Time.time + 6f;
                mode?.RaiseStatusMessage(En
                    ? $"🅿️ {inCustody} customer car(s) still with you — their tips will be lost. Press again to end anyway."
                    : $"🅿️ Hâlâ {inCustody} müşteri aracı sende — bahşişleri yanar. Yine de bitirmek için tekrar bas.");
                return;
            }
            EndShift();
        }

        public void EndShift()
        {
            if (!IsShiftActive) return;
            IsShiftActive = false;
            PlayerModeController mode = PlayerModeController.Instance;
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                ValetCar car = _cars[i];
                if (car.Accepted && car.State != CarState.Delivered)
                {
                    int damageCharge = DamageCharge(car, DamageAmount(car));
                    ApplyPenalty(damageCharge);
                    RecordReview(1f);
                }
                RemoveCar(car);
            }
            for (int i = 0; i < _bayMarkers.Length; i++) _bayMarkers[i].SetActive(false);
            _dropMarker.SetActive(false);
            _hud.SetActive(false);
            RefreshKioskPrompt();
            float avg = _shiftDelivered > 0 ? _shiftStarSum / _shiftDelivered : 0f;
            int net = _shiftFees + _shiftTips - _shiftPenalties;
            if (_shiftDelivered > 0) GameFeelAudio.PlayMilestoneFanfare();
            mode?.RaiseStatusMessage(En
                ? $"🅿️ Valet shift over · Parked {_shiftParked} · Returned {_shiftDelivered} · Fees {_shiftFees} ₺ · Tips {_shiftTips} ₺{(_shiftPenalties > 0 ? $" · Damages -{_shiftPenalties} ₺" : "")} · Net {net} ₺ · ★{avg:0.0}"
                : $"🅿️ Vale vardiyası bitti · Park {_shiftParked} · Teslim {_shiftDelivered} · Ücret {_shiftFees} ₺ · Bahşiş {_shiftTips} ₺{(_shiftPenalties > 0 ? $" · Hasar -{_shiftPenalties} ₺" : "")} · Net {net} ₺ · ★{avg:0.0}");
        }

        // ================================================================= customers
        private static (Tier tier, int fee, string tr, string en, Color paint, string chassis) RollCustomer()
        {
            SaveData sd = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool vipMaster = sd != null && sd.ownsIapSimValetVip;
            bool hasVipRadio = vipMaster || (sd != null && sd.hasValetVipRadio);
            float r = Random.value;
            if (r < (vipMaster ? 0.06f : hasVipRadio ? 0.15f : 0.34f))
            {
                Color[] c = { new Color(0.78f, 0.78f, 0.76f), new Color(0.62f, 0.12f, 0.12f), new Color(0.92f, 0.90f, 0.86f) };
                return (Tier.Economy, Random.Range(10, 36), "Ekonomik Hatchback", "Economy Hatchback", c[Random.Range(0, c.Length)], null);
            }
            if (r < (vipMaster ? 0.24f : hasVipRadio ? 0.42f : 0.66f))
            {
                Color[] c = { new Color(0.16f, 0.30f, 0.56f), new Color(0.28f, 0.30f, 0.32f), new Color(0.88f, 0.88f, 0.90f) };
                return (Tier.Family, Random.Range(40, 81), "Aile Sedanı", "Family Sedan", c[Random.Range(0, c.Length)], null);
            }
            if (r < (vipMaster ? 0.56f : hasVipRadio ? 0.74f : 0.88f))
            {
                Color[] c = { new Color(0.06f, 0.07f, 0.09f), new Color(0.20f, 0.34f, 0.24f), new Color(0.55f, 0.56f, 0.58f) };
                return (Tier.Premium, Random.Range(85, 141), "Premium SUV", "Premium SUV", c[Random.Range(0, c.Length)], "car_aydos_suv");
            }
            Color[] lux = { new Color(0.85f, 0.08f, 0.10f), new Color(0.02f, 0.02f, 0.03f), new Color(0.86f, 0.66f, 0.20f), new Color(0.05f, 0.62f, 0.66f) };
            return (Tier.Luxury, Random.Range(150, 201), "Lüks Spor Araba", "Luxury Sports Car", lux[Random.Range(0, lux.Length)], "car_turkuaz_gt");
        }

        private int FreeBayCount()
        {
            int n = 0;
            for (int i = 0; i < _bayOwner.Length; i++) if (_bayOwner[i] == null) n++;
            return n;
        }

        private void SpawnCustomer()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            GameObject prefab = AmbientTrafficManager.Instance != null ? AmbientTrafficManager.Instance.DrivableCarPrefab : null;
            if (prefab == null || mode == null) return;
            // keep the arrival clear: wait if anything solid is parked on it
            if (Physics.CheckBox(Arrival + Vector3.up * 1f, new Vector3(1.2f, 0.7f, 2.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                _nextArrival = Time.time + 4f;
                return;
            }

            var roll = RollCustomer();
            _carCounter++;
            Vector3 approachStart = Arrival + new Vector3(0f, 0.18f, -12.5f);
            bool approachBlocked = Physics.CheckBox(approachStart + Vector3.up * 1f, new Vector3(1.1f, 0.6f, 2.0f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            Vector3 spawnPos = approachBlocked ? (Arrival + Vector3.up * 0.25f) : approachStart;

            GameObject go = Instantiate(prefab, spawnPos, Quaternion.identity);
            go.name = $"ValetCustomerCar_{_carCounter:00}";
            go.SetActive(true);
            SedanVehicleController car = go.GetComponent<SedanVehicleController>();
            if (car == null) { Destroy(go); return; }
            car.HoldBrakeUntilRelease = true;
            if (!string.IsNullOrEmpty(roll.chassis)) car.ApplyDealershipChassisFromId(roll.chassis);
            car.SetFuel(Random.Range(0.45f, 0.95f));
            TintPaint(car, roll.paint);

            Rigidbody rb = go.GetComponent<Rigidbody>();
            InteractableTrigger trig = go.GetComponent<InteractableTrigger>() ?? go.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownVehicle, $"valet_car_{_carCounter:00}", "ui.btn.drive", 4.2f);
            trig.SetCustomPrompt($"🅿️ {roll.tr} sür ({roll.fee} ₺)", $"🅿️ Drive {roll.en} ({roll.fee} ₺)");

            var v = new ValetCar
            {
                Body = go.GetComponent<BoxCollider>(),
                Rb = rb,
                Trigger = trig,
                Id = _carCounter,
                Tier = roll.tier,
                Fee = roll.fee,
                NameTr = roll.tr,
                NameEn = roll.en,
                OwnerName = OwnerNames[(_carCounter - 1) % OwnerNames.Length],
                Car = car,
                Probe = go.AddComponent<ValetImpactProbe>(),
                Damage = go.GetComponent<VehicleDamageSystem>(),
                State = approachBlocked ? CarState.WaitingPark : CarState.Approaching,
                ArrivedAt = Time.time
            };
            if (v.State == CarState.Approaching)
            {
                if (rb != null) rb.isKinematic = true;
                trig.enabled = false;
            }
            v.HealthAtStart = v.Damage != null ? v.Damage.HealthNormalized : 1f;
            v.Label = Label(go.transform, new Vector3(0f, 2.3f, 0f), "", 0.07f, new Color(1f, 0.86f, 0.30f));
            _cars.Add(v);
            UpdateCarLabel(v);

            if (v.State == CarState.WaitingPark)
            {
                CompleteCustomerArrival(v, mode);
            }
        }

        private void CompleteCustomerArrival(ValetCar v, PlayerModeController mode)
        {
            v.State = CarState.WaitingPark;
            v.ArrivedAt = Time.time;
            if (v.Rb != null)
            {
                v.Rb.isKinematic = false;
                v.Rb.linearVelocity = Vector3.zero;
                v.Rb.angularVelocity = Vector3.zero;
            }
            v.Car.HoldBrakeUntilRelease = true;
            if (v.Trigger != null) v.Trigger.enabled = true;
            UpdateCarLabel(v);
            mode?.RefreshInteractablesCache();

            RealWorldDetailsSystem.PlayCarAlarmChirp(Arrival, highTone: false);
            SpawnValetCustomerNpc(v, atDropOffReturn: false);

            string tierNm = En ? v.NameEn : v.NameTr;
            mode?.RaiseStatusMessage(En
                ? $"🚗 {v.OwnerName} pulled up in a {tierNm} ({v.Fee} ₺) — handed over the keys! Park in the green bay."
                : $"🚗 {v.OwnerName}, {tierNm} ({v.Fee} ₺) ile girişe yanaştı ve anahtarı bıraktı! Yeşil alana park et.");
        }

        private void SpawnValetCustomerNpc(ValetCar v, bool atDropOffReturn)
        {
            if (v.CustomerNpcObj != null) Destroy(v.CustomerNpcObj);
            ProceduralHumanoid tmpl = PlayerModeController.Instance?.FootController?.Humanoid;
            if (tmpl == null) return;

            Vector3 spawnPos = atDropOffReturn
                ? (DropOff + new Vector3(-2.35f, 0.05f, 0.35f))
                : (v.Car.transform.position + new Vector3(-1.45f, 0.05f, 0.15f));
            GameObject npcGo = new GameObject($"ValetOwner_{v.Id:00}_{v.OwnerName}");
            npcGo.transform.SetParent(transform, false);
            npcGo.transform.position = spawnPos;
            npcGo.transform.rotation = Quaternion.Euler(0f, atDropOffReturn ? 90f : 0f, 0f);

            ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(tmpl, npcGo.transform);
            if (hum != null)
            {
                hum.transform.localPosition = Vector3.zero;
                hum.transform.localRotation = Quaternion.identity;
                hum.SetAutoRandomWave(false);
                MixamoNpcSkin.AutoAttachFromExistingRig(hum);
            }
            v.CustomerNpcObj = npcGo;
            v.CustomerHum = hum;

            if (atDropOffReturn)
            {
                v.NpcWalkingToMall = false;
                v.NpcBoardingCar = false;
                hum?.SetLocomotion(0f, true, 0f);
                hum?.PlayWave();
                string msg = En ? "Over here! Ready for my car whenever you are!" : "Buradayım usta! Aracımı teslim alabilirim!";
                NpcSpeechBubbleManager.Say(npcGo.transform, v.OwnerName, msg, 3.6f, NpcBubbleMood.Friendly, 1.95f);
            }
            else
            {
                v.NpcWalkingToMall = true;
                v.NpcBoardingCar = false;
                v.NpcTargetPos = new Vector3(Mall.x, 0.05f, Mall.z - 19.5f);
                string line = En
                    ? ArrivalLinesEn[v.Id % ArrivalLinesEn.Length]
                    : ArrivalLinesTr[v.Id % ArrivalLinesTr.Length];
                NpcSpeechBubbleManager.Say(npcGo.transform, v.OwnerName, line, 3.8f, NpcBubbleMood.Friendly, 1.95f);
            }
        }

        private void UpdateCustomerNpc(ValetCar v, float dt)
        {
            if (v.CustomerNpcObj == null) return;
            Transform ntr = v.CustomerNpcObj.transform;

            if (v.NpcWalkingToMall)
            {
                Vector3 delta = v.NpcTargetPos - ntr.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist <= 0.45f)
                {
                    Destroy(v.CustomerNpcObj);
                    v.CustomerNpcObj = null;
                    v.CustomerHum = null;
                    v.NpcWalkingToMall = false;
                    return;
                }
                Vector3 dir = delta / dist;
                ntr.position += dir * Mathf.Min(dist, 1.75f * dt);
                ntr.rotation = Quaternion.Slerp(ntr.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-9f * dt));
                v.CustomerHum?.SetLocomotion(1.75f, true, 0f, dir);
            }
            else if (v.NpcBoardingCar && v.Car != null)
            {
                Vector3 doorSpot = v.Car.transform.position - v.Car.transform.right * 1.15f;
                Vector3 delta = doorSpot - ntr.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist <= 0.45f)
                {
                    Destroy(v.CustomerNpcObj);
                    v.CustomerNpcObj = null;
                    v.CustomerHum = null;
                    v.NpcBoardingCar = false;
                    if (v.Rb != null) v.Rb.isKinematic = true;
                    return;
                }
                Vector3 dir = delta / dist;
                ntr.position += dir * Mathf.Min(dist, 2.35f * dt);
                ntr.rotation = Quaternion.Slerp(ntr.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                v.CustomerHum?.SetLocomotion(2.35f, true, 0f, dir);
            }
        }

        private static void TintPaint(SedanVehicleController car, Color paint)
        {
            Transform root = car.BodyVisualRoot != null ? car.BodyVisualRoot : car.transform;
            var mpb = new MaterialPropertyBlock();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int s = 0; s < mats.Length; s++)
                {
                    if (mats[s] == null) continue;
                    string n = mats[s].name;
                    if (n.IndexOf("Paint", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                        n.IndexOf("Body", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    r.GetPropertyBlock(mpb, s);
                    mpb.SetColor("_BaseColor", paint);
                    mpb.SetColor("_Color", paint);
                    r.SetPropertyBlock(mpb, s);
                }
            }
        }

        private void RemoveCar(ValetCar v)
        {
            if (v.Bay >= 0 && _bayOwner[v.Bay] == v) _bayOwner[v.Bay] = null;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.IsDriving && mode.CurrentVehicle == v.Car) mode.TryExitVehicle();
            if (v.CustomerNpcObj != null) Destroy(v.CustomerNpcObj);
            if (v.Car != null) Destroy(v.Car.gameObject);
            _cars.Remove(v);
            mode?.RefreshInteractablesCache();
        }

        private void UpdateCarLabel(ValetCar v)
        {
            if (v.Label == null) return;
            string tierName = En ? v.NameEn : v.NameTr;
            switch (v.State)
            {
                case CarState.Approaching:
                    v.Label.text = $"{tierName}\n{(En ? "ARRIVING..." : "YANAŞIYOR...")}";
                    v.Label.color = new Color(0.55f, 0.90f, 1.0f);
                    break;
                case CarState.WaitingPark:
                    v.Label.text = $"{tierName}\n{v.Fee} TL · {(En ? "PARK ME" : "PARK ET")}{(v.Bay >= 0 ? $" → P{v.Bay + 1}" : "")}";
                    v.Label.color = new Color(1f, 0.86f, 0.30f);
                    break;
                case CarState.Parked:
                    v.Label.text = $"P{v.Bay + 1}";
                    v.Label.color = new Color(0.75f, 0.85f, 0.95f);
                    break;
                case CarState.Requested:
                    v.Label.text = En ? $"OWNER WAITING!\nBring to entrance" : $"SAHİBİ BEKLİYOR!\nGirişe getir";
                    v.Label.color = new Color(1f, 0.55f, 0.20f);
                    break;
                case CarState.Delivered:
                    v.Label.text = En ? "Thank you!" : "Teşekkürler!";
                    v.Label.color = new Color(0.40f, 1f, 0.55f);
                    break;
            }
        }

        // ================================================================= loop
        private void Update()
        {
            if (!IsShiftActive) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            float now = Time.time;

            float dt = Time.deltaTime;
            SyncRedCarpetVisual();

            int waiting = 0, custody = 0;
            foreach (ValetCar v in _cars)
            {
                if (v.State == CarState.Approaching || v.State == CarState.WaitingPark) waiting++;
                if (v.State != CarState.Delivered) custody++;
            }
            if (waiting == 0 && custody < 6 && FreeBayCount() > 0 && now >= _nextArrival)
            {
                bool vipRadio = SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.hasValetVipRadio;
                _nextArrival = now + (vipRadio ? Random.Range(6.5f, 11.5f) : Random.Range(9.5f, 16.5f));
                SpawnCustomer();
            }

            SedanVehicleController driving = mode.IsDriving ? mode.CurrentVehicle : null;
            bool anyRequested = false;
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                ValetCar v = _cars[i];
                if (v.Car == null)
                {
                    if (v.CustomerNpcObj != null) Destroy(v.CustomerNpcObj);
                    if (v.Bay >= 0 && _bayOwner[v.Bay] == v) _bayOwner[v.Bay] = null;
                    _cars.RemoveAt(i);
                    continue;
                }

                UpdateCustomerNpc(v, dt);

                if (v.Label != null && _labelCamera != null)
                    v.Label.transform.rotation = Quaternion.LookRotation(v.Label.transform.position - _labelCamera.transform.position);

                if (v.State == CarState.Approaching)
                {
                    Vector3 cur = v.Car.transform.position;
                    Vector3 target = Arrival + Vector3.up * 0.16f;
                    Vector3 delta = target - cur;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist <= 0.18f)
                    {
                        v.Car.transform.position = target;
                        CompleteCustomerArrival(v, mode);
                    }
                    else
                    {
                        float spd = Mathf.Clamp(dist * 1.4f, 2.2f, 7.2f);
                        v.Car.transform.position = cur + (delta / dist) * Mathf.Min(dist, spd * dt);
                    }
                    continue;
                }

                if (v.State == CarState.Delivered)
                {
                    if (v.CustomerNpcObj == null && !v.NpcBoardingCar)
                    {
                        if (v.Rb != null && !v.Rb.isKinematic) v.Rb.isKinematic = true;
                        v.Car.transform.position += v.Car.transform.forward * (7.5f * dt);
                    }
                    if (now >= v.DespawnAt) RemoveCar(v);
                    continue;
                }

                bool playerHasIt = driving == v.Car;
                if (v.SettleCheckAt > 0f)
                {
                    if (playerHasIt) v.SettleCheckAt = -1f;               // got back in: cancel
                    else if (now >= v.SettleCheckAt && v.Car.SpeedKmh < StopSpeed) { v.SettleCheckAt = -1f; JudgeAfterExit(v); }
                    else if (now >= v.SettleCheckAt + 4f) { v.SettleCheckAt = -1f; JudgeAfterExit(v); }
                    if (v.State == CarState.Delivered || v.Car == null) continue;
                }
                if (playerHasIt)
                {
                    v.Accepted = true;
                    v.MaxLotSpeed = Mathf.Max(v.MaxLotSpeed, v.Car.SpeedKmh);
                    if (v.State == CarState.WaitingPark && now >= _nextBayCheck)
                    {
                        _nextBayCheck = now + .55f;
                        if (v.Bay < 0 || Occupied(v.Bay, v.Car)) ReserveBay(v);
                    }
                    if (CheckLeash(v)) continue;
                }

                if (v.State == CarState.Parked && now - v.ParkedAt >= v.ReturnAfter)
                {
                    v.State = CarState.Requested;
                    v.RequestAt = now;
                    UpdateCarLabel(v);
                    SpawnValetCustomerNpc(v, atDropOffReturn: true);
                    GameFeelAudio.PlayUiClick();
                    mode.RaiseStatusMessage(En
                        ? $"🔔 {v.OwnerName} wants their {v.NameEn} (P{v.Bay + 1}) back — bring it to the golden drop-off!"
                        : $"🔔 {v.OwnerName}, {v.NameTr} aracını istiyor (P{v.Bay + 1}) — girişteki altın teslim noktasına getir!");
                }
                if (v.State == CarState.Requested) anyRequested = true;
            }

            ValetCar parkingNow = null;
            foreach (ValetCar v in _cars) if (v.State == CarState.WaitingPark && driving == v.Car) parkingNow = v;
            for (int b=0;b<_bayMarkers.Length;b++)
            {
                bool target=parkingNow != null && parkingNow.Bay==b;
                if (_bayMarkers[b].activeSelf!=target) _bayMarkers[b].SetActive(target);
            }
            ValetCar deliveringNow = null;
            foreach (ValetCar v in _cars) if (v.State == CarState.Requested && driving == v.Car) deliveringNow = v;
            if (_dropMarker.activeSelf != anyRequested) _dropMarker.SetActive(anyRequested);
            if (now < _nextGuide) return;
            _nextGuide=now+.25f;

            RefreshHud(parkingNow, deliveringNow);
        }

        readonly Collider[] _overlaps = new Collider[24];

        bool Occupied(int bay,SedanVehicleController own)
        {
            int count = Physics.OverlapBoxNonAlloc(BayCenter(bay)+Vector3.up, new Vector3(1.32f,.68f,2.48f),
                _overlaps,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var other=_overlaps[i].GetComponentInParent<SedanVehicleController>();
                if(other && other!=own) return true;
            }
            return false;
        }

        private void ReserveBay(ValetCar v)
        {
            if(v.Bay>=0) _bayOwner[v.Bay]=null;
            v.Bay=-1;
            int best = -1;
            float bestD = float.MaxValue;
            Vector3 p = v.Car.transform.position;
            for (int i = 0; i < _bayOwner.Length; i++)
            {
                if (_bayOwner[i] != null || Occupied(i,v.Car)) continue;
                float d = (BayCenter(i) - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) { UpdateCarLabel(v); return; }
            v.Bay = best;
            _bayOwner[best] = v;
            UpdateCarLabel(v);
            PlayerModeController.Instance?.RaiseStatusMessage(En
                ? $"🅿️ Park the {v.NameEn} in bay P{best + 1} (green), then step out."
                : $"🅿️ {v.NameTr} aracını P{best + 1} park yerine (yeşil) bırak, sonra arabadan in.");
        }

        /// <summary>Returns true when the car was lost (driven off with).</summary>
        private bool CheckLeash(ValetCar v)
        {
            Vector3 p = v.Car.transform.position;
            float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(Mall.x, Mall.z - 26f));
            PlayerModeController mode = PlayerModeController.Instance;
            if (d > LeashLoseMeters)
            {
                int penalty = Mathf.Max(25, v.Fee) + DamageCharge(v, DamageAmount(v));
                RecordReview(1f);
                ApplyPenalty(penalty);
                mode?.RaiseStatusMessage(En
                    ? $"🚨 You drove off with a customer's {v.NameEn}! The owner called the mall security. -{penalty} ₺"
                    : $"🚨 Müşterinin {v.NameTr} aracıyla gezmeye çıktın! Sahibi AVM güvenliğini aradı. -{penalty} ₺");
                RemoveCar(v);
                return true;
            }
            _leashWarnCooldown -= Time.deltaTime;
            if (d > LeashWarnMeters && _leashWarnCooldown <= 0f)
            {
                _leashWarnCooldown = 6f;
                mode?.RaiseStatusMessage(En
                    ? "⚠️ This is a customer's car — head back to the AVM lot!"
                    : "⚠️ Bu müşterinin arabası — AVM otoparkına geri dön!");
            }
            return false;
        }

        // ================================================================= park / deliver on exit
        private void HandleExitedVehicle(SedanVehicleController car)
        {
            if (!IsShiftActive || car == null) return;
            ValetCar v = _cars.Find(c => c.Car == car);
            if (v == null) return;
            PlayerModeController mode = PlayerModeController.Instance;

            if (v.State == CarState.WaitingPark || v.State == CarState.Requested)
            {
                // The car may still be rolling the moment the player steps out; judge it once it has settled.
                v.SettleCheckAt = Time.time + 1.1f;
                return;
            }

            if (v.State == CarState.Parked && v.Bay >= 0 && !IsInBay(v, out _, out _))
            {
                // moved a parked car around: treat it as waiting again so it gets re-parked
                v.State = CarState.WaitingPark;
                UpdateCarLabel(v);
            }
        }

        private void JudgeAfterExit(ValetCar v)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (v.State == CarState.WaitingPark)
            {
                if (v.Bay < 0 || !IsInBay(v, out float centreErr, out float yawErr))
                {
                    if (_lastExited != v || Time.time - v.ArrivedAt > 3f)
                        mode?.RaiseStatusMessage(En
                            ? $"🅿️ Not parked yet — leave the car inside the green bay{(v.Bay >= 0 ? $" P{v.Bay + 1}" : "")}."
                            : $"🅿️ Henüz park etmedin — arabayı yeşil park yerinin{(v.Bay >= 0 ? $" (P{v.Bay + 1})" : "")} içine bırak.");
                    _lastExited = v;
                    return;
                }
                v.State = CarState.Parked;
                if (v.FeePaid)
                {
                    UpdateCarLabel(v);
                    return;
                }
                v.FeePaid=true;
                v.ParkedAt = Time.time;
                v.ReturnAfter = Random.Range(40f, 75f);
                v.ParkPrecision = Mathf.Clamp01(1f - centreErr / 1.0f) * Mathf.Clamp01(1f - yawErr / 25f);
                _shiftParked++;
                _shiftFees += CareerSystem.Pay(CareerSystem.Valet, v.Fee);
                UpdateCarLabel(v);
                GameFeelAudio.PlayCoinChime();
                string grade = v.ParkPrecision > 0.8f ? (En ? "Perfect park!" : "Kusursuz park!")
                             : v.ParkPrecision > 0.45f ? (En ? "Good park." : "Güzel park.")
                             : (En ? "Parked a bit crooked." : "Biraz yamuk park ettin.");
                mode?.RaiseStatusMessage(En
                    ? $"✅ {grade} +{v.Fee} ₺ fee. The owner will call for the car later."
                    : $"✅ {grade} +{v.Fee} ₺ ücret. Sahibi birazdan aracını isteyecek.");
                return;
            }

            if (v.State == CarState.Requested)
            {
                if (!Measure(v,DropOff,true).Ready)
                {
                    mode?.RaiseStatusMessage(En
                        ? "🅿️ Bring the car right up to the glowing entrance spot."
                        : "🅿️ Arabayı girişteki parlayan teslim noktasına getir.");
                    return;
                }
                Deliver(v);
            }
        }

        // Project the vehicle rectangle onto both bay axes. Nose-in and reverse use the same test.
        private readonly struct Alignment
        {
            public readonly float X,Z,Yaw,WidthError,LengthError;
            public readonly bool Ready;
            public float Distance => Mathf.Sqrt(X*X+Z*Z);
            public Alignment(Vector3 offset,float yaw,float halfWidth,float halfLength,float speed,bool handover)
            {
                X=offset.x;
                Z=offset.z;
                float angle=Mathf.Abs(Mathf.DeltaAngle(yaw,0));
                Yaw=Mathf.Min(angle,180-angle);
                float sin=Mathf.Sin(Yaw*Mathf.Deg2Rad), cos=Mathf.Cos(Yaw*Mathf.Deg2Rad);
                WidthError=Mathf.Abs(X)+halfWidth*cos+halfLength*sin-(handover?1.73f:1.45f);
                LengthError=Mathf.Abs(Z)+halfLength*cos+halfWidth*sin-(handover?2.9f:2.7f);
                Ready=WidthError<=0 && LengthError<=0 && speed<StopSpeed;
            }
        }

        static Alignment Measure(ValetCar v,Vector3 destination,bool handover)
        {
            var body=v.Body;
            var tr=v.Car.transform;
            Vector3 centre=body?tr.TransformPoint(body.center):tr.position;
            var size=body?Vector3.Scale(body.size,tr.lossyScale):new Vector3(1.9f,1,4.46f);
            return new Alignment(centre-destination,tr.eulerAngles.y,Mathf.Abs(size.x)*.5f,
                Mathf.Abs(size.z)*.5f,v.Car.SpeedKmh,handover);
        }

        private bool IsInBay(ValetCar v,out float centreErr,out float yawErr)
        {
            var a=Measure(v,BayCenter(v.Bay),false);
            centreErr=a.Distance;
            yawErr=a.Yaw;
            return a.Ready && !Occupied(v.Bay,v.Car);
        }

        string Guide(ValetCar v,bool returning)
        {
            if(!returning && v.Bay<0) return En?"Waiting for an empty bay":"Boş yer aranıyor";
            string target=returning?(En?"Return":"Teslim"):$"P{v.Bay+1}";
            var a=Measure(v,returning?DropOff:BayCenter(v.Bay),returning);
            if(a.Ready) return target+(En?"  ·  In position. Step out.":"  ·  Tamam. Araçtan in.");
            if(a.Distance>5) return $"{target}  ·  {a.Distance:0.0} m  ·  {v.Car.SpeedKmh:0} km/h";
            if(a.Yaw>10) return $"{target}  ·  {a.Yaw:0}°  ·  "+(En?"Straighten the car":"Aracı düzelt");
            if(a.WidthError<=0 && a.LengthError<=0) return target+(En?"  ·  Brake to stop":"  ·  Frenle ve dur");
            bool across=a.WidthError>a.LengthError;
            var delta=across?Vector3.right*a.X:Vector3.forward*a.Z;
            Vector3 local=v.Car.transform.InverseTransformDirection(-delta);
            string dir=across?(local.x>0?(En?"Right":"Sağa"):(En?"Left":"Sola")):
                (local.z>0?(En?"Forward":"İleri"):(En?"Back":"Geri"));
            return $"{target}  ·  {dir} {delta.magnitude:0.00} m  ·  {a.Yaw:0}°";
        }

        private static float DamageAmount(ValetCar v)
        {
            float healthLoss = v.Damage != null ? Mathf.Max(0f, v.HealthAtStart - v.Damage.HealthNormalized) : 0f;
            return Mathf.Max(healthLoss, v.Probe != null ? v.Probe.ImpactScore / 60f : 0f);
        }

        private static int DamageCharge(ValetCar v, float damage)
        {
            float strict = v.Tier == Tier.Luxury ? 0.6f : 1f;
            return damage > 0.03f * strict ? Mathf.Clamp(Mathf.RoundToInt(v.Fee * damage * 3f + 15f), 15, 250) : 0;
        }

        private static void RecordReview(float stars)
        {
            var sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return;
            var d = sm.Data;
            d.transportValetRating = TransportShift.Review(d.transportValetRating, d.transportValetReviews++, stars);
            sm.Save();
        }

        private void Deliver(ValetCar v)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            float parkTime = v.ParkedAt - v.ArrivedAt;
            float returnTime = Time.time - v.RequestAt;
            SaveData sd = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool vipMaster = sd != null && sd.ownsIapSimValetVip;
            float damage = vipMaster ? 0f : DamageAmount(v);

            float parkSpeed = parkTime < 20f ? 1f : parkTime < 40f ? 0.6f : parkTime < 70f ? 0.3f : 0f;
            float returnSpeed = returnTime < 25f ? 1f : returnTime < 45f ? 0.6f : returnTime < 75f ? 0.25f : 0f;
            float tipRate = 0.05f + 0.15f * parkSpeed + 0.15f * v.ParkPrecision + 0.15f * returnSpeed;
            float tierMult = v.Tier == Tier.Luxury ? 1.25f : v.Tier == Tier.Premium ? 1.1f : 1f;

            List<string> notes = new List<string>(3);
            int penalty = vipMaster ? 0 : DamageCharge(v, damage);
            float strict = v.Tier == Tier.Luxury ? 0.6f : 1f; // luxury owners notice smaller scratches
            if (damage > 0.15f * strict)
            {
                tipRate = 0f;

                notes.Add(En ? $"damaged the car (-{penalty} ₺)" : $"arabaya hasar verdin (-{penalty} ₺)");
            }
            else if (damage > 0.03f * strict)
            {
                tipRate *= 0.4f;
                notes.Add(En ? $"small scratch (-{penalty} ₺)" : $"ufak çizik (-{penalty} ₺)");
            }
            if (v.MaxLotSpeed > LotSpeedLimitKmh)
            {
                tipRate *= 0.5f;
                notes.Add(En ? $"too fast ({v.MaxLotSpeed:0} km/h)" : $"çok hızlı sürdün ({v.MaxLotSpeed:0} km/s)");
            }

            GetValetCareerLevel(out int valetLv, out _, out _);
            float careerMul = 1f + (valetLv - 1) * 0.06f;
            float redCarpetMul = (vipMaster || (sd != null && sd.hasValetRedCarpet)) ? 1.25f : 1f;
            float sensorPrecision = (vipMaster || (sd != null && sd.hasValetParkSensor)) ? Mathf.Clamp01(v.ParkPrecision + (vipMaster ? 0.25f : 0.18f)) : v.ParkPrecision;
            float vipMasterTipMul = vipMaster ? 1.50f : 1f;
            tipRate = 0.05f + 0.15f * parkSpeed + 0.15f * sensorPrecision + 0.15f * returnSpeed;
            if (damage > 0.15f * strict) tipRate = 0f;
            else if (damage > 0.03f * strict) tipRate *= 0.4f;
            if (v.MaxLotSpeed > LotSpeedLimitKmh) tipRate *= 0.5f;

            // Consecutive scratch-free streak multiplier (up to 2.0x VIP tip!) + VIP Rush fast-return bonus!
            if (damage <= 0.03f * strict && penalty == 0) _flawlessStreak++;
            else _flawlessStreak = 0;
            float streakMul = Mathf.Min(2.0f, 1f + Mathf.Max(0, _flawlessStreak - 1) * 0.20f);
            int vipRushBonus = (v.Tier >= Tier.Premium && returnTime < 22f && penalty == 0) ? 120 : 0;
            if (vipRushBonus > 0) notes.Add(En ? $"⚡ VIP Rush +{vipRushBonus} ₺" : $"⚡ VIP Hızlı Teslim +{vipRushBonus} ₺");
            if (_flawlessStreak >= 2) notes.Add(En ? $"🔥 {_flawlessStreak}x Streak" : $"🔥 {_flawlessStreak}x Çiziksiz Seri");

            int tip = Mathf.RoundToInt(v.Fee * tipRate * tierMult * careerMul * redCarpetMul * streakMul * vipMasterTipMul) + vipRushBonus;
            float stars = Mathf.Clamp(1f + 4f * (tipRate / 0.5f), 1f, 5f);
            if (penalty > 0) stars = damage > 0.15f * strict ? 1f : Mathf.Min(stars, 3f);
            RecordReview(stars);

            if (tip > 0) tip = CareerSystem.Pay(CareerSystem.Valet, tip, countsAsJob: false);
            if (penalty > 0) ApplyPenalty(penalty);
            if (sd != null)
            {
                sd.valetTotalDelivered++;
                if (stars >= 4.5f) sd.valetPerfectParks++;
                sd.valetTotalEarnings += Mathf.Max(0, v.Fee + tip - penalty);
                int baseXp = stars >= 4.5f ? 55 : (penalty > 0 ? 10 : 35);
                sd.valetCareerXp += vipMaster ? baseXp * 2 : baseXp;
                SaveManager.Instance.Save();
            }
            _shiftTips += tip;
            _shiftDelivered++;
            _shiftStarSum += stars;

            v.State = CarState.Delivered;
            v.DespawnAt = Time.time + 2.5f;
            if (v.Trigger != null) v.Trigger.enabled = false;
            if (v.CustomerNpcObj != null)
            {
                v.NpcWalkingToMall = false;
                v.NpcBoardingCar = true;
                NpcSpeechBubbleManager.Say(v.CustomerNpcObj.transform, v.OwnerName,
                    stars >= 4.2f ? (En ? "Spotless service, thank you!" : "Tertemiz hizmet, eline sağlık!") : (En ? "Thanks, got my keys." : "Teşekkürler, iyi çalışmalar."),
                    2.2f, NpcBubbleMood.Friendly, 1.95f);
            }
            if (v.Bay >= 0 && _bayOwner[v.Bay] == v) _bayOwner[v.Bay] = null;
            UpdateCarLabel(v);
            if (tip > 0) GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(v.Car.transform.position + Vector3.up * 1.4f, new Color(0.4f, 1f, 0.55f), 10, 0.7f);

            string starStr = new string('★', Mathf.RoundToInt(stars)) + new string('☆', 5 - Mathf.RoundToInt(stars));
            string why = notes.Count > 0 ? " · " + string.Join(", ", notes) : "";
            mode?.RaiseStatusMessage(En
                ? $"🤝 Car returned {starStr} · Tip +{tip} ₺{why}"
                : $"🤝 Araç teslim edildi {starStr} · Bahşiş +{tip} ₺{why}");
        }

        private void ApplyPenalty(int amount)
        {
            if (amount <= 0) return;
            int take = 0;
            SaveManager sm = SaveManager.Instance;
            if (sm != null)
            {
                take = Mathf.Min(amount, Mathf.Max(0, sm.Data.money));
                if (take > 0) sm.TrySpend(take);
            }
            _shiftPenalties += take;
        }

        private void RefreshHud(ValetCar parking, ValetCar delivering)
        {
            if (_hudText == null) return;
            int waiting = 0, parked = 0, requested = 0;
            foreach (ValetCar v in _cars)
            {
                if (v.State == CarState.WaitingPark) waiting++;
                else if (v.State == CarState.Parked) parked++;
                else if (v.State == CarState.Requested) requested++;
            }
            string task;
            float alignScore = 0f;
            bool hasSensor = SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.hasValetParkSensor;
            if (_careerHudBtn != null)
            {
                bool showCareerBtn = parking == null && delivering == null;
                if (_careerHudBtn.gameObject.activeSelf != showCareerBtn) _careerHudBtn.gameObject.SetActive(showCareerBtn);
                if (_careerHudBtnText != null) _careerHudBtnText.text = En ? "📋 Upgrades" : "📋 Ekipman";
            }

            if (parking != null)
            {
                task = Guide(parking, false);
                if (parking.Bay >= 0)
                {
                    var a = Measure(parking, BayCenter(parking.Bay), false);
                    alignScore = a.Ready ? 1f : Mathf.Clamp01(1f - (a.Distance / 8f)) * Mathf.Clamp01(1f - (a.Yaw / 45f));
                    if (hasSensor && a.Distance < 9.5f)
                    {
                        task += a.Ready
                            ? (En ? " · 🔊 SENSOR: PERFECT" : " · 🔊 SENSÖR: TAM HİZALI")
                            : $" · 🔊 {a.Distance:0.0}m / {a.Yaw:0}°";
                        TickParkSensorBeep(a.Distance, a.Ready);
                    }
                }
            }
            else if (delivering != null)
            {
                task = Guide(delivering, true);
                var a = Measure(delivering, DropOff, true);
                alignScore = a.Ready ? 1f : Mathf.Clamp01(1f - (a.Distance / 10f));
                if (hasSensor && a.Distance < 9.5f)
                {
                    task += a.Ready
                        ? (En ? " · 🔊 SENSOR: READY" : " · 🔊 SENSÖR: TESLİME HAZIR")
                        : $" · 🔊 {a.Distance:0.0}m";
                    TickParkSensorBeep(a.Distance, a.Ready);
                }
            }
            else if (requested > 0) task = En ? $"{requested} owner(s) waiting at the entrance!" : $"{requested} müşteri girişte bekliyor!";
            else if (waiting > 0) task = En ? "A car is waiting at the entrance" : "Girişte park bekleyen araç var";
            else task = En ? "Waiting for the next customer…" : "Sıradaki müşteri bekleniyor…";

            if (_hudAlignFill != null)
            {
                _hudAlignFill.rectTransform.anchorMax = new Vector2(alignScore, 1f);
                _hudAlignFill.color = alignScore >= 0.92f
                    ? new Color(0.24f, 0.95f, 0.52f, 1f)
                    : (alignScore >= 0.45f ? new Color(0.98f, 0.78f, 0.24f, 1f) : new Color(0.22f, 0.72f, 0.96f, 1f));
            }

            string streakStr = _flawlessStreak >= 2 ? $" · 🔥 {_flawlessStreak}x" : "";
            _hudText.text = (En
                ? $"VALET · Earned {_shiftFees} ₺ + tips {_shiftTips} ₺ · Parked {parked}{streakStr}"
                : $"VALE · Kazanç {_shiftFees} ₺ + bahşiş {_shiftTips} ₺ · Parkta {parked}{streakStr}") + "\n" + task;
        }

        private void TickParkSensorBeep(float distMeters, bool ready)
        {
            if (Time.unscaledTime < _nextSensorBeep) return;
            float interval = ready ? 0.22f : Mathf.Clamp(distMeters * 0.16f, 0.26f, 1.15f);
            _nextSensorBeep = Time.unscaledTime + interval;
            GameFeelAudio.PlayUiClick();
        }
    }

    /// <summary>Sums hard impacts on a valet customer's car (used to cut the tip / charge damages).</summary>
    public sealed class ValetImpactProbe : MonoBehaviour
    {
        public float ImpactScore { get; private set; }
        private float _lastHitTime = -10f;

        private void OnCollisionEnter(Collision c)
        {
            if (c == null || c.contactCount == 0) return;
            if (Time.time - _lastHitTime < 0.35f) return;
            if (c.GetContact(0).normal.y > 0.6f) return; // landing on the ground isn't a crash
            float v = c.relativeVelocity.magnitude;
            if (v > 2.2f)
            {
                ImpactScore += v;
                _lastHitTime = Time.time;
            }
        }
    }
}
