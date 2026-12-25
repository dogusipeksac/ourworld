using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Pillar 3B: Buyable Real Estate Portfolio (Lakefront Timber Cabin, Aydos Hilltop Villa, Atlas Mall Residence):
    /// - Builds 3 signature 3D properties on scenic open plots across Sultanbeyli.
    /// - Buy permanently, teleport home & rest (100% Energy + Health), upgrade 3 exterior decor tiers (real 3D lanterns/terrace/pool),
    ///   and toggle Rent Out for steady real-time passive rental income (offline catch-up up to 24h)!
    /// </summary>
    public sealed class RealEstatePortfolioManager : MonoBehaviour
    {
        public static RealEstatePortfolioManager Instance { get; private set; }

        public struct PropertyDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public string DescTr;
            public string DescEn;
            public Vector3 WorldPos;
            public Vector3 TeleportPos;
            public float Yaw;
            public int BuyPrice;
            public int DecorCost;
            public int BaseRentPerHour;
            public Color WallColor;
            public Color RoofColor;
        }

        public static readonly PropertyDef[] Catalog =
        {
            new PropertyDef
            {
                Id = "prop_lake_cabin",
                NameTr = "Gölet Kenarı Ahşap Ev",
                NameEn = "Lakefront Timber Cabin",
                DescTr = "Zümrüt Göleti manzaralı ahşap ev · Ücretsiz tekne kiralama dahil!",
                DescEn = "Cozy timber cabin overlooking Emerald Lake · Includes free boat rentals!",
                WorldPos = new Vector3(-160f, 0.12f, -34f),
                TeleportPos = new Vector3(-160f, 0.25f, -27f),
                Yaw = 0f,
                BuyPrice = 2200,
                DecorCost = 450,
                BaseRentPerHour = 190,
                WallColor = new Color(0.64f, 0.42f, 0.24f),
                RoofColor = new Color(0.24f, 0.38f, 0.26f)
            },
            new PropertyDef
            {
                Id = "prop_atlas_residence",
                NameTr = "Kuzey Plaza AVM Rezidans Dairesi",
                NameEn = "Kuzey Plaza Mall Modern Residence",
                DescTr = "AVM'ye 20 metre · Modern cam teraslı dubleks rezidans",
                DescEn = "Steps from Kuzey Plaza Mall · Modern glass-balcony duplex residence",
                WorldPos = new Vector3(-72.8f, 0.12f, -64.4f), // behind the pavement: it used to stand on the avenue,
                TeleportPos = new Vector3(-78.4f, 0.25f, -64.4f),
                Yaw = -90f,
                BuyPrice = 3200,
                DecorCost = 650,
                BaseRentPerHour = 290,
                WallColor = new Color(0.86f, 0.89f, 0.94f),
                RoofColor = new Color(0.18f, 0.26f, 0.36f)
            },
            new PropertyDef
            {
                Id = "prop_aydos_villa",
                NameTr = "Çamtepe Manzaralı Villa",
                NameEn = "Çamtepe Hilltop Luxury Villa",
                DescTr = "Çift katlı havuzlu taş villa · En yüksek kira getirisi",
                DescEn = "Two-story hilltop villa with garden terrace & highest rental yield",
                WorldPos = new Vector3(204f, 0.12f, -80.5f),
                TeleportPos = new Vector3(196f, 0.25f, -80.5f),
                Yaw = -90f,
                BuyPrice = 4500,
                DecorCost = 900,
                BaseRentPerHour = 440,
                WallColor = new Color(0.96f, 0.94f, 0.89f),
                RoofColor = new Color(0.76f, 0.28f, 0.20f)
            }
        };

        private readonly GameObject[] _decorTier2 = new GameObject[3];
        private readonly GameObject[] _decorTier3 = new GameObject[3];
        private readonly List<Material> _mats = new List<Material>(14);
        private bool _subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_RealEstatePortfolio");
            go.AddComponent<RealEstatePortfolioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildWorldProperties();
            RefreshWorldDecor();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        private Material MakeMat(Color col, Color? emit = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (emit.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
            }
            _mats.Add(m);
            return m;
        }

        private void BuildWorldProperties()
        {
            Material glass = MakeMat(new Color(0.28f, 0.56f, 0.74f));
            Material wood = MakeMat(new Color(0.45f, 0.28f, 0.16f));
            Material lantern = MakeMat(new Color(1.0f, 0.86f, 0.42f), new Color(1.0f, 0.78f, 0.30f) * 1.8f);
            Material poolWater;
            Shader clearShader = Resources.Load<Shader>("ClearPoolSurface");
            if (clearShader != null)
            {
                poolWater = new Material(clearShader) { name = "MAT_GardenPoolClearWater" };
                poolWater.SetVector("_Size", new Vector4(3.2f, 4.2f, 0f, 0f));
                _mats.Add(poolWater);
            }
            else poolWater = MakeMat(new Color(0.16f, 0.80f, 0.92f), new Color(0.10f, 0.52f, 0.68f) * 0.5f);

            for (int i = 0; i < Catalog.Length; i++)
            {
                PropertyDef p = Catalog[i];
                GameObject root = new GameObject($"RealEstate_{p.Id}");
                root.transform.SetParent(transform, false);
                root.transform.position = p.WorldPos;
                root.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);

                Material wall = MakeMat(p.WallColor);
                Material roof = MakeMat(p.RoofColor);

                bool isVilla = i == 2;
                float h = isVilla ? 6.2f : (i == 1 ? 5.6f : 3.6f);
                MakeBox(root.transform, "HouseBody", new Vector3(0f, h * 0.5f, 0f), new Vector3(8.2f, h, 6.4f), wall, true);
                MakeBox(root.transform, "Roof", new Vector3(0f, h + 0.35f, 0f), new Vector3(8.9f, 0.7f, 7.1f), roof, false);
                MakeBox(root.transform, "Door", new Vector3(0f, 1.15f, 3.24f), new Vector3(1.35f, 2.3f, 0.14f), wood, false);
                MakeBox(root.transform, "WindowL", new Vector3(-2.5f, 1.8f, 3.24f), new Vector3(1.8f, 1.3f, 0.12f), glass, false);
                MakeBox(root.transform, "WindowR", new Vector3( 2.5f, 1.8f, 3.24f), new Vector3(1.8f, 1.3f, 0.12f), glass, false);
                if (h > 4.5f)
                {
                    MakeBox(root.transform, "Balcony", new Vector3(0f, 3.4f, 3.85f), new Vector3(5.6f, 0.24f, 1.4f), wood, false);
                    MakeBox(root.transform, "UpperGlass", new Vector3(0f, 4.7f, 3.24f), new Vector3(5.2f, 1.5f, 0.12f), glass, false);
                }

                // Decor Tier 2: Garden Lanterns & Wooden Porch Deck
                GameObject d2 = new GameObject("DecorTier2");
                d2.transform.SetParent(root.transform, false);
                MakeBox(d2.transform, "PorchDeck", new Vector3(0f, 0.10f, 4.6f), new Vector3(6.8f, 0.20f, 2.6f), wood, true);
                MakeBox(d2.transform, "LanternL", new Vector3(-3.0f, 1.5f, 5.4f), new Vector3(0.32f, 0.42f, 0.32f), lantern, false);
                MakeBox(d2.transform, "LanternR", new Vector3( 3.0f, 1.5f, 5.4f), new Vector3(0.32f, 0.42f, 0.32f), lantern, false);
                _decorTier2[i] = d2;

                // Decor Tier 3: Luxury Garden Plunge Pool & Pergola
                GameObject d3 = new GameObject("DecorTier3");
                d3.transform.SetParent(root.transform, false);
                MakeBox(d3.transform, "PoolFrame", new Vector3(5.8f, 0.15f, 2.2f), new Vector3(3.8f, 0.32f, 4.8f), wall, true);
                MakeBox(d3.transform, "PoolWater", new Vector3(5.8f, 0.28f, 2.2f), new Vector3(3.2f, 0.10f, 4.2f), poolWater, false);
                _decorTier3[i] = d3;

                SphereCollider trigCol = root.AddComponent<SphereCollider>();
                trigCol.isTrigger = true;
                trigCol.radius = 4.8f;
                InteractableTrigger trig = root.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, p.Id, p.NameTr, 4.8f);
                trig.SetCustomPrompt($"Emlak & Ev: {p.NameTr}", $"Real Estate: {p.NameEn}");
            }
        }

        private static void MakeBox(Transform p, string n, Vector3 pos, Vector3 scl, Material m, bool col)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scl;
            if (!col) Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (trig.InteractableId == Catalog[i].Id)
                {
                    if (IsOwned(i))
                    {
                        int idx = i;
                        EconomyOwnerPanel.Open(this, LocalizationService.IsEnglish ? Catalog[i].NameEn : Catalog[i].NameTr,
                            GetSaleValue(i), () => RestAtProperty(idx), () => SellProperty(idx));
                    }
                    else OpenWorldSandboxHubPanel.OpenToTab(3); // Real Estate tab
                    return;
                }
            }
        }

        public static bool IsOwned(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null && d.ownedPropertyIds != null && idx >= 0 && idx < Catalog.Length && d.ownedPropertyIds.Contains(Catalog[idx].Id);
        }

        public static bool IsRentedOut(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.ownedPropertyIds == null || idx < 0 || idx >= Catalog.Length) return false;
            int pos = d.ownedPropertyIds.IndexOf(Catalog[idx].Id);
            return pos >= 0 && d.propertyRentedFlags != null && pos < d.propertyRentedFlags.Count && d.propertyRentedFlags[pos];
        }

        public static int GetDecorTier(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.ownedPropertyIds == null || idx < 0 || idx >= Catalog.Length) return 0;
            int pos = d.ownedPropertyIds.IndexOf(Catalog[idx].Id);
            if (pos < 0) return 0;
            return d.propertyDecorTiers != null && pos < d.propertyDecorTiers.Count ? Mathf.Max(1, d.propertyDecorTiers[pos]) : 1;
        }

        public static int GetPropertyRentPerHour(int idx)
        {
            return IsOwned(idx) && IsRentedOut(idx) ? Mathf.Max(0, EconomyInvestmentLedger.PropertyGross(idx) - EconomyInvestmentLedger.PropertyCosts(idx)) : 0;
        }

        public static int GetPendingRentTotal()
        {
            EconomyInvestmentLedger.Tick();
            return Mathf.Max(0, SaveManager.Instance?.Data?.ownerRentPending ?? 0);
        }

        public bool TryBuyProperty(int idx, out string msg)
        {
            EconomyInvestmentLedger.Tick();
            bool en = LocalizationService.IsEnglish;
            if (idx < 0 || idx >= Catalog.Length) { msg = ""; return false; }
            PropertyDef p = Catalog[idx];
            if (IsOwned(idx)) { msg = en ? "Already own this property!" : "Bu mülk zaten senin!"; return false; }
            SaveManager sm = SaveManager.Instance;
            if (sm == null || !sm.TrySpend(p.BuyPrice))
            {
                msg = en ? $"Need {p.BuyPrice} ₺ to purchase!" : $"Satın almak için {p.BuyPrice} ₺ gerekli!";
                return false;
            }
            SaveData d = sm.Data;
            if (d.ownedPropertyIds == null) d.ownedPropertyIds = new List<string>();
            if (d.propertyRentedFlags == null) d.propertyRentedFlags = new List<bool>();
            if (d.propertyDecorTiers == null) d.propertyDecorTiers = new List<int>();
            EconomyInvestmentLedger.Ensure(d);
            d.ownerInvestmentHours[idx + 3] = 0;
            while (d.propertyRentedFlags.Count < d.ownedPropertyIds.Count) d.propertyRentedFlags.Add(false);
            while (d.propertyDecorTiers.Count < d.ownedPropertyIds.Count) d.propertyDecorTiers.Add(1);
            d.ownedPropertyIds.Add(p.Id);
            d.propertyRentedFlags.Add(false);
            d.propertyDecorTiers.Add(1);
            if (d.lastRentCollectUtc <= 0) d.lastRentCollectUtc = DateTime.UtcNow.Ticks;
            sm.Save();

            RefreshWorldDecor();
            NeighborhoodReputation.AddReputation(85);
            GameFeelAudio.PlayMilestoneFanfare();
            msg = en ? $"🏡 Purchased {p.NameEn}! Decorate or rent it out for passive income!" : $"🏡 {p.NameTr} tapusu artık senin! Dekore edebilir veya kiraya verebilirsin!";
            return true;
        }

        public bool TryUpgradeDecor(int idx, out string msg)
        {
            EconomyInvestmentLedger.Tick();
            bool en = LocalizationService.IsEnglish;
            if (!IsOwned(idx)) { msg = en ? "Purchase property first!" : "Önce evi satın al!"; return false; }
            int tier = GetDecorTier(idx);
            if (tier >= 3) { msg = en ? "Max luxury decor (Tier 3)!" : "En üst lüks dekorasyon (Sv.3)!"; return false; }
            int cost = Catalog[idx].DecorCost * tier;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || !sm.TrySpend(cost))
            {
                msg = en ? $"Decor upgrade costs {cost} ₺!" : $"Dekorasyon yükseltmesi {cost} ₺!";
                return false;
            }
            int pos = sm.Data.ownedPropertyIds.IndexOf(Catalog[idx].Id);
            while (sm.Data.propertyDecorTiers.Count <= pos) sm.Data.propertyDecorTiers.Add(1);
            sm.Data.propertyDecorTiers[pos] = tier + 1;
            sm.Save();
            RefreshWorldDecor();
            GameFeelAudio.PlayCoinChime();
            msg = en ? $"✨ Exterior upgraded to Tier {tier + 1} (+20% rent value)!" : $"✨ Ev dekorasyonu Sv.{tier + 1} oldu (+%20 kira değeri)!";
            return true;
        }

        public bool ToggleRentOut(int idx, out string msg)
        {
            EconomyInvestmentLedger.Tick();
            bool en = LocalizationService.IsEnglish;
            if (!IsOwned(idx)) { msg = en ? "Buy first!" : "Önce satın al!"; return false; }
            SaveManager sm = SaveManager.Instance;
            int pos = sm.Data.ownedPropertyIds.IndexOf(Catalog[idx].Id);
            while (sm.Data.propertyRentedFlags.Count <= pos) sm.Data.propertyRentedFlags.Add(false);
            bool next = !sm.Data.propertyRentedFlags[pos];
            sm.Data.propertyRentedFlags[pos] = next;
            if (next && sm.Data.lastRentCollectUtc <= 0) sm.Data.lastRentCollectUtc = DateTime.UtcNow.Ticks;
            sm.Save();
            GameFeelAudio.PlayUiClick();
            msg = next
                ? (en ? $"🔑 Rented out! Earning {GetPropertyRentPerHour(idx)} ₺/hr." : $"🔑 Kiraya verildi! Saatlik {GetPropertyRentPerHour(idx)} ₺ kira getiriyor.")
                : (en ? "🏠 Switched back to private residence." : "🏠 Kişisel kullanımına geri alındı.");
            return true;
        }

        public int CollectAllRent()
        {
            int due = GetPendingRentTotal();
            if (due <= 0) return 0;
            SaveManager sm = SaveManager.Instance;
            sm.Data.lastRentCollectUtc = DateTime.UtcNow.Ticks;
            sm.Data.ownerRentPending = 0;
            sm.Data.totalRentCollected += due;
            sm.AddMoney(due);
            sm.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            return due;
        }

        public void RestAtProperty(int idx)
        {
            if (!IsOwned(idx)) return;
            if (IsRentedOut(idx))
            {
                PlayerModeController.Instance?.RaiseStatusMessage(LocalizationService.IsEnglish ? "End rental before resting here." : "Dinlenmeden önce kiralamayı sonlandır.");
                return;
            }
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null)
            {
                if (pm.IsDriving) pm.TryExitVehicle();
                pm.FootController?.TeleportTo(Catalog[idx].TeleportPos, Quaternion.Euler(0f, Catalog[idx].Yaw, 0f));
                PlayerNeedsController.Instance?.RestoreEnergy(100f);
                PlayerNeedsController.Instance?.RestoreHealth(100f);
                GameFeelAudio.PlayMilestoneFanfare();
                bool en = LocalizationService.IsEnglish;
                pm.RaiseStatusMessage(en
                    ? $"🏡 Rested at {Catalog[idx].NameEn} — Energy & Health 100%!"
                    : $"🏡 {Catalog[idx].NameTr} evinde dinlendin — Enerji & Can %100!");
            }
        }

        public int GetSaleValue(int idx) => IsOwned(idx) ? EconomyInvestmentLedger.Resale(idx + 3, Catalog[idx].BuyPrice,
            Catalog[idx].DecorCost * (GetDecorTier(idx) == 3 ? 3 : GetDecorTier(idx) - 1)) : 0;

        public int SellProperty(int idx)
        {
            EconomyInvestmentLedger.Tick();
            int value = GetSaleValue(idx);
            if (value <= 0) return 0;
            SaveManager sm = SaveManager.Instance;
            SaveData d = sm.Data;
            int pos = d.ownedPropertyIds.IndexOf(Catalog[idx].Id);
            d.ownedPropertyIds.RemoveAt(pos);
            if (pos < d.propertyDecorTiers.Count) d.propertyDecorTiers.RemoveAt(pos);
            if (pos < d.propertyRentedFlags.Count) d.propertyRentedFlags.RemoveAt(pos);
            sm.AddMoney(value);
            sm.Save();
            RefreshWorldDecor();
            return value;
        }

        private void RefreshWorldDecor()
        {
            for (int i = 0; i < Catalog.Length; i++)
            {
                int tier = GetDecorTier(i);
                if (_decorTier2[i] != null) _decorTier2[i].SetActive(tier >= 2);
                if (_decorTier3[i] != null) _decorTier3[i].SetActive(tier >= 3);
            }
        }
    }
}
