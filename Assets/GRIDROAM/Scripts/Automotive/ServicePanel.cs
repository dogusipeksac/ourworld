using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Vehicle status, diagnosis, repairs, parts and service book of the player's car.</summary>
    public sealed class ServicePanel : SimPanel
    {
        protected override Color Awning => OurWorldUiKit.AccentCoral;
        private static ServicePanel _instance;
        public static ServicePanel Instance => _instance;
        public static void Open(int tab) => Ensure(ref _instance).Show(tab);

        private int _scanUnknown = -1;
        private string _filter = "";
        private string _supplier = "local";

        protected override string Title => T("Oto Servis", "Auto Service") + " · " + VehicleGarage.ActiveSpec.Name;
        protected override OurWorldIconId PanelIcon => OurWorldIconId.GarageWrench;
        protected override OurWorldIconId[] TabIcons => Icons;
        private static readonly OurWorldIconId[] Icons = { OurWorldIconId.CarSedan, OurWorldIconId.UiTarget, OurWorldIconId.GarageWrench, OurWorldIconId.GarageRim, OurWorldIconId.UiStory };
        protected override string[] TabNames => En ? new[] { "Status", "Diagnosis", "Repairs", "Parts", "History" } : new[] { "Durum", "Arıza tespiti", "Onarım", "Parça", "Geçmiş" };
        protected override float LiveRefresh => 1f;
        protected override string Info
        {
            get
            {
                ServiceTools.GetMechanicLevel(out int lv, out int xp, out int next);
                VehicleRecord r = VehicleGarage.Active;
                return T($"{Money:N0} ₺  ·  tamirci seviyesi {lv} ({xp}/{next} XP)  ·  {r.odometerKm:0.0} km", $"{Money:N0} ₺  ·  mechanic level {lv} ({xp}/{next} XP)  ·  {r.odometerKm:0.0} km");
            }
        }

        private static SaveData D => VehicleGarage.Live;
        private static VehicleRecord R => VehicleGarage.Active;
        private static string Pct(float v) => En ? $"{v * 100:0}%" : $"%{v * 100:0}";

        protected override void OnShown() { _scanUnknown = -1; _filter = ""; }

        protected override void Fill(int tab)
        {
            switch (tab) { case 0: Status(); break; case 1: Diagnosis(); break; case 2: Repairs(); break; case 3: Parts(); break; default: History(); break; }
        }

        private void Status()
        {
            SimSpecialRow(OurWorldIapCatalog.SimAutoProKitId);
            OwnCarBay bay = OwnCarBay.Instance;
            if (bay != null && bay.Op != null)
                Row("Job", T("Liftteki iş: ", "On the lift: ") + bay.Op.Name, $"{bay.Step}/{bay.Op.steps.Length}", true, Gold, new Act("JobResume", T("Devam et", "Continue"), Teal, () => { Close(); bay.Resume(); }, !bay.Working), new Act("JobCancel", T("Bırak", "Abandon"), Red, () => { bay.Cancel(); Say(T("İş bırakıldı, parçalar kullanıldı", "Job abandoned, the parts are gone")); }));
            AutoBusiness shop = D.automotive.workshop;
            Row("GoTuning", T("Modifiye, görünüm ve dyno", "Tuning, look and dyno"), T("Parça tak, ayarla, boya ve gücünü ölç", "Fit parts, set up, paint and measure the power"), true, Teal, new Act("GoTuningBtn", T("Aç", "Open"), Teal, () => { Close(); TuningPanel.Open(0); }));
            Row("GoCustomers", T("Müşteri araçları", "Customers' cars"), shop.owned ? T($"{shop.jobs.Count} araç sırada ya da peronda · kasa {shop.cash:N0} ₺", $"{shop.jobs.Count} cars waiting or in a bay · till {shop.cash:N0} ₺") : T("Yandaki tamirhaneyi ücretsiz devral, müşteri tamir et", "Take over the workshop next door for free and repair for customers"), true, Gold, new Act("GoCustomersBtn", T("Aç", "Open"), Gold, () => { Close(); BusinessPanel.Open(false); }));
            float overall = VehicleHealth.Overall(D, R);
            Bar("Overall", T("Genel durum", "Overall"), overall, Pct(overall), Health(overall));
            for (var c = VehicleComponent.Engine; c <= VehicleComponent.Exterior; c++)
            {
                VehicleComponent comp = c;
                float v = VehicleHealth.Get(D, R, c);
                bool wash = c >= VehicleComponent.Interior;
                Bar("Cond_" + c, AutomotiveCatalog.Name(c), v, Pct(v), Health(v), wash
                    ? new Act("Wash_" + c, T("Temizle", "Clean"), Blue, () => { Close(); CarWashSession.Begin(VehicleGarage.Car); }, v < .97f)
                    : new Act("Fix_" + c, T("Onar", "Repair"), v < .66f ? Gold : Blue, () => { _filter = comp.ToString(); Select(2); _filter = comp.ToString(); MarkDirty(); }, v < .995f));
            }
            float oil = VehicleCare.OilRemaining(D);
            Bar("Oil", T("Motor yağı", "Engine oil"), oil, Pct(oil), Health(oil));
            AutomotiveRuntime rt = AutomotiveRuntime.Instance;
            if (rt != null) Paragraph(T($"Motor {rt.EngineTemp:0} °C  ·  fren {rt.BrakeTemp:0} °C  ·  rot ayarı {Pct(R.alignment)}", $"Engine {rt.EngineTemp:0} °C  ·  brakes {rt.BrakeTemp:0} °C  ·  alignment {Pct(R.alignment)}"), 34);
        }

        private void Diagnosis()
        {
            SimSpecialRow(OurWorldIapCatalog.SimAutoProKitId);
            ServiceTools.GetMechanicLevel(out int lv, out _, out _);
            int skill = VehicleHealth.ScanSkill(lv, D.hasProObdScanner);
            Row("Scan", T("Arıza tespit cihazını bağla", "Connect the diagnostic scanner"), T($"Tespit gücü {skill}/4. Zor arızalar için tamirci seviyesi ya da profesyonel cihaz gerekir.", $"Reading power {skill}/4. Hard faults need a higher mechanic level or the pro scanner."), false, null,
                new Act("ScanBtn", T("Tara", "Scan"), Teal, () =>
                {
                    if (OwnCarBay.Instance == null || !OwnCarBay.Instance.CarInBay(out string why)) { Say(OwnCarBay.Instance != null && !OwnCarBay.Instance.CarInBay(out why) ? why : "", false); return; }
                    var found = new List<FaultDef>();
                    _scanUnknown = VehicleHealth.Scan(R, skill, found);
                    D.mechanicXp += found.Count * 3;
                    Say(found.Count == 0 && _scanUnknown == 0 ? T("Kayıtlı arıza kodu yok", "No fault codes stored") : T($"{found.Count} arıza bulundu", $"{found.Count} faults found"));
                }));
            if (!D.hasProObdScanner)
                Row("ProScanner", T("Profesyonel cihaz", "Professional scanner"), T("Tespit gücü +1, kalıcı.", "Reading power +1, permanent."), false, null, new Act("ProScannerBtn", "450 ₺", Gold, () => { bool ok = SaveManager.Instance.TrySpend(450); if (ok) D.hasProObdScanner = true; Say(ok ? T("Cihaz alındı", "Scanner bought") : T("450 ₺ gerekiyor", "You need 450 ₺"), ok); }));
            Header(T("Bulunan arızalar", "Known faults"));
            int shown = 0;
            foreach (ActiveFault a in R.faults)
            {
                FaultDef f = AutomotiveCatalog.Get<FaultDef>(a.id);
                if (f == null || !a.known) continue;
                shown++;
                RepairDef op = AutomotiveCatalog.Get<RepairDef>(f.repair);
                Row("Fault_" + f.id, $"{f.code} · {f.Name}", $"{f.Symptom}  →  {op.Name}", false, OurWorldUiKit.AccentCoral, new Act("FaultFix_" + f.id, T("Onarıma git", "Go to repair"), Gold, () => { Select(2); _filter = op.component; MarkDirty(); }));
            }
            if (shown == 0) Paragraph(T("Bilinen arıza yok.", "No known faults."), 40);
            if (_scanUnknown > 0) Paragraph(T($"Cihaz {_scanUnknown} anlaşılmayan sinyal okudu. Daha yüksek tespit gücü gerekli.", $"The scanner reads {_scanUnknown} signals it cannot name. More reading power is needed."), 40);
            Header(T("Parça taraması", "Component readings"));
            foreach (VehicleComponent c in new[] { VehicleComponent.Engine, VehicleComponent.Transmission, VehicleComponent.Brake, VehicleComponent.Battery, VehicleComponent.Cooling, VehicleComponent.Exhaust })
            { float v = VehicleHealth.Get(D, R, c); Bar("Read_" + c, AutomotiveCatalog.Name(c), v, Pct(v), Health(v)); }
        }

        private void Repairs()
        {
            if (_filter != "") Row("Filter", T("Yalnız: ", "Only: ") + AutomotiveCatalog.Name(AutomotiveCatalog.Component(_filter)), "", true, null, new Act("FilterOff", T("Hepsi", "All"), Blue, () => { _filter = ""; MarkDirty(); }));
            foreach (var group in AutomotiveCatalog.Config.repairs.Where(o => _filter == "" || AutomotiveCatalog.Component(o.component) == AutomotiveCatalog.Component(_filter)).GroupBy(o => o.component))
            {
                Header(AutomotiveCatalog.Name(AutomotiveCatalog.Component(group.Key)));
                foreach (RepairDef op in group)
                {
                    RepairDef o = op;
                    string parts = string.Join(", ", o.parts.Select(p => $"{AutomotiveCatalog.Get<PartDef>(p).Name} ({PartsStore.Count(D.automotive.parts, p)})"));
                    string effect = o.restoreTo > 0f ? T($"{Pct(o.restoreTo)} duruma getirir", $"restores to {Pct(o.restoreTo)}") : T("arızayı giderir", "clears the fault");
                    string missing = o.parts.FirstOrDefault(p => PartsStore.Count(D.automotive.parts, p) <= 0);
                    bool needed = R.faults.Exists(a => a.known && AutomotiveCatalog.Get<FaultDef>(a.id).repair == o.id);
                    Row("Op_" + o.id, o.Name, $"{T("işçilik", "labour")} {OwnCarBay.EffectiveLabour(o)} ₺ · {o.steps.Length} {T("adım", "steps")} · {effect}{(parts == "" ? "" : " · " + parts)}", needed, needed ? OurWorldUiKit.AccentCoral : (Color?)null,
                        missing != null ? new Act("OpPart_" + o.id, T("Parça al", "Get part"), Gold, () => Buy(missing, 1)) :
                        new Act("OpGo_" + o.id, T("Başla", "Start"), Teal, () => { if (OwnCarBay.Instance.Begin(o, out string why)) Close(); else Say(why, false); }));
                }
            }
        }

        private void Buy(string part, int count)
        {
            bool ok = PartsStore.Order(D, part, _supplier, count, false, c => SaveManager.Instance.TrySpend(c), PartsStore.Now, out string m);
            Say(m, ok);
        }

        private void Parts()
        {
            SupplierDef s = AutomotiveCatalog.Get<SupplierDef>(_supplier);
            SupplierDef[] all = AutomotiveCatalog.Config.suppliers;
            Row("Supplier", T("Tedarikçi: ", "Supplier: ") + s.Name, T($"fiyat ×{s.price:0.00} · kalite {Pct(s.quality)} · {s.hours:0} saatte gelir · 5 adette %8 indirim", $"price ×{s.price:0.00} · quality {Pct(s.quality)} · arrives in {s.hours:0} h · 8% off from 5"), true, null, new Act("SupplierNext", T("Değiştir", "Change"), Blue, () => { _supplier = all[(System.Array.IndexOf(all, s) + 1) % all.Length].id; MarkDirty(); }));
            foreach (PartOrder o in D.automotive.orders.Where(x => !x.business))
                Row("Order", $"{o.count}× {AutomotiveCatalog.Get<PartDef>(o.part).Name}", T($"Yolda, {Mathf.Max(0f, o.readyHour - PartsStore.Now):0.0} oyun saati kaldı", $"On the way, {Mathf.Max(0f, o.readyHour - PartsStore.Now):0.0} game hours left"), false, Gold);
            foreach (var group in AutomotiveCatalog.Config.parts.GroupBy(p => p.component))
            {
                Header(group.Key == "wash" ? T("Yıkama malzemesi", "Cleaning supplies") : AutomotiveCatalog.Name(AutomotiveCatalog.Component(group.Key)));
                foreach (PartDef p in group)
                {
                    string id = p.id;
                    int have = PartsStore.Count(D.automotive.parts, id);
                    string stock = group.Key == "wash" ? T($"rafta {have} · {PartsStore.UsesLeft(D, id)} kullanım", $"{have} on the shelf · {PartsStore.UsesLeft(D, id)} uses") : T($"rafta {have}", $"{have} on the shelf");
                    Row("Part_" + id, p.Name, stock, false, null, new Act("Buy1_" + id, $"1 · {PartsStore.Price(id, _supplier, 1)} ₺", Gold, () => Buy(id, 1)), new Act("Buy5_" + id, $"5 · {PartsStore.Price(id, _supplier, 5)} ₺", Blue, () => Buy(id, 5)));
                }
            }
        }

        private void History()
        {
            if (R.history.Count == 0) { Paragraph(T("Bu araca henüz bakım yapılmadı.", "This car has no service entries yet."), 60); return; }
            Paragraph(T($"{R.history.Count} kayıt · toplam {R.history.Sum(h => h.cost):N0} ₺ harcandı", $"{R.history.Count} entries · {R.history.Sum(h => h.cost):N0} ₺ spent"), 34);
            foreach (ServiceEntry h in R.history)
                Row("Entry", En ? h.textEn : h.textTr, $"{(En ? $"day {h.day}" : $"{h.day}. gün")} {(int)h.hour:00}:{(int)(h.hour % 1f * 60f):00} · {h.km:0.0} km · {h.cost} ₺{(h.after >= 0f ? $" · {Pct(h.before)} → {Pct(h.after)}" : "")}{(string.IsNullOrEmpty(h.partsTr) ? "" : " · " + (En ? h.partsEn : h.partsTr))}", false, h.kind == "wash" ? OurWorldUiKit.AccentSky : h.kind == "upgrade" ? Gold : Teal);
        }
    }
}
