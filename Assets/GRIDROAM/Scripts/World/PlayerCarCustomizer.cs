using System;
using OurWorld.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Applies permanent player-owned car visual customizations stored in <see cref="SaveData"/>
    /// (paint, rims, neon underglow, lowered stance, dark window tint).
    /// </summary>
    public static class PlayerCarCustomizer
    {
        public static readonly Color[] PaintColors =
        {
            new Color(0.78f, 0.14f, 0.16f), // 0: Kırmızı
            new Color(0.14f, 0.34f, 0.72f), // 1: Gece Mavisi
            new Color(0.12f, 0.56f, 0.42f), // 2: Zümrüt
            new Color(0.92f, 0.68f, 0.16f), // 3: Altın Sarı
            new Color(0.14f, 0.15f, 0.17f), // 4: Mat Siyah
            new Color(0.90f, 0.91f, 0.93f), // 5: İnci Beyaz
        };

        public static readonly string[] PaintNamesTr = { "Kırmızı", "Mavi", "Zümrüt", "Sarı", "Siyah", "Beyaz" };

        public static readonly Color[] RimColors =
        {
            new Color(0.84f, 0.86f, 0.90f), // 0: Parlak Gümüş
            new Color(0.95f, 0.78f, 0.30f), // 1: Altın Alaşım
            new Color(0.10f, 0.10f, 0.11f), // 2: Mat Siyah
        };

        public static readonly string[] RimNamesTr = { "Gümüş", "Altın", "Mat Siyah" };

        public static readonly Color[] NeonColors =
        {
            new Color(0.12f, 0.92f, 1.00f), // 0: Turkuaz
            new Color(1.00f, 0.18f, 0.24f), // 1: Kırmızı
            new Color(0.74f, 0.24f, 1.00f), // 2: Mor
            new Color(0.22f, 0.98f, 0.42f), // 3: Yeşil
        };

        public static readonly string[] NeonNamesTr = { "Turkuaz", "Kırmızı", "Mor", "Yeşil" };

        private sealed class LoweredStanceAnchor : MonoBehaviour
        {
            public float OriginalLocalY;
            public bool Initialized;
        }

        public static void ApplyTo(GameObject car)
        {
            if (car == null) return;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;

            var slots = new System.Collections.Generic.List<Finish>();
            Collect(car, slots);
            if ((uint)d.playerCarPaintIdx < PaintColors.Length)
                Apply(slots, Surface.Paint, PaintColors[d.playerCarPaintIdx], .90f, .38f);
            if ((uint)d.playerRimsIdx < RimColors.Length)
                Apply(slots, Surface.Rim, RimColors[d.playerRimsIdx], .85f, .90f);
            if (d.playerCarTinted)
                Apply(slots, Surface.Glass, new Color(.04f,.05f,.07f), .90f, .20f);

            // 4. Neon Underglow (4 emissive boxes beneath chassis)
            ApplyNeon(car.transform, d.playerNeonIdx);

            // 5. Lowered Stance (model localPosition.y - 0.07f, idempotent)
            ApplyLoweredStance(car.transform, d.playerCarLowered);
        }

        internal enum Surface { Paint, Rim, Glass }
        internal struct Finish
        {
            public Renderer renderer;
            public int index;
            public Surface surface;
        }

        // Blender sedans share one renderer across paint, windows and trim.
        internal static void Collect(GameObject car, System.Collections.Generic.List<Finish> slots)
        {
            slots.Clear();
            var materials = new System.Collections.Generic.List<Material>(8);
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.GetSharedMaterials(materials);
                for (int i=0;i<materials.Count;i++)
                {
                    if (!materials[i]) continue;
                    string name = materials[i].name;
                    bool Has(string key) => name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0;
                    Surface surface;
                    if (Has("Glass") || Has("Window")) surface = Surface.Glass;
                    else if (Has("Rim") || (Has("Chrome") && r.name.Contains("Wheel"))) surface = Surface.Rim;
                    else if (Has("Body") || Has("Paint") || name.StartsWith("MAT_Car_",StringComparison.OrdinalIgnoreCase)) surface = Surface.Paint;
                    else continue;
                    slots.Add(new Finish { renderer=r, index=i, surface=surface });
                }
            }
        }

        private static MaterialPropertyBlock block;
        internal static void Apply(System.Collections.Generic.List<Finish> slots, Surface surface, Color color, float smooth, float metallic)
        {
            block ??= new MaterialPropertyBlock();
            foreach (var slot in slots)
            {
                if (slot.surface != surface || !slot.renderer) continue;
                slot.renderer.GetPropertyBlock(block,slot.index);
                block.SetColor("_BaseColor",color);
                block.SetColor("_Color",color);
                block.SetFloat("_Smoothness",smooth);
                block.SetFloat("_Metallic",metallic);
                slot.renderer.SetPropertyBlock(block,slot.index);
            }
        }

        private static readonly Material[] _neonMatCache = new Material[8];

        private static void ApplyNeon(Transform carRoot, int neonIdx)
        {
            const string neonRootName = "PlayerCustomUnderglow";
            Transform existing = carRoot.Find(neonRootName);
            if (neonIdx < 0 || neonIdx >= NeonColors.Length)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }

            Material neonMat = neonIdx < _neonMatCache.Length ? _neonMatCache[neonIdx] : null;
            if (neonMat == null)
            {
                Color col = NeonColors[neonIdx];
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                neonMat = new Material(sh) { name = $"MAT_PlayerCustomNeon_{neonIdx}", color = col };
                if (neonMat.HasProperty("_BaseColor")) neonMat.SetColor("_BaseColor", col);
                neonMat.EnableKeyword("_EMISSION");
                neonMat.SetColor("_EmissionColor", col * 2.4f);
                if (neonIdx < _neonMatCache.Length) _neonMatCache[neonIdx] = neonMat;
            }

            if (existing == null)
            {
                GameObject root = new GameObject(neonRootName);
                root.transform.SetParent(carRoot, false);
                existing = root.transform;

                CreateNeonBox("NeonL", existing, new Vector3(-0.88f, 0.16f, 0f), new Vector3(0.08f, 0.05f, 3.1f), neonMat);
                CreateNeonBox("NeonR", existing, new Vector3( 0.88f, 0.16f, 0f), new Vector3(0.08f, 0.05f, 3.1f), neonMat);
                CreateNeonBox("NeonF", existing, new Vector3( 0f,    0.16f, 1.85f), new Vector3(1.5f, 0.05f, 0.08f), neonMat);
                CreateNeonBox("NeonB", existing, new Vector3( 0f,    0.16f,-1.85f), new Vector3(1.5f, 0.05f, 0.08f), neonMat);
            }
            else
            {
                existing.gameObject.SetActive(true);
                MeshRenderer[] mrs = existing.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] != null) mrs[i].sharedMaterial = neonMat;
                }
            }
        }

        private static void CreateNeonBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.Destroy(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void ApplyLoweredStance(Transform carRoot, bool lowered)
        {
            // Delegate to SedanVehicleController so stance drop has one source of truth (no double -15.4 cm drop).
            var sedan = carRoot.GetComponent<OurWorld.Vehicle.SedanVehicleController>();
            if (sedan != null && SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                sedan.ApplyTuningFromSave(SaveManager.Instance.Data);
                return;
            }
            Transform modelTf = FindVisualModelChild(carRoot);
            if (modelTf == null) return;

            LoweredStanceAnchor anchor = modelTf.GetComponent<LoweredStanceAnchor>();
            if (anchor == null) anchor = modelTf.gameObject.AddComponent<LoweredStanceAnchor>();
            if (!anchor.Initialized)
            {
                anchor.OriginalLocalY = modelTf.localPosition.y;
                anchor.Initialized = true;
            }

            Vector3 lp = modelTf.localPosition;
            lp.y = lowered ? (anchor.OriginalLocalY - 0.07f) : anchor.OriginalLocalY;
            modelTf.localPosition = lp;
        }

        private static Transform FindVisualModelChild(Transform carRoot)
        {
            Transform fallback = null;
            for (int i = 0; i < carRoot.childCount; i++)
            {
                Transform ch = carRoot.GetChild(i);
                if (ch == null || ch.name == "PlayerCustomUnderglow") continue;
                if (ch.GetComponentInChildren<Renderer>(true) == null) continue;
                if (ch.name.IndexOf("Model", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ch.name.IndexOf("Visual", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ch.name.IndexOf("Sedan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ch.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0)
                    return ch;
                if (fallback == null) fallback = ch;
            }
            return fallback;
        }
    }
}
