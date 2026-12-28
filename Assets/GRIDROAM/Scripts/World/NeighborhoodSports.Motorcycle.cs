using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    public sealed partial class NeighborhoodSports
    {
        private void BuildMotorcycles()
        {
            AudioClip sharedEngineLoop = CreateMotorcycleEngineLoop();

            // 5 distinct motorcycles spread across Petrol Yolu, Fatih Blvd, Havadis St., Kadife St., and Eyyubi Ave
            // (none clustered on No:48's doorstep, rewarding exploration across the full district!)
            (string objName, string triggerId, Vector3 pos, float yaw, Color paintColor)[] bikes =
            {
                ("PetrolYolu_Motosiklet", "selman_motorcycle",  new Vector3(-24.0f, 0.12f,  -72.2f),  90f, new Color(0.61f, 0.14f, 0.075f)),
                ("Fatih_Motosiklet",      "fatih_motorcycle",   new Vector3( 46.0f, 0.12f,  132.4f), 270f, new Color(0.10f, 0.48f, 0.56f)),
                ("Havadis_Motosiklet",    "havadis_motorcycle", new Vector3( 52.0f, 0.12f,  180.6f), 270f, new Color(0.14f, 0.24f, 0.54f)),
                ("Kadife_Motosiklet",     "kadife_motorcycle",  new Vector3(-42.0f, 0.12f, -180.6f),  90f, new Color(0.78f, 0.50f, 0.12f)),
                ("Eyyubi_Motosiklet",     "eyyubi_motorcycle",  new Vector3(-152.5f,0.12f,  -14.5f),   0f, new Color(0.16f, 0.42f, 0.26f))
            };

            for (int i = 0; i < bikes.Length; i++)
            {
                var m = bikes[i];
                BuildMotorcycleAt(m.objName, m.triggerId, m.pos, m.yaw, m.paintColor, sharedEngineLoop);
            }
        }

        private void BuildMotorcycleAt(string objName, string triggerId, Vector3 worldPos, float yaw,
            Color paint, AudioClip engineLoop)
        {
            Transform motor = Child(transform, objName, worldPos);
            motor.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (Physics.Raycast(motor.position + Vector3.up, Vector3.down, out RaycastHit surface, 1.8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                motor.position = surface.point + Vector3.up * 0.018f;
            Transform visual = Child(motor, "Leaning frame", Vector3.zero);
            var model = Vehicle.VehicleRig.StreetRide(visual, objName, true, paint);
            AudioSource engine = motor.gameObject.AddComponent<AudioSource>();
            engine.clip = engineLoop;
            engine.loop = true;
            engine.playOnAwake = false;
            engine.spatialBlend = 0.8f;
            engine.minDistance = 1.5f;
            engine.maxDistance = 24f;
            engine.volume = 0.14f;
            motor.gameObject.AddComponent<BicycleController>().ConfigureMotorcycle(visual,
                model.Find("Fork"), model.Find("Fork/Wheel_Front"), model.Find("Wheel_Rear"), engine);
            motor.gameObject.AddComponent<InteractableTrigger>()
                .Configure(InteractableKind.Motorcycle, triggerId, "ui.btn.ride_motorcycle", 2.7f);
        }

        private AudioClip CreateMotorcycleEngineLoop()
        {
            const int sampleRate = 22050;
            var samples = new float[sampleRate];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)sampleRate * 2f * Mathf.PI;
                float pulse = 0.49f + 0.31f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(19f * t), 3f) +
                    0.19f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(19f * t + 2.16f), 3f);
                samples[i] = pulse * (0.32f * Mathf.Sin(57f * t) + 0.13f * Mathf.Sin(95f * t) + 0.07f * Mathf.Sin(152f * t));
            }
            AudioClip clip = AudioClip.Create("Selman motorcycle twin engine", sampleRate, 1, sampleRate, false);
            clip.SetData(samples, 0);
            _ownedAssets.Add(clip);
            return clip;
        }
    }
}
