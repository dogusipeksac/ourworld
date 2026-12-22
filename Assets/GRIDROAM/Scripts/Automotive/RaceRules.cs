using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;

namespace OurWorld.Automotive
{
    /// <summary>Entry checks for each event and a log of the exact car used in it.</summary>
    public static class RaceRules
    {
        public static bool Allowed(string eventId, out string why)
        {
            why = "";
            SaveData d = VehicleGarage.Live;
            RaceRuleDef e = AutomotiveCatalog.Get<RaceRuleDef>(eventId);
            if (d == null || e == null) return true;
            VehicleRecord r = VehicleGarage.RecordFor(d);
            return Allowed(e, VehicleGarage.Sheet(d, r, false).Rating, r, out why);
        }

        public static bool Allowed(RaceRuleDef e, int rating, VehicleRecord r, out string why)
        {
            bool en = LocalizationService.IsEnglish;
            string drive = string.IsNullOrEmpty(r.setup.drive) ? AutomotiveCatalog.Vehicle(r.id).drive : r.setup.drive;
            why = rating > e.maxRating ? (en ? $"{e.nameEn}: class limit {e.maxRating}, your car is rated {rating}. Use a milder setup or a higher league." : $"{e.nameTr}: sınıf sınırı {e.maxRating}, aracının puanı {rating}. Üst lige gir ya da daha sakin bir araç kullan.")
                : rating < e.minRating ? (en ? $"{e.nameEn}: needs a rating of {e.minRating}, your car has {rating}." : $"{e.nameTr}: en az {e.minRating} puan gerekir, aracının puanı {rating}.")
                : !string.IsNullOrEmpty(e.drive) && drive != e.drive ? (en ? $"{e.nameEn}: only {e.drive} cars. Convert the drive in the tuning garage." : $"{e.nameTr}: yalnız {AutomotiveCatalog.Get<DriveDef>(e.drive).nameTr}. Çekişi modifiye garajında değiştirebilirsin.")
                : !string.IsNullOrEmpty(e.tyre) && r.setup.tyre != e.tyre ? (en ? $"{e.nameEn}: needs {AutomotiveCatalog.Tyre(e.tyre).nameEn}." : $"{e.nameTr}: {AutomotiveCatalog.Tyre(e.tyre).nameTr} gerekir.") : PartLimit(e, r, en);
            return why == "";
        }

        /// <summary>Upgrade restrictions: a banned part, or a part above the highest level the event allows.</summary>
        private static string PartLimit(RaceRuleDef e, VehicleRecord r, bool en)
        {
            foreach (UpgradeSlot s in AutomotiveCatalog.Config.slots)
            {
                int level = r.LevelOf(s.id);
                if (level > 0 && s.id == e.banned) return en ? $"{e.nameEn}: {s.nameEn} is not allowed." : $"{e.nameTr}: {s.nameTr} yasak.";
                if (level > e.maxLevel) return en ? $"{e.nameEn}: parts up to {AutomotiveCatalog.LevelName(e.maxLevel)} only, your {s.nameEn} is {AutomotiveCatalog.LevelName(level)}." : $"{e.nameTr}: en çok {AutomotiveCatalog.LevelName(e.maxLevel)} parça takılabilir, {s.nameTr} {AutomotiveCatalog.LevelName(level)}.";
            }
            return "";
        }

        /// <summary>For race menus: checks and tells the player why the car may not start.</summary>
        public static bool Check(string eventId)
        {
            if (Allowed(eventId, out string why)) return true;
            PlayerModeController.Instance?.RaiseStatusMessage(why);
            return false;
        }

        public static void Record(string eventId, int position, int prize)
        {
            SaveData d = VehicleGarage.Live;
            if (d == null) return;
            VehicleRecord r = VehicleGarage.RecordFor(d);
            PerformanceSheet s = VehicleGarage.Sheet(d, r, false);
            var e = new RaceLogEntry { eventId = eventId, vehicleId = r.id, setupName = r.setup.name, classTier = s.Tier, day = d.gameDayCount, position = position, rating = s.Rating, horsepower = s.Horsepower, prize = prize, setup = r.setup.Clone() };
            foreach (SlotLevel u in r.upgrades) if (u.level > 0) e.upgrades.Add(new SlotLevel { id = u.id, level = u.level, wear = u.wear });
            d.automotive.raceLog.Insert(0, e);
            if (d.automotive.raceLog.Count > 30) d.automotive.raceLog.RemoveRange(30, d.automotive.raceLog.Count - 30);
            r.races++; if (position == 1) r.wins++;
        }
    }
}
