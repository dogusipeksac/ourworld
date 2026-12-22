using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>One owned machine in the world: a drivable tractor, combine or truck, or an implement that hangs on a tractor.</summary>
    public sealed class AgroMachineView : MonoBehaviour
    {
        public AgroMachine Data; public MachineDef Def; public SedanVehicleController Car; public bool Lowered, Auto; public AgroMachineView Tool, Puller;
        public float Load => Def.hopper > 0f ? Data.amount / Def.hopper : 0f; public bool Towed => Def.look == "trailer" || Def.look == "tanker" || Def.look == "baler" || Def.look == "harvester";
        /// <summary>Behind the rear axle, where implements are hooked on.</summary>
        public Vector3 Hitch => transform.TransformPoint(new Vector3(0f, .55f, -1.75f * Def.scale));
        public Transform Body, Lift; private readonly List<(Transform t, float radius, bool steer)> _wheels = new List<(Transform, float, bool)>(); private readonly List<(Transform t, Vector3 axis, float speed)> _spin = new List<(Transform, Vector3, float)>();
        private Transform _fill, _driver; private Vector3 _seat; private readonly List<ParticleSystem> _dust = new List<ParticleSystem>(); private AudioSource _noise; private Vector3 _last; private float _down, _hide, _working; private Rigidbody _rb; private Collider[] _solid; private float _pole = 3f;
        private static Material M(float r, float g, float b, float smooth = .4f, float metal = .2f) => SimKit.Mat(new Color(r, g, b), smooth, metal);

        public static AgroMachineView Create(AgroMachine m, Transform parent, Vector3 at, float yaw)
        {
            MachineDef d = AgroCatalog.Machine(m.def); GameObject go;
            if (d.Vehicle)
            {
                GameObject prefab = AmbientTrafficManager.Instance != null ? AmbientTrafficManager.Instance.DrivableCarPrefab : null; if (prefab == null) return null;
                go = Instantiate(prefab, at + Vector3.up * .25f, Quaternion.Euler(0f, yaw, 0f)); go.transform.SetParent(parent, true); go.SetActive(true);
            }
            else { go = new GameObject(); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); }
            go.name = "Agro_" + m.def; var v = go.AddComponent<AgroMachineView>(); v.Data = m; v.Def = d; v.Car = go.GetComponent<SedanVehicleController>(); v._rb = go.GetComponent<Rigidbody>(); v.Build(); return v;
        }

        private void Build()
        {
            _last = transform.position; Body = SimKit.Group("AgroBody", transform); Lift = SimKit.Group("Lift", Body); foreach (InteractableTrigger t in GetComponentsInChildren<InteractableTrigger>()) t.gameObject.SetActive(t.gameObject == gameObject);
            if (Car != null)
            {
                foreach (InteractableTrigger t in GetComponents<InteractableTrigger>()) Destroy(t); Car.SetFuel(Data.fuel); Car.SpeedCapKmh = Def.speed; Car.GruntFactor = Def.kind == "pickup" ? 1f : 1.5f; Hide();
                Transform visual = Car.BodyVisualRoot; if (visual != null) _driver = visual.Find("SeatedDriverRoot");
            }
            switch (Def.look) { case "tractor": Tractor(); break; case "combine": Combine(); break; case "watertruck": case "pickup": Truck(Def.look == "watertruck"); break; default: Implement(); break; }
            if (Def.Vehicle) SimKit.Prompt("agro_machine_" + Data.uid, transform, new Vector3(-1.4f * Def.scale, .4f, 0f), 2.8f, Def.nameTr + " · bin", "Drive " + Def.nameEn); else SimKit.Prompt("agro_machine_" + Data.uid, transform, new Vector3(0f, .4f, -.6f), 2.2f, Def.nameTr, Def.nameEn);
            _solid = GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray(); if (Def.work != "" && Def.work != "haul") { _noise = SimAudio.Source(SimKit.Group("WorkSound", transform).gameObject, true); _noise.clip = (SimAudio.Noise(Def.work == "water" || Def.work == "spray" ? "agro_spray" : "agro_work", Def.work == "water" || Def.work == "spray" ? .1f : .75f, Def.work == "harvest" || Def.work == "bale" ? 46f : 0f)); _noise.volume = 0f; _noise.Play(); }
        }

        /// <summary>The town car underneath gives the drive, the body on top gives the look.</summary>
        private void Hide() { if (Car == null) return; foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(Body) && (_driver == null || !r.transform.IsChildOf(_driver)) && !(r is ParticleSystemRenderer)) r.forceRenderingOff = true; }

        private void Wheel(Transform visual, float radius, bool steer) { if (visual == null) return; Vector3 c = Centre(visual); Transform s = SimKit.Group("SteerPivot", Body); s.position = c; Transform r = SimKit.Group("Roll", s); visual.SetParent(r, true); _wheels.Add((r, radius, steer)); }
        private static Vector3 Centre(Transform t) { Renderer[] rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return t.position; Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds); return b.center; }
        private void Tyre(Transform p, Vector3 at, float radius, float width, bool steer, Material hub)
        {
            Transform g = SimKit.Group("Tyre", p, at); SimKit.Cyl("Rubber", g, Vector3.zero, radius, width, M(.06f, .06f, .065f, .15f, 0f), false, Quaternion.Euler(0f, 0f, 90f)); SimKit.Cyl("Hub", g, Vector3.zero, radius * .55f, width + .04f, hub, false, Quaternion.Euler(0f, 0f, 90f)); for (int i = 0; i < 10; i++) { float a = i * 36f; Vector3 o = Quaternion.Euler(a, 0f, 0f) * Vector3.up * radius; SimKit.Box("Lug", g, o, new Vector3(width, .07f, .1f), M(.05f, .05f, .055f, .1f, 0f), false, Quaternion.Euler(a, 0f, 0f)); } Wheel(g, radius, steer);
        }

        private Material Paint => Def.power >= 3f ? M(.08f, .26f, .52f, .6f) : Def.power >= 2f ? M(.12f, .38f, .14f, .6f) : M(.62f, .11f, .07f, .6f);

        private void Tractor()
        {
            float k = Def.scale; GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_FarmTractor", Body, Vector3.zero, Quaternion.identity); if (fbx != null) { fbx.transform.localScale *= k; foreach (Collider c in fbx.GetComponentsInChildren<Collider>()) Destroy(c); foreach (string n in new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" }) { Transform w = OurWorldModelLibrary.FindPart(fbx.transform, n); if (w != null) { Renderer r = w.GetComponentInChildren<Renderer>(); Wheel(w, r != null ? r.bounds.extents.y : .5f, n[6] == 'F'); } } Tint(fbx); }
            _seat = new Vector3(0f, 1.35f * k - .2f, -.55f * k); /* the model's cushion is 1.35 m up */ SimKit.Box("Drawbar", Body, new Vector3(0f, .5f * k, -1.55f * k), new Vector3(.12f, .1f, .6f), M(.2f, .2f, .22f)); Transform arms = SimKit.Group("LinkArms", Lift); foreach (float x in new[] { -.35f, .35f }) SimKit.Box("Arm", arms, new Vector3(x * k, .55f, -1.55f * k), new Vector3(.07f, .07f, .5f), M(.2f, .2f, .22f)); ParticleSystem smoke = SimSpray.Create("Exhaust", Body, new Color(.25f, .25f, .25f, .25f), 1.2f, .16f, 6f, 1.2f, -.05f); smoke.transform.localPosition = new Vector3(.42f * k, 2.2f * k, .9f * k); smoke.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); _exhaust = smoke;
        }

        private ParticleSystem _exhaust;
        private void Tint(GameObject fbx) { bool gold = OurWorldIapManager.IsOwned(OurWorldIapCatalog.FarmGoldenTractorId); if (Def.power < 2f && !gold) return; Color c = gold ? new Color(.86f, .62f, .14f) : Def.power >= 3f ? new Color(.1f, .3f, .6f) : new Color(.13f, .42f, .16f); foreach (Renderer r in fbx.GetComponentsInChildren<Renderer>()) { Material[] ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) { if (ms[i] == null || !ms[i].HasProperty("_BaseColor")) continue; Color b = ms[i].GetColor("_BaseColor"); Color.RGBToHSV(b, out float h, out float sat, out float val); if (sat > .45f && (h < .08f || h > .92f)) { ms[i] = new Material(ms[i]); ms[i].SetColor("_BaseColor", c * Mathf.Lerp(.7f, 1.3f, val)); } } r.sharedMaterials = ms; } }

        private void Combine()
        {
            Material p = M(.78f, .6f, .08f, .6f), dark = M(.12f, .12f, .13f), glass = SimKit.Mat(new Color(.12f, .2f, .26f), .9f, .3f), steel = M(.6f, .62f, .64f, .6f, .7f); SimKit.Box("Hull", Body, new Vector3(0f, 1.75f, -.5f), new Vector3(2.4f, 1.6f, 4.2f), p); SimKit.Box("Belly", Body, new Vector3(0f, .85f, -.3f), new Vector3(1.6f, .5f, 3.8f), dark); SimKit.Box("GrainTank", Body, new Vector3(0f, 2.75f, -.7f), new Vector3(2.3f, .5f, 2.4f), p); foreach (float x in new[] { -1.1f, 1.1f }) SimKit.Box("TankWall", Body, new Vector3(x, 3.1f, -.7f), new Vector3(.08f, .35f, 2.4f), p); foreach (float z in new[] { -1.9f, .5f }) SimKit.Box("TankWall", Body, new Vector3(0f, 3.1f, z), new Vector3(2.3f, .35f, .08f), p);
            SimKit.Box("CabFloor", Body, new Vector3(0f, 1.6f, 2f), new Vector3(1.6f, .12f, 1.3f), dark); foreach (float x in new[] { -.75f, .75f }) foreach (float z in new[] { 1.4f, 2.6f }) SimKit.Box("CabPost", Body, new Vector3(x, 2.4f, z), new Vector3(.08f, 1.6f, .08f), dark); SimKit.Box("CabRoof", Body, new Vector3(0f, 3.25f, 2f), new Vector3(1.8f, .14f, 1.6f), p); SimKit.Box("SeatPan", Body, new Vector3(0f, 1.74f, 1.8f), new Vector3(.5f, .12f, .48f), dark); SimKit.Box("SeatBack", Body, new Vector3(0f, 2.05f, 1.56f), new Vector3(.48f, .62f, .1f), dark, false, Quaternion.Euler(-8f, 0f, 0f)); SimKit.Cyl("SteerColumn", Body, new Vector3(0f, 1.95f, 2.42f), .035f, .62f, dark, false, Quaternion.Euler(-22f, 0f, 0f)); SimKit.Cyl("SteerWheel", Body, new Vector3(0f, 2.24f, 2.3f), .19f, .03f, M(.12f, .12f, .13f), false, Quaternion.Euler(-22f, 0f, 0f)); SimKit.Box("CabBack", Body, new Vector3(0f, 2.3f, 1.38f), new Vector3(1.5f, 1.3f, .04f), glass); _seat = new Vector3(0f, 1.45f, 1.85f);
            _fill = SimKit.Group("Grain", Body, new Vector3(0f, 2.9f, -.7f)); SimKit.Ball("Heap", _fill, Vector3.zero, new Vector3(2.1f, .8f, 2.3f), M(.82f, .68f, .3f, .1f, 0f)); SimKit.Cyl("Auger", Body, new Vector3(-1.35f, 2.9f, -1.2f), .12f, 3f, p, false, Quaternion.Euler(82f, 0f, 0f)); SimKit.Box("Straw", Body, new Vector3(0f, 1.4f, -2.8f), new Vector3(1.6f, .8f, .5f), dark, false, Quaternion.Euler(-24f, 0f, 0f));
            foreach (float x in new[] { -1.15f, 1.15f }) { Tyre(Body, new Vector3(x, .8f, 1.2f), .8f, .55f, false, p); Tyre(Body, new Vector3(x * .9f, .5f, -1.7f), .5f, .35f, true, p); } SimKit.Box("Feeder", Lift, new Vector3(0f, 1f, 2.7f), new Vector3(.9f, .6f, 1.4f), dark, false, Quaternion.Euler(24f, 0f, 0f)); float w = Def.width; SimKit.Box("HeaderBack", Lift, new Vector3(0f, .75f, 3.3f), new Vector3(w, .8f, .1f), p); SimKit.Box("HeaderPan", Lift, new Vector3(0f, .35f, 3.7f), new Vector3(w, .06f, .9f), steel); foreach (float x in new[] { -.5f, .5f }) SimKit.Box("HeaderSide", Lift, new Vector3(x * w, .6f, 3.8f), new Vector3(.08f, .7f, 1.3f), p);
            for (int i = 0; i < 14; i++) SimKit.Box("Knife", Lift, new Vector3((i - 6.5f) * w / 14f, .33f, 4.2f), new Vector3(.05f, .04f, .22f), steel); Transform auger = SimKit.Group("HeaderAuger", Lift, new Vector3(0f, .6f, 3.6f)); SimKit.Cyl("Tube", auger, Vector3.zero, .14f, w * .96f, steel, false, Quaternion.Euler(0f, 0f, 90f)); for (int i = 0; i < 12; i++) SimKit.Box("Flight", auger, new Vector3((i - 5.5f) * w / 13f, Mathf.Sin(i * 1.2f) * .16f, Mathf.Cos(i * 1.2f) * .16f), new Vector3(.03f, .2f, .2f), steel); _spin.Add((auger, Vector3.right, 420f));
            Transform reel = SimKit.Group("Reel", Lift, new Vector3(0f, 1.05f, 4.1f)); for (int i = 0; i < 6; i++) { Quaternion q = Quaternion.Euler(i * 60f, 0f, 0f); SimKit.Box("Bat", reel, q * new Vector3(0f, .48f, 0f), new Vector3(w * .97f, .09f, .03f), M(.7f, .12f, .08f), false, q); foreach (float x in new[] { -.48f, 0f, .48f }) SimKit.Box("Spoke", reel, new Vector3(x * w, 0f, 0f) + q * new Vector3(0f, .24f, 0f), new Vector3(.03f, .48f, .03f), dark, false, q); } _spin.Add((reel, Vector3.right, 160f)); Dust(new Vector3(0f, 1.2f, -3f), new Color(.8f, .68f, .4f, .5f), 1.4f); var box = Body.gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(0f, 2f, 0f); box.size = new Vector3(2.4f, 1.7f, 4.8f);
        }

        private void Truck(bool water)
        {
            Material p = water ? M(.85f, .87f, .9f, .6f) : M(.2f, .36f, .3f, .6f), dark = M(.1f, .1f, .11f), glass = SimKit.Mat(new Color(.12f, .2f, .26f), .9f, .3f), wood = M(.42f, .3f, .19f, .15f, 0f); float y = water ? .25f : 0f; SimKit.Box("Frame", Body, new Vector3(0f, .55f + y, -.2f), new Vector3(1.1f, .2f, 4.6f), dark); SimKit.Box("Bonnet", Body, new Vector3(0f, .95f + y, 1.75f), new Vector3(1.7f, .6f, 1.2f), p); SimKit.Box("Grille", Body, new Vector3(0f, .9f + y, 2.37f), new Vector3(1.3f, .4f, .05f), dark); SimKit.Box("Bumper", Body, new Vector3(0f, .55f + y, 2.42f), new Vector3(1.8f, .2f, .14f), M(.6f, .6f, .62f, .7f, .8f)); foreach (float x in new[] { -.68f, .68f }) SimKit.Cyl("Lamp", Body, new Vector3(x, .98f + y, 2.37f), .13f, .06f, SimKit.Mat(new Color(1f, .97f, .85f), .8f, 0f, .4f), false, Quaternion.Euler(90f, 0f, 0f));
            SimKit.Box("CabLow", Body, new Vector3(0f, .95f + y, .6f), new Vector3(1.75f, .65f, 1.2f), p); foreach (float x in new[] { -.82f, .82f }) foreach (float z in new[] { .1f, 1.12f }) SimKit.Box("Pillar", Body, new Vector3(x, 1.6f + y, z), new Vector3(.07f, .7f, .08f), p); SimKit.Box("Roof", Body, new Vector3(0f, 1.98f + y, .6f), new Vector3(1.75f, .1f, 1.2f), p); SimKit.Box("RearGlass", Body, new Vector3(0f, 1.6f + y, .06f), new Vector3(1.55f, .6f, .03f), glass); _seat = new Vector3(-.4f, .5f + y, .4f);
            if (water) { SimKit.Cyl("Tank", Body, new Vector3(0f, 1.55f + y, -1.35f), .85f, 2.6f, M(.16f, .4f, .62f, .6f), false, Quaternion.Euler(90f, 0f, 0f)); foreach (float z in new[] { -.4f, -1.35f, -2.3f }) SimKit.Cyl("Band", Body, new Vector3(0f, 1.55f + y, z), .87f, .08f, dark, false, Quaternion.Euler(90f, 0f, 0f)); SimKit.Box("SprayBar", Body, new Vector3(0f, .8f, -2.75f), new Vector3(2.4f, .08f, .08f), dark); for (int i = 0; i < 6; i++) Spray(new Vector3((i - 2.5f) * .5f, .8f, -2.8f), (i - 2.5f) * 16f, new Color(.8f, .9f, 1f, .5f), 4.5f); }
            else { SimKit.Box("Bed", Body, new Vector3(0f, .78f, -1.3f), new Vector3(1.8f, .08f, 2.5f), wood); foreach (float x in new[] { -.9f, .9f }) SimKit.Box("Side", Body, new Vector3(x, 1.05f, -1.3f), new Vector3(.06f, .5f, 2.5f), p); foreach (float z in new[] { -2.54f, -.06f }) SimKit.Box("Gate", Body, new Vector3(0f, 1.05f, z), new Vector3(1.8f, .5f, .06f), p); _fill = SimKit.Group("Cargo", Body, new Vector3(0f, .84f, -1.3f)); for (int i = 0; i < 6; i++) SimKit.Box("Crate", _fill, new Vector3((i % 2 - .5f) * .85f, .25f, (i / 2 - 1) * .8f), new Vector3(.78f, .5f, .72f), i % 2 == 0 ? wood : M(.55f, .4f, .24f, .15f, 0f)); }
            foreach (float x in new[] { -.85f, .85f }) { Tyre(Body, new Vector3(x, .42f + y * .4f, 1.6f), .42f + y * .4f, .26f, true, M(.6f, .6f, .62f, .6f, .6f)); Tyre(Body, new Vector3(x, .42f + y * .4f, -1.5f), .42f + y * .4f, .3f, false, M(.6f, .6f, .62f, .6f, .6f)); }
        }

        private void Implement()
        {
            Material p = M(.1f, .32f, .5f, .5f), red = M(.62f, .14f, .08f, .5f), steel = M(.55f, .57f, .6f, .6f, .75f), dark = M(.13f, .13f, .14f), wood = M(.48f, .34f, .2f, .15f, 0f); float w = Mathf.Max(1.6f, Def.width); bool bar = Def.width > 0f && !Towed; Transform l = Lift; var soil = new Color(.34f, .25f, .16f, .5f);
            if (bar && Def.look != "spreader") { SimKit.Box("Beam", l, new Vector3(0f, .75f, -.7f), new Vector3(Def.look == "sprayer" ? 1.6f : w, .14f, .14f), p); foreach (float x in new[] { -.35f, .35f }) SimKit.Box("Link", l, new Vector3(x, .6f, -.35f), new Vector3(.07f, .07f, .7f), dark); SimKit.Box("Mast", l, new Vector3(0f, 1f, -.62f), new Vector3(.1f, .6f, .1f), p); foreach (float x in new[] { -w * .4f, w * .4f }) if (Def.look != "sprayer") SimKit.Box("Stand", l, new Vector3(x, .35f, -.7f), new Vector3(.06f, .7f, .06f), dark); }
            switch (Def.look)
            {
                case "plow": { int n = Mathf.RoundToInt(w / .75f); for (int i = 0; i < n; i++) { var at = new Vector3((i - (n - 1) * .5f) * .75f, 0f, -.9f - i * .45f); SimKit.Box("Leg", l, at + new Vector3(0f, .5f, 0f), new Vector3(.08f, .6f, .14f), dark); SimKit.Box("Share", l, at + new Vector3(.12f, .17f, .05f), new Vector3(.5f, .36f, .05f), steel, false, Quaternion.Euler(-14f, 42f, 8f)); } SimKit.Box("Diagonal", l, new Vector3(0f, .82f, -.9f - (n - 1) * .225f), new Vector3(.12f, .12f, Mathf.Sqrt(n * n * .56f + n * n * .2f)), p, false, Quaternion.Euler(0f, -59f, 0f)); Dust(new Vector3(0f, .15f, -1.6f), soil, w); break; }
                case "cultivator": { for (int row = 0; row < 2; row++) { SimKit.Box("Bar", l, new Vector3(0f, .7f, -.9f - row * .5f), new Vector3(w, .08f, .08f), p); int n = Mathf.RoundToInt(w / .3f); for (int i = 0; i < n; i++) { SimKit.Box("Tine", l, new Vector3((i - (n - 1) * .5f) * .3f + row * .15f, .4f, -.95f - row * .5f), new Vector3(.04f, .62f, .04f), steel, false, Quaternion.Euler(18f, 0f, 0f)); } } Transform roll = SimKit.Group("Roller", l, new Vector3(0f, .22f, -1.9f)); SimKit.Cyl("Core", roll, Vector3.zero, .12f, w, dark, false, Quaternion.Euler(0f, 0f, 90f)); for (int i = 0; i < 8; i++) { Quaternion q = Quaternion.Euler(i * 45f, 0f, 0f); SimKit.Box("Bar", roll, q * new Vector3(0f, .2f, 0f), new Vector3(w, .03f, .05f), steel, false, q); } _spin.Add((roll, Vector3.right, 260f)); Dust(new Vector3(0f, .12f, -2f), soil, w); break; }
                case "seeder": { SimKit.Box("Hopper", l, new Vector3(0f, 1.15f, -1f), new Vector3(w, .5f, .55f), red); SimKit.Box("Lid", l, new Vector3(0f, 1.42f, -1f), new Vector3(w + .06f, .05f, .6f), dark); int n = Mathf.RoundToInt(w / .3f); for (int i = 0; i < n; i++) { float x = (i - (n - 1) * .5f) * .3f; SimKit.Cyl("Tube", l, new Vector3(x, .6f, -1.1f), .025f, .75f, dark, false, Quaternion.Euler(10f, 0f, 0f)); Transform disc = SimKit.Group("Disc", l, new Vector3(x, .2f, -1.25f)); SimKit.Cyl("Blade", disc, Vector3.zero, .19f, .02f, steel, false, Quaternion.Euler(0f, 0f, 90f)); SimKit.Box("Mark", disc, new Vector3(.012f, .08f, 0f), new Vector3(.012f, .16f, .03f), dark); if (i % 2 == 0) _spin.Add((disc, Vector3.right, 300f)); } Dust(new Vector3(0f, .1f, -1.5f), soil, w); break; }
                case "spreader": { SimKit.Box("Frame", l, new Vector3(0f, .6f, -.75f), new Vector3(1.2f, .1f, .9f), dark); Transform cone = SimKit.Group("Cone", l, new Vector3(0f, 1f, -.85f)); for (int i = 0; i < 4; i++) SimKit.Box("Wall", cone, Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, .1f, .42f), new Vector3(1.1f, .8f, .05f), red, false, Quaternion.Euler(0f, i * 90f, 0f) * Quaternion.Euler(-24f, 0f, 0f)); SimKit.Box("Load", cone, new Vector3(0f, .38f, 0f), new Vector3(.95f, .08f, .95f), M(.75f, .72f, .64f, .1f, 0f)); Transform disc = SimKit.Group("Spinner", l, new Vector3(0f, .5f, -1.1f)); SimKit.Cyl("Plate", disc, Vector3.zero, .32f, .04f, steel); for (int i = 0; i < 4; i++) SimKit.Box("Vane", disc, Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, .05f, .16f), new Vector3(.03f, .08f, .3f), steel, false, Quaternion.Euler(0f, i * 90f, 0f)); _spin.Add((disc, Vector3.up, 900f)); for (int i = 0; i < 5; i++) Spray(new Vector3(0f, .55f, -1.2f), (i - 2) * 36f, new Color(.85f, .83f, .75f, .9f), 6f, .05f); break; }
                case "sprayer": { SimKit.Cyl("Tank", l, new Vector3(0f, 1.15f, -1f), .48f, 1.4f, M(.85f, .87f, .82f, .5f, 0f), false, Quaternion.Euler(0f, 0f, 90f)); SimKit.Box("Boom", l, new Vector3(0f, .7f, -1.5f), new Vector3(w, .06f, .06f), p); foreach (float x in new[] { -1f, 1f }) SimKit.Box("Stay", l, new Vector3(x * w * .22f, .95f, -1.4f), new Vector3(w * .46f, .04f, .04f), p, false, Quaternion.Euler(0f, 0f, -x * 11f)); for (int i = 0; i < 7; i++) { Transform g = SimKit.Group("Nozzle", l, new Vector3((i - 3f) * w / 7f, .66f, -1.5f)); ParticleSystem s = SimSpray.Create("Mist", g, new Color(.85f, .95f, .9f, .3f), 2.4f, .2f, 32f, .4f, .6f); s.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); _dust.Add(s); } break; }
                case "mower": { SimKit.Box("Deck", l, new Vector3(0f, .38f, -1.1f), new Vector3(w, .14f, .95f), red); SimKit.Box("Skirt", l, new Vector3(0f, .24f, -.62f), new Vector3(w, .2f, .04f), dark); int n = Mathf.RoundToInt(w / .8f); for (int i = 0; i < n; i++) { Transform d = SimKit.Group("Drum", l, new Vector3((i - (n - 1) * .5f) * .8f, .24f, -1.1f)); SimKit.Cyl("Plate", d, Vector3.zero, .3f, .03f, steel); SimKit.Box("Blade", d, Vector3.zero, new Vector3(.78f, .02f, .08f), steel); _spin.Add((d, Vector3.up, 1100f)); } Dust(new Vector3(0f, .25f, -1.7f), new Color(.45f, .6f, .25f, .7f), w); break; }
                case "baler": { SimKit.Box("Chamber", l, new Vector3(0f, 1f, -2.6f), new Vector3(1.5f, 1.1f, 2f), red); SimKit.Box("Chute", l, new Vector3(0f, .75f, -4f), new Vector3(1.1f, .6f, .9f), dark); Pole(2f); Transform pick = SimKit.Group("Pickup", l, new Vector3(0f, .3f, -1.4f)); SimKit.Cyl("Core", pick, Vector3.zero, .14f, w * .8f, dark, false, Quaternion.Euler(0f, 0f, 90f)); for (int i = 0; i < 24; i++) { Quaternion q = Quaternion.Euler(i * 45f, 0f, 0f); SimKit.Box("Tooth", pick, new Vector3((i % 8 - 3.5f) * w * .1f, 0f, 0f) + q * new Vector3(0f, .2f, 0f), new Vector3(.02f, .22f, .02f), steel, false, q); } _spin.Add((pick, Vector3.right, 340f)); _fill = SimKit.Group("Bales", l, new Vector3(0f, 1.55f, -2.6f)); for (int i = 0; i < 6; i++) SimKit.Box("Bale", _fill, new Vector3((i % 2 - .5f) * .72f, .22f, (i / 2 - 1) * .66f), new Vector3(.68f, .42f, .6f), M(.74f, .62f, .32f, .1f, 0f)); foreach (float x in new[] { -.95f, .95f }) Tyre(l, new Vector3(x, .45f, -2.8f), .45f, .3f, false, p); _pole = 2.8f; Dust(new Vector3(0f, .5f, -1.4f), new Color(.75f, .65f, .35f, .5f), w * .6f); break; }
                case "harvester": { SimKit.Box("Frame", l, new Vector3(0f, .85f, -2f), new Vector3(1.7f, .14f, 3f), p); Pole(1.2f); SimKit.Box("Belt", l, new Vector3(0f, .75f, -1.6f), new Vector3(1.3f, .08f, 2f), dark, false, Quaternion.Euler(-26f, 0f, 0f)); Transform sieve = SimKit.Group("Digger", l, new Vector3(0f, .25f, -.9f)); for (int i = 0; i < 9; i++) SimKit.Box("Tine", sieve, new Vector3((i - 4f) * .19f, 0f, 0f), new Vector3(.05f, .05f, .7f), steel, false, Quaternion.Euler(28f, 0f, 0f)); SimKit.Box("Bin", l, new Vector3(0f, 1.25f, -3f), new Vector3(1.8f, .7f, 1.5f), red); _fill = SimKit.Group("Roots", l, new Vector3(0f, 1.62f, -3f)); for (int i = 0; i < 16; i++) SimKit.Ball("Root", _fill, new Vector3((i % 4 - 1.5f) * .4f, .06f + i % 3 * .05f, (i / 4 - 1.5f) * .33f), Vector3.one * .28f, M(.66f, .5f, .3f, .1f, 0f)); foreach (float x in new[] { -1f, 1f }) Tyre(l, new Vector3(x, .45f, -2.9f), .45f, .3f, false, p); _pole = 2.9f; Dust(new Vector3(0f, .2f, -1.1f), soil, 1.4f); break; }
                case "trailer": case "tanker":
                {
                    Pole(1.1f); SimKit.Box("Chassis", l, new Vector3(0f, .72f, -2.7f), new Vector3(1.1f, .14f, 3.4f), dark); foreach (float x in new[] { -.95f, .95f }) foreach (float z in new[] { -2.4f, -3.4f }) Tyre(l, new Vector3(x, .4f, z), .4f, .26f, false, p); _pole = 2.9f;
                    if (Def.look == "trailer") { SimKit.Box("Bed", l, new Vector3(0f, .86f, -2.8f), new Vector3(2f, .1f, 3.6f), wood); foreach (float x in new[] { -1f, 1f }) SimKit.Box("Side", l, new Vector3(x, 1.2f, -2.8f), new Vector3(.07f, .65f, 3.6f), red); foreach (float z in new[] { -1f, -4.6f }) SimKit.Box("Gate", l, new Vector3(0f, 1.2f, z), new Vector3(2f, .65f, .07f), red); _fill = SimKit.Group("Cargo", l, new Vector3(0f, .92f, -2.8f)); SimKit.Box("Heap", _fill, new Vector3(0f, .25f, 0f), new Vector3(1.9f, .5f, 3.5f), M(.8f, .66f, .32f, .1f, 0f)); SimKit.Ball("HeapTop", _fill, new Vector3(0f, .48f, 0f), new Vector3(1.8f, .6f, 3.3f), M(.8f, .66f, .32f, .1f, 0f)); }
                    else { SimKit.Cyl("Tank", l, new Vector3(0f, 1.55f, -2.8f), .8f, 3.2f, M(.18f, .45f, .62f, .6f), false, Quaternion.Euler(90f, 0f, 0f)); SimKit.Box("SprayBar", l, new Vector3(0f, .75f, -4.6f), new Vector3(2.6f, .08f, .08f), dark); for (int i = 0; i < 5; i++) Spray(new Vector3((i - 2f) * .55f, .75f, -4.65f), (i - 2f) * 17f, new Color(.8f, .9f, 1f, .5f), 4.2f); } break;
                }
            }
            var box = gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(0f, .8f, Towed ? -2.8f : -1.1f); box.size = new Vector3(Mathf.Min(w, 3f), 1.3f, Towed ? 3.6f : 1.3f);
        }

        private void Pole(float length) { SimKit.Box("DrawPole", Lift, new Vector3(0f, .55f, -length * .5f), new Vector3(.1f, .1f, length), M(.13f, .13f, .14f)); }
        private void Dust(Vector3 at, Color c, float width) { ParticleSystem d = SimSpray.Create("Dust", Lift, c, 1.1f, .5f, 50f, 1.1f, .12f); d.transform.localPosition = at; d.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f); var s = d.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(width, .1f, .1f); _dust.Add(d); }
        private void Spray(Vector3 at, float yaw, Color c, float speed, float size = .12f) { ParticleSystem d = SimSpray.Create("Spray", Lift, c, speed, size, 9f, .7f, 1f); d.transform.localPosition = at; d.transform.localRotation = Quaternion.Euler(-18f, 180f + yaw, 0f); _dust.Add(d); }

        // --- Running ------------------------------------------------------------------------------------------------------

        /// <summary>Called for each frame in which at least one cell was worked.</summary>
        public void Working() => _working = .35f;
        public bool IsWorking => _working > 0f; public float LiftNow => _down;

        private void LateUpdate()
        {
            float dt = Time.deltaTime; if (Data == null || dt <= 0f) return; float dist = Vector3.Dot(transform.position - _last, transform.forward); _last = transform.position; _working -= dt;
            _down = Mathf.MoveTowards(_down, Lowered || !Def.Vehicle && Puller == null ? 1f : 0f, dt * 1.6f); bool raised = Def.kind == "combine" || !Def.Vehicle && !Towed && Puller != null; Lift.localPosition = new Vector3(0f, raised ? (1f - _down) * .42f : 0f, 0f); if (Def.kind == "combine") Lift.localRotation = Quaternion.identity;
            foreach ((Transform t, float radius, bool steer) in _wheels) { t.Rotate(dist / Mathf.Max(.1f, radius) * Mathf.Rad2Deg, 0f, 0f, Space.Self); if (steer) t.parent.localRotation = Quaternion.Euler(0f, Auto || Car == null ? 0f : Car.SteerAngle, 0f); }
            bool on = Lowered && _down > .8f && Mathf.Abs(dist) / dt > .15f || Lowered && Def.kind == "combine"; bool live = _working > 0f; foreach ((Transform t, Vector3 axis, float speed) in _spin) if (on || live) t.Rotate(axis * (speed * dt), Space.Self);
            foreach (ParticleSystem p in _dust) SimSpray.Rate(p, live ? 45f : 0f); if (_noise != null) _noise.volume = Mathf.MoveTowards(_noise.volume, live ? .3f : 0f, dt * 1.5f); if (_exhaust != null) SimSpray.Rate(_exhaust, Auto || Car != null && Car.IsPlayerDriving ? 14f : 0f);
            if (_fill != null) { float f = Mathf.Clamp01(Load); _fill.gameObject.SetActive(f > .01f); _fill.localScale = Def.look == "trailer" || Def.look == "combine" ? new Vector3(1f, Mathf.Lerp(.15f, 1f, f), 1f) : Vector3.one; if (_fill.childCount > 3) for (int i = 0; i < _fill.childCount; i++) _fill.GetChild(i).gameObject.SetActive(i < Mathf.CeilToInt(f * _fill.childCount)); }
            if (_driver != null && Car.IsPlayerDriving) _driver.position = transform.TransformPoint(_seat + new Vector3(0f, .2f, 0f));
            if (Car != null && (_hide -= dt) <= 0f) { _hide = 1.5f; Hide(); }
            if (Puller != null) Follow();
        }

        private void Follow()
        {
            Vector3 hitch = Puller.Hitch; hitch.y = Puller.transform.position.y; if (!Towed) { transform.SetPositionAndRotation(hitch, Puller.transform.rotation); return; }
            // The axle is dragged behind the hitch: it only ever rolls towards it.
            Vector3 axle = transform.position - transform.forward * _pole, d = hitch - axle; d.y = 0f; if (d.sqrMagnitude < .01f) d = Puller.transform.forward; Vector3 dir = d.normalized, ahead = Puller.transform.forward; ahead.y = 0f; float off = Vector3.SignedAngle(ahead, dir, Vector3.up); if (Mathf.Abs(off) > 72f) dir = Quaternion.Euler(0f, Mathf.Sign(off) * 72f, 0f) * ahead.normalized; transform.SetPositionAndRotation(hitch, Quaternion.LookRotation(dir));
        }

        public void Hook(AgroMachineView tool) { Tool = tool; tool.Puller = this; Data.attached = tool.Data.uid.ToString(); tool.Solid(false); if (tool.Towed) { tool.transform.SetPositionAndRotation(Hitch - Vector3.up * .55f, transform.rotation); } }
        public AgroMachineView Unhook() { AgroMachineView t = Tool; Tool = null; Lowered = false; Data.attached = ""; if (t != null) { t.Puller = null; t.Lowered = false; t.Solid(true); Vector3 p = t.transform.position; p.y = -.05f; t.transform.position = p; } return t; }
        private void Solid(bool on) { foreach (Collider c in _solid) if (c != null) c.enabled = on; }

        /// <summary>A hired operator moves the machine; physics are off meanwhile.</summary>
        public void SetAuto(bool on)
        {
            if (Auto == on || Car == null) return; Auto = on; Car.enabled = !on; if (on && !_rb.isKinematic) { _rb.linearVelocity = _rb.angularVelocity = Vector3.zero; } _rb.isKinematic = on; _rb.interpolation = on ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate; /* else physics writes the old pose back over the driven one */ if (_driver != null) _driver.gameObject.SetActive(on); if (on && _driver != null) _driver.position = transform.TransformPoint(_seat + new Vector3(0f, .2f, 0f)); if (!on) { _rb.WakeUp(); if (Tool == null) Lowered = false; }
        }
    }
}
