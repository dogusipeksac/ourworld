#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator RunLakeAudit()
        {
            _context = "lake";
            yield return 2f;
            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
                MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 3f;
            var cycle = Object.FindAnyObjectByType<DayNightCycle>();
            var player = Object.FindAnyObjectByType<PlayerModeController>();
            if (player != null && player.FootController != null)
                player.FootController.TeleportTo(new Vector3(-179,.55f,0),Quaternion.identity);
            if (cycle != null) cycle.SetTimeOfDay(13f);
            yield return 1f;
            var lake = GameObject.Find("SultanbeyliLakeAndPineGrove_West");
            if (!lake || !Camera.main) { Bug("Missing lake or camera"); yield break; }
            Note("Lake renderers including trees and wildlife: " + lake.GetComponentsInChildren<Renderer>(true).Length);
            var water = lake.transform.Find("LakeWater");
            if (!water) Bug("Missing lake water");
            else Note("Surface shader " + water.GetComponent<Renderer>().sharedMaterial.shader.name);
            if (!WaterZone.TrySampleWater(new Vector3(-198,0,0),out float y,out float floor))
                Bug("Missing swim zone");
            else Note($"Water y={y}, floor={floor}");
            void CheckFloor(string label,Vector3 expected)
            {
                var go = GameObject.Find(label);
                var ray = new Ray(expected+Vector3.up*2,Vector3.down);
                if (!go || !go.TryGetComponent<Collider>(out var col) ||
                    !col.Raycast(ray,out var hit,3) || Mathf.Abs(hit.point.y-expected.y)>.02f)
                    Bug("Incorrect walkable height at "+label);
                else Note($"{label} y={hit.point.y:F3}");
            }
            CheckFloor("PierDeck",new Vector3(-182,.44f,0));
            CheckFloor("PierRamp",new Vector3(-167,.264f,0));
            CheckFloor("RentalDeck",new Vector3(-179,.50f,-3.4f));
            CheckFloor("LakeIslandGround",new Vector3(-214,.49f,8.5f));
            if (!water || water.GetComponent<Renderer>().sharedMaterial.shader.name!="GRIDROAM/LakeSurface")
                Bug("Unexpected water shader");
            Camera.main.fieldOfView = 52;
            Vector3 eye = new Vector3(-168.5f,4.64f,-9.5f), target = new Vector3(-194,.94f,2.5f);
            yield return CaptureIstanbulVerifyShot("LakeDay.png",eye,target);
            yield return CaptureIstanbulVerifyShot("LakeDeck.png",new Vector3(-170,2,-.5f),new Vector3(-191,.5f,0));
            yield return CaptureIstanbulVerifyShot("LakeAbove.png",new Vector3(-196,53,-15),new Vector3(-198,0,0));
            if (cycle != null) cycle.SetTimeOfDay(18.5f);
            yield return 1f;
            yield return CaptureIstanbulVerifyShot("LakeDusk.png",eye,target);
        }
    }
}
#endif
