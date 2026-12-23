#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>-botMode uithumbs: photographs the places shown on the menu and hub cards to Logs/UiThumbs (scripts/blender/ui_icons/thumbs.py makes the card pictures).</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_uithumbs()
        {
            yield return FishBoot();
            _context = "ui thumbs";
            string dir = Path.GetFullPath("Logs/UiThumbs");
            Directory.CreateDirectory(dir);
            string only = Arg("-uiOnly", "");
            var list = new List<(string name, StoreShot shot)>();
            foreach (var (field, prefix) in new[] { ("Districts", "district"), ("QuickSports", "sport"), ("SimulationOptions", "sim") })
            {
                var all = (Array)typeof(MainMenuController).GetField(field, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                for (int i = 0; i < all.Length; i++)
                {
                    object o = all.GetValue(i);
                    Vector3 G(string f) => (Vector3)o.GetType().GetField(f).GetValue(o);
                    list.Add(($"{prefix}_{i}", Vista(prefix, G("PreviewLookAt"), G("PreviewCamPos"), G("PreviewLookAt"), 50f, 10.5f)));
                }
            }
            list.Add(("night_race", Vista("n", V(-20, .2f, .2f), V(-27.5f, 1.9f, -2.6f), V(-12f, 1f, .8f), 52f, 21.3f, true)));
            list.Add(("dolmus", Vista("n", V(4, .2f, 8), V(-6, 2.6f, -2.5f), V(10, 1.6f, 5f), 52f, 10.5f)));
            list.Add(("metro", Vista("n", V(-6, .2f, 248), V(-15, 3.4f, 238), V(-5, 1.6f, 252), 52f, 10.5f)));
            list.Add(("market", Vista("n", V(6.5f, .2f, 4.5f), V(-2, 2.2f, -2f), V(9f, 1.9f, 7f), 48f, 10.5f)));
            list.Add(("castle", Vista("n", V(236, .2f, -138), V(222, 9.8f, -145), V(250, 5.5f, -122), 52f, 10.5f)));
            list.Add(("mall_front", Vista("n", V(-116, .2f, -58), V(-134, 6.5f, -74), V(-114, 8f, -40), 56f, 10.5f)));
            list.Add(("workshop", Vista("n", V(121, .2f, 20), V(130, 3.4f, 13), V(119, 1.8f, 29), 52f, 10.5f)));
            list.Add(("street", Vista("n", V(6, .2f, 4), V(-8, 2.2f, -3.2f), V(8, 1.8f, 3.4f), 56f, 17.4f)));
            list.Add(("night_town", Vista("n", V(0, .2f, 130), V(-14, 3.4f, 110), V(-5, 5f, 136), 58f, 21.2f)));
            for (int i = 0; i < PlayerBusinessEmpireManager.Catalog.Length; i++) AddAt("business_" + i, PlayerBusinessEmpireManager.Catalog[i]);
            for (int i = 0; i < RealEstatePortfolioManager.Catalog.Length; i++) AddAt("home_" + i, RealEstatePortfolioManager.Catalog[i]);
            for (int i = 0; i < ParkourAndPhotoQuestManager.ParkourCourses.Length; i++) AddAt("parkour_" + i, ParkourAndPhotoQuestManager.ParkourCourses[i]);

            void AddAt(string name, object o)
            {
                foreach (FieldInfo f in o.GetType().GetFields())
                {
                    if (f.FieldType != typeof(Vector3)) continue;
                    var p = (Vector3)f.GetValue(o);
                    Note($"{name} {f.Name} {p}");
                    list.Add(($"{name}_a", Vista("a", p, p + V(-9f, 4.5f, -9f), p + V(1.5f, 1.8f, 2f), 54f, 10.5f)));
                    list.Add(($"{name}_b", Vista("b", p, p + V(9f, 4.5f, 9f), p + V(-1.5f, 1.8f, -2f), 54f, 10.5f)));
                    break;
                }
            }

            foreach (var (name, shot) in list)
            {
                if (only.Length > 0 && !name.StartsWith(only)) continue;
                DayNightCycle.Instance?.SetTimeOfDay(shot.Hour);
                Mode.FootController.TeleportTo(new Vector3(shot.Stand.x, Mathf.Max(.25f, shot.Stand.y > 4f ? .25f : shot.Stand.y), shot.Stand.z), Quaternion.identity);
                yield return 1.2f;
                yield return StorePicture(Path.Combine(dir, name + ".png"), false, shot);
            }
        }
    }
}
#endif
