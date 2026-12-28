using UnityEngine;

namespace OurWorld.Vehicle
{
    public enum MarineStyle
    {
        Speedboat,
        Skiff,
        Sailboat,
        Trawler,
        Yacht,
        Gulet,
        Ferry,
        Cargo
    }

    public readonly struct MarineSpec
    {
        public readonly float length;
        public readonly float halfBeam;
        public readonly float airDraft;
        public readonly float minOffshore;
        public readonly float maxSpeed;
        public readonly float reverseSpeed;
        public readonly float accel;
        public readonly float turnRate;
        public readonly float camDist;
        public readonly float camHeight;
        public readonly float bridgeEyeOffsetY;
        public readonly Vector3 helmLocal;
        public readonly Vector3 hullColliderCenter;
        public readonly Vector3 hullColliderSize;
        public readonly string titleTr;
        public readonly string titleEn;

        public MarineSpec(
            float length,
            float halfBeam,
            float airDraft,
            float minOffshore,
            float maxSpeed,
            float reverseSpeed,
            float accel,
            float turnRate,
            float camDist,
            float camHeight,
            float bridgeEyeOffsetY,
            Vector3 helmLocal,
            Vector3 hullColliderCenter,
            Vector3 hullColliderSize,
            string titleTr,
            string titleEn)
        {
            this.length = length;
            this.halfBeam = halfBeam;
            this.airDraft = airDraft;
            this.minOffshore = minOffshore;
            this.maxSpeed = maxSpeed;
            this.reverseSpeed = reverseSpeed;
            this.accel = accel;
            this.turnRate = turnRate;
            this.camDist = camDist;
            this.camHeight = camHeight;
            this.bridgeEyeOffsetY = bridgeEyeOffsetY;
            this.helmLocal = helmLocal;
            this.hullColliderCenter = hullColliderCenter;
            this.hullColliderSize = hullColliderSize;
            this.titleTr = titleTr;
            this.titleEn = titleEn;
        }

        public static MarineSpec Of(MarineStyle style) => style switch
        {
            MarineStyle.Speedboat => new MarineSpec(
                length: 5.8f, halfBeam: 1.08f, airDraft: 1.05f, minOffshore: 10f,
                maxSpeed: 19.5f, reverseSpeed: 6.5f, accel: 3.8f, turnRate: 92f,
                camDist: 9.2f, camHeight: 3.1f, bridgeEyeOffsetY: 0.72f,
                helmLocal: new Vector3(-0.36f, 0.36f, -0.05f),
                hullColliderCenter: new Vector3(0f, 0.35f, 0.05f),
                hullColliderSize: new Vector3(2.05f, 1.05f, 5.50f),
                titleTr: "Riva Sürat Teknesi", titleEn: "Riva Sport Runabout"),

            MarineStyle.Skiff => new MarineSpec(
                length: 4.9f, halfBeam: 0.91f, airDraft: 0.92f, minOffshore: 9f,
                maxSpeed: 12.5f, reverseSpeed: 4.5f, accel: 2.8f, turnRate: 84f,
                camDist: 7.8f, camHeight: 2.6f, bridgeEyeOffsetY: 0.85f,
                helmLocal: new Vector3(0f, 0.38f, -1.35f),
                hullColliderCenter: new Vector3(0f, 0.28f, 0.05f),
                hullColliderSize: new Vector3(1.72f, 0.88f, 4.65f),
                titleTr: "Kıyı Balıkçı Sandalı", titleEn: "Coastal Fishing Skiff"),

            MarineStyle.Sailboat => new MarineSpec(
                length: 8.8f, halfBeam: 1.44f, airDraft: 9.45f, minOffshore: 14f,
                maxSpeed: 13.5f, reverseSpeed: 4.5f, accel: 2.1f, turnRate: 64f,
                camDist: 14.5f, camHeight: 5.2f, bridgeEyeOffsetY: 1.15f,
                helmLocal: new Vector3(0f, 0.44f, -3.28f),
                hullColliderCenter: new Vector3(0f, 0.55f, 0.10f),
                hullColliderSize: new Vector3(2.75f, 1.75f, 8.45f),
                titleTr: "Marina Yelkenlisi", titleEn: "Marina Cruising Sailboat"),

            MarineStyle.Trawler => new MarineSpec(
                length: 14.4f, halfBeam: 2.28f, airDraft: 6.30f, minOffshore: 18f,
                maxSpeed: 12.0f, reverseSpeed: 4.5f, accel: 1.7f, turnRate: 48f,
                camDist: 19.5f, camHeight: 6.8f, bridgeEyeOffsetY: 1.24f,
                helmLocal: new Vector3(0f, 1.35f, 2.02f),
                hullColliderCenter: new Vector3(0f, 1.45f, 0.15f),
                hullColliderSize: new Vector3(4.35f, 3.80f, 13.8f),
                titleTr: "Marmara Gırgır Balıkçı Gemisi", titleEn: "Marmara Fishing Trawler"),

            MarineStyle.Yacht => new MarineSpec(
                length: 17.4f, halfBeam: 2.40f, airDraft: 5.30f, minOffshore: 18f,
                maxSpeed: 21.0f, reverseSpeed: 7.0f, accel: 2.9f, turnRate: 62f,
                camDist: 21.5f, camHeight: 7.2f, bridgeEyeOffsetY: 1.14f,
                helmLocal: new Vector3(-0.45f, 3.18f, 0.10f),
                hullColliderCenter: new Vector3(0f, 1.55f, 0.15f),
                hullColliderSize: new Vector3(4.60f, 3.85f, 16.8f),
                titleTr: "Flybridge Lüks Motoryat", titleEn: "Flybridge Luxury Yacht"),

            MarineStyle.Gulet => new MarineSpec(
                length: 23.2f, halfBeam: 2.98f, airDraft: 13.90f, minOffshore: 22f,
                maxSpeed: 14.2f, reverseSpeed: 4.8f, accel: 1.6f, turnRate: 44f,
                camDist: 28.0f, camHeight: 9.4f, bridgeEyeOffsetY: 1.20f,
                helmLocal: new Vector3(0f, 1.65f, -7.30f),
                hullColliderCenter: new Vector3(0f, 1.35f, 0.10f),
                hullColliderSize: new Vector3(5.70f, 3.60f, 21.4f),
                titleTr: "Bodrum Ahşap Gulet", titleEn: "Bodrum Wooden Gulet"),

            MarineStyle.Ferry => new MarineSpec(
                length: 27.2f, halfBeam: 3.36f, airDraft: 7.52f, minOffshore: 24f,
                maxSpeed: 14.8f, reverseSpeed: 5.5f, accel: 1.5f, turnRate: 38f,
                camDist: 31.5f, camHeight: 10.2f, bridgeEyeOffsetY: 0.76f,
                helmLocal: new Vector3(0f, 5.52f, 3.25f),
                hullColliderCenter: new Vector3(0f, 2.55f, 0.20f),
                hullColliderSize: new Vector3(6.50f, 6.40f, 26.2f),
                titleTr: "Şehir Hatları Boğaz Vapuru", titleEn: "Bosphorus Passenger Ferry"),

            MarineStyle.Cargo => new MarineSpec(
                length: 52.0f, halfBeam: 4.92f, airDraft: 15.30f, minOffshore: 36f,
                maxSpeed: 13.5f, reverseSpeed: 4.2f, accel: 1.05f, turnRate: 24f,
                camDist: 52.0f, camHeight: 17.5f, bridgeEyeOffsetY: 1.42f,
                helmLocal: new Vector3(0f, 8.65f, -13.50f),
                hullColliderCenter: new Vector3(0f, 4.40f, 0.40f),
                hullColliderSize: new Vector3(9.60f, 11.2f, 50.8f),
                titleTr: "Boğaz Konteyner Kargo Gemisi", titleEn: "Bosphorus Container Ship"),

            _ => new MarineSpec(
                length: 8f, halfBeam: 1.4f, airDraft: 2.5f, minOffshore: 12f,
                maxSpeed: 14f, reverseSpeed: 5f, accel: 2.5f, turnRate: 65f,
                camDist: 14f, camHeight: 4.5f, bridgeEyeOffsetY: 1.0f,
                helmLocal: Vector3.up, hullColliderCenter: Vector3.up * 0.5f,
                hullColliderSize: new Vector3(2.6f, 1.5f, 7.5f),
                titleTr: "Tekne", titleEn: "Vessel")
        };
    }

    public sealed partial class VehicleRig
    {
        [field: SerializeField] public bool IsMarine { get; private set; }
        [field: SerializeField] public MarineStyle MarineVessel { get; private set; }

        public static MarineStyle ParseMarineStyle(string modelId)
        {
            string s = (modelId ?? "").ToLowerInvariant();
            if (s.Contains("cargo") || s.Contains("container")) return MarineStyle.Cargo;
            if (s.Contains("ferry") || s.Contains("vapur")) return MarineStyle.Ferry;
            if (s.Contains("gulet")) return MarineStyle.Gulet;
            if (s.Contains("yacht")) return MarineStyle.Yacht;
            if (s.Contains("trawler") || s.Contains("girgir")) return MarineStyle.Trawler;
            if (s.Contains("sail")) return MarineStyle.Sailboat;
            if (s.Contains("row") || s.Contains("skiff")) return MarineStyle.Skiff;
            return MarineStyle.Speedboat;
        }

        public static VehicleRig Marine(
            Transform parent,
            MarineStyle style,
            Color hullPaint,
            Vector3 localPos = default,
            Quaternion? localRot = null,
            bool castShadows = true)
        {
            Transform root = Node(parent, "Marine_" + style, localPos);
            if (localRot.HasValue) root.localRotation = localRot.Value;

            var rig = root.gameObject.AddComponent<VehicleRig>();
            rig.IsMarine = true;
            rig.MarineVessel = style;
            rig.FactoryColor = hullPaint;
            rig.shell = Node(root, "HullShell");

            string assetName = "Marine_" + style;
            rig.FleetPart(rig.shell, assetName,
                lod => FleetLibrary.BuildComposite(assetName, lod, assetName + " Body", "Body"));

            if (!castShadows)
            {
                for (int l = 0; l < rig.levels.Length; l++)
                {
                    foreach (var r in rig.levels[l])
                    {
                        if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }

            // Generous maritime LOD thresholds so large ships stay detailed across the Bosphorus & open ocean
            rig.Finish(0.14f, 0.038f, 0.0012f);
            World.OurWorldModelLibrary.TintMaterialByKeyword(root.gameObject, "BodyPaint", hullPaint);
            return rig;
        }
    }
}
