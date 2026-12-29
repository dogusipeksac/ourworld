using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Books of the owned workshop or car wash: jobs, stock, staff, prices, expansion and daily accounts.</summary>
    public sealed class BusinessPanel : SimPanel
    {
        protected override Color Awning => Gold;
        private static BusinessPanel _instance;
        public static BusinessPanel Instance => _instance;
        private bool _wash; private string _supplier = "local";
        private readonly System.Random _rnd = new System.Random();
        public static void Open(bool wash) { Ensure(ref _instance)._wash = wash; _instance.Show(0); }

        private static SaveData D => VehicleGarage.Live;
        private AutoBusiness B => BusinessSite.Data(_wash);
        private int Day => Mathf.FloorToInt(PartsStore.Now / 24f);

        protected override string Title => B.owned ? BusinessSim.Tier(B, _wash).Name : _wash ? T("Oto yıkama işletmesi", "Car wash business") : T("Oto tamirhane işletmesi", "Workshop business");
        protected override OurWorldIconId PanelIcon => OurWorldIconId.BusinessShop;
        protected override OurWorldIconId[] TabIcons => Icons;
        private static readonly OurWorldIconId[] Icons = { OurWorldIconId.GarageWrench, OurWorldIconId.GarageRim, OurWorldIconId.UiPeople, OurWorldIconId.BusinessShop, OurWorldIconId.UiCoins };
        protected override string[] TabNames => En ? new[] { "Jobs", "Stock", "Staff", "Business", "Accounts" } : new[] { "İşler", "Stok", "Ekip", "İşletme", "Hesap" };
        protected override float LiveRefresh => 1f;
        protected override string Info => !B.owned ? $"{Money:N0} ₺" : T($"Cüzdan {Money:N0} ₺  ·  kasa {B.cash:N0} ₺  ·  itibar {B.reputation:0}/100  ·  memnuniyet %{B.satisfaction * 100:0}  ·  peron {B.jobs.Count(j => j.stage == 2)}/{BusinessSim.Tier(B, _wash).bays}", $"Wallet {Money:N0} ₺  ·  till {B.cash:N0} ₺  ·  reputation {B.reputation:0}/100  ·  satisfaction {B.satisfaction * 100:0}%  ·  bays {B.jobs.Count(j => j.stage == 2)}/{BusinessSim.Tier(B, _wash).bays}");
        private static bool Pay(int c) => SaveManager.Instance.TrySpend(c);
        private static void Store() => SaveManager.Instance.Save();

        protected override void Fill(int tab)
        {
            if (!B.owned) { ForSale(); return; }
            switch (tab) { case 0: Jobs(); break; case 1: Stock(); break; case 2: Team(); break; case 3: Company(); break; default: Accounts(); break; }
        }

        private void ForSale()
        {
            SimSpecialRow(_wash ? OurWorldIapCatalog.SimWashTurboId : OurWorldIapCatalog.SimAutoProKitId);
            BusinessConfig c = AutomotiveCatalog.Config.business; int price = _wash ? c.washPrice : c.repairPrice;
            Paragraph(_wash ? T("Müşterilerin aracını yıka ya da ekip kur. Fiyatı, malzemeyi ve büyümeyi sen yönetirsin.", "Wash customers' cars yourself or hire a crew. You run the prices, supplies and growth.") : T("Müşteri araçlarını tamir et ya da usta tut. Fiyatı, yedek parçayı ve büyümeyi sen yönetirsin.", "Repair customers' cars yourself or hire mechanics. You run the prices, spares and growth."), 60);
            Row("BuyBusiness", price > 0 ? T("İşletmeyi satın al", "Buy the business") : T("Tamirhaneyi ücretsiz devral", "Take over the workshop for free"), T($"Günlük gider: kira {c.rentPerHour * .25f * 24f:0} ₺ ve ekip maaşı", $"Daily costs: rent {c.rentPerHour * .25f * 24f:0} ₺ plus wages"), true, Gold, new Act("BuyBusinessBtn", price > 0 ? $"{price:N0} ₺" : T("Devral", "Take over"), Gold, () =>
            {
                bool ok = BusinessSim.Buy(D, _wash, Pay); if (ok) { Store(); GameFeelAudio.PlayMilestoneFanfare(); }
                Say(ok ? T("Artık işletme senin", "The business is yours") : T($"{price:N0} ₺ gerekiyor", $"You need {price:N0} ₺"), ok);
            }));
        }

        private void Jobs()
        {
            SimSpecialRow(_wash ? OurWorldIapCatalog.SimWashTurboId : OurWorldIapCatalog.SimAutoProKitId);
            BusinessConfig c = AutomotiveCatalog.Config.business;
            Row("OpenSign", B.open ? T("Açık", "Open") : T("Kapalı", "Closed"), T($"Çalışma saati {c.openHour:0}:00-{c.closeHour:0}:00. Kapalıyken yeni müşteri gelmez.", $"Hours {c.openHour:0}:00-{c.closeHour:0}:00. No new customers while closed."), B.open, B.open ? Teal : OurWorldUiKit.AccentCoral, new Act("ToggleOpen", B.open ? T("Kapat", "Close") : T("Aç", "Open"), Blue, () => { B.open = !B.open; Store(); MarkDirty(); }));
            BusinessSite site = BusinessSite.Instance;
            if (site != null && site.Mine != null && B.jobs.Contains(site.Mine)) Row("MineNow", T("Senin işin: ", "Your job: ") + BusinessSim.ServiceName(site.Mine, _wash), site.Mine.customer, true, Gold, new Act("MineGo", T("Devam et", "Continue"), Teal, () => { site.ResumeMine(); Close(); }));
            if (B.jobs.Count == 0) Paragraph(T("Şu an müşteri yok.", "No customers right now."), 44);
            foreach (BusinessJob job in B.jobs.OrderByDescending(j => j.stage))
            {
                BusinessJob j = job; string car = AutomotiveCatalog.Vehicle(j.car).Name, service = BusinessSim.ServiceName(j, _wash);
                string missing = BusinessSim.MissingPart(B, j, _wash);
                if (j.stage == BusinessSim.InBay) { Worker w = B.staff.Find(x => x.id == j.worker); Bar("Job_" + j.uid, $"{j.customer} · {service}", j.worker == "player" ? 0f : j.progress / j.need, w != null ? w.name : T("sen", "you"), Teal); continue; }
                FaultDef f = AutomotiveCatalog.Get<FaultDef>(j.problem);
                string need = f != null ? f.Symptom : service;
                if (j.stage == BusinessSim.Waiting)
                    Row("Job_" + j.uid, $"{j.customer} · {car}", $"{need} → {service} · {T("malzeme", "materials")} {BusinessSim.MaterialCost(j.service, _wash)} ₺ · {T("sabır", "patience")} {j.patience:0.0} {T("sa", "h")}", false, Gold, new Act("Quote_" + j.uid, T("Fiyat ver ", "Quote ") + BusinessSim.Price(B, j.service, _wash) + " ₺", Gold, () => { bool ok = BusinessSim.Quote(B, _wash, j, _rnd); Store(); Say(ok ? T($"{j.customer} kabul etti", $"{j.customer} agreed") : T($"{j.customer} pahalı bulup gitti", $"{j.customer} found it too expensive"), ok); }));
                else
                    Row("Job_" + j.uid, $"{j.customer} · {service}", missing != null ? T("Stok bitti: ", "Out of stock: ") + AutomotiveCatalog.Get<PartDef>(missing).Name : $"{j.estimate} ₺ · {T("kâr", "profit")} {j.estimate - BusinessSim.MaterialCost(j.service, _wash)} ₺ · {T("sabır", "patience")} {j.patience:0.0} {T("sa", "h")}", false, missing != null ? OurWorldUiKit.AccentCoral : Teal,
                        new Act("Serve_" + j.uid, T("Kendin yap", "Do it yourself"), Teal, () => { if (site.Serve(j, _wash, out string why)) Close(); else Say(why, false); }, missing == null));
            }
        }

        private void Stock()
        {
            SupplierDef s = AutomotiveCatalog.Get<SupplierDef>(_supplier); SupplierDef[] all = AutomotiveCatalog.Config.suppliers;
            Row("Supplier", T("Tedarikçi: ", "Supplier: ") + s.Name, T($"fiyat ×{s.price:0.00} · kalite %{s.quality * 100:0} · {s.hours:0} saat", $"price ×{s.price:0.00} · quality {s.quality * 100:0}% · {s.hours:0} h"), true, null, new Act("SupplierNext", T("Değiştir", "Change"), Blue, () => { _supplier = all[(System.Array.IndexOf(all, s) + 1) % all.Length].id; MarkDirty(); }));
            foreach (PartOrder o in D.automotive.orders.Where(o => o.business && (AutomotiveCatalog.Get<PartDef>(o.part).component == "wash") == _wash)) Row("Order", $"{o.count}× {AutomotiveCatalog.Get<PartDef>(o.part).Name}", T($"{Mathf.Max(0f, o.readyHour - PartsStore.Now):0.0} saat sonra gelir", $"arrives in {Mathf.Max(0f, o.readyHour - PartsStore.Now):0.0} h"), false, Gold);
            var used = new HashSet<string>(_wash ? BusinessSim.Washes(B).SelectMany(w => w.stock) : BusinessSim.Repairs(B).SelectMany(r => r.parts));
            foreach (PartDef p in AutomotiveCatalog.Config.parts.Where(p => used.Contains(p.id)))
            {
                string id = p.id; int have = PartsStore.Count(B.stock, id), open = B.stock.Find(x => x.id == "open_" + id)?.count ?? 0;
                Row("Stock_" + id, p.Name, T($"stok {have}", $"stock {have}") + (_wash ? T($" · açık pakette {open} kullanım", $" · {open} uses in the open pack") : ""), false, have + open > 0 ? Teal : OurWorldUiKit.AccentCoral, new Act("StockBuy1_" + id, $"1 · {PartsStore.Price(id, _supplier, 1)} ₺", Gold, () => Order(id, 1)), new Act("StockBuy5_" + id, $"5 · {PartsStore.Price(id, _supplier, 5)} ₺", Blue, () => Order(id, 5)));
            }
        }

        private void Order(string id, int n)
        {
            // Supplies are paid from the till first, then from the wallet.
            bool ok = PartsStore.Order(D, id, _supplier, n, true, cost => { int till = Mathf.Clamp(B.cash, 0, cost); if (cost > till && !Pay(cost - till)) return false; B.cash -= till; BusinessSim.Today(B, Day).expenses += cost; return true; }, PartsStore.Now, out string m);
            if (ok) Store(); Say(m, ok);
        }

        private void Team()
        {
            BusinessTier t = BusinessSim.Tier(B, _wash);
            Paragraph(T($"Ekip {B.staff.Count}/{t.staff}. Çalışanlar fiyat verir, aracı perona alır ve işi bitirir.", $"Crew {B.staff.Count}/{t.staff}. Staff quote prices, take cars in and finish the work."), 44);
            foreach (Worker w in B.staff) { Worker x = w; BusinessJob j = B.jobs.Find(k => k.worker == x.id && k.stage == 2); Row("Worker_" + w.id, $"{w.name} · {new[] { "", T("çırak", "junior"), T("kalfa", "skilled"), T("usta", "master") }[w.skill]}", $"{BusinessSim.Wage(w):0} ₺/{T("saat", "h")} · {T("moral", "mood")} %{w.mood * 100:0} · {(j != null ? BusinessSim.ServiceName(j, _wash) : T("boşta", "free"))}", false, j != null ? Teal : (Color?)null, new Act("Fire_" + w.id, T("Çıkar", "Let go"), Red, () => { foreach (BusinessJob k in B.jobs) if (k.worker == x.id) { k.stage = 1; k.worker = ""; k.progress = 0f; } B.staff.Remove(x); Store(); MarkDirty(); }, j == null)); }
            Header(T("İşe al", "Hire"));
            for (int s = 1; s <= 3; s++) { int skill = s; int fee = 40 * s * s; Row("Hire_" + s, new[] { "", T("Çırak", "Junior"), T("Kalfa", "Skilled"), T("Usta", "Master") }[s], $"{AutomotiveCatalog.Config.business.wagePerHour * (.7f + .3f * s):0} ₺/{T("saat", "h")} · {T("hız", "speed")} ×{.55f + .25f * s:0.00}", false, null, new Act("HireGo_" + s, fee + " ₺", Gold, () => { if (B.staff.Count >= BusinessSim.Tier(B, _wash).staff) { Say(T("Kadro dolu, önce büyüt", "No room, expand first"), false); return; } if (!Pay(fee)) { Say(T($"{fee} ₺ gerekiyor", $"You need {fee} ₺"), false); return; } BusinessSim.Hire(B, _wash, skill, _rnd); Store(); Say(T("Ekibe katıldı", "Joined the crew")); }, B.staff.Count < t.staff)); }
        }

        private void Company()
        {
            Stepper("PriceFactor", T("Fiyat seviyesi", "Price level"), T($"Bir müşterinin kabul etme ihtimali %{BusinessSim.AcceptChance(B) * 100:0}", $"Chance that a customer agrees: {BusinessSim.AcceptChance(B) * 100:0}%"), $"×{B.priceFactor:0.00}", v => { B.priceFactor = Mathf.Clamp(Mathf.Round((B.priceFactor + v * .05f) * 100f) / 100f, .6f, 1.8f); Store(); MarkDirty(); });
            BusinessTier next = BusinessSim.NextTier(B, _wash);
            if (next == null) Row("Upgrade", BusinessSim.Tier(B, _wash).Name, T("En büyük hali", "Fully expanded"), true, Teal);
            else Row("Upgrade", T("Büyüt: ", "Expand: ") + next.Name, T($"{next.bays} peron · {next.staff} çalışan · ekipman {next.equipment} · itibar {next.reputation:0} gerekli", $"{next.bays} bays · {next.staff} staff · equipment {next.equipment} · needs reputation {next.reputation:0}"), false, Gold, new Act("UpgradeGo", $"{next.cost:N0} ₺", Gold, () => { bool ok = BusinessSim.Upgrade(B, _wash, Pay); if (ok) { Store(); GameFeelAudio.PlayMilestoneFanfare(); } Say(ok ? T("İşletme büyüdü", "Business expanded") : T($"{next.cost:N0} ₺ ve {next.reputation:0} itibar gerekiyor", $"Needs {next.cost:N0} ₺ and reputation {next.reputation:0}"), ok); }));
            Header(T("Hizmetler: malzeme · işçilik · fiyat · kâr", "Services: materials · labour · price · profit"));
            IEnumerable<string> services = _wash ? AutomotiveCatalog.Config.business.washServices.Select(w => w.id) : AutomotiveCatalog.Config.repairs.Select(r => r.id);
            foreach (string id in services)
            {
                bool open = _wash ? BusinessSim.Washes(B).Any(w => w.id == id) : BusinessSim.Repairs(B).Any(r => r.id == id);
                int material = BusinessSim.MaterialCost(id, _wash), labour = Mathf.CeilToInt(BusinessSim.WorkHours(id, _wash) * AutomotiveCatalog.Config.business.wagePerHour * 1.3f), price = BusinessSim.Price(B, id, _wash);
                Row("Service_" + id, _wash ? AutomotiveCatalog.Get<WashServiceDef>(id).Name : AutomotiveCatalog.Get<RepairDef>(id).Name, open ? $"{material} · {labour} · {price} · {price - material - labour:+0;-0} ₺" : T("Bu hizmet için işletmeyi büyüt", "Expand to offer this"), open, open ? Teal : (Color?)null);
            }
        }

        private void Accounts()
        {
            Row("Till", T($"Kasa {B.cash:N0} ₺", $"Till {B.cash:N0} ₺"), B.cash >= 0 ? T("Kazancı cüzdana al", "Move the earnings to your wallet") : T("Kasa ekside: borcu kapat", "The till is negative: settle the debt"), true, B.cash >= 0 ? Teal : OurWorldUiKit.AccentCoral,
                new Act("Collect", B.cash >= 0 ? T("Kasayı al", "Collect") : T("Öde", "Pay"), Gold, () => { int c = B.cash; if (c < 0 && !Pay(-c)) { Say(T($"{-c} ₺ gerekiyor", $"You need {-c} ₺"), false); return; } if (c > 0) SaveManager.Instance.AddMoney(c); B.cash = 0; Store(); GameFeelAudio.PlayCoinChime(); Say(c > 0 ? T($"+{c} ₺ cüzdanda", $"+{c} ₺ in your wallet") : T("Borç kapandı", "Debt settled")); }, B.cash != 0));
            if (B.ledger.Count > 1) Graph("AccountsGraph", T("<color=#33D6BE>gelir</color>   <color=#FF7A66>gider</color> · son günler, sağda bugün", "<color=#33D6BE>revenue</color>   <color=#FF7A66>expenses</color> · recent days, today on the right"), Mathf.Max(50f, B.ledger.Max(x => Mathf.Max(x.revenue, x.expenses))) * 1.1f,
                (new Color(1f, .48f, .4f), x => B.ledger[Mathf.RoundToInt((1f - x) * (B.ledger.Count - 1))].expenses), (new Color(.2f, .84f, .75f), x => B.ledger[Mathf.RoundToInt((1f - x) * (B.ledger.Count - 1))].revenue));
            foreach (BusinessDay x in B.ledger) Row("Day", T($"{x.day}. gün · kâr {x.revenue - x.expenses:+0;-0;0} ₺", $"Day {x.day} · profit {x.revenue - x.expenses:+0;-0;0} ₺"), T($"gelir {x.revenue} · gider {x.expenses} · {x.served} müşteri, {x.lost} kaçan", $"revenue {x.revenue} · expenses {x.expenses} · {x.served} served, {x.lost} lost"), false, x.revenue >= x.expenses ? Teal : OurWorldUiKit.AccentCoral);
        }
    }
}
