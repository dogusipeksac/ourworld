using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    public sealed partial class KuzeyyakaAutoServiceComplex
    {
        private static Vector3 WaitingSpot(BaySlot bay) => bay.BayParkPos+new Vector3(-3.5f,.06f,-2.94f);

        /// <summary>A simple bench at each bay's waiting spot (existing oak + steel PBR, no shadows).</summary>
        private void BuildWaitingBenches()
        {
            Material wood = MakePbrMat("MAT_WaitingBenchWood", new Color(0.62f, 0.44f, 0.28f), 0.26f, "wood_oak_albedo", new Vector2(2f, 1f), "wood_oak_normal");
            _owned.Add(wood);
            for (int i=0;i<2;i++)
            {
                BaySlot bay = _bays[i];
                Vector3 spot = WaitingSpot(bay);
                Vector3 face = bay.BayParkPos-spot;
                face.y = 0;
                Quaternion rot = Quaternion.LookRotation(face.normalized);
                Transform bench = Group(i==0 ? "Waiting bench (repair)" : "Waiting bench (wash)",transform);
                bench.SetPositionAndRotation(new Vector3(spot.x,0,spot.z),rot);
                CreateBox("Seat",bench,new Vector3(0,.44f,-.1f),new Vector3(1.3f,.06f,.44f),wood,true);
                CreateBox("Back",bench,new Vector3(0,.72f,-.33f),new Vector3(1.3f,.42f,.05f),wood,false);
                for (int x=-1;x<=1;x+=2)
                    CreateBox("Leg",bench,new Vector3(x*.58f,.21f,-.1f),new Vector3(.05f,.42f,.4f),_steelMat,false);
            }
        }

        private void UpdateVisitor(BaySlot bay,float dt)
        {
            if (!bay.CustomerNpc || !bay.NpcRoot || bay.Job == null) { bay.Departure=0; return; }
            bool leaving = bay.Departure>0;
            if (!leaving && bay.State!=ServiceBayState.ParkedWaiting) return;
            Transform root = bay.NpcRoot;
            Vector3 door = bay.BayParkPos+new Vector3(-.66f,.06f,.38f);
            Vector3 outside = door+Vector3.left*.97f;
            Vector3 corner = bay.BayParkPos+new Vector3(-1.72f,.06f,-2.94f);
            Vector3 wait = WaitingSpot(bay);
            Vector3 destination;
            if (!leaving)
            {
                // Out of the car, the customer waits by the door to explain the problem;
                // once Deniz takes the job they walk to the waiting bench.
                destination = !bay.Job.Accepted ? outside :
                    root.position.x>outside.x+.02f ? outside :
                    root.position.z>corner.z+.02f ? corner : wait;
            }
            else
            {
                if (bay.LiftCurrentY>0) return;
                bay.Departure = Mathf.Max(0,bay.Departure-dt);
                destination = bay.Departure>2.05f ? corner : bay.Departure>.64f ? outside : door;
            }
            Vector3 delta = destination-root.position;
            float step = leaving ? 2.6f : 1.58f;
            bool walking = delta.sqrMagnitude>.0004f;
            if (walking) root.position = Vector3.MoveTowards(root.position,destination,step*dt);
            Vector3 heading = walking ? delta : bay.CarRoot.transform.position-root.position;
            if (!walking && !leaving && conversation==(bay.IsWashBay ? 1 : 0) && OurWorld.Player.PlayerModeController.Instance)
                heading = OurWorld.Player.PlayerModeController.Instance.FootController.transform.position-root.position;
            heading.y = 0;
            if (heading.sqrMagnitude>.0001f)
                root.rotation = Quaternion.Slerp(root.rotation,Quaternion.LookRotation(heading),1-Mathf.Exp(-10*dt));
            bool seated = !leaving && !walking && bay.Job.Accepted && (root.position-wait).sqrMagnitude<.01f;
            if (seated)
            {
                // Sit facing the car while the work goes on.
                heading = bay.CarRoot.transform.position-root.position;
                heading.y = 0;
                root.rotation = Quaternion.Slerp(root.rotation,Quaternion.LookRotation(heading),1-Mathf.Exp(-10*dt));
            }
            if (seated!=bay.Seated)
            {
                // Same convention as the seated tea guests: the humanoid root rests on the 0.47 m seat.
                bay.Seated = seated;
                var body = bay.CustomerNpc.transform;
                body.localPosition = seated ? new Vector3(0,.47f-.06f,-.12f) : Vector3.zero;
                bay.CustomerNpc.SetSitting(seated);
                if (seated) bay.CustomerNpc.SetSeatContact(root.position.y-.06f,1f);
            }
            if (!seated) bay.CustomerNpc.SetLocomotion(walking ? step : 0,true,0,heading.normalized);
            bool react = leaving && bay.Departure<3.76f && bay.Departure>2.05f;
            bool happy = bay.Job.Satisfaction>=70;
            if (react && !bay.Reaction)
            {
                var bubble = Group("Customer feedback",root,Vector3.up*2.17f);
                bay.Reaction = bubble.gameObject.AddComponent<TextMesh>();
                bay.Reaction.anchor = TextAnchor.MiddleCenter;
                bay.Reaction.fontSize = 52;
                bay.Reaction.characterSize = .034f;
                bay.Reaction.color = happy ? new Color(.51f,1,.68f) : new Color(1,.6f,.32f);
                bay.Reaction.text = bay.Job.Declined ? (IsEn ? "Fine, I'll go elsewhere." : "Peki, başka yere giderim.") :
                    happy ? (IsEn ? "Great job!" : "Eline sağlık!") : (IsEn ? "Still needs work!" : "İş eksik kalmış!");
                if (bay.Job.Declined) bay.Reaction.color = new Color(.86f,.9f,1f);
                if (bay.Tip>0) bay.Reaction.text += (IsEn ? "\nTip +" : "\nBahşiş +")+bay.Tip+" ₺";
                bubble.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            if (bay.Reaction)
            {
                if (!sceneCamera) sceneCamera = Camera.main;
                if (sceneCamera) bay.Reaction.transform.rotation = sceneCamera.transform.rotation;
                if (bay.Departure<=2.05f) bay.Reaction.gameObject.SetActive(false);
            }
            if (react && !bay.Job.Declined)
            {
                float gap = happy ? .035f+.14f*Mathf.Abs(Mathf.Sin(bay.Departure*9)) : .42f;
                Vector3 center = root.position+Vector3.up*1.27f+root.forward*.42f;
                bay.CustomerNpc.SetDualHandAction(true,center-root.right*gap,center+root.right*gap,1,1,4,6);
            }
            else bay.CustomerNpc.SetDualHandAction(false,default,default,0,0);
            if (leaving && bay.Departure<=0)
            {
                root.gameObject.SetActive(false);
                if (bay.Driver) bay.Driver.gameObject.SetActive(true);
            }
        }
    }
}
