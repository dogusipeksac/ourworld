#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.EditorTools
{
    /// <summary>-botMode simmenu: every card of the main menu's simulations drawer has to land the player at its activity.</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_simmenu()
        {
            yield return FishBoot();
            _context = "simulations menu";
            (string card, string prompt)[] expect =
            {
                ("Oto Servis & Modifiye", "own_car_bay"), ("Oto Yıkama İşletmesi", "auto_business_wash"),
                ("Aydos Çiftliği", "agro_office"), ("Direksiyon & Park Sınavları", "parking_academy")
            };
            MainMenuController menu = MainMenuController.Instance;
            int count = 1;
            for (int i = 0; i < count; i++)
            {
                menu.OpenMenu(true, true); yield return 1f;
                menu.OpenDrawer(MenuDrawer.Simulations, true); yield return 1f;
                Button[] cards = Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(b => b.name.StartsWith("SimCard_")).ToArray();
                count = cards.Length;
                Button card = cards.FirstOrDefault(b => b.name == "SimCard_" + i);
                if (card == null) { Bug("card missing " + i); yield break; }
                string title = card.transform.Find("Title").GetComponent<Text>().text;
                card.onClick.Invoke(); yield return 1.2f;
                if (i == 0 || i == 2) FishShot("Sim_menu" + i);
                FishShot("Sim_preview" + i, Camera.main.transform.position, Camera.main.transform.position + Camera.main.transform.forward);
                if (i % 2 == 0) Expect(FishPress("Btn_SimTeleport"), title + ": go button");
                else card.transform.Find("Btn_SimGo").GetComponent<Button>().onClick.Invoke();
                yield return FishUntil(() => !MainMenuController.IsMenuActive && !menu.IsTransitioning, 10f);
                yield return 1.5f;
                Vector3 at = Mode.FootController.transform.position;
                Expect(!MainMenuController.IsMenuActive && Mode.CurrentMode == ControlMode.OnFoot, $"{title}: in the world on foot at {at}");
                Expect(!WorldPlacementValidator.IsStandingSpotBlocked(at, out string blocker), $"{title}: free standing spot {blocker}");
                InteractableTrigger near = Object.FindObjectsByType<InteractableTrigger>(FindObjectsSortMode.None).OrderBy(t => (t.transform.position - at).sqrMagnitude).FirstOrDefault();
                Note($"{title}: nearest {near?.InteractableId} at {(near != null ? Vector3.Distance(near.transform.position, at) : 0f):0.0} m");
                string want = expect.FirstOrDefault(e => e.card == title).prompt;
                if (want != null) Expect(Mode.NearestInteractable != null && Mode.NearestInteractable.InteractableId == want, $"{title}: prompt is {Mode.NearestInteractable?.InteractableId}");
                if (title.StartsWith("Dal"))
                {
                    Hub.SetTouchMove(Vector2.up);
                    yield return FishUntil(() => OurWorld.Diving.DiveSystem.Instance.AtSurface, 14f);
                    Hub.SetTouchMove(Vector2.zero);
                    Expect(OurWorld.Diving.DiveSystem.Instance.AtSurface, $"walking off the pier reaches diving water {Mode.FootController.transform.position}");
                }
                if (want == "own_car_bay") Expect(OurWorld.Automotive.OwnCarBay.Instance.CarInBay(out string why), "own car stands in the bay " + why);
                FishShot("Sim_at" + i);
            }
            Expect(count == 10, count + " cards tested");
            Note("simmenu finished");
        }
    }
}
#endif
