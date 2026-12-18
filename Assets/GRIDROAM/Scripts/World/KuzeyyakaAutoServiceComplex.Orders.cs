using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    public sealed partial class KuzeyyakaAutoServiceComplex
    {
        private static void Report(string message)
        {
            if (!string.IsNullOrEmpty(message)) PlayerModeController.Instance?.RaiseStatusMessage(message);
        }

        private string Request(CustomerServiceJob job)
        {
            if (job.IsWashBay)
                return job.WashPackage switch
                {
                    1 => L("Arabamı yıkar mısın? İçini de süpürüp camları siler misin?", "Could you wash my car, vacuum the inside and clean the glass?"),
                    2 => L("İç dış yıkama istiyorum. Seramik cila ve lastik parlatma da yapar mısın?", "Could you wash it inside and out, wax the paint and shine the tires?"),
                    _ => L("Arabam çok kirlendi. Dışını yıkayıp kurular mısın?", "My car is filthy. Could you wash and dry the outside?")
                };
            string line = IsEn ? job.ComplaintEn+". Can you check it?" : job.ComplaintTr+". Bir bakar mısın?";
            foreach (var f in job.Faults)
                if (f.IsTuningMod) line += IsEn ? " I'd also like "+f.NameEn+"." : " Bir de "+f.NameTr+" istiyorum.";
            return line;
        }

        private bool Ready(int bay) => IsJobComplete(bay, out _);

        private static bool AllDiscoveredFixed(CustomerServiceJob job)
        {
            foreach (var f in job.Faults) if (f.Discovered && !f.IsFixed) return false;
            return true;
        }

        private static string WashSide(int zone) => zone switch
        {
            0 or 4 => L("Ön taraf","Front"),
            1 or 2 or 8 or 9 => L("Sol taraf","Left side"),
            3 or 7 or 10 => L("Sağ taraf","Right side"),
            _ => L("Arka taraf","Rear")
        };

        private static string WashAction(WashPanelStage stage) => stage switch
        {
            WashPanelStage.Dirty => L("Köpükle","Foam"),
            WashPanelStage.Foamed => L("Süngerle ov","Scrub"),
            WashPanelStage.Scrubbed => L("Durula","Rinse"),
            _ => L("Kurula","Dry")
        };

        private string NextTask(int bay)
        {
            if (!HasParkedJob(bay)) return "";
            var job = GetJob(bay);
            if (!job.Accepted)
                return job.CustomerName + L(" • Aracın sol arkasındaki müşteriyle konuş"," • Talk to the customer behind the car on the left");
            if (bay==1)
            {
                int done=0, next=-1;
                for (int i=0;i<8;i++)
                {
                    if (GetWashPanelStage(job,i)==WashPanelStage.Clean) done++;
                    else if (next<0) next=i;
                }
                if (next>=0)
                {
                    var stage = GetWashPanelStage(job,next);
                    return $"{done}/8 {L("temiz","clean")}  •  "+WashSide(next)+" › "+AreaName(next)+": "+
                        WashPanelStageName(stage,IsEn)+" → "+WashAction(stage);
                }
                if (job.PackageNeedsInterior && (!job.Vacuumed || !job.GlassDone))
                    return L("Sol taraf • İç süpürme ve cam temizliği","Left side • Vacuum and glass");
                if (job.PackageNeedsDetail && !job.TireShine) return L("Sağ taraf • Lastikleri parlat","Right side • Shine tires");
                if (job.PackageNeedsDetail)
                    for (int i=0;i<8;i++) if (job.WashZones[i]!=WashZoneState.Waxed)
                        return WashSide(i)+" › "+L("Cila: ","Wax: ")+AreaName(i);
            }
            else
            {
                if (!job.IsObdScanned)
                {
                    if (!job.HoodOpen && !job.EngineChecked) return L("Kaput • Kaputu aç","Hood • Open the hood");
                    if (!job.EngineChecked) return L("Kaput • Motoru incele","Hood • Inspect the engine");
                    if (!job.ObdConnected) return L("Kaput • OBD-II cihazını bağla","Hood • Connect the OBD-II scanner");
                    return L("Kaput • Arıza kodlarını oku","Hood • Read the fault codes");
                }
                if (IsLiftUp(0) && !job.IsInspected) return L("Sol ön tekerlek • Alt takımı incele","Front left wheel • Inspect underneath");
                for (int pass=0;pass<2;pass++)
                foreach (var f in job.Faults)
                {
                    if (f.IsFixed || !f.Discovered || (pass==0 && f.NeedsLift!=IsLiftUp(0))) continue;
                    if (f.NeedsLift!=IsLiftUp(0)) return LiftLabel();
                    string where = Station(f) switch {
                        Point.Wheel => L("Sol ön tekerlek","Front left wheel"),
                        Point.Rear => L("Bagaj","Trunk"),
                        Point.Body => L("Sol kapı","Left door"),
                        _ => L("Kaput","Hood")
                    };
                    return where+" • "+(IsEn ? f.NameEn : f.NameTr);
                }
                if (!job.IsInspected || !IsLiftDown(0)) return LiftLabel();
                if (!job.Verified) return L("Kaput • Onarımı kontrol et","Hood • Check the repair");
            }
            return job.CustomerName+L(" • Anahtarı müşteriye teslim et"," • Return the keys");
        }

        private void DrawCustomer(int bay)
        {
            var job = GetJob(bay);
            bool ready = Ready(bay);
            title.text = job.CustomerName+"   •   "+job.CarModel;
            if (conversation!=bay)
            {
                detail.text = ready ? L("Arabam hazır mı?","Is my car ready?") :
                    job.Accepted ? NextTask(bay) : bay==1 ? L("Merhaba usta, yıkama için geldim.","Hi, I'm here for a wash.") :
                    L("Merhaba usta, arabamda bir sorun var.","Hi, something's wrong with my car.");
                Option(L("Konuş","Talk"),()=>
                {
                    conversation=bay;
                    var foot = PlayerModeController.Instance.FootController.transform;
                    Vector3 dir = Vector3.ProjectOnPlane(points[bay].transform.position-foot.position,Vector3.up);
                    if (dir.sqrMagnitude>.01f) foot.rotation = Quaternion.LookRotation(dir);
                });
                return;
            }
            detail.text = Request(job);
            if (ready)
            {
                detail.text = L("Her şey tamam mı? Anahtarı alabilir miyim?","All set? Can I have the keys?");
                Option(L("Teslim et, ödemeyi al","Hand over & get paid"),()=>
                {
                    if (GetJob(bay)==job && !TryDeliverCompletedCar(bay,out _,out var msg)) Report(msg);
                    conversation=-1;
                });
            }
            else if (!job.Accepted)
            {
                Option(L("Kabul et","Accept"),()=>
                {
                    if (GetJob(bay)==job) AcceptJob(bay);
                    conversation=-1;
                    Report(NextTask(bay));
                });
                Option(L("Reddet","Decline"),()=>
                {
                    if (GetJob(bay)==job && DeclineJob(bay,out var msg)) Report(msg);
                    conversation=-1;
                });
            }
            else
            {
                IsJobComplete(bay,out string missing);
                detail.text = L("Ne durumda usta?","How is it going?")+"\n"+missing;
                Option(L("Devam ediyorum","Still working"),()=>{conversation=-1; Report(NextTask(bay));});
                return;
            }
            Option(L("Birazdan","Later"),()=>conversation=-1);
        }

        private static Point Station(MechanicPartFault f) => f.Id switch
        {
            "brakes" or "susp" or "mod_rims" or "mod_lower" or "mod_neon" => Point.Wheel,
            "mod_spoiler" => Point.Rear,
            "mod_paint" or "mod_tint" => Point.Body,
            _ => Point.Hood
        };

        private int FindFault(Point station)
        {
            var job = GetJob(0);
            int fallback = -1;
            for (int i=0;i<job.Faults.Count;i++)
            {
                var f = job.Faults[i];
                if (!f.Discovered || f.IsFixed || Station(f)!=station) continue;
                if (f.NeedsLift==IsLiftUp(0)) return i;
                fallback=i;
            }
            return fallback;
        }

        private string LiftLabel() => IsLiftUp(0) ? L("Lifti indir","Lower lift") : L("Lifti kaldır","Raise lift");

        internal void StartLiftWork(int tab)
        {
            if (!HasParkedJob(0) || IsLiftMoving(0)) return;
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(new Vector3(113.07f,0,30.96f),
                new Vector3(113.06f,1.44f,31.66f),LiftLabel(),Color.yellow,false,1.9f,tab,
                () => ToggleLift(0,out _),ServiceTool.Lift);
        }

        private void DrawRepair(Point point)
        {
            var job = GetJob(0);
            title.text = points[(int)point].GetLocalizedPrompt();
            detail.text = NextTask(0);
            if (point==Point.Lift) { Option(LiftLabel(),()=>StartLiftWork(-1)); return; }
            if (point==Point.Diagnostic || (point==Point.Hood && !job.IsObdScanned))
            {
                detail.text = L("Belirti: ","Symptom: ")+(IsEn ? job.ComplaintEn : job.ComplaintTr);
                if (job.EngineChecked) detail.text += "\n"+EngineInspectionClue(job,IsEn);
                if (IsLiftUp(0)) { Option(LiftLabel(),()=>StartLiftWork(-1)); return; }
                if (point==Point.Hood && !job.HoodOpen && !job.EngineChecked)
                {
                    Option(L("Kaputu aç","Open the hood"),()=>HoodStep(job,0));
                    return;
                }
                if (point==Point.Hood && !job.EngineChecked)
                {
                    Option(L("Motoru incele","Inspect the engine"),()=>HoodStep(job,1));
                    return;
                }
                if (!job.ObdConnected) { Option(L("OBD-II cihazını bağla","Connect OBD-II"),()=>HoodStep(job,2)); return; }
                Option(L("Arıza kodlarını oku","Read fault codes"),()=>HoodStep(job,3));
                return;
            }
            if (point==Point.Hood && AllDiscoveredFixed(job) && job.IsInspected && !job.Verified)
            {
                title.text = L("Son kontrol","Final check");
                detail.text = L("Belirti: ","Symptom: ")+(IsEn ? job.ComplaintEn : job.ComplaintTr);
                if (!IsLiftDown(0)) { Option(LiftLabel(),()=>StartLiftWork(-1)); return; }
                Option(L("Onarımı kontrol et","Check the repair"),()=>FinalCheck(job));
                return;
            }
            if (point==Point.Wheel && !job.IsInspected)
            {
                if (!IsLiftUp(0)) Option(LiftLabel(),()=>StartLiftWork(-1));
                else Option(L("Alt takımı incele","Inspect underside"),()=>
                    AutoServiceLiveActionRunner.EnsureInstance().RunAction(Bay1Pos+new Vector3(-1.48f,0,.44f),
                        Bay1Pos+new Vector3(-.55f,1.36f,.44f),title.text,Color.cyan,false,1.8f,-1,
                        ()=>{ RunUnderInspection(0,out string msg); Report(msg); },ServiceTool.Inspection));
                return;
            }
            int index=FindFault(point);
            if (index<0)
            {
                detail.text = L("Buradaki işler tamam. ","All done here. ")+NextTask(0);
                if (!IsLiftDown(0) || !job.IsInspected) Option(LiftLabel(),()=>StartLiftWork(-1));
                return;
            }
            var f=job.Faults[index];
            title.text = (IsEn ? f.NameEn : f.NameTr)+"   "+f.ObdCode;
            detail.text = StageLabel(f,IsEn);
            if (f.NeedsLift!=IsLiftUp(0)) { Option(LiftLabel(),()=>StartLiftWork(-1)); return; }
            if (StageIsPart(f))
            {
                Option((f.IsTuningMod ? L("Tak","Install") : L("Orijinal","OEM"))+$" · {f.PartCostTl} ₺",()=>Repair(index,0));
                if (!f.IsTuningMod) Option(L("Yan sanayi","Aftermarket")+$" · {AftermarketCost(f)} ₺",()=>Repair(index,1));
            }
            else Option(StageNames(f.Id,IsEn)[f.Stage],()=>Repair(index,0));
        }

        /// <summary>Hood diagnosis, one physical step at a time: 0 open hood, 1 inspect engine, 2 plug in OBD-II, 3 read codes.</summary>
        private void HoodStep(CustomerServiceJob job,int step)
        {
            bool dash = step>=2; // the OBD-II port is under the dash, by the driver's door
            Vector3 stand = dash ? Bay1Pos+new Vector3(-1.48f,0,.45f) : Bay1Pos+new Vector3(-1.48f,0,1.64f);
            Vector3 look = dash ? Bay1Pos+new Vector3(-.78f,step==2 ? .74f : .98f,.48f) : Bay1Pos+new Vector3(-.51f,1.19f,1.61f);
            string label = step switch
            {
                0 => L("Kaput açılıyor","Opening the hood"),
                1 => L("Motor inceleniyor","Inspecting the engine"),
                2 => L("OBD-II cihazı bağlanıyor","Connecting OBD-II"),
                _ => L("Arıza kodları okunuyor","Reading fault codes")
            };
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(stand,look,label,Color.cyan,step==2,step==0 ? 1.3f : 1.9f,-1,()=>
                {
                    if (GetJob(0)!=job) return;
                    string msg;
                    switch (step)
                    {
                        case 0: OpenHood(0,out msg); break;
                        case 1: InspectEngineBay(0,out msg); break;
                        case 2: ConnectObd(0,out msg); break;
                        default: ReadObdCodes(0,out msg); break;
                    }
                    Report(msg);
                },step>=2 ? ServiceTool.Scanner : ServiceTool.Inspection,!dash);
        }

        private void FinalCheck(CustomerServiceJob job)
        {
            // Road-test readout through the OBD-II port under the dash; the hood closes when it passes.
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(Bay1Pos+new Vector3(-1.48f,0,.45f),
                Bay1Pos+new Vector3(-.78f,.98f,.48f),L("Son kontrol yapılıyor","Running the final check"),Color.green,false,2,-1,()=>
                {
                    if (GetJob(0)!=job) return;
                    RunFinalCheck(0,out string msg);
                    Report(msg);
                },ServiceTool.Scanner,false);
        }

        private void Repair(int index,int option)
        {
            var job=GetJob(0);
            var f=job.Faults[index];
            AutoServiceSimPanel.GetFaultWorkSpot(f,out var pos,out var look,out bool crouch,out var color);
            var runner=AutoServiceLiveActionRunner.EnsureInstance();
            runner.RunAction(pos,look,StageLabel(f,IsEn),color,crouch,1.85f,-1,() =>
            {
                if (GetJob(0)!=job || job.Faults[index].Stage!=f.Stage) return;
                TryAdvanceStage(0,index,option,runner.Torque,out string msg);
                Report(msg);
            },AutoServiceSimPanel.StageTool(f),AutoServiceSimPanel.UsesCover(f),StageIsTorque(f));
        }
    }
}
