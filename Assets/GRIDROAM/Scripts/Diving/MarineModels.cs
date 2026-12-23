using UnityEngine;

namespace OurWorld.Diving
{
    internal enum MarineSpecies { Dolphin, Shark, Whale }

    internal static class MarineModels
    {
        // Elliptical sections from snout to caudal peduncle. All lengths are relative to total length.
        public static Mesh Build(MarineSpecies species)
        {
            bool shark = species == MarineSpecies.Shark, whale = species == MarineSpecies.Whale;
            var m = new DiveMesh();
            Color back = whale ? new Color(.14f,.23f,.29f) : shark ? new Color(.20f,.29f,.36f) : new Color(.28f,.40f,.49f);
            Color flank = Color.Lerp(back, Color.white, whale ? .21f : .39f);
            Color belly = new Color(.83f,.86f,.84f);
            float[] radii = whale ? new float[] {0,.069f,.095f,.11f,.114f,.11f,.098f,.081f,.059f,.038f,.022f,.014f}
                : shark ? new float[] {0,.042f,.067f,.081f,.087f,.083f,.072f,.055f,.038f,.024f,.018f,.016f}
                : new float[] {0,.015f,.016f,.056f,.078f,.085f,.078f,.064f,.048f,.033f,.019f,.012f};
            float Radius(float u)
            {
                float f = u * (radii.Length - 1);
                int k = Mathf.Min((int)f, radii.Length - 2);
                return Mathf.Lerp(radii[k], radii[k+1], f-k);
            }
            float Centre(float u) => shark || whale ? 0 : -.017f + .026f * Mathf.SmoothStep(0,1,u*3);
            float Width(float u) => Radius(u) * (whale ? 1.08f : .86f);
            const int rings = 55, sides = 32;
            for (int i = 0; i <= rings; i++)
            {
                float u = (float)i/rings;
                float h = Radius(u);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * 2f*Mathf.PI/sides, y = Mathf.Cos(a);
                    float light = Mathf.SmoothStep(0,1, Mathf.InverseLerp(-.65f,.12f,-y));
                    Color c = Color.Lerp(back, flank, light);
                    c = Color.Lerp(c, belly, Mathf.InverseLerp(-.18f,-.53f,y + .09f*Mathf.Sin(u*9)));
                    if (whale && y < -.45f && u < .46f && j%2 == 0) c *= .83f;
                    if (shark && i >= 10 && i <= 18 && i%2 == 0 && Mathf.Abs(y)<.42f) c *= .57f;
                    m.V(new Vector3(Width(u)*Mathf.Sin(a), Centre(u)+y*h, .5f-.86f*u), c, .86f*u);
                }
                if (i == 0) continue;
                int r = i*sides;
                for (int j = 0; j < sides; j++)
                {
                    int a = r+j, b = r+(j+1)%sides;
                    m.Q(a-sides,b-sides,b,a);
                }
            }

            // Swept fins with a convex leading edge and a concave trailing edge.
            void Fin(Vector3 root, Vector3 tip, float chord, float sweep)
            {
                for (int i=0; i<=12; i++)
                {
                    float t = i/12f;
                    Vector3 p = Vector3.Lerp(root,tip,t) + Vector3.forward*(sweep*t*(1-t));
                    int k = m.V(p, Color.Lerp(flank,back,t), .5f-p.z);
                    p.z -= chord*(1-t)*(.99f-.48f*Mathf.Sin(t*Mathf.PI));
                    m.V(p,back,.5f-p.z);
                    if (i>0) m.Q(k-2,k,k+1,k-1);
                }
            }
            float dorsal = whale ? .72f : .45f;
            Fin(new Vector3(0,Radius(dorsal)*.87f,.5f-.86f*dorsal),
                new Vector3(0,whale ? .103f : shark ? .207f : .175f,whale ? -.20f : .008f), whale ? .09f : .15f,.11f);
            foreach (float sign in new[] {-1f,1f})
            {
                float eye = whale ? .22f : shark ? .14f : .30f;
                Vector3 p = new Vector3(sign*Width(eye), Centre(eye), .5f-.86f*eye);
                float size = whale ? .005f : .009f;
                m.Blob(p,Vector3.one*size,Color.black,Color.black,0,1,6,10);
                m.Blob(p+new Vector3(sign*.87f,.32f,.2f)*size,Vector3.one*(size*.24f),Color.white,flank,0,1,4,6);
                // Trace the jaw along the skin, with an upturned corner on dolphins.
                for (int i=0; i<=14; i++)
                {
                    float t = i/14f;
                    float u = Mathf.Lerp(shark ? .065f : .015f, whale ? .25f : shark ? .17f : .31f, t);
                    float y = shark ? Mathf.Lerp(-.93f,-.42f,t) : whale ? -.28f : -.31f+.16f*t*t;
                    float x = sign*(Width(u)*Mathf.Sqrt(1-y*y)+.0007f);
                    Vector3 jaw = new Vector3(x,Centre(u)+Radius(u)*y,.5f-.86f*u);
                    int k = m.V(jaw,back*.36f,.86f*u);
                    m.V(jaw+Vector3.down*.0028f,back*.55f,.86f*u);
                    if (i>0) m.Q(k-2,k,k+1,k-1);
                }
                Fin(new Vector3(sign*.035f,-.028f,.205f), new Vector3(sign*(whale ? .24f : .185f),-.094f,whale ? -.065f : .042f),.12f,.09f);
                if (!shark)
                    Fin(new Vector3(0,Centre(1),-.335f),new Vector3(sign*.155f,.018f,-.5f),.11f,.22f);
            }
            if (shark)
            {
                Fin(new Vector3(0,0,-.33f),new Vector3(0,.158f,-.5f),.088f,.11f);
                Fin(new Vector3(0,0,-.33f),new Vector3(0,-.098f,-.46f),.088f,.08f);
            }
            Mesh mesh = m.Build(species.ToString());
            mesh.bounds = new Bounds(Vector3.zero,new Vector3(.85f,.8f,1.1f));
            return mesh;
        }

        public static void ShoalFish(DiveMesh m, Vector3 p, float length, Color side)
        {
            m.At = Matrix4x4.TRS(p, Quaternion.identity, Vector3.one*length);
            Color dark = side*.51f;
            Color belly = Color.Lerp(side,Color.white,.62f);
            m.Blob(new Vector3(0,0,.075f),new Vector3(.086f,.18f,.425f),dark,belly,0,1,6,10);
            int root = m.V(new Vector3(0,0,-.26f),side);
            int notch = m.V(new Vector3(0,0,-.435f),dark);
            foreach (float s in new[] {-1f,1f})
            {
                m.T(root,notch,m.V(new Vector3(0,s*.17f,-.53f),dark));
                m.T(m.V(new Vector3(s*.08f,0,.18f),side),m.V(new Vector3(s*.14f,-.08f,0),dark),
                    m.V(new Vector3(s*.08f,-.05f,.1f),side));
            }
            m.At = Matrix4x4.identity;
        }
    }
}
