using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    public sealed partial class KuzeyyakaAutoServiceComplex
    {
        private enum Point
        {
            MechanicGuest, WashGuest, Lift, Diagnostic, Hood, Wheel, Body, Rear,
            Lance, FrontWash, LeftWash, RightWash, RearWash, Count
        }

        private readonly InteractableTrigger[] points = new InteractableTrigger[(int)Point.Count];
        private readonly Button[] buttons = new Button[3];
        private readonly Text[] captions = new Text[3];
        private readonly System.Action[] commands = new System.Action[3];
        private RectTransform hint;
        private Text title, detail, guide;
        private Canvas workCanvas;
        private Camera sceneCamera;
        private Point current = Point.Count;
        private int choices;
        private int conversation = -1;
        private bool refreshPoints = true;
        private bool english;
        private float redrawAt;
        private int guideBay = -1;
        private static string L(string tr,string en) => IsEn ? en : tr;

        private void SetupWorkPoints()
        {
            void Add(Point point, Vector3 location, string tr, string en, float radius = 1.8f)
            {
                var t = CreateBayTrigger("Work_"+point,location,"service_"+point,tr,en);
                t.Configure(InteractableKind.ServicePoint,t.InteractableId,"ui.btn.talk",radius);
                t.enabled = false;
                points[(int)point] = t;
            }
            Add(Point.MechanicGuest,Bay1Pos,"Müşteriyle konuş","Talk to customer",4.1f);
            Add(Point.WashGuest,Bay2Pos,"Müşteriyle konuş","Talk to customer",4.1f);
            Add(Point.Lift,new Vector3(113.06f,0,31.46f),"Lift kumandası","Lift controls",1.4f);
            Add(Point.Diagnostic,new Vector3(111.66f,0,31.1f),"OBD-II bağla","Connect OBD-II");
            Add(Point.Hood,Bay1Pos+new Vector3(-.48f,0,2.32f),"Motoru kontrol et","Check engine");
            Add(Point.Wheel,Bay1Pos+new Vector3(-1.07f,0,1.22f),"Ön tekerlek","Front wheel");
            Add(Point.Body,Bay1Pos+new Vector3(-1.12f,0,-.32f),"Kaporta","Bodywork");
            Add(Point.Rear,Bay1Pos+Vector3.back*2.32f,"Bagaj","Trunk");
            Add(Point.Lance,new Vector3(132.35f,0,33.42f),"Yıkama tabancası","Pressure washer");
            Add(Point.FrontWash,Bay2Pos+Vector3.forward*2.34f,"Ön tarafı yıka","Wash front");
            Add(Point.LeftWash,Bay2Pos+Vector3.left*1.1f,"Sol tarafı yıka","Wash left",2.05f);
            Add(Point.RightWash,Bay2Pos+Vector3.right*1.1f,"Sağ tarafı yıka","Wash right",2.05f);
            Add(Point.RearWash,Bay2Pos+Vector3.back*2.34f,"Arka tarafı yıka","Wash rear");
            OnServiceStateChanged += InvalidatePoints;
            BuildWorkHud();
        }

        private Text WorkText(Transform parent,string label,Vector2 size,float y,int font)
        {
            var text = new GameObject(label,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(parent,false);
            text.rectTransform.sizeDelta = size;
            text.rectTransform.anchoredPosition = new Vector2(0,y);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.alignment = TextAnchor.MiddleCenter;
            text.fontSize = text.resizeTextMaxSize = font;
            text.resizeTextMinSize = 19;
            text.resizeTextForBestFit = true;
            text.raycastTarget = false;
            return text;
        }

        private void BuildWorkHud()
        {
            OurWorldUiKit.EnsureInitialized();
            workCanvas = Group("Workshop prompts",transform).gameObject.AddComponent<Canvas>();
            workCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            workCanvas.sortingOrder = 176;
            var scale = workCanvas.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920,1080);
            scale.matchWidthOrHeight = .5f;
            workCanvas.gameObject.AddComponent<GraphicRaycaster>();
            var bg = new GameObject("Workshop interaction",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            hint = bg.rectTransform;
            hint.SetParent(workCanvas.transform,false);
            hint.sizeDelta = new Vector2(720,228);
            bg.sprite = OurWorldUiKit.CardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(.025f,.055f,.092f,.96f);
            title = WorkText(hint,"Speaker",new Vector2(670,40),84,29);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(1,.79f,.37f);
            detail = WorkText(hint,"Request",new Vector2(678,66),30,26);
            for (int i=0;i<buttons.Length;i++)
            {
                int slot = i;
                var image = new GameObject("Choice "+i,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                image.rectTransform.SetParent(hint,false);
                image.sprite = OurWorldUiKit.SubCardSprite;
                image.type = Image.Type.Sliced;
                image.color = i==0 ? new Color(.12f,.65f,.55f) : new Color(.15f,.26f,.37f);
                buttons[i] = image.gameObject.AddComponent<Button>();
                buttons[i].targetGraphic = image;
                buttons[i].onClick.AddListener(()=>Choose(slot));
                captions[i] = WorkText(image.transform,"Label",new Vector2(206,76),0,26);
                captions[i].fontStyle = FontStyle.Bold;
            }
            hint.gameObject.SetActive(false);
            guide = WorkText(workCanvas.transform,"Next task",new Vector2(850,66),0,27);
            guide.fontStyle = FontStyle.Bold;
            guide.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2,-2);
            guide.gameObject.SetActive(false);
        }

        private void Option(string label,System.Action command)
        {
            captions[choices].text = label;
            commands[choices++] = command;
        }

        private void Choose(int slot)
        {
            var mode = PlayerModeController.Instance;
            if (!mode || mode.IsModalLocked || current==Point.Count || refreshPoints ||
                slot>=choices || mode.NearestInteractable!=points[(int)current]) return;
            var action = commands[slot];
            InvalidatePoints();
            action?.Invoke();
        }

        private void InvalidatePoints() => refreshPoints = true;

        private void StartPoint(InteractableTrigger trigger)
        {
            if (current!=Point.Count && points[(int)current]==trigger) Choose(0);
        }

        private void RefreshPoints()
        {
            for (int i=0;i<points.Length;i++)
            {
                Point p = (Point)i;
                int bay = p==Point.WashGuest || p>=Point.Lance ? 1 : 0;
                bool active = HasParkedJob(bay);
                var job = GetJob(bay);
                if (active && i>1)
                {
                    active = job.Accepted;
                    if (p==Point.Diagnostic) active &= !job.IsObdScanned;
                    if (p==Point.Body || p==Point.Rear) active &= FindFault(p)>=0;
                }
                points[i].enabled = active;
            }
            if (guideBay>=0) guide.text = NextTask(guideBay);
        }

        private void LateUpdate()
        {
            if (!hint) return;
            var mode = PlayerModeController.Instance;
            bool free = mode && !mode.IsModalLocked && mode.CurrentMode==ControlMode.OnFoot && mode.FootController;
            for (int i=0;i<2;i++)
                if (_bays[i].NpcRoot) points[i].transform.position = _bays[i].NpcRoot.position;
            bool dirty = refreshPoints || english!=IsEn;
            if (dirty)
            {
                english = IsEn;
                refreshPoints = false;
                RefreshPoints();
            }
            var target = free ? mode.NearestInteractable : null;
            int id = target && target.isActiveAndEnabled ? System.Array.IndexOf(points,target) : -1;
            Point next = id<0 ? Point.Count : (Point)id;
            if (next!=current)
            {
                conversation = -1;
                current = next;
                dirty = true;
            }
            if (free)
            {
                Vector3 pos = mode.FootController.transform.position;
                int bay = pos.x<122 ? 0 : 1;
                if ((pos-_bays[bay].BayParkPos).sqrMagnitude>104 || !HasParkedJob(bay)) bay=-1;
                if (guideBay!=bay)
                {
                    guideBay=bay;
                    if (bay>=0) guide.text = NextTask(bay);
                }
            }
            bool showGuide = free && guideBay>=0 && conversation<0;
            if (guide.gameObject.activeSelf!=showGuide) guide.gameObject.SetActive(showGuide);
            if (showGuide) guide.transform.position = new Vector3(Screen.safeArea.center.x,Screen.safeArea.yMax-97*workCanvas.scaleFactor,0);
            if (id<0)
            {
                if (hint.gameObject.activeSelf) hint.gameObject.SetActive(false);
                return;
            }
            if (dirty || Time.unscaledTime>=redrawAt) DrawPoint();
            if (!sceneCamera) sceneCamera = Camera.main;
            if (!sceneCamera) return;
            Vector3 screen = sceneCamera.WorldToScreenPoint(target.transform.position+Vector3.up*(id<2 ? 2.36f : 1.74f));
            Rect safe = Screen.safeArea;
            float scale = workCanvas.scaleFactor;
            float fit = Mathf.Min(1,(safe.width-24)/(720*scale));
            hint.localScale = Vector3.one*fit;
            Vector2 half = hint.sizeDelta*(.5f*scale*fit);
            if (screen.z<=0) screen = new Vector3(safe.center.x,safe.center.y,0);
            // Thumb zones stay free: the card keeps to the middle third (joystick on the left, actions on the right)
            // and above the bottom ~28% of the screen where both thumbs rest.
            screen.x = Mathf.Clamp(screen.x,safe.center.x-half.x*.25f,safe.center.x+half.x*.25f);
            screen.x = Mathf.Clamp(screen.x,safe.xMin+half.x+8,safe.xMax-half.x-8);
            screen.y = Mathf.Clamp(screen.y,safe.yMin+half.y+300*scale,Mathf.Max(safe.yMin+half.y+300*scale,safe.yMax-half.y-150*scale));
            screen.z = 0;
            hint.position = screen;
            if (!hint.gameObject.activeSelf) hint.gameObject.SetActive(true);
        }

        private void DrawPoint()
        {
            choices = 0;
            redrawAt = float.PositiveInfinity;
            if (current<=Point.WashGuest) DrawCustomer((int)current);
            else if (current>=Point.Lance) DrawWash(current);
            else DrawRepair(current);
            for (int i=0;i<buttons.Length;i++)
            {
                buttons[i].gameObject.SetActive(i<choices);
                if (i>=choices) continue;
                float width = 690f/choices;
                var rect = (RectTransform)buttons[i].transform;
                rect.anchoredPosition = new Vector2((i-(choices-1)*.5f)*width,-58);
                rect.sizeDelta = new Vector2(width-10,88);
                captions[i].rectTransform.sizeDelta = new Vector2(width-26,78);
            }
        }
    }
}
