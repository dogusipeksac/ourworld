using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Automotive;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>Runs the farm clock, connects it to the wallet, the weather and the save, and builds the farm in the world.</summary>
    public sealed class AgroManager : MonoBehaviour
    {
        public static AgroManager Instance { get; private set; }
        public static AgroSave S => SaveManager.Instance != null ? SaveManager.Instance.Data?.agro : null;
        public static float Now => PartsStore.Now;
        public AgroWeather Weather { get; private set; }
        public readonly System.Random Rnd = new System.Random();
        public readonly List<AgroFieldView> Fields = new List<AgroFieldView>();
        public AgroYard Yard { get; private set; } public AgroHerd Herd { get; private set; } public AgroFleet Fleet { get; private set; } public AgroHands Hands { get; private set; }
        private float _tick, _pending; private int _level; private bool _batch;
        private static bool En => LocalizationService.IsEnglish;
        public static string T(string tr, string en) => En ? en : tr;
        public static void Say(string s) => PlayerModeController.Instance?.RaiseStatusMessage(s);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            var go = new GameObject("OurWorld_Agro"); Instance = go.AddComponent<AgroManager>();
        }

        private void Awake()
        {
            Instance = this; Weather = AgroWeather.At(12f);
            Yard = SimKit.Group("Farmyard", transform).gameObject.AddComponent<AgroYard>(); Transform land = SimKit.Group("Farmland", transform); foreach (FieldDef d in AgroCatalog.Config.fields) Fields.Add(AgroFieldView.Create(d, land));
            Fleet = SimKit.Group("Machines", transform).gameObject.AddComponent<AgroFleet>(); Herd = SimKit.Group("Herd", transform).gameObject.AddComponent<AgroHerd>(); Hands = SimKit.Group("Hands", transform).gameObject.AddComponent<AgroHands>(); gameObject.AddComponent<AgroHud>();
        }

        private void OnEnable()
        {
            Instance = this; if (SaveManager.Instance != null) { SaveManager.Instance.OnBeforeSave += Store; SaveManager.Instance.OnSaveLoaded += Loaded; }
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted += Interacted; if (S != null) AgroSim.Ensure(S);
        }

        private void OnDisable()
        {
            if (SaveManager.Instance != null) { SaveManager.Instance.OnBeforeSave -= Store; SaveManager.Instance.OnSaveLoaded -= Loaded; }
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted -= Interacted; if (Instance == this) Instance = null;
        }

        private void Store(SaveData d) { if (d?.agro != null && d.agro.started) { Fleet?.Remember(); AgroSim.Pack(d.agro); } }
        private void Loaded(SaveData d) { if (d.agro == null) d.agro = new AgroSave(); AgroSim.Ensure(d.agro); _level = 0; Yard.Rebuild(); Fleet.Rebuild(); Herd.Clear(); }

        /// <summary>Wallet of the farm. A negative cost is income. While hours are being simulated the sum is settled once at the end.</summary>
        public bool Pay(float cost)
        {
            SaveManager m = SaveManager.Instance; if (_batch) { if (cost > 0f && m.Data.money - _pending < cost) return false; _pending += cost; return true; }
            if (cost < 0f) { int v = Mathf.RoundToInt(-cost); if (v > 0) m.AddMoney(v); return true; } return cost < .5f || m.TrySpend(Mathf.RoundToInt(cost));
        }

        private void Update()
        {
            if ((_tick -= Time.deltaTime) > 0f) return; _tick = .5f; AgroSave s = S; if (s == null) return; Weather = Live(Now); OldFarm(); if (!s.started) return;
            Simulate();
            int level = AgroCatalog.Level(s); if (_level > 0 && level > _level) { Say(T($"Çiftçilik seviyesi {level}", $"Farming level {level}")); GameFeelAudio.PlayMilestoneFanfare(); } _level = level;
            foreach (AgroAchievement a in AgroCatalog.Config.achievements) if (!s.achievements.Contains(a.id) && AgroSim.Stat(s, a.stat) >= a.need) { s.achievements.Add(a.id); Pay(-a.reward); Say(T($"Çiftlik başarımı: {a.nameTr} (+{a.reward} ₺)", $"Farm achievement: {a.nameEn} (+{a.reward} ₺)")); GameFeelAudio.PlayMilestoneFanfare(); break; }
        }

        /// <summary>Goods and money of the first Aydos farm: the refund is announced, bought feed goes to the new store.</summary>
        private void OldFarm()
        {
            SaveData d = SaveManager.Instance.Data;
            if (d.oldSitesRefund > 0 && PlayerModeController.Instance != null && !PlayerModeController.Instance.IsModalLocked) { Say(T($"Eski çiftlik ve oto servis yenilendi: ödediğin {d.oldSitesRefund} ₺ geri verildi", $"The old farm and car service were rebuilt: the {d.oldSitesRefund} ₺ you paid is refunded")); d.oldSitesRefund = 0; }
            if (d.invAnimalFeed > 0 && S.started) { float got = AgroSim.Add(S, "feed", d.invAnimalFeed * 10f, 1f, Now); if (got > 0f) d.invAnimalFeed = Mathf.Max(0, d.invAnimalFeed - Mathf.CeilToInt(got / 10f)); }
        }

        /// <summary>Catches up with the game clock; also called right after sleeping or loading.</summary>
        public int Simulate()
        {
            AgroSave s = S; _pending = 0f; _batch = true; int hours; try { hours = AgroSim.Advance(s, Now, Rnd, Pay, Weather); } finally { _batch = false; }
            if (hours == 0) return 0; int net = Mathf.RoundToInt(_pending); if (net > 0) SaveManager.Instance.TrySpend(Mathf.Min(net, SaveManager.Instance.Data.money)); else if (net < 0) SaveManager.Instance.AddMoney(-net);
            if (hours > 12) Say(T($"Çiftlik {hours} saat çalıştı", $"The farm ran for {hours} hours")); return hours;
        }

        /// <summary>The model's day, corrected by the sky the player sees.</summary>
        public static AgroWeather Live(float now)
        {
            AgroWeather w = AgroWeather.At(now); NeighborhoodWeatherSystem n = NeighborhoodWeatherSystem.Instance; if (n == null) return w;
            switch (n.CurrentWeather) { case NeighborhoodWeatherState.SummerShower: return AgroWeather.With(w.Sky == Sky.Stormy || n.LightningFlash01 > .1f ? Sky.Stormy : Sky.Rainy, now); case NeighborhoodWeatherState.BreezyOvercast: return AgroWeather.With(w.Sky == Sky.Foggy || w.Sky == Sky.Snowy ? w.Sky : Sky.Cloudy, now); default: return AgroWeather.With(w.Sky == Sky.Foggy ? Sky.Foggy : Sky.Sunny, now); }
        }

        public AgroFieldView FieldAt(Vector3 p, float margin = 0f) { foreach (AgroFieldView f in Fields) { Vector3 d = p - f.transform.position; Vector2 h = f.Size * .5f; if (Mathf.Abs(d.x) <= h.x + margin && Mathf.Abs(d.z) <= h.y + margin && AgroSim.Usable(S, f.Data, Now)) return f; } return null; }

        /// <summary>One cell worked by a machine or by hand, with its supplies and experience. Harvest is returned to the caller.</summary>
        public bool Work(AgroFieldView view, int cell, FieldWork job, string material, out string item, out float amount, out float quality, out string why)
        {
            AgroSave s = S; AgroField f = view.Data; item = null; amount = 0f; quality = 1f; why = "";
            if (job == FieldWork.Seed) { CropDef c = AgroCatalog.Crop(material); if (c == null) { why = T("Tohum seç", "Choose a seed"); return false; } if (view.Def.kind != "greenhouse" && !c.GrowsIn(AgroWeather.SeasonOf(Now))) { why = T($"{c.nameTr} bu mevsim ekilmez", $"{c.nameEn} is not sown this season"); return false; } if (view.Def.kind == "greenhouse" && c.group != "vegetable" && c.id != "strawberry") { why = T("Serada sebze ve çilek yetişir", "The greenhouse is for vegetables and strawberries"); return false; } }
            if (!AgroSim.Use(s, f, job, material, 1f)) { why = job == FieldWork.Water ? T("Su deposu boş", "The water tank is empty") : T("Depoda malzeme bitti", "Out of supplies"); return false; }
            if (!AgroSim.Work(s, f, cell, job, material, 1f, out item, out amount, out quality)) { AgroSim.Unuse(s, f, job, material); return false; }
            _work++; if (_work % 30 == 0) s.xp++; if (item != null) { AgroSim.Harvested(s, amount); _run += amount; s.bestHarvest = Mathf.Max(s.bestHarvest, _run); if (string.IsNullOrEmpty(f.crop) || AgroCatalog.Crop(f.crop).perennial && AgroSim.Growth(f) < .5f) { s.harvests++; s.xp += 20; _run = 0f; Say(T($"{view.Def.nameTr}: hasat tamam", $"{view.Def.nameEn}: harvest finished")); GameFeelAudio.PlayMilestoneFanfare(); } }
            return true;
        }

        private int _work; private float _run;

        private void Interacted(InteractableTrigger t)
        {
            if (t == null || S == null || string.IsNullOrEmpty(t.InteractableId) || !t.InteractableId.StartsWith("agro_")) return; string id = t.InteractableId.Substring(5);
            if (id.StartsWith("machine_")) { Fleet.Board(int.Parse(id.Substring(8))); return; }
            if (id == "office") { OpenFarmForemanConversation(t.transform); return; }
            if (!S.started) { AgroPanel.Open(0); return; }
            if (id.StartsWith("care_")) { string[] a = id.Substring(5).Split(new[] { '_' }, 2); Hands.Care(a[0], a[1]); return; }
            if (id.StartsWith("field_")) AgroPanel.OpenField(id.Substring(6)); else if (id.StartsWith("b_")) AgroPanel.OpenBuilding(id.Substring(2)); else if (id.StartsWith("animal_")) AgroPanel.OpenAnimal(int.Parse(id.Substring(7))); else AgroPanel.Open(0);
        }

        private void OpenFarmForemanConversation(Transform fallbackSpeaker)
        {
            bool started = S != null && S.started;
            int level = S != null ? AgroCatalog.Level(S) : 1;

            SimulationHostDialoguePanel.OpenConversation(new SimulationHostConversationSpec
            {
                HostNpc = Yard != null ? Yard.ForemanNpc : null,
                FallbackSpeaker = fallbackSpeaker,
                NpcName = "İlyas Dayı",
                RoleTr = "Çiftlik Kahyası  ·  Aydos Çiftliği",
                RoleEn = "Farm Foreman  ·  Aydos Farm",
                BadgeTr = started ? $"Seviye {level} Çiftlik" : $"Başlangıç · {AgroFarm.StartCost} ₺",
                BadgeEn = started ? $"Level {level} Farm" : $"Lease · {AgroFarm.StartCost} ₺",
                AccentColor = new Color(0.46f, 0.80f, 0.34f, 1f),
                IsCurrentlyActive = false,

                GreetingTr = started
                    ? $"Hoş geldin Deniz! Toprak bugün bereketli görünüyor (Çiftlik Seviye {level}). Tarlalara, hayvanlara veya sipariş defterine bakalım mı?"
                    : "Hoş geldin Deniz! Aydos'un bu verimli toprağı işleyecek çalışkan birini bekliyor. Kendi çiftliğini kurmaya mı geldin?",
                GreetingEn = started
                    ? $"Welcome back, Deniz! The soil looks rich today (Farm Level {level}). Ready to check the fields, animals or farm ledger?"
                    : "Welcome, Deniz! These fertile Aydos fields are waiting for a hardworking farmer. Here to start your own farm?",
                WantStartChoiceTr = started
                    ? "1. İlyas Dayı, çiftlik işlerine bakalım"
                    : "1. İlyas Dayı, çiftlik işine başlamak istiyorum",
                WantStartChoiceEn = started
                    ? "1. Uncle İlyas, let's check the farm ledger"
                    : "1. Uncle İlyas, I'd like to start farming",
                PlayerWantStartLineTr = started
                    ? "Kolay gelsin İlyas Dayı, çiftlik yönetimine geçelim. Bugün nelere dikkat edeyim?"
                    : "Merhaba İlyas Dayı, burada çiftçiliğe başlamak istiyorum. Kısaca ne yapmam gerekiyor?",
                PlayerWantStartLineEn = started
                    ? "Good day Uncle İlyas, let's check the farm. What should I focus on?"
                    : "Hi Uncle İlyas, I want to start farming here. What do I need to do?",
                BriefingTr = started
                    ? "Tarlalarının nemini ve yabani otunu kontrol et, olgunlaşan mahsulü biçip depoya veya pazara gönder. Ahır ve kümeslerdeki yemlik ile sulukları da dolu tutarsan süt ve yumurta hiç aksamaz!"
                    : $"İlk tarlanı {AgroFarm.StartCost} ₺ ile kiralayıp tohum ve el aletlerini alırsın. Toprağı çapala ya da traktörle sür, mevsime uygun tohumu ek ve sula. Mahsul yetişince hasat edip satar, kazancınla traktör, ahır ve hayvan alırsın!",
                BriefingEn = started
                    ? "Keep an eye on soil moisture and weeds, harvest ripe crops for market, and keep your barn troughs topped up with feed and water so milk and eggs flow steadily!"
                    : $"For {AgroFarm.StartCost} ₺ you lease your first field with starter seeds and hand tools. Till the soil by hoe or tractor, sow seasonal seeds, water them, and sell the harvest to expand into tractors, barns and livestock!",
                ConfirmStartChoiceTr = started
                    ? "1. Tamamdır dayı, çiftlik defterini açalım! ▶"
                    : "1. Anlaştık dayı, çiftliği kuralım! ▶",
                ConfirmStartChoiceEn = started
                    ? "1. Got it, open the farm management book! ▶"
                    : "1. Sounds great, let's open the farm book! ▶",
                StartSendOffTr = "Bereketi bol olsun Deniz, toprağın yüzünü güldür!",
                StartSendOffEn = "May your harvest be plentiful, Deniz!",
                TipReplyTr = "Sözleşmeli siparişleri takip edersen piyasa fiyatının üzerinde toplu ödeme alırsın; sulama sistemi kurmak da seni büyük zahmetten kurtarır!",
                TipReplyEn = "Fulfilling farm contracts pays well above market rate, and upgrading irrigation saves tons of manual watering!",
                OnStartConfirmed = () => AgroPanel.Open(0)
            });
        }
    }
}
