using OurWorld.Core;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Steering wheel, gear lever and instrument cluster. They sit where the car's own wheel sits, so the cockpit camera sees them.</summary>
    public static class CabinParts
    {
        private const string Wheel = "BodyPart_SteeringWheel";

        public static void Apply(SedanVehicleController car, VehicleLook l, Transform g)
        {
            Transform column = car.SteeringColumn;
            if (column == null) return;
            Transform old = column.Find(Wheel);
            if (old != null) { old.name = "BodyPart_Old"; old.gameObject.SetActive(false); Object.Destroy(old.gameObject); }
            foreach (Renderer r in column.GetComponentsInChildren<Renderer>(true)) if (!r.name.StartsWith("BodyPart")) r.forceRenderingOff = l.steering > 0;
            Material dark = SimKit.Mat(new Color(.06f, .06f, .07f), .25f), metal = SimKit.Mat(new Color(.75f, .77f, .8f), .85f, .8f), red = SimKit.Mat(new Color(.8f, .08f, .08f), .4f);
            Vector3 at = car.transform.InverseTransformPoint(column.position);
            if (l.steering > 0) Rim(column, l.steering, dark, metal, red);
            if (l.shifter > 0) Lever(g, l.shifter, new Vector3(at.x + .36f, at.y - .4f, at.z - .16f), dark, metal, red);
            if (l.gauges > 0) Dials(car, g, l.gauges, at, dark);
        }

        /// <summary>The disc lies across the column's own Y axis, which is the axis it turns about.</summary>
        private static void Rim(Transform column, int kind, Material dark, Material metal, Material red)
        {
            Transform w = SimKit.Group(Wheel, column, default, 180f); // the column's +Z points down at the driver's knees
            float radius = kind == 1 ? .165f : .175f, flat = kind == 1 ? -.125f : -1f, dish = kind == 2 ? .045f : 0f;
            const int n = 28;
            Vector3 P(int i) { float a = i * Mathf.PI * 2f / n; return new Vector3(Mathf.Sin(a) * radius, dish, Mathf.Max(flat, Mathf.Cos(a) * radius)); }
            for (int i = 0; i < n; i++)
            {
                Vector3 a = P(i), b = P(i + 1), d = b - a;
                if (d.sqrMagnitude < 1e-6f) continue;
                bool mark = i == 0 || i == n - 1;
                SimKit.Cyl("BodyPart_Grip", w, (a + b) * .5f, .0135f, d.magnitude + .006f, mark ? red : dark, false, Quaternion.FromToRotation(Vector3.up, d.normalized));
            }
            foreach (float deg in kind == 1 ? new[] { 90f, 180f, 270f } : new[] { 0f, 120f, 240f })
            {
                Quaternion q = Quaternion.Euler(0f, deg + (kind == 2 ? 180f : 0f), 0f);
                float reach = kind == 1 && deg == 180f ? .125f : radius;
                SimKit.Box("BodyPart_Arm", w, q * new Vector3(0f, dish * .5f, reach * .5f), new Vector3(kind == 1 ? .035f : .024f, .006f, reach), kind == 1 ? dark : metal, false, q * Quaternion.Euler(-Mathf.Atan2(dish, reach) * Mathf.Rad2Deg, 0f, 0f));
            }
            SimKit.Cyl("BodyPart_Boss", w, new Vector3(0f, .006f, 0f), .038f, .022f, kind == 1 ? dark : metal, false);
            SimKit.Cyl("BodyPart_Horn", w, new Vector3(0f, .019f, 0f), .022f, .008f, red, false);
        }

        private static void Lever(Transform g, int kind, Vector3 at, Material dark, Material metal, Material red)
        {
            SimKit.Box("BodyPart_ShiftBase", g, at, new Vector3(.12f, .04f, .18f), dark);
            float h = kind == 1 ? .16f : .27f;
            Quaternion lean = Quaternion.Euler(kind == 1 ? -8f : -14f, 0f, 0f);
            SimKit.Cyl("BodyPart_ShiftRod", g, at + lean * new Vector3(0f, h * .5f, 0f), .008f, h, metal, false, lean);
            Vector3 top = at + lean * new Vector3(0f, h, 0f);
            if (kind == 1) SimKit.Ball("BodyPart_ShiftKnob", g, top, Vector3.one * .05f, metal);
            else { SimKit.Cyl("BodyPart_ShiftGrip", g, top, .018f, .11f, dark, false, lean); SimKit.Cyl("BodyPart_ShiftCap", g, top + lean * new Vector3(0f, .058f, 0f), .019f, .008f, red, false, lean); }
        }

        private static void Dials(SedanVehicleController car, Transform g, int kind, Vector3 at, Material dark)
        {
            Color c = kind == 1 ? new Color(.95f, .96f, 1f) : kind == 2 ? new Color(1f, .18f, .1f) : new Color(.25f, .75f, 1f);
            // In front of the dashboard, wherever this car has it.
            Transform t = car.transform; float dash = VehicleRay.Hit(t, t.TransformPoint(new Vector3(at.x, at.y + .06f, at.z)), t.forward, .4f, out Vector3 hit, out _) ? t.InverseTransformPoint(hit).z : at.z + .12f;
            Transform pod = SimKit.Group("BodyPart_Gauges", g, new Vector3(at.x, at.y + .065f, Mathf.Clamp(dash - .06f, at.z, at.z + .14f)));
            pod.localRotation = Quaternion.Euler(18f, 0f, 0f);
            SimKit.Box("BodyPart_Hood", pod, new Vector3(0f, 0f, .03f), new Vector3(.31f, .15f, .05f), dark);
            CockpitDials d = pod.gameObject.AddComponent<CockpitDials>();
            Material face = SimKit.Mat(new Color(.03f, .03f, .04f), .2f), ink = SimKit.Mat(c, .3f, 0f, 1.1f), needle = SimKit.Mat(new Color(1f, .35f, .05f), .3f, 0f, 1.6f), hot = SimKit.Mat(new Color(1f, .1f, .08f), .3f, 0f, 1.4f);
            d.Car = car;
            d.Rev = Dial(pod, -.074f, 9, 7, face, ink, needle, hot);
            d.Speed = Dial(pod, .074f, 14, 99, face, ink, needle, hot);
            d.Text = SimKit.Sign("", pod, new Vector3(0f, -.045f, -.004f), 0f, .0042f, c);
            d.Light = SimKit.Cyl("BodyPart_ShiftLight", pod, new Vector3(0f, .055f, 0f), .009f, .006f, hot, false, Quaternion.Euler(90f, 0f, 0f));
        }

        private static Transform Dial(Transform pod, float x, int marks, int redFrom, Material face, Material ink, Material needle, Material hot)
        {
            Transform t = SimKit.Group("BodyPart_Dial", pod, new Vector3(x, 0f, 0f));
            SimKit.Cyl("BodyPart_Face", t, Vector3.zero, .064f, .006f, face, false, Quaternion.Euler(90f, 0f, 0f));
            for (int i = 0; i < marks; i++)
            {
                Quaternion q = Quaternion.Euler(0f, 0f, CockpitDials.Angle(i / (marks - 1f)));
                SimKit.Box("BodyPart_Mark", t, q * new Vector3(0f, .053f, -.005f), new Vector3(.004f, .013f, .002f), i >= redFrom ? hot : ink, false, q);
            }
            Transform hand = SimKit.Group("BodyPart_Hand", t, new Vector3(0f, 0f, -.007f));
            SimKit.Box("BodyPart_Needle", hand, new Vector3(0f, .02f, 0f), new Vector3(.004f, .054f, .002f), needle);
            SimKit.Cyl("BodyPart_Pin", hand, Vector3.zero, .008f, .005f, face, false, Quaternion.Euler(90f, 0f, 0f));
            return hand;
        }
    }

    /// <summary>Needles, gear and shift light read the running car.</summary>
    public sealed class CockpitDials : MonoBehaviour
    {
        public const float MaxRpm = 8000f, MaxSpeed = 260f;
        public SedanVehicleController Car;
        public Transform Rev, Speed;
        public TextMesh Text;
        public GameObject Light;
        private int _shown = -99;

        /// <summary>0 = lower left, 1 = lower right, over the top, as the driver sees it.</summary>
        public static float Angle(float share) => Mathf.Lerp(125f, -125f, Mathf.Clamp01(share));

        private void LateUpdate()
        {
            if (Car == null) return;
            Rev.localRotation = Quaternion.Euler(0f, 0f, Angle(Car.EngineRpm / MaxRpm));
            Speed.localRotation = Quaternion.Euler(0f, 0f, Angle(Car.SpeedKmh / MaxSpeed));
            bool shift = Car.EngineRpm > Car.UpshiftNow * .94f;
            if (Light.activeSelf != shift) Light.SetActive(shift);
            int key = Mathf.RoundToInt(Car.SpeedKmh) * 10 + Car.CurrentGear;
            if (key == _shown) return;
            _shown = key; Text.text = (Car.CurrentGear < 0 ? "R" : Car.CurrentGear == 0 ? "N" : Car.CurrentGear.ToString()) + "  " + Mathf.RoundToInt(Car.SpeedKmh);
        }
    }
}
