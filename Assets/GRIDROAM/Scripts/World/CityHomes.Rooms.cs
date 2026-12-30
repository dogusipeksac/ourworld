using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>The rooms behind the city doors: walls with openings where the house has its windows, furniture from the kit, people and goods.</summary>
    public sealed partial class CityHomes
    {
        private const float FloorTop = .16f;
        private const int Wall = 0, Floor = 1, Tiles = 2, Ceiling = 3, Trim = 4, Wood = 5;

        private sealed class Goods
        {
            public string Tr, En, HelloTr, HelloEn;
            public string[] Furniture;
            /// <summary>Tables with chairs instead of shelves.</summary>
            public bool Tables;
            public (string tr, string en, int price, ShopItemEffect effect, float param, ConsumeAnimKind how, ShopPropVisual look, int colour)[] Items;
        }

        private static (string, string, int, ShopItemEffect, float, ConsumeAnimKind, ShopPropVisual, int) Eat(string tr, string en, int price, float energy, ShopPropVisual look, ConsumeAnimKind how = ConsumeAnimKind.EatFood)
            => (tr, en, price, ShopItemEffect.Energy, energy, how, look, 0);
        private static (string, string, int, ShopItemEffect, float, ConsumeAnimKind, ShopPropVisual, int) Keep(string tr, string en, int price, ShopItemEffect effect, float param, ShopPropVisual look, int colour = 0)
            => (tr, en, price, effect, param, ConsumeAnimKind.None, look, colour);

        private static readonly Dictionary<string, Goods> Stock = new Dictionary<string, Goods>
        {
            { "KURUYEMIS", new Goods { Tr = "Kuruyemişçi", En = "Nut shop", HelloTr = "Hoş geldin! Çekirdek taze kavruldu, bir avuç al.", HelloEn = "Welcome! The seeds are freshly roasted, have a handful.", Furniture = Grocer,
                Items = new[] { Eat("Karışık Kuruyemiş", "Mixed Nuts", 28, 34f, ShopPropVisual.CheeseOlives), Eat("Kuru Kayısı", "Dried Apricots", 22, 26f, ShopPropVisual.FreshFruit), Eat("Soğuk Su", "Cold Water", 6, 18f, ShopPropVisual.WaterBottle, ConsumeAnimKind.DrinkWater) } } },
            { "MARKET", new Goods { Tr = "Market", En = "Market", HelloTr = "Hoş geldiniz, aradığınızı bulamazsanız sorun.", HelloEn = "Welcome, just ask if you can't find something.", Furniture = Grocer,
                Items = new[] { Eat("Soğuk Su", "Cold Water", 6, 18f, ShopPropVisual.WaterBottle, ConsumeAnimKind.DrinkWater), Eat("Enerji İçeceği", "Energy Drink", 55, 100f, ShopPropVisual.EnergyDrink, ConsumeAnimKind.DrinkWater), Eat("Taze Ekmek", "Fresh Bread", 10, 24f, ShopPropVisual.BreadLoaf) } } },
            { "BAKKAL", new Goods { Tr = "Bakkal", En = "Corner shop", HelloTr = "Buyur komşum, veresiye defteri kapandı ama çay var.", HelloEn = "Come in, neighbour. No more credit, but there is tea.", Furniture = Grocer,
                Items = new[] { Eat("Taze Ekmek", "Fresh Bread", 10, 24f, ShopPropVisual.BreadLoaf), Eat("Yayık Ayran", "Ayran", 14, 26f, ShopPropVisual.AyranCup, ConsumeAnimKind.DrinkWater), Eat("Peynir & Zeytin", "Cheese & Olives", 24, 36f, ShopPropVisual.CheeseOlives) } } },
            { "MANAV", new Goods { Tr = "Manav", En = "Greengrocer", HelloTr = "Seçmece bunlar, seçmece! Bahçeden bu sabah geldi.", HelloEn = "Pick your own! It all came from the garden this morning.", Furniture = Grocer,
                Items = new[] { Eat("Mevsim Meyvesi", "Fruit of the Season", 16, 30f, ShopPropVisual.FreshFruit), Eat("Kahvaltılık Zeytin", "Breakfast Olives", 20, 30f, ShopPropVisual.CheeseOlives), Eat("Soğuk Su", "Cold Water", 6, 18f, ShopPropVisual.WaterBottle, ConsumeAnimKind.DrinkWater) } } },
            { "FIRIN", new Goods { Tr = "Fırın", En = "Bakery", HelloTr = "Ekmek yeni çıktı, elin yanmasın!", HelloEn = "The bread is just out of the oven, mind your fingers!", Furniture = Baker,
                Items = new[] { Eat("Sıcak Ekmek", "Hot Bread", 10, 26f, ShopPropVisual.BreadLoaf), Eat("Sıcak Simit", "Hot Simit", 12, 22f, ShopPropVisual.Simit), Eat("Yayık Ayran", "Ayran", 14, 26f, ShopPropVisual.AyranCup, ConsumeAnimKind.DrinkWater) } } },
            { "PASTANE", new Goods { Tr = "Pastane", En = "Patisserie", HelloTr = "Hoş geldiniz! Dondurmamız ev yapımı.", HelloEn = "Welcome! Our ice cream is home made.", Furniture = Baker, Tables = true,
                Items = new[] { Eat("Külah Dondurma", "Ice Cream Cone", 25, 30f, ShopPropVisual.IceCreamCone, ConsumeAnimKind.EatIceCream), Eat("İnce Belli Çay", "Tea", 10, 20f, ShopPropVisual.TurkishTea, ConsumeAnimKind.DrinkHotCup), Eat("Sıcak Simit", "Hot Simit", 12, 22f, ShopPropVisual.Simit) } } },
            { "KAFE", new Goods { Tr = "Kafe", En = "Café", HelloTr = "Hoş geldin, cam kenarı boş. Çay mı, kahve mi?", HelloEn = "Welcome, the window seat is free. Tea or coffee?", Furniture = new[] { "Mall_Espresso" }, Tables = true,
                Items = new[] { Eat("İnce Belli Çay", "Tea", 10, 20f, ShopPropVisual.TurkishTea, ConsumeAnimKind.DrinkHotCup), Eat("Türk Kahvesi", "Turkish Coffee", 20, 35f, ShopPropVisual.TurkishCoffee, ConsumeAnimKind.DrinkHotCup), Eat("Kaşarlı Tost", "Cheese Toast", 25, 40f, ShopPropVisual.ToastSandwich) } } },
            { "LOKANTA", new Goods { Tr = "Lokanta", En = "Diner", HelloTr = "Buyurun! Bugün kuru fasulye var, pilavı bol koyarım.", HelloEn = "Come in! White beans today, with plenty of rice.", Furniture = new[] { "Interior_DrinkFridge" }, Tables = true,
                Items = new[] { Eat("Sıcak Yemek", "Hot Meal", 40, 65f, ShopPropVisual.MealTray), Eat("Kaşarlı Tost", "Cheese Toast", 25, 40f, ShopPropVisual.ToastSandwich), Eat("Yayık Ayran", "Ayran", 14, 26f, ShopPropVisual.AyranCup, ConsumeAnimKind.DrinkWater) } } },
            { "KASAP", new Goods { Tr = "Kasap", En = "Butcher", HelloTr = "Hoş geldin. Köfteyi hazır ettim, tavada iki dakika.", HelloEn = "Welcome. The meatballs are ready, two minutes in the pan.", Furniture = new[] { "Interior_DrinkFridge", "Interior_MarketShelf" },
                Items = new[] { Eat("Köfte Ekmek", "Meatball Sandwich", 38, 60f, ShopPropVisual.ToastSandwich), Eat("Kavurma Tabağı", "Roast Meat Plate", 52, 80f, ShopPropVisual.MealTray), Eat("Yayık Ayran", "Ayran", 14, 26f, ShopPropVisual.AyranCup, ConsumeAnimKind.DrinkWater) } } },
            { "BERBER", new Goods { Tr = "Berber", En = "Barber", HelloTr = "Sıhhatler olsun! Otur hele, sıra sende.", HelloEn = "Good to see you! Sit down, you are next.", Furniture = new[] { "Mall_Mirror", "Mall_Mirror", "Mall_WallShelf" }, Tables = true,
                Items = new[] { Keep("Limon Kolonyası", "Lemon Cologne", 20, ShopItemEffect.ReputationPrestige, 12f, ShopPropVisual.PerfumeBottle), Keep("Saç Bakım Seti", "Hair Care Kit", 38, ShopItemEffect.ReputationPrestige, 20f, ShopPropVisual.PerfumeBottle), Eat("İnce Belli Çay", "Tea", 10, 20f, ShopPropVisual.TurkishTea, ConsumeAnimKind.DrinkHotCup) } } },
            { "TERZI", new Goods { Tr = "Terzi", En = "Tailor", HelloTr = "Hoş geldin. Ceketi üstüne göre daraltırım.", HelloEn = "Welcome. I'll take the jacket in to fit you.", Furniture = Clothes,
                Items = new[] { Keep("Bordo Deri Ceket", "Burgundy Leather Jacket", 220, ShopItemEffect.JacketColor, 1f, ShopPropVisual.JacketFolded, 1), Keep("Zeytin Parka", "Olive Parka", 220, ShopItemEffect.JacketColor, 2f, ShopPropVisual.JacketFolded, 2), Keep("Antrasit Mont", "Anthracite Coat", 220, ShopItemEffect.JacketColor, 3f, ShopPropVisual.JacketFolded, 3) } } },
            { "TUHAFIYE", new Goods { Tr = "Tuhafiye", En = "Haberdashery", HelloTr = "Hoş geldiniz, düğmeden şapkaya her şey var.", HelloEn = "Welcome, we have everything from buttons to caps.", Furniture = Clothes,
                Items = new[] { Keep("Sokak Şapkası", "Street Cap", 45, ShopItemEffect.StreetCap, 0f, ShopPropVisual.StreetCap), Keep("Lacivert Ceket", "Navy Jacket", 120, ShopItemEffect.JacketColor, 0f, ShopPropVisual.JacketFolded), Keep("Koşu Ayakkabısı", "Running Shoes", 180, ShopItemEffect.RunningShoes, 0f, ShopPropVisual.RunningShoes) } } },
            { "OPTIK", new Goods { Tr = "Optik", En = "Optician", HelloTr = "Hoş geldiniz, camları hemen silelim mi?", HelloEn = "Welcome, shall we clean your lenses?", Furniture = new[] { "Mall_WallShelf", "Mall_Mirror", "Interior_StudyDesk" },
                Items = new[] { Keep("Polarize Güneş Gözlüğü", "Polarized Sunglasses", 60, ShopItemEffect.Sunglasses, 0f, ShopPropVisual.Sunglasses), Keep("Klasik Çelik Saat", "Classic Steel Watch", 95, ShopItemEffect.ReputationPrestige, 0f, ShopPropVisual.Wristwatch) } } },
            { "KUYUMCU", new Goods { Tr = "Kuyumcu", En = "Jeweller", HelloTr = "Hoş geldiniz, hayırlı bir iş için mi bakıyorsunuz?", HelloEn = "Welcome, is it for a special day?", Furniture = new[] { "Mall_WallShelf", "Mall_Mirror" },
                Items = new[] { Keep("Klasik Çelik Saat", "Classic Steel Watch", 95, ShopItemEffect.ReputationPrestige, 0f, ShopPropVisual.Wristwatch), Keep("Hediye Seti", "Gift Set", 75, ShopItemEffect.ReputationPrestige, 25f, ShopPropVisual.PerfumeBottle) } } },
            { "NALBUR", new Goods { Tr = "Nalbur", En = "Hardware shop", HelloTr = "Buyur usta, vida mı lazım boya mı?", HelloEn = "What do you need, screws or paint?", Furniture = new[] { "Service_Shelf", "Service_ToolChest", "Service_Shelf" },
                Items = new[] { Keep("Acil Yakıt Bidonu", "Emergency Fuel Can", 60, ShopItemEffect.FuelCan, 0f, ShopPropVisual.FuelCan), Keep("Turbo Motor Kiti", "Turbo Kit", 350, ShopItemEffect.TurboKit, 0f, ShopPropVisual.TurboKit) } } },
            { "ECZANE", new Goods { Tr = "Eczane", En = "Pharmacy", HelloTr = "Geçmiş olsun, reçeteniz var mı?", HelloEn = "Get well soon. Do you have a prescription?", Furniture = Grocer,
                Items = new[] { Eat("Vitamin", "Vitamins", 35, 45f, ShopPropVisual.MedicineBox, ConsumeAnimKind.DrinkWater), Keep("Limon Kolonyası", "Lemon Cologne", 20, ShopItemEffect.ReputationPrestige, 12f, ShopPropVisual.PerfumeBottle), Eat("Soğuk Su", "Cold Water", 6, 18f, ShopPropVisual.WaterBottle, ConsumeAnimKind.DrinkWater) } } },
            { "KITAPEVI", new Goods { Tr = "Kitapevi", En = "Bookshop", HelloTr = "Hoş geldiniz, köşede okuyabilirsiniz.", HelloEn = "Welcome, feel free to read in the corner.", Furniture = Books,
                Items = new[] { Keep("Ada Hikâyeleri", "Island Stories", 32, ShopItemEffect.ReputationPrestige, 10f, ShopPropVisual.BookStack), Eat("İnce Belli Çay", "Tea", 10, 20f, ShopPropVisual.TurkishTea, ConsumeAnimKind.DrinkHotCup) } } },
            { "EMLAK", new Goods { Tr = "Emlakçı", En = "Estate agent", HelloTr = "Hoş geldiniz! Deniz gören iki odalı var, kaçırmayın.", HelloEn = "Welcome! I have two rooms with a sea view, don't miss it.", Furniture = Books,
                Items = new[] { Eat("İkram Çayı", "Tea", 2, 20f, ShopPropVisual.TurkishTea, ConsumeAnimKind.DrinkHotCup), Eat("Türk Kahvesi", "Turkish Coffee", 20, 35f, ShopPropVisual.TurkishCoffee, ConsumeAnimKind.DrinkHotCup) } } }
        };

        private static string[] Grocer => new[] { "Interior_MarketShelf", "Interior_DrinkFridge", "Interior_MarketShelf", "Interior_MarketShelf", "Interior_MarketShelf" };
        private static string[] Baker => new[] { "Interior_MarketShelf", "Interior_DrinkFridge" };
        private static string[] Clothes => new[] { "Mall_Rack", "Mall_Mirror", "Mall_Mannequin", "Mall_WallShelf", "Mall_Mannequin" };
        private static string[] Books => new[] { "Mall_Bookcase", "Interior_StudyDesk", "Mall_Bookcase" };

        private static readonly Color32[] WallPaints = { new Color32(236, 229, 214, 255), new Color32(214, 223, 220, 255), new Color32(232, 214, 196, 255), new Color32(222, 224, 208, 255), new Color32(226, 219, 230, 255), new Color32(240, 236, 228, 255) };
        private readonly List<Object> _owned = new List<Object>();
        private Material[] _mats;

        private Material Lit(string name, Color c, float smooth, string texture, float metres)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CityHome_" + name };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
            Texture2D t = texture != null ? Resources.Load<Texture2D>("OurWorldTheme/Textures/" + texture) : null;
            if (t != null) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", Vector2.one / metres); }
            _owned.Add(m);
            return m;
        }

        private void Materials(int hash)
        {
            _mats ??= new[]
            {
                Lit("Wall", Color.white, .08f, null, 1f), Lit("Oak", new Color(1f, .93f, .84f), .3f, "ph_woodplanks_albedo", 2.2f), Lit("Tiles", new Color(.86f, .85f, .82f), .45f, "hamidiye_concrete_slab_albedo", 1.2f),
                Lit("Ceiling", new Color(.95f, .94f, .91f), .05f, null, 1f), Lit("Trim", new Color(.93f, .92f, .88f), .3f, null, 1f), Lit("Door", new Color(.42f, .27f, .17f), .35f, "wood_oak_albedo", 1.1f)
            };
            _mats[Wall].SetColor("_BaseColor", WallPaints[hash / 3 % WallPaints.Length]);
        }

        /// <summary>Boxes of one material in one mesh, textured in metres.</summary>
        private sealed class Boxes
        {
            private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _t = new List<int>();

            public void Add(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                if (x1 - x0 < .005f || y1 - y0 < .005f || z1 - z0 < .005f) return;
                Vector3 lo = new Vector3(x0, y0, z0), hi = new Vector3(x1, y1, z1);
                for (int axis = 0; axis < 3; axis++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int u = (axis + 1) % 3, w = (axis + 2) % 3, at = _v.Count;
                        Vector3 n = Vector3.zero; n[axis] = side;
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 p = lo; p[axis] = side > 0 ? hi[axis] : lo[axis];
                            p[u] = k == 1 || k == 2 ? hi[u] : lo[u]; p[w] = k >= 2 ? hi[w] : lo[w];
                            _v.Add(p); _n.Add(n); _uv.Add(axis == 0 ? new Vector2(p.z, p.y) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
                        }
                        if (side > 0) _t.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 }); else _t.AddRange(new[] { at, at + 2, at + 1, at, at + 3, at + 2 });
                    }
            }

            public Mesh Make()
            {
                var m = new Mesh { name = "CityHomeRooms" };
                m.SetVertices(_v); m.SetNormals(_n); m.SetUVs(0, _uv); m.SetTriangles(_t, 0); m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }

            public bool Any => _t.Count > 0;
        }

        /// <summary>Frees the meshes with the rooms they belong to.</summary>
        private sealed class RoomMeshes : MonoBehaviour
        {
            public readonly List<Mesh> Made = new List<Mesh>();
            private void OnDestroy() { foreach (Mesh m in Made) Destroy(m); }
        }

        private GameObject BuildRooms(Unit u)
        {
            Materials(u.Hash);
            var root = new GameObject("CityHome_Rooms");
            Transform t = root.transform;
            t.SetParent(transform, false);
            t.SetPositionAndRotation(u.Origin, Quaternion.Euler(0f, u.Yaw, 0f));
            var b = new Boxes[6];
            for (int i = 0; i < b.Length; i++) b[i] = new Boxes();

            bool shop = u.Trade != null;
            float x0 = u.X0 + .22f, x1 = u.X1 - .22f, z1 = u.Depth * .5f - .46f, z0 = -u.Depth * .5f + .24f, y0 = FloorTop, y1 = FloorTop + u.High - .15f;
            b[shop ? Tiles : Floor].Add(u.X0 + .04f, u.X1 - .04f, y0 - .1f, y0, -u.Depth * .5f + .04f, u.Depth * .5f - .06f);
            b[Ceiling].Add(u.X0 + .04f, u.X1 - .04f, y1, y1 + .08f, -u.Depth * .5f + .04f, u.Depth * .5f - .06f);
            b[Wall].Add(x0 - .12f, x0, y0, y1, z0 - .12f, z1 + .12f);
            b[Wall].Add(x1, x1 + .12f, y0, y1, z0 - .12f, z1 + .12f);
            OpenWall(b, x0, x1, y0, y1, z1, z1 + .12f, u.Panes, u.Depth * .5f - u.PaneDepth);
            Vector4[] back = !shop && u.BackWindow > 0f ? new[] { new Vector4(u.BackWindow - .62f, u.BackWindow + .62f, 1.2f, Mathf.Min(2.35f, y1 - .15f)) } : System.Array.Empty<Vector4>();
            OpenWall(b, x0, x1, y0, y1, z0 - .12f, z0, back, -u.Depth * .5f + .14f);

            // Solid round about, windows included: nobody falls out and nobody walks in
            WorldKit.Solid("HomeFloor", t, new Vector3((x0 + x1) * .5f, y0 - .5f, 0f), new Vector3(u.X1 - u.X0, 1f, u.Depth));
            WorldKit.Solid("HomeCeiling", t, new Vector3((x0 + x1) * .5f, y1 + .15f, 0f), new Vector3(u.X1 - u.X0, .3f, u.Depth));
            float mid = (y0 + y1) * .5f, high = y1 - y0;
            WorldKit.Solid("HomeWall", t, new Vector3((u.X0 + x0) * .5f, mid, 0f), new Vector3(x0 - u.X0, high, u.Depth));
            WorldKit.Solid("HomeWall", t, new Vector3((u.X1 + x1) * .5f, mid, 0f), new Vector3(u.X1 - x1, high, u.Depth));
            WorldKit.Solid("HomeWall", t, new Vector3((x0 + x1) * .5f, mid, (z1 + u.Depth * .5f) * .5f), new Vector3(x1 - x0, high, u.Depth * .5f - z1));
            WorldKit.Solid("HomeWall", t, new Vector3((x0 + x1) * .5f, mid, (z0 - u.Depth * .5f) * .5f), new Vector3(x1 - x0, high, z0 + u.Depth * .5f));

            // The street door from inside
            if (!shop)
            {
                b[Trim].Add(u.DoorX - .92f, u.DoorX - .78f, y0, y0 + 2.46f, z1 - .05f, z1); b[Trim].Add(u.DoorX + .78f, u.DoorX + .92f, y0, y0 + 2.46f, z1 - .05f, z1); b[Trim].Add(u.DoorX - .92f, u.DoorX + .92f, y0 + 2.34f, y0 + 2.46f, z1 - .055f, z1);
                b[Wood].Add(u.DoorX - .78f, u.DoorX - .012f, y0 + .02f, y0 + 2.34f, z1 - .035f, z1); b[Wood].Add(u.DoorX + .012f, u.DoorX + .78f, y0 + .02f, y0 + 2.34f, z1 - .035f, z1);
                b[Trim].Add(u.DoorX + .06f, u.DoorX + .1f, y0 + 1f, y0 + 1.2f, z1 - .09f, z1 - .035f);
            }

            var plans = new List<RoomPlan>();
            float partition = z0;
            bool bath = false;
            float doorA = 0f, doorB = 0f, wallX = 0f;
            if (!shop)
            {
                // Living room with the kitchen at the street, bedroom and bathroom behind
                partition = z0 + Mathf.Clamp((z1 - z0) * .4f, 2.7f, 3.4f);
                bath = x1 - x0 > 8f;
                wallX = bath ? x0 + 2.9f : x0;
                doorA = Mathf.Max(wallX + .8f, x0 + (x1 - x0) * .36f); doorB = x0 + 2.1f;
                Vector4[] doors = bath ? new[] { new Vector4(doorB - .46f, doorB + .46f, 0f, 2.12f), new Vector4(doorA - .48f, doorA + .48f, 0f, 2.12f) } : new[] { new Vector4(doorA - .48f, doorA + .48f, 0f, 2.12f) };
                OpenWall(b, x0, x1, y0, y1, partition, partition + .12f, doors, partition);
                float from = x0;
                foreach (Vector4 d in doors)
                {
                    WorldKit.Solid("HomePartition", t, new Vector3((from + d.x) * .5f, mid, partition + .06f), new Vector3(d.x - from, high, .12f));
                    from = d.y;
                    foreach (float s in new[] { d.x - .07f, d.y }) b[Trim].Add(s, s + .07f, y0, y0 + 2.12f, partition - .02f, partition + .14f);
                    b[Trim].Add(d.x - .07f, d.y + .07f, y0 + 2.12f, y0 + 2.2f, partition - .02f, partition + .14f);
                }
                WorldKit.Solid("HomePartition", t, new Vector3((from + x1) * .5f, mid, partition + .06f), new Vector3(x1 - from, high, .12f));
                if (bath)
                {
                    b[Wall].Add(wallX - .1f, wallX, y0, y1, z0, partition);
                    WorldKit.Solid("HomePartition", t, new Vector3(wallX - .05f, mid, (z0 + partition) * .5f), new Vector3(.1f, high, partition - z0));
                    b[Tiles].Add(x0, wallX - .1f, y0, y0 + .012f, z0, partition);
                }
            }
            // Skirting
            float f0 = shop ? z0 : partition + .12f;
            b[Trim].Add(x0, x0 + .02f, y0, y0 + .1f, f0, z1); b[Trim].Add(x1 - .02f, x1, y0, y0 + .1f, f0, z1);

            var meshes = root.AddComponent<RoomMeshes>();
            for (int i = 0; i < b.Length; i++)
            {
                if (!b[i].Any) continue;
                Mesh m = b[i].Make(); meshes.Made.Add(m);
                var go = new GameObject("HomeShell_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(t, false);
                go.GetComponent<MeshFilter>().sharedMesh = m;
                MeshRenderer r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _mats[i]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            RoomPlan Plan(float a0, float a1, float c0, float c1, float door, bool front)
            {
                var room = new Bounds(); room.SetMinMax(new Vector3(a0, y0, c0), new Vector3(a1, y1, c1));
                var p = new RoomPlan(t, room, door);
                p.Solid.Clear();
                // Low things may stand under a window, high ones not
                if (front) foreach (Vector4 q in u.Panes) p.Solid.Add(new Bounds(new Vector3((q.x + q.y) * .5f, y0 + 1.95f, c1), new Vector3(q.y - q.x, 1.6f, .7f)));
                return p;
            }

            if (shop) FurnishShop(t, Plan(x0, x1, z0, z1, u.DoorX, true), u, x0, x1, z0, z1);
            else
            {
                RoomPlan living = Plan(x0, x1, partition + .12f, z1, u.DoorX, true);
                living.Doors.Add((new Bounds(new Vector3(doorA, y0 + 1f, partition + .12f), new Vector3(1f, 2f, 1.5f)), false));
                if (bath) living.Doors.Add((new Bounds(new Vector3(doorB, y0 + 1f, partition + .12f), new Vector3(1f, 2f, 1.5f)), false));
                FurnishHome(t, living, u);
                RoomPlan bed = Plan(wallX, x1, z0, partition, doorA, false);
                bed.Solid.Add(new Bounds(new Vector3(u.BackWindow, y0 + 1.9f, z0), new Vector3(1.4f, 1.3f, .6f)));
                foreach (string m in new[] { "Interior_BedroomSet", u.Hash % 2 == 0 ? "Interior_Wardrobe" : "Home_Wardrobe", u.Hash % 3 == 0 ? "Home_Chest" : "Interior_StudyDesk", "Home_Drawer" }) Put(t, bed, m, out _);
                if (bath) Put(t, Plan(x0, wallX - .1f, z0, partition, doorB, false), "Interior_BathroomSet", out _);
            }

            // Light, camera and the way out
            var lamps = new List<Light>();
            void Lamp(float x, float z, float range)
            {
                var go = new GameObject("HomeLamp"); go.transform.SetParent(t, false); go.transform.localPosition = new Vector3(x, y1 - .35f, z);
                Light l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = shop ? new Color(1f, .96f, .9f) : new Color(1f, .9f, .76f); l.range = range; l.intensity = 14f; l.shadows = LightShadows.None;
                lamps.Add(l);
            }
            if (shop) Lamp((x0 + x1) * .5f, (z0 + z1) * .5f, 11f);
            else { Lamp((x0 + x1) * .5f, (partition + z1) * .5f, 11f); Lamp((wallX + x1) * .5f, (z0 + partition) * .5f, 11f); }
            var zone = new GameObject("HomeZone"); zone.transform.SetParent(t, false);
            BoxCollider area = zone.AddComponent<BoxCollider>(); area.isTrigger = true;
            area.center = new Vector3((x0 + x1) * .5f, mid, (z0 + z1) * .5f); area.size = new Vector3(x1 - x0, high + .4f, z1 - z0);
            zone.AddComponent<InteriorZone>().Configure(lamps.ToArray(), 2.4f);

            _exit = NewDoor(t, "city_exit", 1.7f);
            _exit.transform.localPosition = new Vector3(u.DoorX, y0 + .1f, z1 - .15f);
            _exit.SetCustomPrompt("Dışarı çık", "Go outside");
            return root;
        }

        /// <summary>A wall across x with openings (left, right, bottom, top) and their linings out to <paramref name="outer"/>.</summary>
        private static void OpenWall(Boxes[] b, float x0, float x1, float y0, float y1, float z0, float z1, Vector4[] holes, float outer)
        {
            var list = new List<Vector4>(holes); list.Sort((p, q) => p.x.CompareTo(q.x));
            float at = x0;
            foreach (Vector4 h in list)
            {
                float l = Mathf.Max(h.x, x0), r = Mathf.Min(h.y, x1), low = Mathf.Max(h.z, y0), top = Mathf.Min(h.w, y1);
                if (r - l < .2f || l < at) continue;
                b[Wall].Add(at, l, y0, y1, z0, z1); b[Wall].Add(l, r, y0, low, z0, z1); b[Wall].Add(l, r, top, y1, z0, z1);
                at = r;
                float a = Mathf.Min(z0, outer), c = Mathf.Max(z1, outer);
                if (c - a < .14f) continue;
                b[Trim].Add(l - .05f, l, low - .05f, top + .05f, a, c); b[Trim].Add(r, r + .05f, low - .05f, top + .05f, a, c); b[Trim].Add(l, r, top, top + .05f, a, c);
                if (h.z > .1f) b[Trim].Add(l - .06f, r + .06f, low - .05f, low, outer > z0 ? z0 - .06f : a, outer > z0 ? c : z1 + .06f);
            }
            b[Wall].Add(at, x1, y0, y1, z0, z1);
        }

        private static Bounds Of(Transform frame, Transform t)
        {
            Bounds b = default; bool any = false;
            foreach (MeshFilter m in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (m.sharedMesh == null) continue;
                Bounds q = RoomPlan.Local(frame, m.transform, m.sharedMesh.bounds);
                if (any) b.Encapsulate(q); else { b = q; any = true; }
            }
            return b;
        }

        /// <summary>Sets a kit model with its back to a free piece of wall.</summary>
        private static GameObject Put(Transform t, RoomPlan plan, string model, out Quaternion turn, float lift = 0f)
        {
            turn = Quaternion.identity;
            // These are made with their front to +x
            bool sideways = model == "Mall_Rack" || model == "Mall_WallShelf" || model == "Mall_Mirror";
            GameObject go = WorldKit.Place(model, t, Vector3.zero, Quaternion.Euler(0f, sideways ? -90f : 0f, 0f));
            if (go == null) return null;
            Bounds b = Of(t, go.transform);
            if (!plan.FindWallSpot(b.size + new Vector3(.06f, 0f, .02f), out Vector3 at, out float yaw)) { Destroy(go); return null; }
            turn = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localPosition = at + Vector3.up * lift + turn * (go.transform.localPosition - new Vector3(b.center.x, b.min.y, b.center.z));
            go.transform.localRotation = turn * go.transform.localRotation;
            Bounds s = Of(t, go.transform);
            plan.Solid.Add(new Bounds(s.center, s.size + new Vector3(.12f, 0f, .12f)));
            Vector3 ahead = turn * Vector3.forward;                                                         // room to stand before it
            plan.Solid.Add(new Bounds(new Vector3(s.center.x, s.min.y + .5f, s.center.z) + ahead * (b.size.z * .5f + .35f), new Vector3(Mathf.Abs(ahead.x) > .5f ? .6f : b.size.x * .8f, 1f, Mathf.Abs(ahead.x) > .5f ? b.size.x * .8f : .6f)));
            if (lift < .2f)
            {
                if (WorldKit.AddShapeColliders(go, model)) PreventStepUp(go);
                else WorldKit.Solid("Home_" + model, t, s.center, s.size);
            }
            return go;
        }

        /// <summary>Raises low furniture boxes (<= stepOffset 0.35 m) so the player cannot step up on top of sofas, beds, or stools.</summary>
        private static void PreventStepUp(GameObject go)
        {
            const float minTop = 0.55f;
            foreach (BoxCollider bc in go.GetComponentsInChildren<BoxCollider>(true))
            {
                // WorldKit meshes sit in local space where up is +Z on -90X FBX roots or +Y on unrotated roots; check world bounds top vs base.
                float sy = Mathf.Abs(bc.transform.lossyScale.y);
                float sz = Mathf.Abs(bc.transform.lossyScale.z);
                float zDot = Vector3.Dot(bc.transform.forward, Vector3.up);
                if (zDot > 0.7f && sz > 0.001f)
                {
                    float top = (bc.center.z + bc.size.z * 0.5f) * sz;
                    if (top > 0.05f && top < minTop)
                    {
                        float target = minTop / sz;
                        float bottom = bc.center.z - bc.size.z * 0.5f;
                        bc.size = new Vector3(bc.size.x, bc.size.y, target - bottom);
                        bc.center = new Vector3(bc.center.x, bc.center.y, (bottom + target) * 0.5f);
                    }
                }
                else if (zDot < -0.7f && sz > 0.001f)
                {
                    float top = -(bc.center.z - bc.size.z * 0.5f) * sz;
                    if (top > 0.05f && top < minTop)
                    {
                        float target = -minTop / sz;
                        float bottom = bc.center.z + bc.size.z * 0.5f;
                        bc.size = new Vector3(bc.size.x, bc.size.y, bottom - target);
                        bc.center = new Vector3(bc.center.x, bc.center.y, (bottom + target) * 0.5f);
                    }
                }
                else if (Mathf.Abs(zDot) <= 0.7f && sy > 0.001f)
                {
                    float top = (bc.center.y + bc.size.y * 0.5f) * sy;
                    if (top > 0.05f && top < minTop)
                    {
                        float target = minTop / sy;
                        float bottom = bc.center.y - bc.size.y * 0.5f;
                        bc.size = new Vector3(bc.size.x, target - bottom, bc.size.z);
                        bc.center = new Vector3(bc.center.x, (bottom + target) * 0.5f, bc.center.z);
                    }
                }
            }
        }

        /// <summary>The free place for a thing of this size that is nearest to a wished point.</summary>
        private static bool FreePlace(RoomPlan plan, Vector3 wish, Vector3 size, out Vector3 at)
        {
            at = default; float best = float.MaxValue;
            for (float x = plan.Room.min.x + size.x * .5f + .1f; x <= plan.Room.max.x - size.x * .5f - .1f; x += .2f)
                for (float z = plan.Room.min.z + size.z * .5f + .1f; z <= plan.Room.max.z - size.z * .5f - .1f; z += .2f)
                {
                    float q = (new Vector2(x, z) - new Vector2(wish.x, wish.z)).sqrMagnitude;
                    if (q >= best) continue;
                    var b = new Bounds(new Vector3(x, plan.Room.min.y + size.y * .5f + .03f, z), size);
                    if (plan.Solid.Exists(s => s.Intersects(b)) || plan.Doors.Exists(d => d.box.Intersects(b))) continue;
                    best = q; at = new Vector3(x, plan.Room.min.y, z);
                }
            return best < float.MaxValue;
        }

        private static void Seat(Transform t, Vector3 at, Quaternion facing, string id)
        {
            var go = new GameObject(id); go.transform.SetParent(t, false);
            go.transform.localPosition = at; go.transform.localRotation = facing;
            InteractableTrigger trig = go.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Seat, id, "ui.btn.sit", 1.5f);
            go.AddComponent<SeatInteractable>().Configure(go.transform, trig, false);
        }

        private void FurnishHome(Transform t, RoomPlan plan, Unit u)
        {
            Put(t, plan, "Interior_TurkishKitchen", out _);
            GameObject sofa = Put(t, plan, "Interior_TurkishSofaL", out Quaternion turn);
            if (sofa != null)
            {
                Bounds s = Of(t, sofa.transform);
                Seat(t, new Vector3(s.center.x, FloorTop + .49f, s.center.z) + turn * new Vector3(-.82f, 0f, -.3f), turn, "home_sofa");
                if (FreePlace(plan, s.center + turn * new Vector3(-.4f, 0f, 1.7f), new Vector3(1.1f, .5f, 1.1f), out Vector3 table) && WorldKit.Place("Interior_TurkishTeaTable", t, table, turn) is GameObject tea)
                {
                    WorldKit.Place("Interior_TurkishRugKilim", t, table + Vector3.up * .006f, turn);
                    Bounds q = Of(t, tea.transform);
                    WorldKit.Solid("Home_TeaTable", t, q.center, q.size - new Vector3(.08f, 0f, .08f));
                    plan.Solid.Add(new Bounds(q.center, q.size + new Vector3(.9f, 0f, .9f)));
                }
            }
            Put(t, plan, "Interior_TvUnitVitrin", out _);
            if (FreePlace(plan, new Vector3(-plan.Room.max.x * .5f, 0f, plan.Room.center.z), new Vector3(2.2f, 1f, 2.3f), out Vector3 at) && WorldKit.Place("Interior_DiningSet", t, at, Quaternion.identity) is GameObject dining)
            {
                if (!WorldKit.AddShapeColliders(dining, "Interior_DiningSet")) { Bounds q = Of(t, dining.transform); WorldKit.Solid("Home_Dining", t, q.center, q.size); }
                plan.Solid.Add(new Bounds(at + Vector3.up * .5f, new Vector3(2f, 1f, 2.1f)));
            }
            if (u.Hash % 4 != 0) Put(t, plan, u.Hash % 2 == 0 ? "Home_Chest" : "Home_Drawer", out _);

            // Who lives here
            var family = new (CharacterArchetype who, string tr, string en, string lineTr, string lineEn)[]
            {
                (CharacterArchetype.ElderFemale, "Nermin Teyze", "Aunt Nermin", "Hoş geldin evladım, çay yeni demlendi, otur.", "Welcome, my dear. The tea is just ready, sit down."),
                (CharacterArchetype.CasualMale, "Serkan", "Serkan", "Buyur komşu! Maç birazdan başlıyor, kal istersen.", "Come in, neighbour! The match starts soon, stay if you like."),
                (CharacterArchetype.CasualFemale, "Elif", "Elif", "Aa hoş geldin! Ortalık biraz dağınık, kusura bakma.", "Oh, welcome! Excuse the mess."),
                (CharacterArchetype.ElderMale, "Hikmet Amca", "Uncle Hikmet", "Gel gel, şu balkondan denizi bir göstereyim sana.", "Come, let me show you the sea from the balcony."),
                (CharacterArchetype.SportyYouth, "Can", "Can", "Selam! Ders çalışıyordum, iyi ki geldin.", "Hi! I was studying, good thing you came."),
                (CharacterArchetype.CasualFemale, "Zeynep", "Zeynep", "Hoş geldin, börek fırında, on dakikaya hazır.", "Welcome, the pastry is in the oven, ten more minutes."),
                (CharacterArchetype.Worker, "Yusuf Usta", "Yusuf", "Buyur, işten yeni geldim, bir soluklanıyordum.", "Come in, I just got home from work and was catching my breath.")
            };
            int people = 1 + u.Hash / 7 % 2;
            for (int i = 0; i < people; i++)
            {
                var f = family[(u.Hash / 5 + i * 3) % family.Length];
                if (FreePlace(plan, new Vector3(i == 0 ? 1.2f : -1.6f, 0f, plan.Room.min.z + 1.1f), new Vector3(.7f, 1.7f, .7f), out Vector3 stand)) Person(t, f.who, f.tr, f.en, f.lineTr, f.lineEn, stand, Quaternion.identity, plan, u.Hash + i);
            }
        }

        private void FurnishShop(Transform t, RoomPlan plan, Unit u, float x0, float x1, float z0, float z1)
        {
            Goods g = Stock[u.Trade];
            // Counter across the back, the keeper behind it, goods on top
            bool wide = x1 - x0 > 4.9f;
            string model = u.Trade == "KASAP" ? "Market_SarkuteriDolabi" : "Interior_MarketCounter";
            float cx = Mathf.Clamp(-u.DoorX * .25f + (x0 + x1) * .5f, x0 + 1.75f, x1 - 1.75f), cz = z0 + 1.55f;
            GameObject counter = WorldKit.Place(model, t, new Vector3(cx, FloorTop, cz), Quaternion.identity);
            Bounds c = counter != null ? Of(t, counter.transform) : new Bounds(new Vector3(cx, FloorTop + .5f, cz), new Vector3(1.9f, 1f, .6f));
            WorldKit.Solid("Shop_Counter", t, c.center, c.size);
            plan.Solid.Add(new Bounds(c.center, c.size + new Vector3(.3f, 0f, .4f)));
            plan.Solid.Add(new Bounds(new Vector3(c.center.x, FloorTop + 1f, z0 + .6f), new Vector3(1.3f, 2f, 1.1f)));                          // the keeper's floor
            plan.Solid.Add(new Bounds(new Vector3(c.center.x, FloorTop + 1f, c.max.z + .55f), new Vector3(c.size.x, 2f, 1.1f)));                  // the customer's
            float top = model == "Interior_MarketCounter" ? c.max.y : Mathf.Min(c.max.y, FloorTop + 1.25f), step = Mathf.Min(.58f, (c.size.x - .3f) / g.Items.Length);
            for (int i = 0; i < g.Items.Length; i++)
            {
                var it = g.Items[i];
                var go = new GameObject("CityShopItem_" + it.en); go.transform.SetParent(t, false);
                go.transform.localPosition = new Vector3(c.center.x + (i - (g.Items.Length - 1) * .5f) * step, top + .05f, c.center.z + .1f);
                go.AddComponent<PhysicalShopItem>().Configure(it.tr, it.price, it.effect, it.param, it.how, it.look, false, it.colour, 1.9f, 1.08f, it.en, storeName: g.Tr);
            }
            var keepers = new (CharacterArchetype who, string tr, string en)[] { (CharacterArchetype.Shopkeeper, "Rıza Usta", "Riza"), (CharacterArchetype.CasualFemale, "Sevgi Hanım", "Sevgi"), (CharacterArchetype.ElderMale, "Kemal Amca", "Uncle Kemal"), (CharacterArchetype.CasualMale, "Orhan", "Orhan") };
            var k = keepers[u.Hash / 3 % keepers.Length];
            Person(t, k.who, k.tr, k.en, g.HelloTr, g.HelloEn, new Vector3(c.center.x, FloorTop, c.min.z - .5f), Quaternion.identity, null, u.Hash);

            if (g.Tables)
            {
                int set = 0;
                foreach (float wish in new[] { x1 - 1f, x0 + 1f, (x0 + x1) * .5f })
                {
                    // Two chairs at a table, in a narrow shop one
                    if (set >= (wide ? 3 : 2)) break;
                    bool two = FreePlace(plan, new Vector3(wish, 0f, z1 - 1.3f), new Vector3(1.3f, .8f, 2.3f), out Vector3 at);
                    if (!two && !FreePlace(plan, new Vector3(wish, 0f, .6f), new Vector3(1.1f, .8f, 1.6f), out at)) continue;
                    if (!two) at.z += .3f;
                    set++;
                    bool barber = u.Trade == "BERBER";
                    if (!barber) { WorldKit.Place("Mall_Table", t, at, Quaternion.identity, new Vector3(.8f, .94f, .8f)); WorldKit.Solid("Shop_Table", t, at + Vector3.up * .39f, new Vector3(1.02f, .78f, 1.02f)); }
                    for (int s = -1; s <= (two ? 1 : -1); s += 2)
                    {
                        Vector3 p = at + new Vector3(0f, 0f, s * (barber ? .55f : .85f)); Quaternion face = Quaternion.Euler(0f, s > 0 != barber ? 180f : 0f, 0f);
                        if (barber) face = Quaternion.Euler(0f, wish > (x0 + x1) * .5f ? -90f : 90f, 0f);
                        WorldKit.Place("Mall_Chair", t, p, face);
                        // Solid as in the mall: without it the player squeezes in between table and window and is lifted off the floor
                        WorldKit.Solid("Shop_Chair", t, p + Vector3.up * .45f, new Vector3(.5f, .9f, .5f));
                        Seat(t, p + Vector3.up * .48f, face, "shop_chair");
                    }
                    plan.Solid.Add(new Bounds(at + Vector3.up * .5f, new Vector3(1.5f, 1f, 2.5f)));
                }
            }
            foreach (string f in g.Furniture)
            {
                if (f == "Mall_Espresso" && counter != null) { WorldKit.Place(f, t, new Vector3(c.min.x - .5f, FloorTop + 1f, cz), Quaternion.identity); WorldKit.Place("Interior_MarketCounter", t, new Vector3(c.min.x - .5f, FloorTop, cz), Quaternion.identity, new Vector3(.5f, 1f, 1f)); WorldKit.Solid("Shop_Counter", t, new Vector3(c.min.x - .5f, FloorTop + .5f, cz), new Vector3(1f, 1f, .7f)); }
                else Put(t, plan, f, out _, f == "Mall_Mirror" ? .55f : 0f);
            }

            // Large shops: more of the same along the walls, and a row in the middle
            string more = u.Trade == "KUYUMCU" || u.Trade == "OPTIK" || u.Trade == "TERZI" || u.Trade == "TUHAFIYE" ? "Mall_WallShelf" : g.Furniture == null || g.Tables ? null : System.Array.IndexOf(g.Furniture, "Mall_Bookcase") >= 0 ? "Mall_Bookcase" : "Interior_MarketShelf";
            for (int i = 0; more != null && i < (wide ? 5 : 2); i++) if (Put(t, plan, more, out _) == null) break;
            if (wide && more == "Interior_MarketShelf")
                for (int i = 0; i < 2; i++)
                    if (FreePlace(plan, new Vector3((x0 + x1) * .5f, 0f, z1 - 2.6f), new Vector3(2f, 1.8f, 2.3f), out Vector3 row))
                    {
                        for (int q = 0; q < 2; q++) WorldKit.Place("Interior_MarketShelf", t, row + new Vector3(0f, 0f, q == 0 ? .26f : -.26f), Quaternion.Euler(0f, q * 180f, 0f));
                        WorldKit.Solid("Shop_Row", t, row + Vector3.up * .9f, new Vector3(1.95f, 1.8f, 1.05f));
                        plan.Solid.Add(new Bounds(row + Vector3.up * .9f, new Vector3(3.4f, 1.8f, 2.9f)));
                    }

            // A customer now and then
            if (u.Hash % 3 != 0 && FreePlace(plan, new Vector3((x0 + x1) * .5f, 0f, .4f), new Vector3(.8f, 1.7f, .8f), out Vector3 stand))
                Person(t, u.Hash % 2 == 0 ? CharacterArchetype.CasualFemale : CharacterArchetype.CasualMale, "Müşteri", "Customer", "Ben de yıllardır buradan alırım, tazedir.", "I've been shopping here for years, it's always fresh.", stand, Quaternion.Euler(0f, 180f, 0f), plan, u.Hash + 9);
        }

        // --- People ------------------------------------------------------------------------

        private static void Person(Transform t, CharacterArchetype who, string tr, string en, string lineTr, string lineEn, Vector3 at, Quaternion turn, RoomPlan plan, int seed)
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;
            ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, t);
            hum.name = "CityHome_" + en;
            foreach (Collider c in hum.GetComponentsInChildren<Collider>(true)) Destroy(c);
            CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = .28f; cap.height = 1.74f; cap.center = new Vector3(0f, .87f, 0f);
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);
            Color shirt = Color.HSVToRGB(seed * .137f % 1f, .42f, .62f);
            MixamoNpcSkin.TryAttach(hum, who, shirt, leatherCoat: false, tintStrength: .78f);
            hum.transform.localPosition = at; hum.transform.localRotation = turn;
            hum.gameObject.SetActive(true);
            hum.gameObject.AddComponent<IndoorPerson>().Begin(hum, En ? en : tr, En ? lineEn : lineTr, plan, seed);
        }

        /// <summary>Somebody at home or in a shop: greets, turns to the player, and those with a room to themselves walk about in it.</summary>
        private sealed class IndoorPerson : MonoBehaviour
        {
            private ProceduralHumanoid _hum;
            private string _name, _line;
            private RoomPlan _plan;
            private Vector3 _goal;
            private float _wait, _said = -60f;
            private bool _walks;
            private static readonly RaycastHit[] Hits = new RaycastHit[8];

            public void Begin(ProceduralHumanoid hum, string who, string line, RoomPlan plan, int seed)
            { _hum = hum; _name = who; _line = line; _plan = plan; _wait = 7f + seed % 6; _goal = transform.localPosition; }

            private void Update()
            {
                PlayerModeController mode = PlayerModeController.Instance;
                if (mode == null || _hum == null) return;
                float dt = Time.deltaTime;
                Vector3 to = mode.ActiveWorldPosition - transform.position; to.y = 0f;
                bool near = to.magnitude < 3.4f;
                if (near && Time.time - _said > 28f)
                {
                    _said = Time.time; _wait = Mathf.Max(_wait, 6f); _walks = false;
                    _hum.SetTalking(true, 3f);
                    NpcSpeechBubbleManager.Say(transform, _name, _line, 4f, NpcBubbleMood.Friendly, 1.95f);
                }
                if (_walks)
                {
                    Vector3 way = transform.parent.TransformPoint(_goal) - transform.position; way.y = 0f;
                    if (way.magnitude < .15f || !Free(way.normalized, Mathf.Min(way.magnitude, .45f))) { _walks = false; _wait = Random.Range(6f, 14f); return; }
                    transform.SetPositionAndRotation(transform.position + way.normalized * (.85f * dt), Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 260f * dt));
                    _hum.SetLocomotion(.85f, true, 0f);
                    return;
                }
                _hum.SetLocomotion(0f, true, 0f);
                if (near && to.sqrMagnitude > .1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 150f * dt);
                if (_plan == null || (_wait -= dt) > 0f) return;
                _wait = 3f;
                Bounds r = _plan.Room;
                _goal = new Vector3(Random.Range(r.min.x + .5f, r.max.x - .5f), transform.localPosition.y, Random.Range(r.min.z + .5f, r.max.z - .5f));
                Vector3 line = transform.parent.TransformPoint(_goal) - transform.position; line.y = 0f;
                _walks = line.magnitude > .9f && Free(line.normalized, line.magnitude);
            }

            private bool Free(Vector3 dir, float far)
            {
                int n = Physics.SphereCastNonAlloc(transform.position + Vector3.up * .75f, .27f, dir, Hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (Hits[i].collider != null && !Hits[i].collider.transform.IsChildOf(transform)) return false;
                return true;
            }
        }
    }
}
