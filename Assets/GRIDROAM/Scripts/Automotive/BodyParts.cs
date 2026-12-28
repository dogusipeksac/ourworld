using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Bolt-on parts that follow the shape of each car: positions come from rays against its real body.</summary>
    public static class BodyParts
    {
        private const string Root = "BodyPart_Custom", Rim = "BodyPart_Rim";
        private static readonly Color[] Cabin = { Color.clear, new Color(.62f, .1f, .1f), new Color(.72f, .5f, .28f), new Color(.86f, .84f, .78f) };

        private static float Top(SedanVehicleController car, float x, float z, float fallback)
        {
            Transform t = car.transform;
            return VehicleRay.Hit(t, t.TransformPoint(new Vector3(x, 2.6f, z)), -t.up, 2.4f, out Vector3 p, out _) ? t.InverseTransformPoint(p).y : fallback;
        }

        public static void Apply(SedanVehicleController car, VehicleLook l)
        {
            Transform old = car.BodyVisualRoot.Find(Root);
            if (old != null) { old.name = "BodyPart_Old"; old.gameObject.SetActive(false); Object.Destroy(old.gameObject); }
            Transform t = car.transform;
            Transform g = new GameObject(Root).transform;
            g.SetPositionAndRotation(t.position, t.rotation); g.SetParent(car.BodyVisualRoot, true);
            Color paint = l.customPaint ? new Color(l.r, l.g, l.b) : l.paint >= 0 && l.paint < SedanVehicleController.TuningPaintColors.Length ? SedanVehicleController.TuningPaintColors[l.paint] : new Color(.14f, .56f, .58f);
            Material body = SimKit.Mat(paint, .8f, l.customPaint ? l.metallic : .22f), carbon = SimKit.Mat(new Color(.07f, .08f, .09f), .7f, .3f), steel = SimKit.Mat(new Color(.82f, .84f, .88f), .92f, .9f), blue = SimKit.Mat(new Color(.3f, .42f, .78f), .9f, .85f), yellow = SimKit.Mat(new Color(.93f, .74f, .1f), .4f);
            if (l.wing > 0)
            {
                float y = Top(car, 0f, -1.92f, .9f), h = l.wing == 1 ? .16f : .36f;
                foreach (float x in new[] { -.52f, .52f }) SimKit.Box("BodyPart_Strut", g, new Vector3(x, y + h * .5f, -1.92f), new Vector3(.03f, h, .16f), carbon);
                SimKit.Box("BodyPart_Wing", g, new Vector3(0f, y + h, -1.96f), new Vector3(l.wing == 1 ? 1.36f : 1.62f, .035f, .3f), l.wing == 1 ? body : carbon, false, Quaternion.Euler(-7f, 0f, 0f));
                if (l.wing == 2) foreach (float x in new[] { -.82f, .82f }) SimKit.Box("BodyPart_EndPlate", g, new Vector3(x, y + h - .03f, -1.96f), new Vector3(.02f, .2f, .36f), carbon);
            }
            if (l.scoop > 0)
            {
                float y = Top(car, 0f, 1.35f, .86f), front = Top(car, 0f, 1.6f, .84f), back = Top(car, 0f, 1.1f, .88f);
                Quaternion tilt = Quaternion.Euler(Mathf.Atan2(back - front, .5f) * Mathf.Rad2Deg, 0f, 0f);
                if (l.scoop == 1) { SimKit.Box("BodyPart_Scoop", g, new Vector3(0f, y + .045f, 1.35f), new Vector3(.46f, .09f, .5f), body, false, tilt); SimKit.Box("BodyPart_ScoopMouth", g, new Vector3(0f, front + .05f, 1.605f), new Vector3(.38f, .055f, .02f), carbon); }
                else foreach (float x in new[] { -.36f, .36f }) for (int i = 0; i < 3; i++) SimKit.Box("BodyPart_Vent", g, new Vector3(x, Top(car, x, 1.2f + i * .12f, y) + .006f, 1.2f + i * .12f), new Vector3(.3f, .018f, .05f), carbon, false, tilt);
            }
            if (l.fender > 0)
                foreach (float z in new[] { 1.38f, -1.32f }) foreach (float side in new[] { -1f, 1f })
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.Lerp(12f, 168f, i / 6f) * Mathf.Deg2Rad;
                        SimKit.Box("BodyPart_Flare", g, new Vector3(side * .93f, .36f + Mathf.Sin(a) * .42f, z + Mathf.Cos(a) * .42f), new Vector3(l.fender == 1 ? .07f : .13f, .06f, .21f), l.fender == 1 ? body : carbon, false, Quaternion.Euler(90f - a * Mathf.Rad2Deg, 0f, 0f));
                    }
            if (l.tips > 0)
                foreach (float x in l.tips == 1 ? new[] { -.55f, .55f } : new[] { -.09f, .09f })
                    SimKit.Cyl("BodyPart_Tip", g, new Vector3(x, .29f, -Reach(car, -1f, x) + .16f), .055f, .46f, /* runs in under the bumper: a short tip hung in the air behind it */ l.tips == 1 ? steel : blue, false, Quaternion.Euler(90f, 0f, 0f));
            if (l.mirror > 0) foreach (float x in new[] { -1f, 1f }) SimKit.Ball("BodyPart_Mirror", g, new Vector3(x * .97f, .98f, .62f), new Vector3(.2f, .14f, .13f), l.mirror == 1 ? carbon : steel);
            if (l.cage)
            {
                float roof = Mathf.Min(1.36f, Top(car, 0f, -.3f, 1.4f) - .07f);
                foreach (float x in new[] { -.52f, .52f })
                {
                    SimKit.Cyl("BodyPart_Cage", g, new Vector3(x, (roof + .35f) * .5f, -.62f), .022f, roof - .35f, yellow);
                    SimKit.Cyl("BodyPart_Cage", g, new Vector3(x, (roof + .4f) * .5f, -1f), .02f, Mathf.Sqrt((roof - .4f) * (roof - .4f) + .56f), yellow, false, Quaternion.Euler(-Mathf.Atan2(.75f, roof - .4f) * Mathf.Rad2Deg, 0f, 0f));
                }
                SimKit.Cyl("BodyPart_Cage", g, new Vector3(0f, roof, -.62f), .022f, 1.06f, yellow, false, Quaternion.Euler(0f, 0f, 90f));
                SimKit.Cyl("BodyPart_Cage", g, new Vector3(0f, .86f, -.62f), .02f, 1.2f, yellow, false, Quaternion.Euler(0f, 0f, 62f));
            }
            if (l.seats || l.cabin > 0)
            {
                Material trim = SimKit.Mat(l.cabin > 0 ? Cabin[l.cabin] : new Color(.1f, .1f, .12f), .2f), belt = SimKit.Mat(new Color(.75f, .1f, .1f), .2f);
                foreach (float x in new[] { -.38f, .38f })
                {
                    SimKit.Box("BodyPart_SeatBack", g, new Vector3(x, .84f, -.5f), new Vector3(.4f, .62f, .1f), trim, false, Quaternion.Euler(-12f, 0f, 0f));
                    SimKit.Box("BodyPart_SeatBase", g, new Vector3(x, .5f, -.24f), new Vector3(.42f, .1f, .46f), trim);
                    if (!l.seats) continue;
                    foreach (float s in new[] { -.2f, .2f }) SimKit.Box("BodyPart_Bolster", g, new Vector3(x + s, .86f, -.44f), new Vector3(.06f, .5f, .18f), trim, false, Quaternion.Euler(-12f, 0f, 0f));
                    foreach (float s in new[] { -.08f, .08f }) SimKit.Box("BodyPart_Harness", g, new Vector3(x + s, .84f, -.435f), new Vector3(.045f, .58f, .012f), belt, false, Quaternion.Euler(-12f, 0f, 0f));
                }
                SimKit.Box("BodyPart_Dash", g, new Vector3(0f, .905f, .74f), new Vector3(1.2f, .03f, .14f), trim);
            }
            foreach (Renderer r in car.BodyVisualRoot.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("Taillight") || r.name.Contains("TailLight"))
                    foreach (Material m in r.materials) if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", l.tail == 1 ? new Color(.2f, .03f, .03f) : l.tail == 2 ? new Color(1f, .35f, .3f) : new Color(.75f, .06f, .05f));
            CabinParts.Apply(car, l, g);
            Rims(car, l);
            VehicleSurface.For(car)?.WheelsChanged();
        }

        /// <summary>Distance from the car's centre to its bumper at exhaust height.</summary>
        private static float Reach(SedanVehicleController car, float dir, float x)
        {
            Transform t = car.transform;
            return VehicleRay.Hit(t, t.TransformPoint(new Vector3(x, .42f, dir * 3.5f)), t.forward * -dir, 3f, out Vector3 p, out _) ? Mathf.Abs(t.InverseTransformPoint(p).z) : 2.05f;
        }

        private static void Rims(SedanVehicleController car, VehicleLook l)
        {
            if (car.TryGetComponent(out VehicleRig rig))
            {
                rig.Fit(rig.Style, l);
                return;
            }
            Color c = l.rim >= 0 && l.rim < SedanVehicleController.TuningRimColors.Length ? SedanVehicleController.TuningRimColors[l.rim] : Color.gray;
            int index = 0;
            foreach (Transform w in car.WheelVisuals.ToArray())
            {
                float side = index++ % 2 == 0 ? -1f : 1f;
                if (w == null) continue;
                Transform old = w.Find(Rim);
                if (old != null) { old.name = "BodyPart_Old"; old.gameObject.SetActive(false); Object.Destroy(old.gameObject); }
                WheelStock stock = w.GetComponent<WheelStock>();
                if (stock == null) { stock = w.gameObject.AddComponent<WheelStock>(); stock.Scale = w.localScale; }
                // Tyre and rim width: outwards along the axle, the radius stays the one the physics uses.
                float wide = 1f + .09f * l.tyreWidth + .03f * l.rimWidth, big = 1f + .075f * l.rimSize;
                w.localScale = Vector3.Scale(stock.Scale, new Vector3(wide, 1f, 1f));
                if (l.rimDesign <= 0 && l.rimSize <= 0 && l.rimWidth <= 0) continue;
                Transform g = new GameObject(Rim).transform;
                g.SetPositionAndRotation(w.position, car.transform.rotation); g.SetParent(w, true);
                Material m = SimKit.Mat(c, .8f, .7f), dark = SimKit.Mat(new Color(.05f, .05f, .06f), .3f);
                float x = side * (.115f * wide - .012f * l.rimWidth); // a wider rim is dished deeper
                Quaternion flat = Quaternion.Euler(0f, 0f, 90f);
                SimKit.Cyl("BodyPart_Dish", g, new Vector3(x, 0f, 0f), .225f * big, .012f, dark, false, flat);
                SimKit.Cyl("BodyPart_Hub", g, new Vector3(x + side * .014f, 0f, 0f), .045f, .03f, m, false, flat);
                int n = l.rimDesign switch { 0 => 8, 1 => 5, 2 => 12, _ => 3 };
                for (int i = 0; i < n; i++)
                {
                    float a = i * 360f / n; Quaternion q = Quaternion.Euler(a, 0f, 0f);
                    SimKit.Box("BodyPart_Spoke", g, new Vector3(x + side * .012f, 0f, 0f) + q * new Vector3(0f, .125f * big, 0f), new Vector3(.02f, .2f * big, l.rimDesign switch { 0 => .034f, 1 => .05f, 2 => .018f, _ => .15f }), m, false, q);
                }
                for (int i = 0; i < 16; i++) { Quaternion q = Quaternion.Euler(i * 22.5f, 0f, 0f); SimKit.Box("BodyPart_Lip", g, new Vector3(x + side * .01f, 0f, 0f) + q * new Vector3(0f, .222f * big, 0f), new Vector3(.024f + .012f * l.rimWidth, .018f, .092f * big), m, false, q); }
            }
        }
    }

    /// <summary>Remembers the factory scale of a wheel.</summary>
    public sealed class WheelStock : MonoBehaviour { public Vector3 Scale = Vector3.one; }
}
