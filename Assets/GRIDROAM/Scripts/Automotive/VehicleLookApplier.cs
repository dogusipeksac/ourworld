using System;
using OurWorld.Core;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Paint that goes beyond the eight stock colours: free RGB, metallic, gloss and a pearl coat.</summary>
    public static class VehicleLookApplier
    {
        private static readonly int Base = Shader.PropertyToID("_BaseColor"), Metallic = Shader.PropertyToID("_Metallic"), Smooth = Shader.PropertyToID("_Smoothness"), Emission = Shader.PropertyToID("_EmissionColor");

        private static readonly System.Collections.Generic.HashSet<int> Touched = new System.Collections.Generic.HashSet<int>();

        private static void Paint(SedanVehicleController car, Color c, float metallic, float smooth)
        {
            foreach (Renderer r in car.BodyVisualRoot.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.materials)
                    if (IsPaint(r, m)) { m.SetColor(Base, c); m.SetFloat(Metallic, metallic); m.SetFloat(Smooth, smooth); if (m.HasProperty(Emission)) m.SetColor(Emission, Color.black); }
        }

        public static bool IsPaint(Renderer r, Material m)
        {
            if (m == null) return false;
            string n = r.gameObject.name, mn = m.name;
            foreach (string skip in new[] { "Glass", "Window", "light", "Reverse", "Wheel", "Spoiler", "RoofRack", "SportExhaust", "Neon", "Driver", "VipLuxury", "Dirt", "Decal", "BodyPart" })
                if (n.IndexOf(skip, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // One mesh carries paint, trim, chrome and glass as separate materials, all named after the car.
            foreach (string other in new[] { "Trim", "Glass", "Chrome", "Light", "Rubber", "Char_" })
                if (mn.IndexOf(other, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            foreach (string paint in new[] { "Paint", "Body", "Sedan", "MAT_Car" })
                if (mn.IndexOf(paint, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static readonly Color[] Film = { Color.clear, new Color(.18f, .24f, .30f, .72f), new Color(.08f, .10f, .14f, .88f), new Color(.02f, .03f, .04f, .96f) };
        private static readonly System.Collections.Generic.Dictionary<Renderer, Color> ClearGlass = new System.Collections.Generic.Dictionary<Renderer, Color>();

        /// <summary>Window film on the glass of the body mesh; level 0 gives the factory glass back.</summary>
        private static void Glass(SedanVehicleController car, int level)
        {
            foreach (Renderer r in car.BodyVisualRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("BodyPart")) continue;
                int slot = Array.FindIndex(r.sharedMaterials, m => m != null && m.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 && m.HasProperty(Base));
                if (slot < 0 || level <= 0 && !ClearGlass.ContainsKey(r)) continue;
                Material glass = r.materials[slot];
                if (!ClearGlass.ContainsKey(r)) ClearGlass[r] = glass.GetColor(Base);
                bool clear = glass.HasProperty("_Surface") && glass.GetFloat("_Surface") > 0f;
                glass.SetColor(Base, level <= 0 ? ClearGlass[r] : clear ? Film[Mathf.Min(level, 3)] : Color.Lerp(ClearGlass[r], Color.black, .3f * level));
            }
        }

        public static void Apply(SedanVehicleController car, VehicleRecord rec)
        {
            if (car == null || rec == null || car.BodyVisualRoot == null) return;
            VehicleLook l = rec.look;
            // Going back to a car's factory colour or clear glass is not something the older code does.
            bool factory = !l.customPaint && l.paint < 0;
            if (l.customPaint) Touched.Add(car.GetInstanceID());
            else if (factory && Touched.Contains(car.GetInstanceID())) Paint(car, new Color(.14f, .56f, .58f), .22f, .84f);
            BodyParts.Apply(car, l);
            foreach (Renderer r in car.BodyVisualRoot.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Body" && r.sharedMaterial && r.sharedMaterial.HasProperty("_Pearl"))
                {
                    r.SetPropertyBlock(null, 0);
                    r.material.SetFloat("_Pearl", l.customPaint ? l.pearl : 0);
                    r.material.SetColor(Emission, Color.black);
                }
            Glass(car, l.tint);
            if (l.customPaint)
                foreach (Renderer r in car.BodyVisualRoot.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = r.materials;
                    foreach (Material m in mats)
                    {
                        if (!IsPaint(r, m)) continue;
                        var c = new Color(l.r, l.g, l.b);
                        if (m.HasProperty(Base)) m.SetColor(Base, c);
                        if (m.HasProperty(Metallic)) m.SetFloat(Metallic, l.metallic);
                        if (m.HasProperty(Smooth)) m.SetFloat(Smooth, l.smoothness);
                        if (!m.HasProperty("_Pearl") && m.HasProperty(Emission) && l.pearl > 0f) { m.EnableKeyword("_EMISSION"); Color.RGBToHSV(c, out float h, out float s, out float v); m.SetColor(Emission, Color.HSVToRGB(Mathf.Repeat(h + .12f, 1f), s * .6f, v) * (.10f * l.pearl)); }
                    }
                    r.materials = mats;
                }
            VehicleSurface.For(car)?.SetDecal(l);
        }
    }
}
