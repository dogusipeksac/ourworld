using System.Collections;
using System.Collections.Generic;
using OurWorld.Diving;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>Ships round the island: coasters and a gulet under way outside the rocks, others at anchor off the beaches and piers.</summary>
    public sealed class SeaTraffic : MonoBehaviour
    {
        private sealed class Ship { public Transform Tr; public Vector3 At; public float Yaw, Phase, Roll, Angle, Off, Speed; public MarineStyle Style; public MarineSpec Spec; }

        private readonly List<Ship> _ships = new List<Ship>();
        private const float Y = IslandDesertedOceanBuilder.OceanSurfaceY;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_SeaTraffic").AddComponent<SeaTraffic>();
        }

        private IEnumerator Start()
        {
            // Outside the rocks (they end about 320 m off): nobody can swim or row out there.
            Sail("Ship_Cargo", 20f, 390f, 6.5f, 0);
            Sail("Ship_Cargo", 205f, 450f, -5.5f, 0);
            Sail("Ship_Gulet", 95f, 350f, 4f, 0);
            Sail("Ship_Trawler", 280f, 345f, -3.6f, 0);
            Sail("Ship_Gulet", 310f, 365f, 4.4f, 0);
            yield return null;
            // At anchor, bows into the same wind.
            Anchor("Ship_Gulet", 341f, 62f, 24f, new Vector3(5.6f, 4f, 21f));
            Anchor("Ship_Yacht", 352f, 74f, 40f, new Vector3(4.6f, 4f, 17f));
            Anchor("Ship_Trawler", 73f, 58f, 15f, new Vector3(4.4f, 4f, 13f));
            Anchor("Ship_Yacht", 78f, 82f, -20f, new Vector3(4.6f, 4f, 17f));
            Anchor("Ship_Gulet", 176f, 64f, 200f, new Vector3(5.6f, 4f, 21f));
            Anchor("Ship_Yacht", 171f, 52f, 170f, new Vector3(4.6f, 4f, 17f));
            Anchor("Ship_Trawler", 210f, 60f, 130f, new Vector3(4.4f, 4f, 13f));
            Anchor("Ship_Yacht", 273f, 66f, 250f, new Vector3(4.6f, 4f, 17f));
            Anchor("Ship_Gulet", 268f, 92f, 230f, new Vector3(5.6f, 4f, 21f));
            Anchor("Ship_Gulet", 139f, 66f, 310f, new Vector3(5.6f, 4f, 21f));
            yield return null;
            // Along the strait, clear of the ferry lanes & Beşiktaş Gulet departure lane!
            Moor("Ship_Trawler", new Vector3(-584.5f, Y, -146f), 4f, new Vector3(4.4f, 4f, 13f));
            Moor("Ship_Trawler", new Vector3(-736.5f, Y, 198f), 182f, new Vector3(4.4f, 4f, 13f));
        }

        private static readonly Color[] HullPalette =
        {
            new Color(0.13f, 0.25f, 0.38f),
            new Color(0.52f, 0.18f, 0.14f),
            new Color(0.14f, 0.38f, 0.34f),
            new Color(0.88f, 0.90f, 0.93f),
            new Color(0.20f, 0.32f, 0.50f),
            new Color(0.46f, 0.23f, 0.12f)
        };

        private Ship Add(string model, Vector3 at, float yaw)
        {
            int idx = _ships.Count;
            var go = new GameObject("Sea_" + model);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));

            MarineStyle style = VehicleRig.ParseMarineStyle(model);
            Color paint = style == MarineStyle.Yacht
                ? (idx % 2 == 0 ? new Color(0.92f, 0.94f, 0.96f) : new Color(0.14f, 0.24f, 0.38f))
                : HullPalette[idx % HullPalette.Length];
            VehicleRig.Marine(go.transform, style, paint, castShadows: false);

            var s = new Ship { Tr = go.transform, At = at, Yaw = yaw, Phase = idx * 1.9f, Roll = style == MarineStyle.Cargo ? .5f : 1.7f, Style = style, Spec = MarineSpec.Of(style) };
            _ships.Add(s);
            NavalFleetManager.EnsureInstance()?.RegisterVessel(
                go.transform,
                style,
                $"sea_{idx}_{style.ToString().ToLowerInvariant()}",
                addHullCollider: true,
                isTrafficShip: true);
            return s;
        }

        private void Sail(string model, float degrees, float off, float speed, float yaw)
        {
            Ship s = Add(model, Vector3.zero, yaw);
            s.Angle = degrees * Mathf.Deg2Rad; s.Off = off; s.Speed = speed;
        }

        private void Anchor(string model, float degrees, float off, float yaw, Vector3 body)
        {
            Vector2 p = IslandDesertedOceanBuilder.CoastPointAtAngle(degrees * Mathf.Deg2Rad, off);
            if (SeaWrecks.NearYard(p.x, p.y, 0f)) p = IslandDesertedOceanBuilder.CoastPointAtAngle((degrees + 9f) * Mathf.Deg2Rad, off);
            Moor(model, new Vector3(p.x, Y, p.y), yaw, body);
        }

        private void Moor(string model, Vector3 at, float yaw, Vector3 body)
        {
            Ship s = Add(model, at, yaw);
            WorldKit.Solid("Hull", s.Tr, new Vector3(0f, body.y * .5f - 1.1f, 0f), body);
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(s.Tr.gameObject);
        }

        private Camera _cachedMainCam;

        private Camera GetMainCamera()
        {
            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled) _cachedMainCam = Camera.main;
            return _cachedMainCam;
        }

        private void Update()
        {
            Camera cam = GetMainCamera();
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            float t = Time.time, dt = Time.deltaTime;
            for (int i = 0; i < _ships.Count; i++)
            {
                Ship s = _ships[i];
                if (s.Tr == null || NavalFleetManager.IsTrafficPausedFor(s.Tr)) continue;
                if (s.Speed != 0f)
                {
                    Vector2 a = IslandDesertedOceanBuilder.CoastPointAtAngle(s.Angle, s.Off), b = IslandDesertedOceanBuilder.CoastPointAtAngle(s.Angle + .002f * Mathf.Sign(s.Speed), s.Off);
                    Vector2 way = b - a;
                    s.Angle = Mathf.Repeat(s.Angle + .002f * s.Speed * dt / Mathf.Max(.01f, way.magnitude), Mathf.PI * 2f);
                    s.At = new Vector3(a.x, Y, a.y);
                    s.Yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
                }
                else if ((s.At - eye).sqrMagnitude > 260f * 260f) continue;
                s.Tr.SetPositionAndRotation(s.At + Vector3.up * (Mathf.Sin(t * .8f + s.Phase) * .06f), Quaternion.Euler(Mathf.Sin(t * .7f + s.Phase) * s.Roll * .5f, s.Yaw, Mathf.Sin(t * .55f + s.Phase * 2f) * s.Roll));
                if (s.Speed != 0f)
                {
                    MarineWakeSystem.Instance?.ReportVessel(
                        s.Tr,
                        s.Style,
                        s.At,
                        s.Tr.forward,
                        s.Tr.right,
                        s.Spec.length,
                        s.Spec.halfBeam,
                        Mathf.Abs(s.Speed),
                        s.Spec.maxSpeed,
                        Y);
                }
            }
        }
    }
}
