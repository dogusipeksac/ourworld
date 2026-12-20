using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    public enum ServiceTool { Ratchet, Scanner, Paint, Foam, Water, Pad, Lift, Inspection }

    public sealed partial class KuzeyyakaAutoServiceComplex
    {
        // Bake the rigid pieces once per workshop, one renderer per finish.
        private readonly Dictionary<ServiceTool, Transform> tools = new();
        private readonly List<CombineInstance> pieces = new();
        private Mesh cylinder, box;
        private Material alloy, grip, accent, cloth;
        private Transform cover, motor, chassis;
        private AudioSource pump;
        private float liftPhase;

        private Transform Group(string label, Transform parent, Vector3 position = default)
        {
            Transform t = new GameObject(label).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private Mesh Primitive(PrimitiveType kind)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.SetActive(false);
            Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return mesh;
        }

        private void Part(Vector3 p, Vector3 size, float tilt = 0f)
        {
            pieces.Add(new CombineInstance { mesh = box, transform = Matrix4x4.TRS(p, Quaternion.Euler(tilt,0,0), size) });
        }

        private void Tube(Vector3 a, Vector3 b, float diameter)
        {
            Vector3 d = b - a;
            pieces.Add(new CombineInstance { mesh = cylinder, transform = Matrix4x4.TRS((a+b)*.5f,
                Quaternion.FromToRotation(Vector3.up,d), new Vector3(diameter,d.magnitude*.5f,diameter)) });
        }

        private MeshRenderer Bake(Transform parent, Material finish)
        {
            Mesh mesh = new Mesh { name = parent.name + " finish" };
            mesh.CombineMeshes(pieces.ToArray());
            pieces.Clear();
            _owned.Add(mesh);
            Transform t = Group(finish.name, parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = finish;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        private void BuildWorkshopDetails()
        {
            cylinder = Primitive(PrimitiveType.Cylinder);
            box = Primitive(PrimitiveType.Cube);
            alloy = MakePbrMat("Brushed alloy", new Color(.66f,.71f,.75f),.72f,"",Vector2.one,"metal_brushed_normal");
            alloy.SetFloat("_Metallic", .78f);
            grip = MakePbrMat("Rubber",new Color(.24f,.27f,.3f),.23f,"tractor_tire_albedo",Vector2.one,"tractor_tire_normal");
            accent = MakePbrMat("Enamel",new Color(.98f,.32f,.045f),.56f,"",Vector2.one,"tractor_paint_normal");
            cloth = MakePbrMat("Microfiber",new Color(.22f,.77f,.92f),.22f,"fabric_linen_albedo",Vector2.one,"fabric_linen_normal");
            BuildPowertrain();
            Transform rack = GetTool(ServiceTool.Water);
            rack.SetPositionAndRotation(new Vector3(132.48f,1.18f,33.48f),Quaternion.Euler(68,0,0));
            rack.gameObject.SetActive(true);
            tools.Remove(ServiceTool.Water);
            tools.Add(ServiceTool.Water, Instantiate(rack, transform));
            tools[ServiceTool.Water].gameObject.SetActive(false);

            pump = Group("Hydraulic pump",transform,new Vector3(113,1.5f,32)).gameObject.AddComponent<AudioSource>();
            pump.playOnAwake = false;
            pump.spatialBlend = .88f;
            pump.maxDistance = 15;
            pump.loop = true;
            var samples = new float[22050];
            for (int i=0;i<samples.Length;i++)
            {
                float t = i * (2*Mathf.PI/samples.Length);
                samples[i] = .43f*Mathf.Sin(116*t)+.19f*Mathf.Sin(232*t)+.08f*Mathf.Sin(696*t+.7f*Mathf.Sin(6*t));
            }
            pump.clip = AudioClip.Create("Pump",samples.Length,1,samples.Length,false);
            pump.clip.SetData(samples,0);
            _owned.Add(pump.clip);
        }

        private void DrivePump(BaySlot bay, float dt)
        {
            if (bay.LiftCurrentY == bay.LiftTargetY) return;
            bool up = bay.LiftTargetY > 0;
            liftPhase = Mathf.MoveTowards(liftPhase,up ? 1 : 0,dt/1.85f);
            bay.LiftCurrentY = Mathf.SmoothStep(0,LiftTopY,liftPhase);
            bool moving = bay.LiftCurrentY != bay.LiftTargetY;
            if (!moving) InvalidatePoints();
            var runner = AutoServiceLiveActionRunner.Instance;
            if (cover && cover.gameObject.activeSelf && (!runner || !runner.IsRunning)) SetCover(CoverRest);
            if (moving && !pump.isPlaying) pump.Play();
            if (!moving && pump.isPlaying) pump.Stop();
            float speed = 4*liftPhase*(1-liftPhase);
            pump.volume = speed * (up ? .38f : .22f);
            pump.pitch = (up ? .84f : .62f)+speed*.23f;
            bool visible = liftPhase > .03f && bay.CarRoot != null;
            if (chassis != null)
            {
                chassis.position = Bay1Pos + Vector3.up * bay.LiftCurrentY;
                if (chassis.gameObject.activeSelf != visible) chassis.gameObject.SetActive(visible);
            }
        }

        private void BuildPowertrain()
        {
            cover = Group("Hinged service cover",transform,Bay1Pos+new Vector3(0,1.09f,.91f));
            Part(new Vector3(0,0,.52f),new Vector3(1.49f,.036f,1.04f));
            for (int i=-1;i<=1;i+=2)
                Tube(new Vector3(i*.61f,0,.04f),new Vector3(i*.49f,0,.95f),.055f);
            Bake(cover,_steelMat);
            Tube(new Vector3(-.65f,0,0),new Vector3(.65f,0,0),.064f);
            Bake(cover,alloy);
            motor = Group("Engine tray",transform,Bay1Pos+new Vector3(0,1.065f,1.43f));
            Part(Vector3.zero,new Vector3(1.44f,.04f,.98f));
            Part(new Vector3(-.46f,.085f,.16f),new Vector3(.32f,.15f,.37f));
            Part(new Vector3(.05f,.08f,0),new Vector3(.49f,.12f,.62f));
            Bake(motor,grip);
            for (int i=0;i<4;i++)
            {
                float z = -.21f+i*.14f;
                Tube(new Vector3(-.14f,.14f,z),new Vector3(.38f,.14f,z),.064f);
                Tube(new Vector3(.38f,.14f,z),new Vector3(.52f,.04f,z),.064f);
            }
            Tube(new Vector3(-.61f,.16f,.22f),new Vector3(-.61f,.2f,.22f),.05f);
            Bake(motor,alloy);
            Tube(new Vector3(-.35f,.16f,.22f),new Vector3(-.35f,.2f,.22f),.066f);
            Tube(new Vector3(.06f,.16f,.27f),new Vector3(.06f,.21f,.27f),.084f);
            Bake(motor,accent);
            SetCover(0);

            chassis = Group("Exhaust and suspension",transform,Bay1Pos+Vector3.up*LiftTopY);
            Tube(new Vector3(.12f,.18f,1.37f),new Vector3(.12f,.18f,-1.23f),.078f);
            Tube(new Vector3(.12f,.18f,-1.23f),new Vector3(.48f,.18f,-1.57f),.08f);
            Tube(new Vector3(.48f,.19f,-1.54f),new Vector3(.48f,.19f,-1.97f),.22f);
            Tube(new Vector3(.48f,.18f,-1.97f),new Vector3(.48f,.18f,-2.24f),.09f);
            for (int x=-1;x<=1;x+=2)
            for (int z=-1;z<=1;z+=2)
            {
                Vector3 hub = new Vector3(x*.84f,.44f,z*1.38f);
                Tube(hub+Vector3.right*(x*.10f),hub+Vector3.right*(x*.13f),.39f);
                Tube(hub,hub+new Vector3(-x*.48f,-.24f,.12f),.075f);
                Vector3 strut = hub+Vector3.left*(x*.24f);
                Tube(strut-Vector3.up*.19f,strut+Vector3.up*.22f,.065f);
                for (int i=-2;i<=2;i++)
                    Tube(strut+Vector3.up*(i*.058f),strut+Vector3.up*(i*.058f+.021f),.135f);
            }
            Bake(chassis,alloy);
            chassis.gameObject.SetActive(false);
        }

        internal void SetCover(float amount)
        {
            if (!cover) return;
            cover.gameObject.SetActive(amount>0);
            motor.gameObject.SetActive(amount>.16f);
            cover.localRotation = Quaternion.Euler(-74*amount,0,0);
            float height = _bays[0]?.LiftCurrentY ?? 0;
            cover.position = Bay1Pos+new Vector3(0,1.09f+height,.91f);
            motor.position = Bay1Pos+new Vector3(0,1.065f+height,1.43f);
        }

        internal Transform FoamAt(Vector3 target)
        {
            var bay = _bays[1];
            if (!HasParkedJob(1)) return null;
            float nearest = .7f;
            Transform hit = null;
            for (int i=0;i<bay.MudPatches.Length;i++)
            {
                Transform patch = bay.MudPatches[i].transform;
                float distance = (patch.position-target).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                hit = bay.Job.WashZones[i]==WashZoneState.Foamed ? patch : null;
            }
            return hit;
        }

        internal Transform GetTool(ServiceTool kind)
        {
            if (kind == ServiceTool.Lift) return null;
            if (tools.TryGetValue(kind,out Transform tool)) return tool;
            tool = Group(kind.ToString(),transform);
            tools.Add(kind,tool);
            Vector3 f = Vector3.forward, u = Vector3.up;
            switch (kind)
            {
                case ServiceTool.Water:
                case ServiceTool.Foam:
                case ServiceTool.Paint:
                    float length = kind == ServiceTool.Paint ? .16f : .43f;
                    Tube(-u*.1f-f*.03f,u*.065f,.054f);
                    Tube(-f*.06f,f*.11f,.075f);
                    Bake(tool,grip);
                    Tube(f*.08f,f*length,.023f);
                    Tube(f*.055f,u*.09f+f*.055f,.026f);
                    if (kind != ServiceTool.Water) Tube(f*.055f+u*.08f,f*.055f+u*.21f,.11f);
                    Bake(tool,alloy);
                    Tube(f*(length-.04f),f*length,.047f);
                    Tube(f*.025f,f*.09f,.081f);
                    Bake(tool,accent);
                    Group("Nozzle",tool,f*length);
                    break;
                case ServiceTool.Scanner:
                case ServiceTool.Inspection:
                    Part(Vector3.zero,new Vector3(.18f,.245f,.046f),-28);
                    Tube(u*.1f,u*.18f,.015f);
                    Bake(tool,grip);
                    Part(u*.026f-f*.043f,new Vector3(.148f,.14f,.008f),-28);
                    Bake(tool,cloth);
                    for (int i=-1;i<=1;i++) Part(Vector3.right*i*.041f-u*.084f+f*.014f,new Vector3(.029f,.018f,.013f),-28);
                    Bake(tool,accent);
                    break;
                case ServiceTool.Pad:
                    Tube(-f*.034f,f*.042f,.17f);
                    Bake(tool,cloth);
                    Tube(f*.042f,f*.067f,.15f);
                    Bake(tool,grip);
                    break;
                default:
                    Tube(-f*.11f,f*.08f,.042f);
                    Bake(tool,grip);
                    Tube(f*.07f,f*.31f,.024f);
                    Tube(f*.31f-u*.045f,f*.31f+u*.018f,.064f);
                    Tube(f*.31f-u*.092f,f*.31f-u*.042f,.039f);
                    Bake(tool,alloy);
                    Tube(f*.044f,f*.066f,.046f);
                    Bake(tool,accent);
                    break;
            }
            tool.gameObject.SetActive(false);
            return tool;
        }
    }
}
