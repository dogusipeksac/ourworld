using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    // Generated once per lake. Only the surface shader moves each frame.
    public sealed class LakeScenery : MonoBehaviour
    {
        readonly List<Object> owned = new();
        readonly System.Random rng = new(6791);
        readonly Batch water = new(), shore = new(), plants = new(), timber = new(), fittings = new();
        static readonly Vector3 Up = Vector3.up, X = Vector3.right, Z = Vector3.forward;
        static readonly Vector3 Center = new(-198,0,0);
        static readonly Color Iron = new(.19f,.22f,.22f), Hemp = new(.74f,.63f,.44f);
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());
        static Vector3 Radial(float a) => X*Mathf.Cos(a) + Z*Mathf.Sin(a);

        // Periodic filtered noise avoids the regular bands from repeated sine waves.
        Texture2D BuildSlopes()
        {
            const int size=128;
            var noise=new float[size*size];
            var temp=new float[noise.Length];
            var pixels=new Color32[noise.Length];
            var random=new System.Random(306);
            for(int i=0;i<noise.Length;i++) noise[i]=(float)random.NextDouble();
            int At(int x,int y) => (y & (size-1))*size+(x & (size-1));
            for(int pass=0;pass<3;pass++)
            {
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                    temp[At(x,y)]=(noise[At(x-1,y)]+2*noise[At(x,y)]+noise[At(x+1,y)])*.25f;
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                    noise[At(x,y)]=(temp[At(x,y-1)]+2*temp[At(x,y)]+temp[At(x,y+1)])*.25f;
            }
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float a=noise[At(x+1,y)]-noise[At(x-1,y)];
                float b=noise[At(x,y+1)]-noise[At(x,y-1)];
                pixels[At(x,y)]=new Color(.5f+a,.5f+1.42f*b,1);
            }
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true);
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            owned.Add(tex);
            return tex;
        }

        public void Build()
        {
            BuildBanks();
            BuildPier();
            Publish(water,"LakeWater",BuildSlopes(),true);
            Publish(shore,"LakeShore",Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_sand_albedo"));
            Publish(plants,"LakeReedsAndLilies");
            Publish(timber,"LakePierWood",Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_woodplanks_albedo"));
            Publish(fittings,"LakePierHardware");
        }

        void Publish(Batch batch,string label,Texture texture=null,bool surface=false)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform,false);
            var mesh = batch.Finish(label);
            var mat = new Material(Resources.Load<Shader>(surface ? "LakeSurface" : "LakeDetails")) { name = label };
            if (texture) mat.SetTexture(surface ? "_Waves" : "_BaseMap",texture);
            owned.Add(mesh);
            owned.Add(mat);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void OnDestroy()
        {
            foreach (var item in owned) Destroy(item);
        }

        class Batch
        {
            List<Vector3> points = new();
            List<Vector2> uv = new();
            List<Color> colors = new();
            List<int> indices = new();

            public int Point(Vector3 p,Color c,Vector2? tex=null)
            {
                points.Add(p);
                colors.Add(c.linear);
                uv.Add(tex ?? new Vector2(p.x+p.y*.3f,p.z+p.y)*.46f);
                return points.Count-1;
            }
            public void Tri(int a,int b,int c)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
            }
            public void Quad(int a,int b,int c,int d)
            {
                Tri(a,b,c); Tri(c,d,a);
            }
            public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint,float offset=0)
            {
                float u = Vector3.Distance(a,b)*.36f, v = Vector3.Distance(a,d)*.36f;
                Quad(Point(a,tint,new(0,offset)),Point(b,tint,new(u,offset)),
                     Point(c,tint,new(u,v+offset)),Point(d,tint,new(0,v+offset)));
            }
            public void Box(Vector3 center,Vector3 size,Color tint,float offset=0,float roll=0)
            {
                var rot = Quaternion.AngleAxis(roll,Z);
                var x = rot*X*size.x*.5f;
                var y = rot*Up*size.y*.5f;
                var z = Z*size.z*.5f;
                void Side(Vector3 p,Vector3 u,Vector3 v) =>
                    Face(p-u-v,p+u-v,p+u+v,p-u+v,tint,offset);
                Side(center+y,z,x); Side(center-y,z,-x);
                Side(center+x,z,-y); Side(center-x,z,y);
                Side(center+z,x,y); Side(center-z,x,-y);
            }
            public void Tube(Vector3 a,Vector3 b,float radius,Color color,int sides=7,bool caps=true)
            {
                var axis = (b-a).normalized;
                var u = Vector3.Cross(axis,Mathf.Abs(axis.y)>.95f ? Z : Up).normalized;
                var v = Vector3.Cross(axis,u);
                int start = points.Count;
                for (int j=0;j<sides;j++)
                {
                    float t = 2*Mathf.PI*j/sides;
                    var shift = radius*(u*Mathf.Cos(t)+v*Mathf.Sin(t));
                    int k = Point(a+shift,color,new(t*radius,0));
                    Point(b+shift,color,new(t*radius,(b-a).magnitude*.4f));
                    int next = start+2*((j+1)%sides);
                    Quad(k,next,next+1,k+1);
                    if (caps && j>0 && j<sides-1)
                    {
                        Tri(start,next,k);
                        Tri(start+1,k+1,next+1);
                    }
                }
            }
            public Mesh CopySurface(int startVertex,int startTriangle)
            {
                var mesh = new Mesh { name="Island collision" };
                mesh.SetVertices(points,startVertex,points.Count-startVertex);
                var faces=indices.GetRange(startTriangle,indices.Count-startTriangle);
                for(int i=0;i<faces.Count;i++) faces[i]-=startVertex;
                mesh.SetTriangles(faces,0);
                return mesh;
            }
            public int IndexCount => indices.Count;
            public Mesh Finish(string label)
            {
                var mesh = new Mesh { name=label };
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                points=null; colors=null; uv=null; indices=null;
                return mesh;
            }
        }

        static Vector3 Edge(float angle)
        {
            var d = Radial(angle);
            float norm = Mathf.Pow(Mathf.Pow(d.x,8)+Mathf.Pow(d.z,8),.125f);
            float wobble = .78f*Mathf.Sin(angle*7)+.32f*Mathf.Cos(angle*13)+.18f*Mathf.Sin(angle*23);
            return Center + Vector3.Scale(d/norm,new Vector3(27.45f+wobble,0,20.8f+wobble*.65f));
        }

        void BuildBanks()
        {
            const int count=144;
            int center = water.Point(Center+Up*.08f,Color.white,Vector2.zero);
            for (int j=0;j<count;j++)
            {
                float angle=2*Mathf.PI*j/count;
                var p = Edge(angle);
                var dir = (p-Center).normalized;
                int k = water.Point(p-dir*5+Up*.08f,Color.white,Vector2.zero);
                water.Point(p+Up*.08f,Color.white,Vector2.right);
                int next = 1+(j+1)%count*2;
                water.Tri(center,next,k);
                water.Quad(k,next,next+1,k+1);
                bool path = p.x>-173;
                int s = shore.Point(p-dir*.85f-Up*.18f,new Color(.44f,.54f,.48f));
                shore.Point(p-dir*.12f+Up*.09f,new Color(.78f,.72f,.58f));
                shore.Point(p+dir*.38f+Up*(path?.12f:Range(.14f,.33f)),new Color(.95f,1.08f,.68f));
                shore.Point(p+dir*(path?.9f:Range(1.5f,3.6f))-Up*.09f,new Color(.59f,.83f,.37f));
                int n = (j+1)%count*4;
                for(int l=0;l<3;l++) shore.Quad(s+l,n+l,n+l+1,s+l+1);
            }
            var island = LakeBoatingManager.HiddenIslandPos;
            island.y=0;
            Mound(island,5.05f,4.55f,.49f,42,true);
            for(int i=0;i<34;i++)
            {
                float a=Range(0,Mathf.PI*2);
                var p=Edge(a);
                if (i<8) p=island+Vector3.Scale(Radial(a),new Vector3(4.6f,0,4.2f));
                else if(p.x>-173 && Mathf.Abs(p.z)<7) continue;
                int stones=rng.Next(2,7);
                for(int j=0;j<stones;j++)
                {
                    float r=Range(.19f,.95f);
                    Mound(p+Radial(Range(0,6.28f))*Range(.1f,1.6f),r,r*Range(.55f,1.1f),r*Range(.45f,1.1f),7,false);
                }
                for(int j=0;j<5;j++) Reeds(p+Radial(Range(0,6.28f))*Range(.28f,1.45f));
            }
            foreach(var p in new[]{new Vector3(-192,0,9),new(-196,0,11),new(-206,0,6),
                                    new(-202,0,-10),new(-189,0,-8),new(-212,0,-4)})
                for(int j=0;j<9;j++) Lily(p+Radial(j*2.4f)*Mathf.Sqrt(j)*.52f,j%5==0);
        }

        void Mound(Vector3 p,float rx,float rz,float h,int sides,bool island)
        {
            Color tint = island ? new Color(.62f,1.07f,.34f) : new Color(.88f,.94f,.98f)*Range(.5f,1.04f);
            int start=shore.IndexCount;
            int top=shore.Point(p+Up*h,tint);
            for(int j=0;j<sides;j++)
            {
                var d=Vector3.Scale(Radial(2*Mathf.PI*j/sides),new Vector3(rx,0,rz));
                int k=shore.Point(p+d*(island?.66f:Range(.28f,.64f))+Up*h*(island?1:Range(.64f,1)),tint);
                shore.Point(p+d*Range(.78f,.96f)+Up*h*Range(.38f,.65f),island?new Color(1.35f,1.18f,.87f):tint*.84f);
                shore.Point(p+d*Range(.97f,1.16f)-Up*.14f,Color.white*.43f);
                int n=top+1+3*((j+1)%sides);
                shore.Tri(top,n,k);
                shore.Quad(k,n,n+1,k+1);
                shore.Quad(k+1,n+1,n+2,k+2);
            }
            if(island)
            {
                var colliderMesh=shore.CopySurface(top,start);
                owned.Add(colliderMesh);
                var land=new GameObject("LakeIslandGround");
                land.transform.SetParent(transform,false);
                land.AddComponent<MeshCollider>().sharedMesh=colliderMesh;
            }
        }

        void Reeds(Vector3 p)
        {
            float h=Range(.46f,1.28f);
            for(int i=0;i<12;i++)
            {
                var d=Radial(i*2.4f);
                var root=p+d*Range(.02f,.23f);
                var side=Vector3.Cross(d,Up)*Range(.024f,.055f);
                var tip=root+Up*h*Range(.55f,1.12f)+d*Range(.09f,.4f);
                Color c=Color.Lerp(new Color(.29f,.43f,.15f),new Color(.76f,.72f,.34f),Range(0,1));
                for(int sign=-1;sign<=1;sign+=2)
                    plants.Tri(plants.Point(root+side*sign,c*.42f),plants.Point(root-side*sign,c*.42f),plants.Point(tip,c));
            }
            if(h<.8f) return;
            var end=p+Up*h*1.18f;
            plants.Tube(p,end,.013f,new Color(.46f,.52f,.23f),4,false);
            plants.Tube(end-Up*.16f,end,.038f,new Color(.4f,.23f,.11f),5);
        }

        void Lily(Vector3 p,bool flower)
        {
            p.y=Range(.092f,.104f);
            float r=Range(.16f,.34f), angle=Range(0,6.28f);
            var c=Color.Lerp(new Color(.19f,.39f,.17f),new Color(.47f,.59f,.22f),Range(0,1));
            int center=plants.Point(p,c*.61f);
            for(int i=0;i<=12;i++)
            {
                int edge=plants.Point(p+Radial(angle+i*.49f)*r+Up*Range(0,.013f),c);
                if(i>0) plants.Tri(center,edge,edge-1);
            }
            if(!flower) return;
            for(int i=0;i<12;i++)
            {
                var d=Radial(i*2.4f);
                var side=Vector3.Cross(Up,d)*.046f;
                var mid=p+d*.068f+Up*.043f;
                var pink=new Color(1,.61f,.73f);
                plants.Quad(plants.Point(p,pink),plants.Point(mid-side,pink),
                    plants.Point(p+d*(i%2==0?.15f:.083f)+Up*Range(.08f,.16f),Color.white),plants.Point(mid+side,pink));
            }
            plants.Tube(p,p+Up*.074f,.034f,new Color(1,.66f,.11f));
        }

        public void BuildBoat(bool vip,Color stripe)
        {
            var hull = new Batch();
            var ivory = new Color(.96f,.94f,.86f);
            var teak = vip ? new Color(.53f,.3f,.17f) : new Color(.68f,.45f,.27f);
            // Cross sections from transom to bow. Walk the perimeter so all side normals point out.
            var rim = new Vector3[] {
                new(-.78f,.56f,-2), new(-.9f,.52f,-1.46f), new(-.92f,.52f,.48f),
                new(-.78f,.58f,1.42f),new(-.48f,.64f,2.02f),new(0,.74f,2.57f),
                new(.48f,.64f,2.02f),new(.78f,.58f,1.42f),new(.92f,.52f,.48f),
                new(.9f,.52f,-1.46f),new(.78f,.56f,-2)
            };
            Vector3 At(Vector3 p,float width,float height) => new(p.x*width,height,p.z*width);
            for(int i=0;i<rim.Length;i++)
            {
                var a=rim[i];
                var b=rim[(i+1)%rim.Length];
                var lowA=At(a,.71f,-.32f);
                var lowB=At(b,.71f,-.32f);
                var midA=At(a,.96f,a.y-.16f);
                var midB=At(b,.96f,b.y-.16f);
                var inA=At(a,.88f,a.y);
                var inB=At(b,.88f,b.y);
                var footA=At(a,.74f,.15f);
                var footB=At(b,.74f,.15f);
                hull.Tri(hull.Point(-Up*.32f,Iron),hull.Point(lowB,Iron),hull.Point(lowA,Iron));
                hull.Face(lowA,lowB,midB,midA,ivory);
                hull.Face(midA,midB,b,a,stripe);
                hull.Face(a,b,inB,inA,teak);
                hull.Face(inA,inB,footB,footA,ivory*.68f);
                hull.Tri(hull.Point(Up*.15f,teak),hull.Point(footA,teak),hull.Point(footB,teak));
                hull.Tube(a,b,.035f,Iron,5,false);
            }
            foreach(float z in new[]{-1.13f,-.26f,.89f})
            {
                hull.Box(new(0,.39f,z),new(1.5f,.095f,.37f),teak);
                hull.Box(new(0,.46f,z),new(1.31f,.078f,.34f),ivory);
            }
            hull.Box(new(0,.31f,-2.13f),new(.25f,.65f,.25f),Iron);
            hull.Box(new(0,.71f,-2.14f),new(.48f,.41f,.47f),Iron);
            hull.Box(new(0,.74f,-2.14f),new(.49f,.041f,.48f),stripe);
            Publish(hull,"LakeHull");
            if(vip) transform.Find("LakeHull").localScale = new Vector3(1.1f,1,1.1f);
        }

        // Steer both bird species around the dock and moored hull.
        public static Vector3 ClearPier(Vector3 p)
        {
            float t = Mathf.InverseLerp(3.4f, 6.2f, Mathf.Abs(p.z + 1.1f));
            float limit = Mathf.SmoothStep(-184.6f, -177f, t);
            float boat = Mathf.InverseLerp(2.9f, 5.4f, Mathf.Abs(p.z + 5.2f));
            p.x = Mathf.Min(p.x, Mathf.Min(limit, Mathf.SmoothStep(-186.3f, -177f, boat)));
            return p;
        }

        void BuildPier()
        {
            Color wood=new(.93f,.89f,.83f), wet=new(.45f,.43f,.39f);
            void Planks(float start,float end,float height,float z,float width,int count,float roll=0)
            {
                float step=(end-start)/count;
                for(int i=0;i<count;i++)
                {
                    var p=new Vector3(start+(i+.5f)*step,height-.048f,z);
                    p.y+=Mathf.Tan(roll*Mathf.Deg2Rad)*(p.x-start);
                    timber.Box(p,new Vector3(step/Mathf.Cos(roll*Mathf.Deg2Rad)-.009f,.096f,width+Range(-.018f,.018f)),
                        wood*Range(.84f,1.13f),Range(0,1),roll);
                    if(roll!=0) continue;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var nail=p+Z*(width*.5f-.17f)*sign+Up*.049f;
                        fittings.Tube(nail-Up*.006f,nail,.014f,Iron,5);
                    }
                }
            }
            Planks(-183,-168,.44f,0,4.2f,68);
            Planks(-181.3f,-176.7f,.5f,-3.35f,2.5f,21);
            Planks(-168,-165.8f,.44f,0,4.2f,10,-10);
            timber.Box(new(-175.5f,.26f,0),new(14.97f,.17f,4.15f),wet);
            timber.Box(new(-179,.29f,-3.35f),new(4.55f,.23f,2.48f),wet);
            for(int side=-1;side<=1;side+=2)
            {
                var last=Vector3.zero;
                foreach(float x in new[]{-168.35f,-171.1f,-173.85f,-176.6f,-178.95f,-181.4f})
                {
                    if(side<0 && x< -176.6f) break;
                    var p=new Vector3(x,0,1.99f*side);
                    Post(p,1.31f);
                    if(last!=Vector3.zero)
                    {
                        Rope(last+Up*1.15f,p+Up*1.15f,.19f);
                        Rope(last+Up*.84f,p+Up*.84f,.14f);
                    }
                    last=p;
                }
            }
            Post(new(-181.4f,0,-1.99f),1.04f);
            for(int side=-1;side<=1;side+=2)
            {
                var p=new Vector3(-179+side*2.14f,0,-4.45f);
                Post(p,.91f);
                var cleat=p-X*side*.52f+Up*.55f;
                fittings.Box(cleat,new(.18f,.1f,.09f),Iron);
                fittings.Tube(cleat-X*.21f+Up*.05f,cleat+X*.21f+Up*.05f,.041f,Iron);
            }
            // Lifebuoy hung on the seaward face of the last span.
            var buoy=new Vector3(-175.96f,.92f,-2.145f);
            for(int i=0;i<32;i++)
            {
                Vector3 Rim(float a) => buoy+.319f*(X*Mathf.Cos(a)+Up*Mathf.Sin(a));
                float step=Mathf.PI/16;
                fittings.Tube(Rim(step*(i-.08f)),Rim(step*(i+1.08f)),.073f,
                    i%8<2 ? Color.white : new Color(.98f,.29f,.065f),8,false);
            }
        }

        void Post(Vector3 p,float h)
        {
            timber.Tube(p-Up*1.73f,p+Up*.29f,.133f,new Color(.44f,.44f,.4f),10);
            timber.Tube(p+Up*.28f,p+Up*h,.128f,new Color(.78f,.71f,.61f),10);
            fittings.Tube(p+Up*(h-.064f),p+Up*h,.134f,Iron,10);
            for(int i=0;i<3;i++)
                fittings.Tube(p+Up*(h-.2f+i*.031f),p+Up*(h-.173f+i*.031f),.145f,Hemp,10,false);
            var col=new GameObject("PierPiling");
            col.transform.SetParent(transform,false);
            col.transform.localPosition=p+Up*(h-1.7f)*.5f;
            col.AddComponent<BoxCollider>().size=new(.24f,h+1.7f,.24f);
        }

        void Rope(Vector3 a,Vector3 b,float sag)
        {
            var prev=a;
            for(int i=1;i<=8;i++)
            {
                float t=i/8f;
                var next=Vector3.Lerp(a,b,t)-Up*(4*t*(1-t)*sag);
                fittings.Tube(prev,next,.026f,Hemp,5,false);
                prev=next;
            }
        }
    }
}
