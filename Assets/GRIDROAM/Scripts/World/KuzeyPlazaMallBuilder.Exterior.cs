using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    public sealed partial class KuzeyPlazaMallBuilder
    {
        Mesh _atlasMesh;
        static readonly Color Claret = new(.72f,.095f,.155f);
        static readonly Color Pearl = new(.96f,.94f,.89f);
        static readonly Color Steel = new(.18f,.20f,.23f);
        static readonly Color Amber = new(1f,.76f,.38f,.1f);

        void BuildAtlasExterior(Transform ext)
        {
            var mesh = new SceneryMesh();
            BuildRoofAndBracing(mesh,ext);
            BuildShopfront(mesh,ext);
            BuildForecourt(mesh,ext);
            var go = new GameObject("AtlasFacadeAndMarkings");
            go.transform.SetParent(ext,false);
            _atlasMesh = mesh.Finish(go.name);
            go.AddComponent<MeshFilter>().sharedMesh = _atlasMesh;
            Shader sh = Resources.Load<Shader>("AtlasExterior") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "Atlas exterior" };
            _mats.Add(mat);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Solid(Transform parent,string name,Vector3 pos,Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent,false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void BuildRoofAndBracing(SceneryMesh m,Transform ext)
        {
            const float angle = -4f;
            float Height(float x) => 23.76f + x*Mathf.Tan(angle*Mathf.Deg2Rad);
            // Cantilever over the plaza. The back edge stops short of the atrium skylight.
            m.Box(new(0,23.76f,-16.1f),new(43,.58f,17.6f),new Color(.89f,.033f,.11f),0,angle);
            m.Box(new(0,24.10f,-16.1f),new(43.14f,.2f,17.75f),Pearl,0,angle);
            m.Box(new(0,23.94f,-24.92f),new(43.06f,.085f,.085f),Amber,0,angle);
            for(int i=-10;i<=10;i++)
            {
                float x=i*2.04f;
                m.Box(new(x,Height(x)-.304f,-16.1f),new(.046f,.046f,17.52f),Claret);
                if(i%2==0)
                    m.Box(new(x,Height(x)-.336f,-22.6f),new(.16f,.044f,.68f),Amber);
            }
            foreach(float x in new[]{-16.9f,-5.35f,12.6f,16.9f})
            {
                var foot=new Vector3(x,.05f,-19.43f);
                var joint=new Vector3(x,Height(x)-.18f,-19.43f);
                m.Tube(foot,joint,.21f,Claret,12);
                m.Tube(foot,foot+Vector3.up*.63f,.32f,Steel,12);
                Solid(ext,"CanopySupport",foot+Vector3.up*2,new(.48f,4,.48f));
                float tip=x==12.6f?16.8f:x+Mathf.Sign(x)*(Mathf.Abs(x)<10?6:2.8f);
                m.Tube(foot+Vector3.up*3.9f,new(tip,Height(tip)-.24f,-22.6f),.158f,Claret,10);
                m.Tube(new(x,18.5f,-15.7f),new(x,Height(x)-.2f,-13),.136f,Claret);
                m.Tube(new(x,18.5f,-15.7f),joint,.136f,Claret);
            }
        }

        void BuildShopfront(SceneryMesh m,Transform ext)
        {
            // Reflective spandrels over the existing glass shell, clear at the door.
            for(int i=0;i<20;i++)
            {
                float x=(i-9.5f)*1.8f;
                for(int row=0;row<8;row++)
                {
                    if(row<2 && Mathf.Abs(x)<3.5f) continue;
                    Color glass=row<2 ? new(.14f,.235f,.285f,.5f) :
                        new(.39f+.025f*Mathf.Sin(i*3.54f),.153f,.195f+.009f*row,.5f);
                    m.Box(new(x,1.15f+row*2.3f,-17.22f),new(1.8f,2.3f,.09f),glass);
                }
                float y0=Mathf.Abs(x)<3.5f?4.6f:0;
                m.Box(new(x,(18.4f+y0)*.5f,-17.3f),new(.066f,18.4f-y0,.09f),Steel);
                if(y0==0)
                {
                    m.Box(new(x,3.54f,-17.34f),new(1.49f,.052f,.05f),Amber);
                    m.Box(new(x,.24f,-17.34f),new(1.8f,.42f,.15f),Steel);
                }
            }
            for(int row=2;row<=8;row++)
                m.Box(new(0,2.3f*row,-17.32f),new(36,.085f,.08f),Steel);
            foreach(int sign in new[]{-1,1})
                Solid(ext,"DisplayWindow",new(sign*10.8f,2,-16.74f),new(14.4f,4,1.13f));
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(new(side*3.58f,2.15f,-16.66f),new(.18f,4.3f,1.52f),Steel);
                m.Box(new(side*3.56f,2.15f,-17.45f),new(.055f,4.3f,.06f),Amber);
            }
            m.Box(new(0,4.36f,-17.98f),new(10.4f,.26f,4.18f),Steel);
            m.Box(new(0,4.37f,-20.1f),new(10.45f,.23f,.12f),Pearl);
            m.Box(new(0,4.19f,-19.95f),new(10.28f,.05f,.1f),Amber);
            CreateSignText("G İ R İ Ş",ext,new(0,3.94f,-20.15f),Quaternion.identity,.083f,Color.white);
            m.Box(new(0,3.95f,-20.02f),new(4.2f,.59f,.16f),Steel);

            // Ivory rainscreen wraps the corner, with staggered bands of punched panels.
            m.Box(new(10.4f,11.63f,-17.95f),new(16.12f,13.88f,1.15f),new Color(.57f,.56f,.53f));
            m.Box(new(17.94f,11.63f,-10f),new(1.12f,13.88f,16.94f),Steel);
            for(int col=0;col<10;col++)
            for(int row=0;row<10;row++)
            {
                bool holes = (row+col/2)%4<2 && !(col<5 && row>=2 && row<8);
                float shade=1-.035f*((col*17+row*7)%3);
                var tint=new Color(shade,shade*.984f,shade*.953f,holes?.25f:1);
                m.Box(new(3.2f+1.6f*col,5.42f+1.38f*row,-18.56f),new(1.582f,1.363f,.14f),tint);
                tint.a=(row+col/2)%4<2?.25f:1;
                m.Box(new(18.52f,5.42f+1.38f*row,-17.67f+1.69f*col),new(.14f,1.363f,1.67f),tint);
            }
            // A continuous recessed bronze shop cornice below the screen.
            foreach(int side in new[]{-1,1})
            {
                m.Box(new(side*11.42f,3.98f,-17.86f),new(13.2f,.19f,1.35f),Steel);
                m.Box(new(side*11.42f,3.93f,-18.55f),new(13.2f,.055f,.074f),Amber);
            }
            m.Box(new(10.4f,4.67f,-18.6f),new(16.16f,.09f,.13f),Amber);
            var center=new Vector3(6.91f,12.78f,-18.72f);
            m.Tube(center,center-Vector3.forward*.22f,2.22f,new Color(.05f,.24f,.33f,Claret.a),48);
            // Compass rose: the long needle points north, each point has a light and a shaded half.
            for(int k=0;k<4;k++)
            {
                Quaternion turn=Quaternion.Euler(0,0,-90f*k);
                float reach=k==0?1.98f:k==2?1.7f:1.12f;
                Color lit=k==0?new Color(1,.57f,.075f,.1f):new Color(.96f,.94f,.88f,.1f);
                Vector3 At(float x,float y)=>center+turn*new Vector3(x,y,0)-Vector3.forward*.24f;
                m.Face(At(0,0),At(0,reach),At(.36f,.36f),At(0,0),lit);
                m.Face(At(0,0),At(-.36f,.36f),At(0,reach),At(0,0),new Color(lit.r*.72f,lit.g*.72f,lit.b*.72f,.1f));
            }
            CreateSignText("kuzey plaza",ext,new(6.99f,9.41f,-18.8f),Quaternion.identity,.312f,new Color(.19f,.18f,.19f));
        }

        void BuildForecourt(SceneryMesh m,Transform ext)
        {
            var paving=MakeMat(Shader.Find("Universal Render Pipeline/Lit"),"Atlas plaza",new(.79f,.79f,.76f),.35f);
            BindMallPbr(paving,"hamidiye_concrete_slab_albedo",null,new(12,2));
            Box("EntrancePlaza",ext,new(0,.05f,-18.86f),new(37.9f,.054f,5.7f),paving,false,false);
            for(int j=0;j<11;j++)
                m.Box(new(0,.069f,-22.25f-j*.84f),new(3.88f,.015f,.41f),Pearl);
            var yellow=new Color(1,.72f,.18f);
            foreach(int s in new[]{-1,1})
            {
                m.Box(new(s*13,.082f,-21.54f),new(11.8f,.022f,.115f),yellow);
                for(int i=0;i<5;i++)
                    m.Box(new(s*(7.2f+2.9f*i),.066f,-24.5f),new(.105f,.023f,5.4f),Pearl);
                for(int i=0;i<4;i++)
                {
                    float x=s*(8.65f+i*2.9f);
                    m.Box(new(x,.066f,-21.86f),new(2.9f,.02f,.105f),Pearl);
                    m.Box(new(x,.126f,-22.17f),new(1.66f,.15f,.21f),Steel);
                    for(int n=-1;n<=1;n++)
                        m.Box(new(x+n*.57f,.14f,-22.17f),new(.23f,.15f,.22f),yellow);
                    CreateSignText("P"+(s<0?4-i:5+i),ext,new(x,.085f,-26.54f),Quaternion.Euler(90,0,0),.134f,Pearl);
                }
                for(int i=0;i<4;i++)
                {
                    float x=s*(2.62f+1.06f*i);
                    var basePos=new Vector3(x,.08f,-21.28f);
                    m.Tube(basePos,basePos+Vector3.up*.77f,.083f,Steel,9);
                    m.Tube(basePos+Vector3.up*.58f,basePos+Vector3.up*.68f,.087f,Amber,9);
                    Solid(ext,"Bollard",basePos+Vector3.up*.38f,new(.17f,.77f,.17f));
                }
                var bed=new Vector3(s*9.73f,.36f,-19.83f);
                m.Box(bed,new(6.68f,.61f,1.65f),new(.44f,.45f,.43f));
                m.Box(bed+Vector3.up*.32f,new(6.8f,.09f,1.74f),Pearl);
                Solid(ext,"Planter",bed,new(6.8f,.69f,1.7f));
                for(int i=0;i<34;i++)
                {
                    var p=bed+new Vector3((i%17-8)*.37f,.35f,(i/17-.5f)*.68f);
                    var leaf=new Color(.31f+.09f*Mathf.Sin(i),.44f+.09f*Mathf.Sin(i*4),.17f);
                    m.Tube(p,p+Vector3.up*(.46f+.13f*Mathf.Sin(i*2)),.389f,leaf,6);
                }
                for(int i=0;i<2;i++)
                {
                    var foot=new Vector3(s*(7.2f+5*i),.67f,-19.84f);
                    m.Tube(foot,foot+Vector3.up*5,.056f,Claret);
                    for(int dir=-1;dir<=1;dir+=2)
                    {
                        var arm=foot+Vector3.up*(4+dir*.55f);
                        var tip=arm+new Vector3(dir*.84f,.38f,0);
                        m.Tube(arm,tip,.046f,Claret);
                        m.Tube(tip,tip+Vector3.right*dir*.54f,.054f,Amber);
                    }
                }
                // Direction arrows on the approach, leaving space for the handover labels.
                float lane=s*3.32f;
                var mid=new Vector3(lane,.08f,-35.6f);
                m.Box(mid,new(.16f,.018f,1.84f),Pearl);
                var head=mid+Vector3.forward*s*.76f;
                m.Tri(m.Point(head-Vector3.right*.51f*s,Pearl),
                      m.Point(head+Vector3.forward*.83f*s,Pearl),
                      m.Point(head+Vector3.right*.51f*s,Pearl));
                for(int i=0;i<2;i++)
                    m.Box(new(lane+(i-.5f)*3.46f,.068f,-35.6f),new(.11f,.019f,5.8f),yellow);
                CreateSignText(s>0?"VALE":"TESLİM",ext,new(lane,.082f,-32.15f),Quaternion.Euler(90,0,0),.085f,Pearl);
            }
        }
    }
}
