using UnityEngine;

namespace OurWorld.Diving
{
    internal enum MarineSpecies { Dolphin, Shark, Whale, Octopus, Lobster, Swordfish, Jellyfish,
        Garfish, RedBream, Barracuda, Mahi, Turbot, Scorpionfish, Moray, Lionfish,
        Parrotfish, Clownfish, BlueTang, Butterflyfish, Pufferfish, Seahorse, Stingray, Manta, Sunfish,
        GiantTuna, GiantGrouper, Amberjack, Dentex, Sailfish, SeaBream, EagleRay, Hammerhead }

    internal static class MarineModels
    {
        /// <summary>Blender skin (scripts/blender/generate_marine_life.py &amp; generate_deep_marine_expansion.py): length 1, snout at +z, vertex colour, uv.x = distance from the snout.</summary>
        public static Mesh Build(MarineSpecies species)
        {
            MeshFilter source = Resources.Load<GameObject>("MarineLife/" + species).GetComponentInChildren<MeshFilter>(true);
            Mesh mesh = Object.Instantiate(source.sharedMesh);
            mesh.name = species.ToString();
            bool wideWings = species == MarineSpecies.Manta || species == MarineSpecies.EagleRay;
            mesh.bounds = new Bounds(Vector3.zero, species < MarineSpecies.Octopus || species > MarineSpecies.Jellyfish ? new Vector3(wideWings ? 1.55f : .95f, 1.15f, 1.35f) : Vector3.one * 2.2f); // room for the swim wave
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
