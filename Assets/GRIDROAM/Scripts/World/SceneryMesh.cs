using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    public sealed class SceneryMesh
    {
        static readonly Vector3 Up = Vector3.up, X = Vector3.right, Z = Vector3.forward;
        List<Vector3> points = new();
        List<Vector2> uv = new();
        List<Color> colors = new();
        List<int> indices = new();
        // Boxes and tubes thick enough to bump into; leaves, wires and flat paint stay out.
        readonly List<int> solid = new();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh,Mesh> Collision = new();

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
            int from=indices.Count-24;
            Side(center+z,x,y); Side(center-z,x,-y);
            if (Mathf.Max(size.x,size.y,size.z)>.2f && size.y>.055f) MarkSolid(from);
        }
        /// <summary>Everything drawn since that index also blocks the player.</summary>
        public void MarkSolid(int fromIndex) => solid.AddRange(indices.GetRange(fromIndex,indices.Count-fromIndex));
        public void Tube(Vector3 a,Vector3 b,float radius,Color color,int sides=7,bool caps=true)
        {
            var axis = (b-a).normalized;
            var u = Vector3.Cross(axis,Mathf.Abs(axis.y)>.95f ? Z : Up).normalized;
            var v = Vector3.Cross(axis,u);
            int start = points.Count, from = indices.Count;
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
            if (radius>.02f && (b-a).magnitude+radius>.2f) MarkSolid(from);
        }
        /// <summary>Rounded body with shared normals: a ball (lump 0), a shrub or a stone (lump .2 - .4).</summary>
        public void Ball(Vector3 center,Vector3 radii,Color tint,float lump=0,float seed=0,int sides=14,int rings=8)
        {
            int from=indices.Count, top=points.Count;
            for(int l=0;l<=rings;l++)
                for(int j=0;j<sides;j++)
                {
                    float a=Mathf.PI*l/rings, b=2*Mathf.PI*(j+.5f*(l%2))/sides;
                    var d=new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));
                    float w=lump<=0 ? .5f : Mathf.PerlinNoise(d.x*1.7f+seed+9,d.z*1.7f+d.y*1.3f+9)*.65f+Mathf.PerlinNoise(d.z*4+seed+5,d.x*4-d.y*3+5)*.35f;
                    Point(center+Vector3.Scale(d,radii)*(1+lump*(w-.5f)*2),tint*(.72f+.22f*(d.y+1)+lump*(w-.5f)*1.4f));
                }
            for(int l=0;l<rings;l++)
                for(int j=0;j<sides;j++)
                {
                    int n=(j+1)%sides, u=top+l*sides, b=u+sides;
                    if(l%2==0) { if(l>0) Tri(u+j,u+n,b+j); if(l<rings-1) Tri(u+n,b+n,b+j); else Tri(u+j,u+n,b+j); }
                    else { if(l<rings-1) Tri(u+j,b+n,b+j); Tri(u+j,u+n,b+n); }
                }
            if(Mathf.Min(radii.x,radii.y,radii.z)>.1f) MarkSolid(from);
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
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            if (solid.Count>0)
            {
                var map=new Dictionary<int,int>(); var at=new List<Vector3>(); var faces=new List<int>(solid.Count);
                foreach (int i in solid) { if (!map.TryGetValue(i,out int k)) { map[i]=k=at.Count; at.Add(points[i]); } faces.Add(k); }
                var body=new Mesh { name=label+" collision", indexFormat=at.Count>65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                body.SetVertices(at); body.SetTriangles(faces,0);
                Collision.Add(mesh,body);
            }
            points=null; colors=null; uv=null; indices=null;
            return mesh;
        }
        /// <summary>Collision shape of a finished scenery mesh (null when nothing in it is solid).</summary>
        public static Mesh CollisionOf(Mesh mesh) => Collision.TryGetValue(mesh,out Mesh body) ? body : null;
    }
}
