using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Parts on the shelf and orders on the road. Quality of the supplier decides how well a repair holds.</summary>
    public static class PartsStore
    {
        public static float Now => EconomyInvestmentLedger.CurrentHour + (DayNightCycle.Instance != null ? Mathf.Repeat(DayNightCycle.Instance.CurrentHour, 1f) : 0f);

        public static int Count(List<PartStack> shelf, string part) { foreach (PartStack s in shelf) if (s.id == part) return s.count; return 0; }

        public static void Add(List<PartStack> shelf, string part, int count, float quality)
        {
            PartStack s = shelf.Find(x => x.id == part);
            if (s == null) { shelf.Add(new PartStack { id = part, count = count, quality = quality }); return; }
            s.quality = (s.quality * s.count + quality * count) / Mathf.Max(1, s.count + count);
            s.count += count;
        }

        public static bool Take(List<PartStack> shelf, string part, out float quality)
        {
            quality = 1f;
            PartStack s = shelf.Find(x => x.id == part);
            if (s == null || s.count <= 0) return false;
            quality = s.quality;
            if (--s.count == 0) shelf.Remove(s);
            return true;
        }

        public static int UsesPerPack(string part) => part == "wax" ? 5 : part == "shampoo" || part == "foam" ? 10 : 1;

        /// <summary>One wash worth of a cleaning product; opens a new pack when the last one is empty.</summary>
        public static bool TakeUse(SaveData d, string part)
        {
            PartStack open = d.automotive.opened.Find(x => x.id == part);
            if (open == null) d.automotive.opened.Add(open = new PartStack { id = part, count = 0 });
            if (open.count <= 0) { if (!Take(d.automotive.parts, part, out _)) return false; open.count = UsesPerPack(part); }
            open.count--;
            return true;
        }

        public static int UsesLeft(SaveData d, string part) => (d.automotive.opened.Find(x => x.id == part)?.count ?? 0) + Count(d.automotive.parts, part) * UsesPerPack(part);

        public static int Price(string part, string supplier, int count) => Mathf.CeilToInt(AutomotiveCatalog.Get<PartDef>(part).price * AutomotiveCatalog.Get<SupplierDef>(supplier).price * count * (count >= 5 ? .92f : 1f));

        public static bool Order(SaveData d, string part, string supplier, int count, bool business, Func<int, bool> pay, float now, out string message)
        {
            bool en = LocalizationService.IsEnglish;
            PartDef p = AutomotiveCatalog.Get<PartDef>(part); SupplierDef s = AutomotiveCatalog.Get<SupplierDef>(supplier);
            if (p == null || s == null || count <= 0) { message = en ? "Unknown part" : "Bilinmeyen parça"; return false; }
            int cost = Price(part, supplier, count);
            if (!pay(cost)) { message = en ? $"You need {cost} ₺" : $"{cost} ₺ gerekiyor"; return false; }
            d.automotive.orders.Add(new PartOrder { part = part, supplier = supplier, count = count, quality = s.quality, readyHour = now + s.hours, business = business });
            message = en ? $"{count}× {p.nameEn} ordered, here in {s.hours:0} h" : $"{count}× {p.nameTr} sipariş edildi, {s.hours:0} saatte gelir";
            return true;
        }

        /// <summary>Moves arrived orders to the shelf; returns how many arrived.</summary>
        public static int Deliver(SaveData d, float now)
        {
            int n = 0;
            for (int i = d.automotive.orders.Count - 1; i >= 0; i--)
            {
                PartOrder o = d.automotive.orders[i];
                if (o.readyHour > now) continue;
                List<PartStack> shelf = !o.business ? d.automotive.parts : AutomotiveCatalog.Get<PartDef>(o.part)?.component == "wash" ? d.automotive.wash.stock : d.automotive.workshop.stock;
                Add(shelf, o.part, o.count, o.quality);
                d.automotive.orders.RemoveAt(i); n++;
            }
            return n;
        }
    }
}
