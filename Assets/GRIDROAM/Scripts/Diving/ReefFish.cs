using System;
using System.Collections.Generic;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Diving
{
    /// <summary>
    /// The coloured fish that live on the reef and are only there to be looked at: small groups that keep to their corner,
    /// seahorses in the shallows, rays over the sand, a manta and a sunfish in the open water. They cannot be speared.
    /// </summary>
    internal sealed class ReefFish
    {
        private enum Life { Reef, Upright, Sand, Open }
        private sealed class One { public Transform Tr; public MeshRenderer Skin; public Vector3 Offset, Push; public float Phase, Beat; public Group Of; }
        private sealed class Group { public MarineSpecies Kind; public Life Life; public Vector3 Home; public float Size, Roam, Rate, Phase; public bool Flat; }

        private const float See = 38f;
        private static readonly int Swim = Shader.PropertyToID("_Swim"), Vertical = Shader.PropertyToID("_Vertical");
        private readonly List<One> _all = new List<One>(48);
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public ReefFish(Transform root, Material skin, Func<MarineSpecies, Mesh> model)
        {
            var dice = new System.Random(31);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            // kind, way of life, place (y = height above the bed), length in metres, how many, how far they roam
            (MarineSpecies kind, Life life, Vector3 at, float size, int count, float roam)[] plan =
            {
                (MarineSpecies.Clownfish, Life.Reef, new Vector3(629f, 1f, 10f), .17f, 4, 1.1f), (MarineSpecies.Clownfish, Life.Reef, new Vector3(646f, 1f, -24f), .17f, 3, 1.1f),
                (MarineSpecies.BlueTang, Life.Reef, new Vector3(634f, 1.6f, -4f), .27f, 6, 5f), (MarineSpecies.BlueTang, Life.Reef, new Vector3(652f, 2f, 34f), .27f, 5, 5f),
                (MarineSpecies.Butterflyfish, Life.Reef, new Vector3(640f, 1.4f, 16f), .21f, 4, 3.5f), (MarineSpecies.Butterflyfish, Life.Reef, new Vector3(701f, 1.5f, -51f), .21f, 4, 3.5f),
                (MarineSpecies.Parrotfish, Life.Reef, new Vector3(643f, 1.3f, -12f), .52f, 3, 7f), (MarineSpecies.Pufferfish, Life.Reef, new Vector3(626f, 1.1f, -16f), .34f, 2, 3f),
                (MarineSpecies.Seahorse, Life.Upright, new Vector3(622f, .55f, 4f), .22f, 3, .7f), (MarineSpecies.Stingray, Life.Sand, new Vector3(690f, .22f, 14f), 1.3f, 2, 9f),
                (MarineSpecies.Manta, Life.Open, new Vector3(705f, 11f, 4f), 3.3f, 1, 34f), (MarineSpecies.Sunfish, Life.Open, new Vector3(765f, 13f, -14f), 2.5f, 1, 22f),
                (MarineSpecies.SeaBream, Life.Reef, new Vector3(636f, 2.2f, 18f), .56f, 5, 7f), (MarineSpecies.Dentex, Life.Reef, new Vector3(662f, 3.0f, -14f), 1.02f, 3, 9f),
                (MarineSpecies.GiantGrouper, Life.Reef, new Vector3(726f, 2.4f, 16f), 1.72f, 2, 8f), (MarineSpecies.Amberjack, Life.Open, new Vector3(692f, 8.5f, -24f), 1.75f, 3, 18f),
                (MarineSpecies.GiantTuna, Life.Open, new Vector3(752f, 14f, 8f), 2.45f, 3, 28f), (MarineSpecies.Sailfish, Life.Open, new Vector3(782f, 16f, -6f), 2.95f, 2, 32f),
                (MarineSpecies.EagleRay, Life.Open, new Vector3(716f, 6.5f, 26f), 2.65f, 2, 24f), (MarineSpecies.Hammerhead, Life.Open, new Vector3(798f, 12f, 18f), 3.75f, 1, 36f)
            };
            foreach (var p in plan)
            {
                var g = new Group { Kind = p.kind, Life = p.life, Home = p.at, Size = p.size, Roam = p.roam, Rate = (p.life == Life.Open ? 1.1f : p.life == Life.Upright ? .12f : .42f) / Mathf.Max(1f, p.roam), Phase = R(0f, 6f), Flat = p.kind == MarineSpecies.Stingray || p.kind == MarineSpecies.Manta || p.kind == MarineSpecies.EagleRay };
                for (int i = 0; i < p.count; i++)
                {
                    var go = new GameObject("Reef_" + p.kind); go.transform.SetParent(root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = model(p.kind);
                    var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = skin; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                    go.transform.localScale = Vector3.one * (p.size * R(.85f, 1.15f));
                    float room = p.life == Life.Sand ? 5f : p.size * 1.3f + p.roam * .12f;
                    _all.Add(new One { Tr = go.transform, Skin = r, Of = g, Phase = R(0f, 6f), Offset = i == 0 ? Vector3.zero : new Vector3(R(-room, room), p.life == Life.Sand ? 0f : R(-.35f, .5f) * Mathf.Min(1f, room), R(-room, room)) });
                }
            }
        }

        public void Show(bool on)
        {
            foreach (One f in _all) { f.Tr.gameObject.SetActive(on); f.Tr.position = Vector3.zero; }
        }

        private static Vector3 Place(One f, float t)
        {
            Group g = f.Of;
            float a = t * g.Rate + g.Phase, own = t * .55f + f.Phase;
            Vector3 p = g.Home + f.Offset + new Vector3(Mathf.Cos(a) * g.Roam, 0f, Mathf.Sin(a * 1.31f) * g.Roam);
            if (g.Life == Life.Reef) p += new Vector3(Mathf.Sin(own), Mathf.Sin(own * .7f) * .35f, Mathf.Cos(own * 1.2f)) * (g.Size * 1.4f + .1f);
            return p;
        }

        public void Tick(DiveSystem dive, float dt)
        {
            float t = Time.time;
            Vector3 eye = dive.Centre;
            foreach (One f in _all)
            {
                Group g = f.Of;
                Vector3 want = Place(f, t);
                float far = new Vector2(want.x - eye.x, want.z - eye.z).magnitude;
                bool near = far < See + g.Size * 6f;
                if (f.Skin.enabled != near) f.Skin.enabled = near;
                want.y = DiveReef.FloorAt(want.x, want.z) + g.Home.y + f.Offset.y;
                if (g.Life == Life.Open) want.y += Mathf.Sin(t * .13f + g.Phase) * 2.5f;
                want.y = Mathf.Clamp(want.y, DiveReef.FloorAt(want.x, want.z) + (g.Life == Life.Sand ? .12f : g.Size * .6f + .15f), dive.SurfaceY - 1f - g.Size * .5f);
                if (!near) { f.Tr.position = want; continue; }
                if (f.Tr.position == Vector3.zero) f.Tr.position = want;

                // Somebody comes too close: they slip aside and drift back when it is quiet again.
                Vector3 off = f.Tr.position - eye;
                float shy = 1.5f + g.Size * .5f;
                if (off.sqrMagnitude < shy * shy) f.Push += off.normalized * (2.6f * dt);
                f.Push = Vector3.ClampMagnitude(Vector3.Lerp(f.Push, Vector3.zero, 1f - Mathf.Exp(-.6f * dt)), 2.2f);
                if (g.Life != Life.Reef && g.Life != Life.Open) f.Push.y = 0f;

                Vector3 before = f.Tr.position;
                Vector3 now = Vector3.Lerp(before, want + f.Push, 1f - Mathf.Exp(-1.8f * dt));
                float bed = DiveReef.FloorAt(now.x, now.z) + (g.Life == Life.Sand ? .1f : .2f);
                if (now.y < bed) now.y = bed;
                f.Tr.position = now;
                Vector3 v = (now - before) / Mathf.Max(.0001f, dt);
                float speed = v.magnitude;
                if (g.Life == Life.Upright) f.Tr.rotation = Quaternion.Euler(Mathf.Sin(t * .8f + f.Phase) * 5f, f.Phase * 57f + Mathf.Sin(t * .3f + f.Phase) * 35f, 0f);
                else if (speed > .03f)
                {
                    Vector3 face = new Vector3(v.x, v.y * .45f, v.z);
                    Quaternion look = Quaternion.LookRotation(face);
                    if (g.Life == Life.Open) look *= Quaternion.Euler(0f, 0f, Mathf.Clamp(-Vector3.SignedAngle(f.Tr.forward, face, Vector3.up) * .8f, -30f, 30f)); // leans into the turn
                    f.Tr.rotation = Quaternion.Slerp(f.Tr.rotation, look, 1f - Mathf.Exp(-(g.Life == Life.Open ? 1.2f : 3.5f) * dt));
                }
                bool wings = g.Flat;
                f.Beat += dt * (wings ? 1.9f : g.Kind == MarineSpecies.Sunfish ? 1.6f : g.Life == Life.Upright ? 1.4f : 5f + speed * 9f);
                _block.SetVector(Swim, new Vector4(f.Beat, wings ? (g.Kind == MarineSpecies.Manta || g.Kind == MarineSpecies.EagleRay ? .15f : .11f) : g.Life == Life.Upright ? .02f : g.Kind == MarineSpecies.Sunfish ? .10f : .06f, 0f, 0f));
                _block.SetFloat(Vertical, wings ? 1f : 0f);
                f.Skin.SetPropertyBlock(_block);
            }
        }
    }
}
