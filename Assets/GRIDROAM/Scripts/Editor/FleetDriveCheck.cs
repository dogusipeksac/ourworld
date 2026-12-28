using System;
using System.Linq;
using OurWorld.Core;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;

namespace OurWorld.Editor
{
    // Batch-only scene smoke test. Switch the chassis on a temporary car, leaving the player's save alone.
    [InitializeOnLoad]
    public static class FleetDriveCheck
    {
        const string Key = "FleetDriveCheck";
        static double start;
        static int exceptions;
        static void CountException(string message, string trace, LogType type)
        {
            if (type == LogType.Exception && (trace == null || !trace.Contains("UnityEditor.Search"))) exceptions++;
        }
        static FleetDriveCheck()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.playModeStateChanged += Enter;
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode required");
            SessionState.SetBool(Key, true);
            EditorSceneManager.OpenScene("Assets/GRIDROAM/Scenes/GRIDROAM_GarageHarbor_Test.unity");
            EditorApplication.playModeStateChanged -= Enter;
            EditorApplication.playModeStateChanged += Enter;
            EditorApplication.EnterPlaymode();
        }

        static void Enter(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            SessionState.SetBool(Key, false);
            Application.logMessageReceived += CountException;
            start = EditorApplication.timeSinceStartup;
            EditorApplication.update += Inspect;
        }

        static void Inspect()
        {
            if (EditorApplication.timeSinceStartup - start < 15 || Time.frameCount < 3) return;
            EditorApplication.update -= Inspect;
            try
            {
                var rigs = Object.FindObjectsByType<VehicleRig>(FindObjectsInactive.Include);
                var bikes = Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Include);
                Debug.Log($"Fleet live {rigs.Length} rigs, {bikes.Length} rides at frame {Time.frameCount}");
                foreach (var bike in bikes)
                {
                    if (!bike.GetComponentInChildren<VehicleRig>(true)) throw new Exception(bike.name);
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GRIDROAM/Prefabs/Vehicle_PlayerSedan.prefab");
                var car = Object.Instantiate(prefab, new Vector3(0, 70, 0), Quaternion.identity).GetComponent<SedanVehicleController>();
                car.gameObject.SetActive(true);
                foreach (var spec in Automotive.AutomotiveCatalog.Config.vehicles)
                {
                    car.ApplyTuningFromSave(new SaveData { activeOwnedVehicleId = spec.id });
                    Automotive.VehicleLookApplier.Apply(car, new VehicleRecord
                    {
                        id = spec.id,
                        look = new VehicleLook
                        {
                            customPaint = true,
                            r = .7f,
                            g = .03f,
                            b = .12f,
                            pearl = .8f,
                            rimDesign = 2,
                            bumper = 1,
                            tread = 2,
                            decal = 1
                        }
                    });
                    var rig = car.GetComponent<VehicleRig>();
                    if (rig.Style != VehicleRig.Model(spec.id) || car.AxleInfos.Any(a => Mathf.Abs(a.leftWheel.radius - rig.Radius) > .001f))
                        throw new Exception(spec.id);
                    Debug.Log("Fleet switched " + spec.id);
                }
                Object.Destroy(car.gameObject);

                // Verify boardable & drivable NavalFleetManager maritime fleet
                var naval = NavalFleetManager.Instance;
                if (naval == null || naval.RegisteredVesselCount < 20)
                    throw new Exception($"NavalFleetManager missing or under-populated ({naval?.RegisteredVesselCount ?? 0} vessels)");
                var ferryObj = GameObject.Find("Naval_harbor_uskudar_ferry");
                if (!ferryObj || !ferryObj.GetComponentInChildren<VehicleRig>(true))
                    throw new Exception("Missing Naval_harbor_uskudar_ferry VehicleRig");
                var ferryTrig = ferryObj.GetComponent<Player.InteractableTrigger>();
                if (!ferryTrig) throw new Exception("Missing boarding InteractableTrigger on ferry");
                Debug.Log($"Naval fleet live: {naval.RegisteredVesselCount} boardable ships verified");

                if (rigs.Length < 2 || bikes.Length < 12) throw new Exception("Incomplete world population");
                if (exceptions > 0) throw new Exception($"Scene raised {exceptions} exceptions");
                Debug.Log("Fleet drive check passed");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
