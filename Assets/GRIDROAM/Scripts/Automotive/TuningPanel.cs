using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace OurWorld.Automotive
{
    /// <summary>Tuning garage: parts, setup sheets, look with live preview, dyno, owned cars and race records. The car stays in view.</summary>
    public sealed class TuningPanel : SimPanel
    {
        protected override Color Awning => OurWorldUiKit.AccentCoral;
        private static TuningPanel _instance;
        public static TuningPanel Instance => _instance;
        public static void Open(int tab) => Ensure(ref _instance).Show(tab);

        private VehicleLook _look;
        private ThirdPersonCameraRig _rig;
        private float _yaw = 215f, _pitch = 14f, _zoom = 5.6f, _dyno, _yawNow = 215f;
        private bool _dynoRunning, _dynoDone;
        private AudioSource _sound;
        private int _race = -1;
        public bool DynoRunning => _dynoRunning;

        protected override string Title => T("Modifiye garajı", "Tuning garage") + " · " + VehicleGarage.ActiveSpec.Name;
        protected override OurWorldIconId PanelIcon => OurWorldIconId.GarageTurbo;
        protected override OurWorldIconId[] TabIcons => Icons;
        private static readonly OurWorldIconId[] Icons = { OurWorldIconId.GarageTurbo, OurWorldIconId.GarageSuspension, OurWorldIconId.UiPaint, OurWorldIconId.UiStats, OurWorldIconId.CarSedan, OurWorldIconId.RaceFlag };
        protected override string[] TabNames => En ? new[] { "Parts", "Setup", "Look", "Dyno", "Garage", "Races" } : new[] { "Parçalar", "Ayar", "Görünüm", "Dyno", "Garaj", "Yarışlar" };
        protected override Vector4 Frame => new Vector4(.015f, .03f, .585f, .97f);
        protected override string Info
        {
            get { PerformanceSheet s = VehicleGarage.Sheet(D, R, false); return $"{Money:N0} ₺  ·  {T("sınıf", "class")} {s.Tier} ({s.Rating})  ·  {s.Horsepower} hp  ·  {s.TorqueNm} Nm  ·  0-100: {s.ZeroToHundred:0.0} s  ·  {s.TopSpeed} km/h"; }
        }

        private static SaveData D => VehicleGarage.Live;
        private static VehicleRecord R => VehicleGarage.Active;

        protected override void OnShown()
        {
            _look = null; _dynoDone = false; _race = -1;
            _rig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_rig != null) _rig.ExternalCameraControl = true;
            OwnCarBay.Instance?.ShowShell(false);
        }

        protected override void OnClosed()
        {
            StopAllCoroutines(); _dynoRunning = false; if (_sound != null) _sound.Stop();
            if (_look != null) { _look = null; VehicleGarage.Apply(); }
            if (_rig != null) _rig.ExternalCameraControl = false;
            if (Camera.main != null) Camera.main.ResetProjectionMatrix();
            OwnCarBay.Instance?.ShowShell(true);
        }

        private void LateUpdate()
        {
            if (!IsOpen || VehicleGarage.Car == null || Camera.main == null) return;
            Mouse m = Mouse.current;
            if (m != null && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                if (m.leftButton.isPressed) { Vector2 d = m.delta.ReadValue(); _yaw += d.x * .3f; _pitch = Mathf.Clamp(_pitch - d.y * .2f, 3f, 55f); }
                _zoom = Mathf.Clamp(_zoom - m.scroll.ReadValue().y * .004f, 4.2f, 6f);
            }
            Transform car = VehicleGarage.Car.transform, cam = Camera.main.transform;
            _yawNow = Mathf.LerpAngle(_yawNow, _yaw, 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime));
            Quaternion q = Quaternion.Euler(_pitch, _yawNow, 0f);
            Vector3 look = car.position + Vector3.up * .55f;
            Camera c = Camera.main;
            cam.SetPositionAndRotation(look - q * Vector3.forward * _zoom, q);
            // Off-centre projection: the car stands in the free part of the screen, the camera still circles it closely.
            c.ResetProjectionMatrix();
            Matrix4x4 m4 = c.projectionMatrix; m4.m02 = -.58f; c.projectionMatrix = m4;
        }

        protected override void Fill(int tab)
        {
            if (tab != 2 && _look != null) { _look = null; VehicleGarage.Apply(); }
            switch (tab) { case 0: Parts(); break; case 1: Setup(); break; case 2: Look(); break; case 3: Dyno(); break; case 4: Garage(); break; default: Races(); break; }
        }

        private static bool Pay(int cost) => SaveManager.Instance.TrySpend(cost);
        private string Need(int cost) => T($"{cost} ₺ gerekiyor", $"You need {cost} ₺");

        // --- Parts ---------------------------------------------------------------------------------------------------

        public static int LevelNeeded(int level) => level <= 1 ? 1 : level == 2 ? 2 : level == 3 ? 3 : 5;
        public static int FittingCost(UpgradeSlot s, int level) => Mathf.CeilToInt(s.levels[level - 1].price * .15f / 5f) * 5;
        public static SupplierDef SupplierOf(int level) => AutomotiveCatalog.Get<SupplierDef>(level <= 1 ? "local" : level == 2 ? "oem" : "race");

        public static VehicleRecord Copy(VehicleRecord r) => JsonUtility.FromJson<VehicleRecord>(JsonUtility.ToJson(r));

        private static string Change(VehicleRecord after)
        {
            PerformanceSheet a = VehicleGarage.Sheet(D, R, false), b = VehiclePerformanceCalculator.Measure(VehiclePerformanceCalculator.Build(AutomotiveCatalog.Vehicle(after.id), after), ConditionEffects.Healthy);
            var parts = new List<string>();
            if (b.Horsepower != a.Horsepower) parts.Add($"{b.Horsepower - a.Horsepower:+0;-0} hp");
            if (Mathf.Abs(b.ZeroToHundred - a.ZeroToHundred) >= .05f) parts.Add($"0-100 {b.ZeroToHundred - a.ZeroToHundred:+0.0;-0.0} s");
            if (b.TopSpeed != a.TopSpeed) parts.Add($"{b.TopSpeed - a.TopSpeed:+0;-0} km/h");
            if (Mathf.Abs(b.BrakeDistance - a.BrakeDistance) >= .1f) parts.Add(T("fren ", "braking ") + $"{b.BrakeDistance - a.BrakeDistance:+0.0;-0.0} m");
            if (Mathf.Abs(b.Lateral - a.Lateral) >= .005f) parts.Add(T("tutunma ", "grip ") + $"{(b.Lateral - a.Lateral) * 100f:+0;-0}%");
            if (b.Rating != a.Rating) parts.Add(T("puan ", "rating ") + $"{b.Rating - a.Rating:+0;-0}");
            return string.Join(" · ", parts);
        }

        private void Parts()
        {
            ServiceTools.GetMechanicLevel(out int skill, out _, out _);
            string[] groups = { "engine", "transmission", "chassis", "aero" };
            string[] names = En ? new[] { "Engine", "Transmission", "Chassis and brakes", "Aerodynamics" } : new[] { "Motor", "Şanzıman ve aktarma", "Şasi ve fren", "Aerodinamik" };
            for (int g = 0; g < groups.Length; g++)
            {
                Header(names[g]);
                foreach (UpgradeSlot s in AutomotiveCatalog.Config.slots.Where(x => x.group == groups[g]))
                {
                    UpgradeSlot slot = s;
                    int level = R.LevelOf(s.id); float wear = R.WearOf(s.id);
                    string state = AutomotiveCatalog.LevelName(level) + (level > 0 && wear > .05f ? T($", %{wear * 100:0} aşınmış", $", {wear * 100:0}% worn") : "");
                    var acts = new List<Act>();
                    if (level > 0 && wear > .1f) { int c = Mathf.CeilToInt(s.levels[level - 1].price * wear * .3f); acts.Add(new Act("Overhaul_" + s.id, T($"Yenile {c} ₺", $"Overhaul {c} ₺"), Blue, () => Install(slot, level, c, 0))); }
                    if (level >= AutomotiveCatalog.MaxLevel) { Row("Slot_" + s.id, $"{s.Name} · {state}", T("En üst seviye takılı", "Top level fitted"), true, Teal, acts.ToArray()); continue; }
                    int next = level + 1, cost = s.levels[level].price + FittingCost(s, next);
                    VehicleRecord after = Copy(R); after.SetLevel(s.id, next);
                    bool can = skill >= LevelNeeded(next);
                    string effect = s.id == "nitro" ? T("daha uzun ve güçlü nitro", "longer, stronger nitro") : s.id == "cooling" ? T("motor daha geç ısınır", "the engine heats up later") : Change(after);
                    acts.Add(new Act("Buy_" + s.id, can ? $"{cost} ₺" : T($"Seviye {LevelNeeded(next)}", $"Level {LevelNeeded(next)}"), Gold, () => Install(slot, next, cost, FittingCost(slot, next)), can));
                    Row("Slot_" + s.id, $"{s.Name} · {state} → {AutomotiveCatalog.LevelName(next)}", $"{effect} · {SupplierOf(next).Name}", level > 0, level > 0 ? Teal : (Color?)null, acts.ToArray());
                }
            }
            Header(T("Lastik", "Tyres"));
            foreach (TyreDef t in AutomotiveCatalog.Config.tyres)
            {
                TyreDef tyre = t; bool own = R.tyresOwned.Contains(t.id), on = R.setup.tyre == t.id;
                Row("Tyre_" + t.id, t.Name, T($"kuru {t.dry * 100:0} · ıslak {t.wet * 100:0} · toprak {t.dirt * 100:0} · aşınma ×{t.wear:0.0}", $"dry {t.dry * 100:0} · wet {t.wet * 100:0} · dirt {t.dirt * 100:0} · wear ×{t.wear:0.0}"), on, on ? Teal : (Color?)null,
                    new Act("TyreGo_" + t.id, on ? T("Takılı", "Fitted") : own ? T("Tak", "Fit") : t.price + " ₺", own ? Blue : Gold, () =>
                    {
                        if (!own && !Pay(tyre.price)) { Say(Need(tyre.price), false); return; }
                        if (!own) { R.tyresOwned.Add(tyre.id); OwnCarBay.Log(R, "upgrade", tyre.nameTr, tyre.nameEn, null, tyre.price, -1f, -1f); }
                        R.setup.tyre = tyre.id; Save(tyre.Name + T(" takıldı", " fitted"));
                    }, !on));
            }
            Header(T("Çekiş", "Drivetrain"));
            foreach (DriveDef v in AutomotiveCatalog.Config.drives)
            {
                DriveDef drive = v; string factory = VehicleGarage.ActiveSpec.drive, now = string.IsNullOrEmpty(R.setup.drive) ? factory : R.setup.drive;
                bool own = v.id == factory || R.drivesOwned.Contains(v.id), on = now == v.id;
                VehicleRecord after = Copy(R); after.setup.drive = v.id;
                Row("Drive_" + v.id, v.Name, on ? T("Şu anki aktarma", "Current drivetrain") : Change(after), on, on ? Teal : (Color?)null,
                    new Act("DriveGo_" + v.id, on ? T("Takılı", "Fitted") : own ? T("Tak", "Fit") : v.price + " ₺", own ? Blue : Gold, () =>
                    {
                        if (!own && !Pay(drive.price)) { Say(Need(drive.price), false); return; }
                        if (!own) { R.drivesOwned.Add(drive.id); OwnCarBay.Log(R, "upgrade", drive.nameTr, drive.nameEn, null, drive.price, -1f, -1f); }
                        R.setup.drive = drive.id; Save(drive.Name);
                    }, !on));
            }
        }

        private void Save(string message) { VehicleGarage.Apply(); SaveManager.Instance.Save(); Say(message); }

        private static readonly string[][] Work =
        {
            new[] { "engine", "hood", "Kaputu aç, eski parçayı sök", "Open the bonnet and remove the old part", "hood", "Yeni parçayı yerleştir", "Seat the new part", "hood", "Cıvataları torkla", "Torque the bolts", "dash", "Yazılımı güncelle ve dene", "Update the map and test" },
            new[] { "transmission", "lift", "Aracı kaldır", "Raise the car", "under", "Eski aktarma parçasını indir", "Drop the old driveline part", "under", "Yenisini tak ve torkla", "Fit and torque the new one", "lift", "Aracı indir", "Lower the car" },
            new[] { "chassis", "lift", "Aracı kaldır", "Raise the car", "wheelFL", "Sol ön tarafı değiştir", "Fit the front left", "wheelRR", "Sağ arka tarafı değiştir ve torkla", "Fit and torque the rear right", "lift", "Aracı indir", "Lower the car" },
            new[] { "aero", "lightL", "Ön parçayı hizala", "Line up the front piece", "tail", "Arka parçayı bağla", "Bolt on the rear piece", "doorR", "Yan parçaları sık", "Tighten the side pieces" }
        };

        public static RepairDef InstallJob(UpgradeSlot s, int level)
        {
            string[] w = Work.First(x => x[0] == s.group);
            var steps = new List<RepairStep>();
            for (int i = 1; i < w.Length; i += 3) steps.Add(new RepairStep { at = w[i], textTr = w[i + 1], textEn = w[i + 2], tool = w[i] == "lift" ? "Lift" : w[i] == "dash" ? "Scanner" : "Ratchet", seconds = 1.7f, low = w[i].StartsWith("wheel") || w[i] == "under" || w[i] == "tail", torque = w[i + 1].Contains("tork") });
            return new RepairDef { id = "install_" + s.id, nameTr = $"{s.nameTr} {AutomotiveCatalog.LevelName(level)}", nameEn = $"{s.nameEn} {AutomotiveCatalog.LevelName(level)}", component = s.component, parts = new string[0], steps = steps.ToArray(), labour = 0 };
        }

        private void Install(UpgradeSlot s, int level, int cost, int fitting)
        {
            if (OwnCarBay.Instance == null) return;
            if (D.money < cost) { Say(Need(cost), false); return; }
            string car = R.id;
            RepairDef job = InstallJob(s, level);
            bool ok = OwnCarBay.Instance.BeginInstall(job, () =>
            {
                VehicleRecord r = VehicleGarage.Find(D, car);
                r.SetLevel(s.id, level);
                foreach (SlotLevel u in r.upgrades) if (u.id == s.id) u.wear = 0f;
                // Straight to the shared fields: reading the active record first would pull the old level back.
                if (car == D.automotive.mirrorId) VehicleGarage.PushUpgrades(D, r);
                OwnCarBay.Log(r, "upgrade", job.nameTr, job.nameEn, null, cost, -1f, -1f);
            }, out string why);
            if (!ok) { Say(why, false); return; }
            // Kept in the save, so the money comes back if the job is dropped or the app closes before the part is on.
            D.automotive.installPaid = cost;
            if (!Pay(cost)) { D.automotive.installPaid = 0; OwnCarBay.Instance.Cancel(); Say(Need(cost), false); return; }
            Close();
        }

        // --- Setup ---------------------------------------------------------------------------------------------------

        private void Setup()
        {
            TuningSetup t = R.setup;
            Row("SetupNow", T("Etkin ayar: ", "Active setup: ") + (string.IsNullOrEmpty(t.name) ? T("adsız", "unnamed") : t.name), T("Değişiklikler araca hemen uygulanır. Hazır ayarlar takılı parçalara göre çalışır.", "Changes reach the car at once. Presets work with the parts fitted."), true, Teal,
                new Act("SetupSave", T("Kaydet", "Save"), Teal, () => { StoreSetup(); }));
            Header(T("Hazır ayarlar", "Presets"));
            foreach (string id in PresetIds) { string p = id; Row("Preset_" + id, PresetName(id), PresetText(id), false, null, new Act("PresetGo_" + id, T("Uygula", "Apply"), Blue, () => { string missing = ApplyPreset(p); Save(PresetName(p) + (missing == "" ? "" : T(" · eksik: ", " · missing: ") + missing)); })); }
            if (R.savedSetups.Count > 0) Header(T("Kayıtlı ayarların", "Your saved setups"));
            foreach (TuningSetup s in R.savedSetups) { TuningSetup x = s; Row("Saved", x.name, $"{AutomotiveCatalog.Tyre(x.tyre).Name} · {T("son dişli", "final drive")} ×{x.finalDrive:0.00} · {x.rideHeight:+0;-0;0} mm", false, null, new Act("SetupLoad", T("Yükle", "Load"), Blue, () => { string missing = Load(x); Save(x.name + (missing == "" ? "" : T(" · eksik: ", " · missing: ") + missing)); }), new Act("SetupDelete", T("Sil", "Delete"), Red, () => { R.savedSetups.Remove(x); Save(T("Ayar silindi", "Setup deleted")); })); }
            Header(T("Motor ve şanzıman", "Engine and gearbox"));
            bool L(string slot, int n) => R.LevelOf(slot) >= n;
            string Req(string slot, int n, string text) => L(slot, n) ? text : T("Gerekli: ", "Needs: ") + AutomotiveCatalog.Get<UpgradeSlot>(slot).Name + " " + AutomotiveCatalog.LevelName(n);
            Num("ecuMap", T("Motor haritası", "Engine map"), Req("ecu", 1, T("Ekonomi az yakar, yarış daha çok güç ve ısı verir", "Eco saves fuel, race adds power and heat")), new[] { T("Ekonomi", "Eco"), T("Normal", "Normal"), T("Yarış", "Race") }[t.ecuMap], L("ecu", 1), v => t.ecuMap = Mathf.Clamp(t.ecuMap + v, 0, 2));
            Num("finalDrive", T("Son dişli oranı", "Final drive"), Req("gearbox", 1, T("Kısa oran hızlanır, uzun oran son hız verir", "Short pulls harder, long runs faster")), $"×{t.finalDrive:0.00}", L("gearbox", 1), v => t.finalDrive = Clamp(t.finalDrive + v * .05f, .7f, 1.4f));
            Num("gearSpread", T("Dişli aralığı", "Gear spread"), Req("gearbox", 2, T("Dar aralık devri yüksek tutar", "Close gears keep the revs up")), $"×{t.gearSpread:0.00}", L("gearbox", 2), v => t.gearSpread = Clamp(t.gearSpread + v * .05f, .7f, 1.2f));
            Num("diffLock", T("Diferansiyel kilidi", "Differential lock"), Req("differential", 1, T("Yüksek kilit çıkış ve drift, düşük kilit kolay dönüş", "High for exits and drift, low turns in easily")), $"%{t.diffLock * 100:0}", L("differential", 1), v => t.diffLock = Clamp(t.diffLock + v * .1f, 0f, 1f));
            bool awd = (string.IsNullOrEmpty(t.drive) ? VehicleGarage.ActiveSpec.drive : t.drive) == "AWD";
            Num("frontTorque", T("Ön tekerlere giden tork", "Torque to the front"), awd ? T("Az ön tork aracı daha oynak yapar", "Less front torque makes the car looser") : T("Yalnız dört çekerde", "All-wheel drive only"), $"%{t.frontTorque * 100:0}", awd, v => t.frontTorque = Clamp(t.frontTorque + v * .05f, .2f, .7f));
            Header(T("Süspansiyon", "Suspension"));
            string coil = Req("suspension", 1, T("Sert yay daha az yatar, bozuk yolda zıplar", "Stiffer rolls less but skips on bumps"));
            Num("springF", T("Ön yay sertliği", "Front springs"), coil, $"×{t.springF:0.00}", L("suspension", 1), v => t.springF = Clamp(t.springF + v * .1f, .6f, 2f));
            Num("springR", T("Arka yay sertliği", "Rear springs"), coil, $"×{t.springR:0.00}", L("suspension", 1), v => t.springR = Clamp(t.springR + v * .1f, .6f, 2f));
            Num("damper", T("Amortisör", "Dampers"), Req("suspension", 1, T("Salınımı söndürür", "Settles the body")), $"×{t.damper:0.00}", L("suspension", 1), v => t.damper = Clamp(t.damper + v * .1f, .5f, 2f));
            Num("rideHeight", T("Sürüş yüksekliği", "Ride height"), Req("suspension", 1, T("Alçak araç daha az yatar, yüksek araç arazide sürtmez", "Low rolls less, high clears rough ground")), $"{t.rideHeight:+0;-0;0} mm", L("suspension", 1), v => t.rideHeight = Clamp(t.rideHeight + v * 10f, -60f, 80f));
            Num("antiRollF", T("Ön viraj demiri", "Front anti-roll bar"), Req("antiroll", 1, T("Sert ön demir önden kaydırır", "Stiff front pushes wide")), $"×{t.antiRollF:0.00}", L("antiroll", 1), v => t.antiRollF = Clamp(t.antiRollF + v * .1f, .3f, 2f));
            Num("antiRollR", T("Arka viraj demiri", "Rear anti-roll bar"), Req("antiroll", 1, T("Sert arka demir arkayı kaydırır", "Stiff rear slides the tail")), $"×{t.antiRollR:0.00}", L("antiroll", 1), v => t.antiRollR = Clamp(t.antiRollR + v * .1f, .3f, 2f));
            string geo = Req("suspension", 2, T("Lastiğin yere basış açısı", "Angle of the tyre on the road"));
            Num("camberF", T("Ön kamber", "Front camber"), geo, $"{t.camberF:0.0}°", L("suspension", 2), v => t.camberF = Clamp(t.camberF + v * .3f, -4f, 1f));
            Num("camberR", T("Arka kamber", "Rear camber"), geo, $"{t.camberR:0.0}°", L("suspension", 2), v => t.camberR = Clamp(t.camberR + v * .3f, -4f, 1f));
            Num("toeF", T("Ön toe", "Front toe"), Req("suspension", 2, T("Dışa açı hızlı dönüş verir, lastiği yer", "Toe-out turns in quicker and wears tyres")), $"{t.toeF:0.0}°", L("suspension", 2), v => t.toeF = Clamp(t.toeF + v * .2f, -1f, 1f));
            Header(T("Lastik, fren ve hava", "Tyres, brakes and air"));
            Num("pressureF", T("Ön lastik basıncı", "Front tyre pressure"), T("Asfaltta 32 psi en iyisi, toprakta düşük basınç", "32 psi is best on tarmac, softer off-road"), $"{t.pressureF:0} psi", true, v => t.pressureF = Clamp(t.pressureF + v, 20f, 42f));
            Num("pressureR", T("Arka lastik basıncı", "Rear tyre pressure"), T("Asfaltta 32 psi en iyisi", "32 psi is best on tarmac"), $"{t.pressureR:0} psi", true, v => t.pressureR = Clamp(t.pressureR + v, 20f, 42f));
            Num("brakeBias", T("Fren dengesi (ön)", "Brake balance (front)"), Req("brakes", 2, T("Arkaya kaydıkça arka tekerler erken kilitlenir", "Towards the rear the back locks earlier")), $"%{t.brakeBias * 100:0}", L("brakes", 2), v => t.brakeBias = Clamp(t.brakeBias + v * .02f, .45f, .75f));
            Num("brakePressure", T("Fren basıncı", "Brake pressure"), Req("brakes", 1, T("Pedalın gücü", "Strength of the pedal")), $"%{t.brakePressure * 100:0}", L("brakes", 1), v => t.brakePressure = Clamp(t.brakePressure + v * .05f, .7f, 1.2f));
            Num("aeroF", T("Ön kanat açısı", "Front wing"), Req("aero", 1, T("Basma kuvveti artar, son hız düşer", "More downforce, less top speed")), $"%{t.aeroF * 100:0}", L("aero", 1), v => t.aeroF = Clamp(t.aeroF + v * .1f, 0f, 1f));
            Num("aeroR", T("Arka kanat açısı", "Rear wing"), Req("aero", 1, T("Basma kuvveti artar, son hız düşer", "More downforce, less top speed")), $"%{t.aeroR * 100:0}", L("aero", 1), v => t.aeroR = Clamp(t.aeroR + v * .1f, 0f, 1f));
        }

        private static float Clamp(float v, float a, float b) => Mathf.Clamp(Mathf.Round(v * 100f) / 100f, a, b);
        private void Num(string id, string title, string detail, string value, bool on, Action<int> change) => Stepper("Set_" + id, title, detail, value, v => { change(v); VehicleGarage.Apply(); GameFeelAudio.PlayUiClick(); MarkDirty(); }, on);

        private void StoreSetup()
        {
            if (R.savedSetups.Count >= 8) { Say(T("En çok 8 ayar saklanır", "Up to 8 setups can be kept"), false); return; }
            TuningSetup copy = R.setup.Clone();
            copy.name = (string.IsNullOrEmpty(copy.name) ? T("Ayar", "Setup") : copy.name) + " " + (R.savedSetups.Count + 1);
            R.savedSetups.Add(copy); SaveManager.Instance.Save(); Say(copy.name + T(" kaydedildi", " saved"));
        }

        public static readonly string[] PresetIds = { "street", "drift", "drag", "circuit", "rally" };
        private static string PresetName(string id) => id switch { "street" => T("Sokak", "Street"), "drift" => "Drift", "drag" => "Drag", "circuit" => T("Pist", "Circuit"), _ => T("Ralli", "Rally") };
        private static string PresetText(string id) => id switch { "street" => T("Dengeli yol tutuş, rahat yay", "Balanced handling, comfortable springs"), "drift" => T("Drift lastiği, yüksek kilit, sert arka", "Drift tyres, high lock, stiff rear"), "drag" => T("Kısa dişli, yarı kaygan lastik, yumuşak arka", "Short gears, semi-slicks, soft rear"), "circuit" => T("Yarış yayı, kamber, kanat ve fren", "Race springs, camber, wing and brakes"), _ => T("Yüksek şasi, ralli lastiği, yumuşak yay", "Raised body, rally tyres, soft springs") };

        public static TuningSetup Preset(string id)
        {
            var s = new TuningSetup { name = PresetName(id) };
            switch (id)
            {
                case "street": s.tyre = "sport"; s.springF = s.springR = 1.1f; s.damper = 1.1f; s.rideHeight = -10f; break;
                case "drift": s.tyre = "drift"; s.drive = "RWD"; s.diffLock = .9f; s.springF = 1.3f; s.springR = 1.6f; s.antiRollF = .8f; s.antiRollR = 1.6f; s.camberF = -3.2f; s.toeF = .6f; s.finalDrive = 1.15f; s.pressureR = 36f; s.ecuMap = 2; s.rideHeight = -20f; break;
                case "drag": s.tyre = "semislick"; s.finalDrive = 1.25f; s.gearSpread = .95f; s.diffLock = .8f; s.springR = .8f; s.pressureR = 28f; s.aeroF = s.aeroR = 0f; s.ecuMap = 2; break;
                case "circuit": s.tyre = "semislick"; s.springF = 1.5f; s.springR = 1.4f; s.damper = 1.4f; s.antiRollF = 1.4f; s.antiRollR = 1.3f; s.camberF = -1.8f; s.camberR = -1.2f; s.rideHeight = -40f; s.brakeBias = .6f; s.brakePressure = 1.15f; s.aeroF = .7f; s.aeroR = .8f; s.diffLock = .5f; s.ecuMap = 2; break;
                default: s.tyre = "rally"; s.rideHeight = 50f; s.springF = s.springR = .9f; s.damper = 1.3f; s.antiRollF = s.antiRollR = .7f; s.pressureF = s.pressureR = 27f; s.finalDrive = 1.1f; s.diffLock = .6f; break;
            }
            return s;
        }

        private string ApplyPreset(string id) { TuningSetup p = Preset(id); if (p.drive == "") p.drive = R.setup.drive; return Load(p); }

        /// <summary>Loads a setup; settings and tyres the car has no parts for stay as they are and are named.</summary>
        public static string Load(TuningSetup source) => LoadInto(R, source);

        public static string LoadInto(VehicleRecord r, TuningSetup source)
        {
            TuningSetup now = r.setup, s = source.Clone();
            var missing = new List<string>();
            void Part(string slot, int level, Action keep) { if (r.LevelOf(slot) >= level) return; keep(); string n = AutomotiveCatalog.Get<UpgradeSlot>(slot).Name; if (!missing.Contains(n)) missing.Add(n); }
            if (!r.tyresOwned.Contains(s.tyre)) { missing.Add(AutomotiveCatalog.Tyre(s.tyre).Name); s.tyre = now.tyre; }
            string factory = AutomotiveCatalog.Vehicle(r.id).drive;
            if (s.drive != "" && s.drive != factory && !r.drivesOwned.Contains(s.drive)) { missing.Add(AutomotiveCatalog.Get<DriveDef>(s.drive).Name); s.drive = now.drive; }
            if (s.ecuMap != now.ecuMap) Part("ecu", 1, () => s.ecuMap = now.ecuMap);
            if (s.finalDrive != now.finalDrive) Part("gearbox", 1, () => s.finalDrive = now.finalDrive);
            if (s.gearSpread != now.gearSpread) Part("gearbox", 2, () => s.gearSpread = now.gearSpread);
            if (s.diffLock != now.diffLock) Part("differential", 1, () => s.diffLock = now.diffLock);
            if (s.springF != now.springF || s.springR != now.springR || s.damper != now.damper || s.rideHeight != now.rideHeight) Part("suspension", 1, () => { s.springF = now.springF; s.springR = now.springR; s.damper = now.damper; s.rideHeight = now.rideHeight; });
            if (s.camberF != now.camberF || s.camberR != now.camberR || s.toeF != now.toeF) Part("suspension", 2, () => { s.camberF = now.camberF; s.camberR = now.camberR; s.toeF = now.toeF; });
            if (s.antiRollF != now.antiRollF || s.antiRollR != now.antiRollR) Part("antiroll", 1, () => { s.antiRollF = now.antiRollF; s.antiRollR = now.antiRollR; });
            if (s.brakeBias != now.brakeBias) Part("brakes", 2, () => s.brakeBias = now.brakeBias);
            if (s.brakePressure != now.brakePressure) Part("brakes", 1, () => s.brakePressure = now.brakePressure);
            if (s.aeroF != now.aeroF || s.aeroR != now.aeroR) Part("aero", 1, () => { s.aeroF = now.aeroF; s.aeroR = now.aeroR; });
            r.setup = s;
            return string.Join(", ", missing);
        }

        // --- Look ----------------------------------------------------------------------------------------------------

        /// <summary>Price of everything that differs between two looks.</summary>
        public static int LookCost(VehicleLook a, VehicleLook b)
        {
            int c = 0;
            bool rgb = b.customPaint && (!a.customPaint || a.r != b.r || a.g != b.g || a.b != b.b || a.metallic != b.metallic || a.smoothness != b.smoothness || a.pearl != b.pearl);
            if (rgb) c += b.pearl > 0f ? 260 : 160; else if (a.paint != b.paint && !b.customPaint || a.finish != b.finish || a.customPaint && !b.customPaint) c += 85;
            if (a.tread != b.tread) c += 75;
            if (a.bumper != b.bumper) c += 120;
            if (a.rim != b.rim) c += 110; if (a.rimDesign != b.rimDesign && b.rimDesign > 0) c += 240; if (a.tint != b.tint) c += 60; if (a.headlight != b.headlight) c += 90; if (a.tail != b.tail) c += 45;
            if (a.neon != b.neon && b.neon > 0) c += 120; if (a.plate != b.plate) c += 80;
            if (a.wing != b.wing && b.wing > 0) c += b.wing * 130; if (a.scoop != b.scoop && b.scoop > 0) c += 140; if (a.fender != b.fender && b.fender > 0) c += 190; if (a.tips != b.tips && b.tips > 0) c += 85; if (a.mirror != b.mirror && b.mirror > 0) c += 55;
            if (b.spoiler && !a.spoiler) c += 180; if (b.rack && !a.rack) c += 140;
            if (a.decal != b.decal && b.decal > 0 || b.decal > 0 && (a.decalR != b.decalR || a.decalG != b.decalG || a.decalB != b.decalB)) c += 70; if (a.number != b.number && b.number != "") c += 35;
            if (b.cage && !a.cage) c += 280; if (b.seats && !a.seats) c += 220; if (a.cabin != b.cabin && b.cabin > 0) c += 150;
            if (a.rimSize != b.rimSize && b.rimSize > 0) c += 180 + 90 * b.rimSize; if (a.rimWidth != b.rimWidth && b.rimWidth > 0) c += 120 * b.rimWidth; if (a.tyreWidth != b.tyreWidth && b.tyreWidth > 0) c += 90 + 60 * b.tyreWidth;
            if (a.steering != b.steering && b.steering > 0) c += 160; if (a.shifter != b.shifter && b.shifter > 0) c += 95; if (a.gauges != b.gauges && b.gauges > 0) c += 140;
            return c;
        }

        /// <summary>A new coat of paint shakes off the police.</summary>
        private static bool Repainted(VehicleLook a, VehicleLook b) => a.customPaint != b.customPaint || a.finish != b.finish || (b.customPaint ? a.r != b.r || a.g != b.g || a.b != b.b || a.pearl != b.pearl : a.paint != b.paint);

        private void Look()
        {
            VehicleGarage.StoreActive(D);
            if (_look == null) _look = R.look.Clone();
            VehicleLook l = _look; int cost = LookCost(R.look, l);
            bool changed = JsonUtility.ToJson(R.look) != JsonUtility.ToJson(l);
            Row("LookBuy", changed ? T("Önizleme · toplam ", "Preview · total ") + cost + " ₺" : T("Seçtiğin her şey araçta önizlenir", "Everything you pick is previewed on the car"), T("Bu parçalar yalnız görünümü değiştirir. Sağ tarafta sürükleyerek aracı döndür.", "These parts change looks only. Drag on the right to turn around the car."), changed, changed ? Gold : (Color?)null,
                new Act("LookApply", T("Satın al", "Buy"), Gold, () =>
                {
                    if (!Pay(cost)) { Say(Need(cost), false); return; }
                    if (Repainted(R.look, _look)) PoliceWantedSystem.Instance?.ClearWantedFromRespray();
                    R.look = _look; VehicleGarage.WriteLook(D, _look); _look = null;
                    OwnCarBay.Log(R, "upgrade", "Görünüm değişikliği", "Appearance change", null, cost, -1f, -1f);
                    Save(T("Yeni görünüm uygulandı", "New look applied"));
                }, changed), new Act("LookReset", T("Geri al", "Undo"), Blue, () => { _look = null; VehicleGarage.Apply(); Say(T("Önizleme kapatıldı", "Preview cleared")); }, changed));
            void Pick(string id, string name, string[] options, int value, Action<int> set) => Stepper("Look_" + id, name, $"{Mathf.Clamp(value, 0, options.Length - 1) + 1}/{options.Length}", options[Mathf.Clamp(value, 0, options.Length - 1)], v => { set((value + v + options.Length) % options.Length); VehicleGarage.Preview(_look); GameFeelAudio.PlayUiClick(); MarkDirty(); });
            void Slide(string id, string name, float value, Action<float> set) => Stepper("Look_" + id, name, "", $"%{value * 100:0}", v => { set(Mathf.Clamp01(Mathf.Round((value + v * .1f) * 100f) / 100f)); l.customPaint = true; VehicleGarage.Preview(_look); MarkDirty(); });
            string off = T("Yok", "None");
            Header(T("Boya", "Paint"));
            bool chrome = OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId);
            if (OurWorldIapManager.IsVisibleInMenus(OurWorldIapCatalog.AutoGoldChromeKitId)) Row("GoldChrome", T("Altın Krom ve Gökkuşağı Köpük", "Gold Chrome and Rainbow Foam"), chrome ? T("Sende var: ücretsiz uygula. Yıkamada köpük renkli çıkar.", "Yours: apply it for free. Wash foam comes out in colours.") : T("Yalnız görünüm: altın krom boya ve yıkamada renkli köpük", "Looks only: gold chrome paint and coloured wash foam"), chrome, Gold,
                new Act("GoldChromeGo", chrome ? T("Uygula", "Apply") : OurWorldIapManager.EnsureInstance().GetLocalizedPrice(OurWorldIapCatalog.AutoGoldChromeKitId), Gold, () =>
                {
                    if (!chrome) { OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.AutoGoldChromeKitId); return; }
                    VehicleLook gold = R.look.Clone();
                    gold.customPaint = true; gold.pearl = 0f; (gold.r, gold.g, gold.b) = (.93f, .66f, .16f); (gold.metallic, gold.smoothness) = (.95f, .96f);
                    R.look = gold; VehicleGarage.WriteLook(D, gold); _look = null; Save(T("Altın krom uygulandı", "Gold chrome applied"));
                }));
            string[] paints = En ? new[] { "Factory", "Teal", "Red", "Black", "Pearl", "Green", "Gold", "Violet", "Blue" } : new[] { "Fabrika", "Turkuaz", "Ateş", "Siyah", "İnci", "Çamtepe", "Altın", "Mor", "Boğaz" };
            Pick("paint", T("Hazır renk", "Stock colour"), paints, l.customPaint ? 0 : l.paint + 1, v => { l.customPaint = false; l.paint = v - 1; });
            Pick("finish", T("Kaplama", "Finish"), En ? new[] { "Solid gloss", "Matte", "Metallic", "Chrome", "Pearlescent" } : new[] { "Parlak düz", "Mat", "Metalik", "Krom", "İnci (sedef)" }, l.customPaint && l.pearl > 0f ? 4 : l.finish, v =>
            {
                l.finish = Mathf.Min(v, 3); l.pearl = 0f;
                (l.metallic, l.smoothness) = v switch { 1 => (.05f, .22f), 2 => (.62f, .88f), 3 => (.94f, .96f), 4 => (.4f, .92f), _ => (.22f, .84f) };
                if (v != 4) return;
                if (!l.customPaint) { Color c = l.paint >= 0 ? SedanVehicleController.TuningPaintColors[l.paint] : new Color(.14f, .56f, .58f); (l.r, l.g, l.b) = (c.r, c.g, c.b); }
                l.customPaint = true; l.pearl = 1f;
            });
            Slide("r", T("Özel renk: kırmızı", "Custom colour: red"), l.r, v => l.r = v); Slide("g", T("Özel renk: yeşil", "Custom colour: green"), l.g, v => l.g = v); Slide("b", T("Özel renk: mavi", "Custom colour: blue"), l.b, v => l.b = v);
            Header(T("Gövde", "Body"));
            Pick("wing", T("Arka kanat", "Rear wing"), En ? new[] { off, "Ducktail", "Race wing" } : new[] { off, "Alçak kanat", "Yarış kanadı" }, l.wing, v => l.wing = v);
            Pick("scoop", T("Kaput", "Bonnet"), En ? new[] { "Stock", "Scoop", "Vents" } : new[] { "Stok", "Hava kepçesi", "Izgaralı" }, l.scoop, v => l.scoop = v);
            Pick("fender", T("Çamurluk", "Fenders"), En ? new[] { "Stock", "Wide", "Carbon wide" } : new[] { "Stok", "Geniş", "Karbon geniş" }, l.fender, v => l.fender = v);
            Pick("mirror", T("Ayna", "Mirrors"), En ? new[] { "Stock", "Carbon", "Chrome" } : new[] { "Stok", "Karbon", "Krom" }, l.mirror, v => l.mirror = v);
            Pick("tips", T("Egzoz ucu", "Exhaust tips"), En ? new[] { "Stock", "Dual polished", "Centre titanium" } : new[] { "Stok", "Çift parlak", "Orta titanyum" }, l.tips, v => l.tips = v);
            Pick("rack", T("Tavan rayı", "Roof rack"), new[] { off, T("Var", "Fitted") }, l.rack ? 1 : 0, v => l.rack = v == 1);
            Pick("drop", T("Gövde alçaltma", "Body drop"), new[] { T("Stok", "Stock"), "-4 cm", "-8 cm" }, l.drop, v => l.drop = v);
            Header(T("Jant, cam ve ışık", "Wheels, glass and lights"));
            Pick("bumper", T("Tampon", "Bumper"), En ? new[] { "Factory", "Sport", "Splitter" } : new[] { "Standart", "Spor", "Splitter" }, l.bumper, v => l.bumper = v);
            Pick("tread", T("Lastik deseni", "Tread"), En ? new[] { "Factory", "Road", "Trail" } : new[] { "Standart", "Yol", "Arazi" }, l.tread, v => l.tread = v);
            Pick("rimDesign", T("Jant tasarımı", "Rim design"), En ? new[] { "Stock", "Five spoke", "Multi spoke", "Three blade" } : new[] { "Stok", "Beş kollu", "Çok kollu", "Üç kanatlı" }, l.rimDesign, v => l.rimDesign = v);
            Pick("rim", T("Jant rengi", "Rim colour"), En ? new[] { "Silver", "Black", "Gold", "Teal" } : new[] { "Gümüş", "Siyah", "Altın", "Turkuaz" }, l.rim, v => l.rim = v);
            string code = VehiclePerformanceCalculator.TyreCode(l), fit = Mathf.Abs(l.tyreWidth - l.rimWidth) > 1 ? T(" · lastik janta uymuyor", " · tyre does not suit the rim") : "";
            Pick("rimSize", T("Jant çapı", "Rim size") + " · " + code, new[] { "16\"", "17\"", "18\"", "19\"" }, l.rimSize, v => l.rimSize = v);
            Pick("rimWidth", T("Jant genişliği", "Rim width") + fit, new[] { "7J", "8J", "9.5J" }, l.rimWidth, v => l.rimWidth = v);
            Pick("tyreWidth", T("Lastik genişliği: kuruda tutar, ıslakta kayar", "Tyre width: grips dry, floats wet"), new[] { "205", "225", "245", "265" }, l.tyreWidth, v => l.tyreWidth = v);
            Pick("tint", T("Cam filmi", "Window tint"), En ? new[] { "None", "Light", "Dark", "Limo" } : new[] { "Yok", "Açık", "Koyu", "Limuzin" }, l.tint, v => l.tint = v);
            Pick("headlight", T("Far rengi", "Headlights"), En ? new[] { "Warm", "Ice xenon", "Rally gold" } : new[] { "Sıcak", "Buz ksenon", "Ralli sarısı" }, l.headlight, v => l.headlight = v);
            Pick("tail", T("Stop lambası", "Tail lights"), En ? new[] { "Red", "Smoked", "Bright" } : new[] { "Kırmızı", "Füme", "Parlak" }, l.tail, v => l.tail = v);
            Pick("neon", T("Alt neon", "Underglow"), En ? new[] { "Off", "Cyan", "Red", "Blue", "Purple", "Gold" } : new[] { "Kapalı", "Turkuaz", "Kırmızı", "Mavi", "Mor", "Altın" }, l.neon, v => l.neon = v);
            Header(T("Kaplama, numara ve plaka", "Vinyls, number and plate"));
            Pick("decal", T("Kaplama deseni", "Vinyl"), En ? new[] { "None", "Twin stripes", "Side line", "Slashes", "Checker bonnet" } : new[] { "Yok", "Çift şerit", "Yan çizgi", "Çapraz", "Damalı kaput" }, l.decal, v => l.decal = v);
            Color[] ink = { Color.white, new Color(.06f, .06f, .07f), new Color(.85f, .1f, .1f), new Color(.98f, .8f, .1f), new Color(.1f, .4f, .9f) };
            Pick("decalColor", T("Kaplama rengi", "Vinyl colour"), En ? new[] { "White", "Black", "Red", "Yellow", "Blue" } : new[] { "Beyaz", "Siyah", "Kırmızı", "Sarı", "Mavi" }, Mathf.Max(0, Array.FindIndex(ink, x => Mathf.Abs(x.r - l.decalR) + Mathf.Abs(x.g - l.decalG) + Mathf.Abs(x.b - l.decalB) < .02f)), v => { l.decalR = ink[v].r; l.decalG = ink[v].g; l.decalB = ink[v].b; });
            int.TryParse(l.number, out int number);
            Stepper("Look_number", T("Yarış numarası", "Race number"), T("0 = numara yok", "0 = no number"), l.number == "" ? off : l.number, v => { int n = (number + v + 100) % 100; l.number = n == 0 ? "" : n.ToString(); VehicleGarage.Preview(_look); MarkDirty(); });
            Pick("plate", T("Plaka", "Plate"), SedanVehicleController.CustomLicensePlates, l.plate, v => l.plate = v);
            Header(T("İç mekan", "Interior"));
            Pick("cabin", T("Döşeme rengi", "Trim colour"), En ? new[] { "Stock", "Red", "Tan", "Cream" } : new[] { "Stok", "Kırmızı", "Taba", "Krem" }, l.cabin, v => l.cabin = v);
            Pick("steering", T("Direksiyon", "Steering wheel"), En ? new[] { "Stock", "Sport flat bottom", "Deep dish" } : new[] { "Stok", "Spor, altı düz", "Derin göbek" }, l.steering, v => l.steering = v);
            Pick("shifter", T("Vites kolu", "Gear lever"), En ? new[] { "Stock", "Short throw", "Sequential" } : new[] { "Stok", "Kısa strok", "Sıralı" }, l.shifter, v => l.shifter = v);
            Pick("gauges", T("Gösterge paneli", "Instruments"), En ? new[] { "Stock", "White", "Red", "Blue" } : new[] { "Stok", "Beyaz", "Kırmızı", "Mavi" }, l.gauges, v => l.gauges = v);
            Pick("seats", T("Yarış koltuğu ve kemer", "Racing seats and harness"), new[] { off, T("Var", "Fitted") }, l.seats ? 1 : 0, v => l.seats = v == 1);
            Pick("cage", T("Takla kafesi", "Roll cage"), new[] { off, T("Var", "Fitted") }, l.cage ? 1 : 0, v => l.cage = v == 1);
        }

        // --- Dyno ----------------------------------------------------------------------------------------------------

        private void Dyno()
        {
            DynamicsProfile now = VehiclePerformanceCalculator.Build(VehicleGarage.ActiveSpec, R), stock = VehiclePerformanceCalculator.Build(VehicleGarage.ActiveSpec, new VehicleRecord { id = R.id });
            float health = VehicleHealth.Effects(D, R).Torque * VehicleHealth.EngineFactor(VehicleHealth.Get(D, R, VehicleComponent.Engine), VehicleHealth.Get(D, R, VehicleComponent.Body));
            float max = VehiclePerformanceCalculator.Redline + now.RedlineAdd, rpm = Mathf.Lerp(1000f, max, _dyno), nm = VehiclePerformanceCalculator.Torque(now, rpm, health);
            Row("DynoRun", _dynoRunning ? $"{rpm:0} rpm · {VehiclePerformanceCalculator.Power(nm, rpm):0} hp · {nm:0} Nm" : T("Dyno testi", "Dyno run"), T($"Motor {AutomotiveRuntime.Instance?.EngineTemp ?? 0f:0} °C · harita {new[] { "ekonomi", "normal", "yarış" }[R.setup.ecuMap]} · motorun şimdiki sağlığı %{health * 100:0}", $"Engine {AutomotiveRuntime.Instance?.EngineTemp ?? 0f:0} °C · {new[] { "eco", "normal", "race" }[R.setup.ecuMap]} map · engine health now {health * 100:0}%"), _dynoRunning, null,
                new Act("DynoGo", _dynoRunning ? "..." : T("Başlat", "Run"), Teal, StartDyno, !_dynoRunning));
            float limit = _dynoRunning || _dynoDone ? _dyno : 0f;
            float top = 60f;
            for (float x = 1000f; x < max; x += 100f) top = Mathf.Max(top, VehiclePerformanceCalculator.Torque(now, x), VehiclePerformanceCalculator.Power(VehiclePerformanceCalculator.Torque(now, x), x), VehiclePerformanceCalculator.Torque(stock, x));
            float Rpm(float x) => Mathf.Lerp(1000f, max - 1f, x);
            Graph("DynoGraph", T("<color=#33D6BE>güç (hp)</color>   <color=#F2B94B>tork (Nm)</color>   <color=#7C8A99>stok güç ve tork</color>", "<color=#33D6BE>power (hp)</color>   <color=#F2B94B>torque (Nm)</color>   <color=#7C8A99>stock power and torque</color>"), top * 1.1f,
                (new Color(.48f, .54f, .6f), x => VehiclePerformanceCalculator.Power(VehiclePerformanceCalculator.Torque(stock, Rpm(x)), Rpm(x))),
                (new Color(.48f, .54f, .6f), x => VehiclePerformanceCalculator.Torque(stock, Rpm(x))),
                (new Color(.95f, .73f, .29f), x => x > limit ? 0f : VehiclePerformanceCalculator.Torque(now, Rpm(x), health)),
                (new Color(.2f, .84f, .75f), x => x > limit ? 0f : VehiclePerformanceCalculator.Power(VehiclePerformanceCalculator.Torque(now, Rpm(x), health), Rpm(x))));
            PerformanceSheet a = VehiclePerformanceCalculator.Measure(stock, ConditionEffects.Healthy), b = VehicleGarage.Sheet(D, R, false), c = VehicleGarage.Sheet(D, R, true);
            Header(T("Stok  →  modifiyeli  →  şu anki yıpranmış hali", "Stock  →  tuned  →  as worn today"));
            void Line(string name, string text) => Row("Stat", name, text, false, null);
            Line(T("Güç", "Power"), $"{a.Horsepower} → {b.Horsepower} → {c.Horsepower} hp  ({b.PeakHpRpm} rpm)"); Line(T("Tork", "Torque"), $"{a.TorqueNm} → {b.TorqueNm} → {c.TorqueNm} Nm  ({b.PeakTorqueRpm} rpm)");
            Line("0-100 km/h", $"{a.ZeroToHundred:0.0} → {b.ZeroToHundred:0.0} → {c.ZeroToHundred:0.0} s"); Line(T("Son hız", "Top speed"), $"{a.TopSpeed} → {b.TopSpeed} → {c.TopSpeed} km/h");
            Line(T("100-0 fren mesafesi", "Braking 100-0"), $"{a.BrakeDistance:0.0} → {b.BrakeDistance:0.0} → {c.BrakeDistance:0.0} m"); Line(T("Yanal tutunma", "Lateral grip"), $"%{a.Lateral * 100:0} → %{b.Lateral * 100:0} → %{c.Lateral * 100:0}"); Line(T("Performans puanı", "Performance rating"), $"{a.Rating} ({a.Tier}) → {b.Rating} ({b.Tier}) → {c.Rating} ({c.Tier})");
        }

        public void StartDyno() { if (!_dynoRunning) StartCoroutine(RunDyno()); }

        private IEnumerator RunDyno()
        {
            _dynoRunning = true; _dyno = 0f;
            if (_sound == null) { _sound = SimAudio.Source(gameObject, true, 0f); _sound.clip = SimAudio.Noise("DynoEngine", .8f, 82f); }
            _sound.volume = .5f; _sound.Play();
            while (_dyno < 1f)
            {
                _dyno = Mathf.Min(1f, _dyno + .2f / 5f); _sound.pitch = .7f + _dyno * 1.9f; MarkDirty();
                yield return new WaitForSecondsRealtime(.2f);
            }
            _sound.Stop(); _dynoRunning = false; _dynoDone = true; MarkDirty();
        }

        // --- Garage and races -----------------------------------------------------------------------------------------

        private void Garage()
        {
            GarageConfig g = AutomotiveCatalog.Config.garage;
            bool full = D.automotive.garageCapacity >= g.maxCapacity;
            Row("Capacity", T($"Garaj {D.ownedVehicleIds.Count}/{D.automotive.garageCapacity} araç", $"Garage {D.ownedVehicleIds.Count}/{D.automotive.garageCapacity} cars"), T($"En çok {g.maxCapacity} yer. Yeni araçları galeriden alırsın.", $"Up to {g.maxCapacity} spaces. New cars are sold at the dealership."), false, null,
                new Act("BuySlot", full ? T("Dolu", "Max") : T($"Yer aç {g.slotPrice} ₺", $"Add {g.slotPrice} ₺"), Gold, () => { if (!Pay(g.slotPrice)) { Say(Need(g.slotPrice), false); return; } D.automotive.garageCapacity++; Save(T("Garaj büyüdü", "Garage extended")); }, !full));
            PerformanceSheet mine = VehicleGarage.Sheet(D, R, false);
            foreach (string id in D.ownedVehicleIds.ToArray())
            {
                string car = id; bool on = id == R.id;
                VehicleRecord r = on ? R : VehicleGarage.Find(D, id) ?? new VehicleRecord { id = id };
                if (r.condition == null || r.condition.Length == 0) r.condition = Enumerable.Repeat(1f, Enum.GetValues(typeof(VehicleComponent)).Length).ToArray();
                PerformanceSheet s = VehicleGarage.Sheet(D, r, false);
                string compare = on ? "" : $" · {T("fark", "vs yours")} {s.Rating - mine.Rating:+0;-0}";
                int value = AutoDealershipManager.Instance != null ? AutoDealershipManager.Instance.GetTradeInValue(id) : 0;
                Row("Car_" + id, $"{AutomotiveCatalog.Vehicle(id).Name} · {s.Tier} {s.Rating}{compare}", $"{s.Horsepower} hp · 0-100 {s.ZeroToHundred:0.0} s · {s.TopSpeed} km/h · {T("durum", "condition")} %{VehicleHealth.Overall(D, r) * 100:0} · {r.odometerKm:0} km · {r.wins}/{r.races} {T("galibiyet", "wins")}", on, on ? Teal : (Color?)null,
                    new Act("Use_" + id, on ? T("Etkin", "Active") : T("Kullan", "Use"), Teal, () => { if (VehicleGarage.Select(car)) Say(AutomotiveCatalog.Vehicle(car).Name + T(" hazır", " is ready")); }, !on),
                    new Act("Sell_" + id, T($"Sat {value} ₺", $"Sell {value} ₺"), Red, () =>
                    {
                        if (OwnCarBay.Instance != null && OwnCarBay.Instance.Op != null) { Say(T("Araç liftte", "The car is on the lift"), false); return; }
                        int got = Sell(car); Say(got > 0 ? T($"Satıldı: +{got} ₺", $"Sold: +{got} ₺") : T("Bu araç satılamaz", "This car cannot be sold"), got > 0);
                    }, value > 0 && D.ownedVehicleIds.Count > 1));
            }
        }

        private int Sell(string id)
        {
            string active = D.activeOwnedVehicleId;
            if (id != active) VehicleGarage.Select(id);
            int got = AutoDealershipManager.Instance.TradeInActiveCar();
            if (id != active) VehicleGarage.Select(active);
            return got;
        }

        private void Races()
        {
            Header(T("Yarışlar ve sınıf kuralları", "Events and class rules"));
            int rating = VehicleGarage.Sheet(D, R, false).Rating;
            foreach (RaceRuleDef e in AutomotiveCatalog.Config.events)
            {
                bool ok = RaceRules.Allowed(e, rating, R, out string why);
                Row("Event_" + e.id, e.Name, ok ? T("Aracın bu yarışa uygun", "Your car may enter") + $" · {e.minRating}-{(e.maxRating > 1000 ? "∞" : e.maxRating.ToString())}{(e.drive != "" ? " · " + e.drive : "")}" : why, ok, ok ? Teal : OurWorldUiKit.AccentCoral);
            }
            Header(T("Yarış geçmişi", "Race log"));
            List<RaceLogEntry> log = D.automotive.raceLog;
            if (log.Count == 0) Paragraph(T("Henüz yarış kaydı yok.", "No races yet."), 40);
            for (int i = 0; i < log.Count; i++)
            {
                RaceLogEntry x = log[i]; int index = i;
                Row("Race", $"{AutomotiveCatalog.Get<RaceRuleDef>(x.eventId)?.Name} · {x.position}. · +{x.prize} ₺", $"{AutomotiveCatalog.Vehicle(x.vehicleId).Name} · {x.classTier} {x.rating} · {x.horsepower} hp · {T("gün", "day")} {x.day}", _race == i, x.position == 1 ? Gold : (Color?)null, new Act("RaceSetup", T("Ayarı gör", "See setup"), Blue, () => { _race = _race == index ? -1 : index; MarkDirty(); }));
                if (_race != i) continue;
                TuningSetup s = x.setup;
                Paragraph($"{AutomotiveCatalog.Tyre(s.tyre).Name} · {(string.IsNullOrEmpty(s.drive) ? AutomotiveCatalog.Vehicle(x.vehicleId).drive : s.drive)} · {T("son dişli", "final")} ×{s.finalDrive:0.00} · {T("yay", "springs")} {s.springF:0.0}/{s.springR:0.0} · {s.rideHeight:0} mm · {T("kamber", "camber")} {s.camberF:0.0}/{s.camberR:0.0} · {s.pressureF:0}/{s.pressureR:0} psi · {T("fren", "brake")} %{s.brakeBias * 100:0} · {T("kilit", "lock")} %{s.diffLock * 100:0} · {T("kanat", "aero")} {s.aeroF:0.0}/{s.aeroR:0.0}\n{string.Join(", ", x.upgrades.Select(u => AutomotiveCatalog.Get<UpgradeSlot>(u.id)?.Name + " " + AutomotiveCatalog.LevelName(u.level)))}", 74);
            }
        }
    }
}
