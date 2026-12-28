using UnityEngine;
using OurWorld.Core;

namespace OurWorld.Vehicle
{
    public sealed partial class VehicleRig
    {
        public CycleStyle Cycle { get; private set; }
        public Vector3 Grip { get; private set; }
        public int Options { get; private set; }
        public Color FactoryColor { get; set; }
        static readonly Color[] Enamel ={ Color.white,new(.9f,.089f,.054f),new(.046f,.204f,.696f),
            new(.93f,.61f,.058f),new(.08f,.09f,.11f),new(.88f,.91f,.92f) };
        public static CycleStyle CycleModel(string name, bool motor)
        {
            if (motor)
            {
                if (name.StartsWith("Fatih")) return CycleStyle.Naked;
                if (name.StartsWith("Havadis")) return CycleStyle.Touring;
                if (name.StartsWith("Kadife")) return CycleStyle.Cruiser;
                if (name.StartsWith("Eyyubi")) return CycleStyle.Dirt;
                return CycleStyle.Sport;
            }
            if (name.StartsWith("Park") || name.StartsWith("Farm")) return CycleStyle.Mountain;
            if (name.StartsWith("Fatih")) return CycleStyle.BMX;
            if (name.StartsWith("Havadis") || name.StartsWith("Lake")) return CycleStyle.Road;
            if (name.StartsWith("Kadife")) return CycleStyle.Electric;
            return CycleStyle.City;
        }
        public static Transform StreetRide(Transform parent, string id, bool motor, Color paint)
        {
            var style = CycleModel(id, motor);
            var saved = SaveManager.Instance?.Data?.cycleStyles;
            int options = saved != null && saved.Length > (int)style ? saved[(int)style] : 0;
            return TwoWheeler(parent, style, options, paint).transform;
        }

        public static VehicleRig TwoWheeler(Transform parent, CycleStyle style, int options, Color paint)
        {
            Transform root = Node(parent, style.ToString());
            var rig = root.gameObject.AddComponent<VehicleRig>();
            rig.cycle = true;
            rig.Cycle = style;
            rig.FactoryColor = paint;
            rig.Options = options;
            int kit = options / 10 % 3, bars = options / 100 % 3, seat = options / 1000 % 3, extra = options / 10000 % 3;
            var c = new CycleFit(style, bars);
            rig.Radius = c.radius; rig.Grip = c.grip - c.front;
            var fork = Node(root, "Fork", c.front);
            var front = Node(fork, "Wheel_Front");
            var rear = Node(root, "Wheel_Rear", c.rear);
            rig.shell = Node(root, "Chassis");
            string cycleAsset = (c.motor ? "Moto_" : "Bike_") + style;
            bool addLuggage = extra == 1 && style != CycleStyle.Touring && style != CycleStyle.City;
            rig.FleetPart(rig.shell, $"FleetFrame {style} {addLuggage}",
                lod => addLuggage
                    ? FleetLibrary.BuildComposite(cycleAsset, lod, $"{cycleAsset} Frame+Lug", "Frame", "Luggage")
                    : FleetLibrary.BuildComposite(cycleAsset, lod, $"{cycleAsset} Frame", "Frame"));
            rig.FleetPart(fork, $"FleetFork {style}",
                lod => FleetLibrary.BuildComposite(cycleAsset, lod, $"{cycleAsset} Fork", "Fork"));

            string wheelPre = c.motor
                ? (c.trail ? "WheelMotoDirt" : ((extra == 2 || style == CycleStyle.Cruiser) ? "WheelMotoSpoke" : "WheelMotoCast"))
                : (style == CycleStyle.Road ? "WheelBikeAero" : (c.trail || style == CycleStyle.BMX ? "WheelBikeMTB" : "WheelBikeSpoke"));
            float refR = c.motor ? FleetLibrary.MotoWheelRefRadius : FleetLibrary.BikeWheelRefRadius;
            float refW = c.motor ? FleetLibrary.MotoWheelRefWidth : FleetLibrary.BikeWheelRefWidth;
            float back = c.motor ? c.width * 1.29f : c.width;
            Vector3 frontScale = new(c.width / refW, c.radius / refR, c.radius / refR);
            Vector3 rearScale = new(back / refW, c.radius / refR, c.radius / refR);
            rig.FleetPart(front, $"FleetFrontW {wheelPre} {c.radius:F3} {c.width:F3}",
                lod => FleetLibrary.BuildTransformed("Wheels_Fleet", wheelPre, lod, $"Wheels_Fleet {wheelPre}", frontScale, Vector3.zero));
            rig.FleetPart(rear, $"FleetRearW {wheelPre} {c.radius:F3} {back:F3}",
                lod => FleetLibrary.BuildTransformed("Wheels_Fleet", wheelPre, lod, $"Wheels_Fleet {wheelPre}", rearScale, Vector3.zero));
            if (!c.motor)
            {
                var crank = Node(root, "Crank", c.crank);
                rig.FleetPart(crank, $"FleetCrank {style}",
                    lod => FleetLibrary.BuildComposite(cycleAsset, lod, $"{cycleAsset} Crank", "Crank"));
            }
            rig.Finish();
            int col = options % 10;
            World.OurWorldModelLibrary.TintMaterialByKeyword(root.gameObject, "BikePaint", col == 0 ? paint : Enamel[col % 6]);
            return rig;
        }

        public void Vibrate(float speed)
        {
            shell.localPosition = Vector3.up * (.0014f * Mathf.Sin(Time.time * 78f + speed));
        }
    }
}
