using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    internal sealed class SceneryMesh
    {
        static readonly Vector3 Up = Vector3.up, X = Vector3.right, Z = Vector3.forward;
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
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            points=null; colors=null; uv=null; indices=null;
            return mesh;
        }
    }
}
