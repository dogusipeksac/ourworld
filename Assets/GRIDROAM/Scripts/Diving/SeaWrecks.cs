using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Diving
{
    /// <summary>
    /// What there is to discover in the sea besides fish: a wreck yard off the north, west and south coast (the old wooden wreck lies on the reef
    /// in the east), and twelve one-time finds spread over the yards, the shallows round the island and the ship on the beach.
    /// <see cref="DiveReef"/> builds the floors and models; this holds the places, the piers ashore and the rewards.
    /// </summary>
    public sealed class SeaWrecks : MonoBehaviour
    {
        public const float Half = 48f;
        private const float Offshore = 98f, PierLength = 28f;
        private const int RelicPay = 180, AllRelicsPay = 2500;

        public sealed class Yard
        {
            public string Id, NameTr, NameEn, Model;
            /// <summary>Polar angle on the island coast, radians.</summary>
            public float Angle, Depth, Yaw;
            public Vector2 At, Chest;
            public Rect Area;
            public Vector2 Buoy => Local(new Vector2(13f, 0f));

            /// <summary>From metres beside and ahead of the wreck to the world.</summary>
            public Vector2 Local(Vector2 p)
            {
                Vector3 w = Quaternion.Euler(0f, Yaw, 0f) * new Vector3(p.x, 0f, p.y);
                return At + new Vector2(w.x, w.z);
            }

            public float FloorAt(float x, float z)
            {
                float edge = Mathf.Min(Mathf.Min(x - Area.xMin, Area.xMax - x), Mathf.Min(z - Area.yMin, Area.yMax - z)) / 21f;
                float swell = (Mathf.PerlinNoise(x * .05f + 40f, z * .05f + 90f) - .5f) * 5f * Mathf.InverseLerp(12f, 40f, (new Vector2(x, z) - At).magnitude) + (Mathf.PerlinNoise(x * .17f + 9f, z * .17f) - .5f) * .7f;
                return Mathf.Lerp(IslandDesertedOceanBuilder.OceanFloorY, swell - Depth, Mathf.SmoothStep(0f, 1f, edge));
            }
        }

        public sealed class Relic
        {
            public string Id, NameTr, NameEn;
            public float Size = 1f;
            public bool Ashore;
            public Vector2 Place;
        }

        private static Yard Make(string id, string tr, string en, string model, float degrees, float depth, float turn, Vector2 chest)
        {
            float a = degrees * Mathf.Deg2Rad;
            Vector2 c = IslandDesertedOceanBuilder.CoastPointAtAngle(a, Offshore);
            c = new Vector2(Mathf.Round(c.x), Mathf.Round(c.y));
            return new Yard { Id = id, NameTr = tr, NameEn = en, Model = model, Angle = a, Depth = depth, Yaw = turn, Chest = chest, At = c, Area = new Rect(c.x - Half, c.y - Half, Half * 2f, Half * 2f) };
        }

        public static readonly Yard[] Yards =
        {
            Make("steamer", "Marmara Vapuru Batığı", "Wreck of the Marmara Steamer", "Wreck_Steamer", 61f, 26f, 35f, new Vector2(-7f, 3f)),
            Make("plane", "Posta Uçağı Batığı", "Sunken Mail Plane", "Wreck_Plane", 188f, 18f, 120f, new Vector2(3.5f, -6f)),
            Make("submarine", "Kayıp Denizaltı", "The Lost Submarine", "Wreck_Submarine", 283f, 33f, 70f, new Vector2(5f, 6.5f))
        };

        /// <summary>Holes in the flat sea bed.</summary>
        public static readonly Rect[] Holes =
        {
            Rect.MinMaxRect(DiveReef.X0, DiveReef.Z0, DiveReef.X1, DiveReef.Z1), Yards[0].Area, Yards[1].Area, Yards[2].Area
        };

        private static Vector2 Coast(float degrees, float off) => IslandDesertedOceanBuilder.CoastPointAtAngle(degrees * Mathf.Deg2Rad, off);

        public static readonly Relic[] Relics =
        {
            new Relic { Id = "Bell", NameTr = "Gemi çanı", NameEn = "Ship's bell", Place = Yards[0].Local(new Vector2(5.5f, -12f)) },
            new Relic { Id = "Telegraph", NameTr = "Makine telgrafı", NameEn = "Engine telegraph", Place = Yards[0].Local(new Vector2(-6f, -9f)) },
            new Relic { Id = "Compass", NameTr = "Pilot pusulası", NameEn = "Pilot's compass", Place = Yards[1].Local(new Vector2(-3.5f, 8f)) },
            new Relic { Id = "Telescope", NameTr = "Pirinç dürbün", NameEn = "Brass spyglass", Size = 1.2f, Place = Yards[1].Local(new Vector2(-7f, -4f)) },
            new Relic { Id = "Porthole", NameTr = "Lombar penceresi", NameEn = "Porthole", Place = Yards[2].Local(new Vector2(-5.5f, 3f)) },
            new Relic { Id = "DiverHelmet", NameTr = "Eski dalgıç başlığı", NameEn = "Old diving helmet", Place = Yards[2].Local(new Vector2(5f, -9f)) },
            new Relic { Id = "Helm", NameTr = "Gemi dümeni", NameEn = "Ship's wheel", Place = new Vector2(DiveReef.WreckAt.x - 7f, DiveReef.WreckAt.z + 6f) },
            new Relic { Id = "Cannon", NameTr = "Osmanlı topu", NameEn = "Ottoman cannon", Place = Coast(336f, 44f) },
            new Relic { Id = "Anchor", NameTr = "Paslı çapa", NameEn = "Rusty anchor", Place = Coast(30f, 48f) },
            new Relic { Id = "Capital", NameTr = "Mermer sütun başlığı", NameEn = "Marble capital", Place = Coast(262f, 46f) },
            new Relic { Id = "Bottle", NameTr = "Şişedeki mektup", NameEn = "Message in a bottle", Size = 1.3f, Place = Coast(146f, 40f) },
            new Relic { Id = "Lantern", NameTr = "Kaptanın feneri", NameEn = "Captain's lantern", Ashore = true }
        };

        /// <summary>Where the storm put the trawler, on the south-west beach.</summary>
        public const float AgroundAngle = 203f * Mathf.Deg2Rad;

        public static Yard At(float x, float z)
        {
            foreach (Yard y in Yards)
                if (Mathf.Abs(x - y.At.x) < Half && Mathf.Abs(z - y.At.y) < Half) return y;
            return null;
        }

        public static bool NearYard(float x, float z, float margin)
        {
            foreach (Yard y in Yards)
                if (Mathf.Abs(x - y.At.x) < Half + margin && Mathf.Abs(z - y.At.y) < Half + margin) return true;
            return false;
        }

        public static bool NearFind(float x, float z, float r)
        {
            var p = new Vector2(x, z);
            foreach (Relic f in Relics) if (!f.Ashore && (f.Place - p).sqrMagnitude < r * r) return true;
            foreach (Yard y in Yards) if ((y.Local(y.Chest) - p).sqrMagnitude < r * r) return true;
            return false;
        }

        /// <summary>Unit vector out to sea, square to the shore.</summary>
        public static Vector3 Outward(float angle)
        {
            if (angle == 0f) return Vector3.right;                               // the old east pier runs along x
            Vector2 a = IslandDesertedOceanBuilder.CoastPointAtAngle(angle - .01f), b = IslandDesertedOceanBuilder.CoastPointAtAngle(angle + .01f);
            return new Vector3(b.y - a.y, 0f, a.x - b.x).normalized;
        }

        public static Vector3 ShoreAt(float angle, float along, float off)
        {
            Vector2 c = IslandDesertedOceanBuilder.CoastPointAtAngle(angle);
            Vector3 o = Outward(angle);
            return new Vector3(c.x, 0f, c.y) + o * off + new Vector3(-o.z, 0f, o.x) * along;
        }

        /// <summary>Middle of the pier at a polar angle, at y 0.</summary>
        public static Vector3 PierAt(float angle) => ShoreAt(angle, 0f, 10f);

        private static bool En => LocalizationService.IsEnglish;
        private static DivingSave Save => SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.diving : null;

        public static string NameOf(string id)
        {
            Relic r = System.Array.Find(Relics, q => q.Id == id);
            return r == null ? "" : En ? r.NameEn : r.NameTr;
        }

        public static void Found(string id)
        {
            DivingSave d = Save;
            if (d == null || d.relics.Contains(id)) return;
            d.relics.Add(id);
            bool all = d.relics.Count == Relics.Length;
            int pay = RelicPay + (all ? AllRelicsPay : 0);
            SaveManager.Instance.AddMoney(pay);
            SaveManager.Instance.Data.fishingXp += 40;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            string tail = all ? En ? " · COLLECTION COMPLETE!" : " · KOLEKSİYON TAMAMLANDI!" : "";
            PlayerModeController.Instance?.RaiseStatusMessage(En ? $"Found: {NameOf(id)} · museum reward +{pay} ₺ · {d.relics.Count}/{Relics.Length}{tail}" : $"Bulundu: {NameOf(id)} · müze ödülü +{pay} ₺ · {d.relics.Count}/{Relics.Length}{tail}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_SeaWrecks").AddComponent<SeaWrecks>();
        }

        private bool _subscribed;
        private float _hint;
        private GameObject _lantern;

        private IEnumerator Start()
        {
            while (IslandDesertedOceanBuilder.Instance == null || IslandDesertedOceanBuilder.Instance.PierWood == null) yield return null;
            foreach (Yard y in Yards)
            {
                // A pier with a boat ashore of every wreck.
                Vector3 o = Outward(y.Angle), at = PierAt(y.Angle);
                Quaternion along = Quaternion.LookRotation(new Vector3(-o.z, 0f, o.x));    // the long side of the pier model is x
                WorldKit.Place("Pier_28x5", transform, at + Vector3.up * .3f, along);
                BoxCollider deck = WorldKit.Solid("WreckPierDeck", transform, at + Vector3.up * .42f, new Vector3(PierLength, .28f, 5f));
                deck.transform.rotation = along;
                BoxCollider ramp = WorldKit.Solid("WreckPierRamp", transform, at - o * (PierLength * .5f + 1.4f) + Vector3.up * .2f, new Vector3(3.2f, .2f, 5f));
                ramp.transform.rotation = along * Quaternion.Euler(0f, 0f, Vector3.Dot(along * Vector3.right, o) > 0f ? 10f : -10f);
                GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                board.name = "WreckPierBoard";
                Destroy(board.GetComponent<Collider>());
                board.transform.SetParent(transform, false);
                board.transform.SetPositionAndRotation(ramp.transform.position - o * .45f - Vector3.up * .08f, ramp.transform.rotation);   // clear of the end beam
                board.transform.localScale = new Vector3(3.2f, .19f, 4.4f);
                board.GetComponent<MeshRenderer>().sharedMaterial = IslandDesertedOceanBuilder.Instance.PierWood;
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", new Color(1f, .84f, .50f));             // the planks of the pier model are lighter
                board.GetComponent<MeshRenderer>().SetPropertyBlock(tint);
                yield return null;
            }
            Vector3 q = Outward(AgroundAngle), ship = ShoreAt(AgroundAngle, 0f, -3f);
            Quaternion lie = Quaternion.LookRotation(Quaternion.Euler(0f, 142f, 0f) * q) * Quaternion.Euler(-6f, 0f, 13f);
            VehicleRig.Marine(transform, MarineStyle.Trawler, new Color(0.42f, 0.24f, 0.16f), ship, lie);
            Vector3 alongBeach = new Vector3(-q.z, 0f, q.x);
            WorldKit.Place("Beach_Ring", transform, ship - q * 3.8f + alongBeach * 2.4f + Vector3.up * 0.04f, 35f);
            WorldKit.Place("Nat_RockCluster", transform, ship + q * 2.8f - alongBeach * 4.2f, 110f);
            BoxCollider hull = WorldKit.Solid("AgroundHull", transform, ship + lie * Vector3.up * .05f, new Vector3(4.1f, 2.6f, 12.6f));
            hull.transform.rotation = lie;
            BoxCollider house = WorldKit.Solid("AgroundHouse", transform, ship + lie * new Vector3(0f, 2.4f, 1.65f), new Vector3(2.7f, 2.6f, 3.2f));
            house.transform.rotation = lie;
            _lantern = new GameObject("AgroundFind");
            _lantern.transform.SetParent(transform, false);
            _lantern.transform.position = ship - q * 4.6f + Vector3.up * .1f;
            var trig = _lantern.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, "sea_aground", "ui.btn.talk", 3.4f);
            trig.SetCustomPrompt("Karaya Vuran Tekneyi Ara", "Search the Stranded Ship");
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null) { pm.OnInteracted += Interacted; pm.RefreshInteractablesCache(); _subscribed = true; }
        }

        private void OnDestroy() { if (_subscribed && PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted -= Interacted; }

        private void Interacted(InteractableTrigger t)
        {
            if (t == null || t.InteractableId != "sea_aground" || Save == null) return;
            if (Save.relics.Contains("Lantern")) PlayerModeController.Instance?.RaiseStatusMessage(En ? "Only sand and rust are left in here." : "İçeride yalnızca kum ve pas kalmış.");
            else Found("Lantern");
        }

        private void Update()
        {
            _hint -= Time.deltaTime;
            if (_hint > 0f) return;
            _hint = 1.1f;
            PlayerModeController pm = PlayerModeController.Instance;
            DiveReef reef = DiveReef.Instance;
            if (pm == null || reef == null) return;
            Vector3 me = pm.ActiveWorldPosition;
            if (IslandDesertedOceanBuilder.SignedDistanceToCoast(me.x, me.z) < -30f) return;
            reef.Refresh();
            DiveSystem dive = DiveSystem.Instance;
            bool under = dive != null && dive.IsDiving;
            foreach (DiveReef.Item it in reef.Items)
            {
                if (it.Taken || it.Kind != DiveReef.ItemKind.Relic) continue;
                Vector3 p = it.Tr.position, d = p - me; d.y = 0f;
                if (d.sqrMagnitude > 55f * 55f) continue;
                // Below: a thread of bubbles. Above: the water boils where it comes up.
                if (under) dive.View.Trail(p + Vector3.up * .3f, IslandDesertedOceanBuilder.OceanSurfaceY);
                else VisualEffectsManager.SpawnWaterSplash(new Vector3(p.x, IslandDesertedOceanBuilder.OceanSurfaceY, p.z));
            }
        }
    }
}
