using OurWorld.Core;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    public sealed partial class KuzeyyakaAutoServiceComplex
    {
        // Indices 0–7 are physical panels. 8–10 are vacuum, glass and tire dressing.
        private static readonly int[][] WashAreas =
        {
            new[] { 0,4 }, new[] { 2,1,8,9 }, new[] { 3,7,10 }, new[] { 5,6 }
        };
        private readonly int[] selectedArea = new int[4];
        private static string AreaName(int i) => i switch
        {
            8 => L("İç süpürme","Vacuum"),
            9 => L("Camlar","Windows"),
            10 => L("Lastikler","Tires"),
            _ => IsEn ? WashZonesEn[i] : WashZonesTr[i]
        };

        private static bool AreaDone(CustomerServiceJob job,int zone) => zone switch
        {
            8 => job.Vacuumed || !job.PackageNeedsInterior,
            9 => job.GlassDone || !job.PackageNeedsInterior,
            10 => job.TireShine || !job.PackageNeedsDetail,
            _ => GetWashPanelStage(job,zone)==WashPanelStage.Clean &&
                 (!job.PackageNeedsDetail || job.WashZones[zone]==WashZoneState.Waxed)
        };

        private void DrawWash(Point point)
        {
            var job = GetJob(1);
            bool station = point==Point.Lance;
            int side = station ? 2 : (int)point-(int)Point.FrontWash;
            int[] areas = WashAreas[side];
            // Arriving at a side shows the first unfinished area there, not a finished one.
            if (AreaDone(job,areas[selectedArea[side]]))
                for (int k=0;k<areas.Length;k++)
                    if (!AreaDone(job,areas[k])) { selectedArea[side]=k; break; }
            int zone = areas[selectedArea[side]];
            string progress = L("İlerleme %","Progress ")+GetWashProgressPct(job)+(IsEn ? "%" : "");
            if (zone>=8)
            {
                title.text = AreaName(zone)+"   •   "+progress;
                bool complete = zone==8 ? job.Vacuumed : zone==9 ? job.GlassDone : job.TireShine;
                bool needed = zone==10 ? job.PackageNeedsDetail : job.PackageNeedsInterior;
                detail.text = complete ? L("Tamamlandı","Done") :
                    PackageName(job.WashPackage,IsEn)+(needed ? "" : L(" • isteğe bağlı (bahşiş)"," • optional (tip)"));
                if (!complete)
                {
                    string action = zone==8 ? L("İçini süpür","Vacuum inside") : zone==9 ? L("Camları temizle","Clean windows") : L("Lastikleri parlat","Shine tyres");
                    Option(action,()=>Wash(zone,5,action));
                }
            }
            else
            {
                var stage = GetWashPanelStage(job,zone);
                title.text = AreaName(zone)+" • "+WashPanelStageName(stage,IsEn)+"   •   "+progress;
                bool pro = SaveManager.Instance && SaveManager.Instance.Data.hasProWashCannon;
                void Tool(int tool,string label) => Option(label,()=>Wash(zone,tool,label));
                switch (stage)
                {
                    case WashPanelStage.Dirty:
                        detail.text = job.Streaked[zone] ? L("Kir izi kaldı. Tekrar köpükle.","Dirt film left. Foam again.") :
                            job.HeavyMud[zone] ? L("Kurumuş çamur • Önce köpükle yumuşat","Caked mud • Soften it with foam first") :
                            L("Kirli • Önce köpükle","Dirty • Foam it first");
                        Tool(0,L("Köpükle","Foam"));
                        break;
                    case WashPanelStage.Foamed:
                        detail.text = L("Köpüklü • Süngerle ov, kiri kaldır","Foamed • Scrub to lift the dirt");
                        Tool(1,L("Süngerle ov","Scrub"));
                        break;
                    case WashPanelStage.Scrubbed:
                        float wait = FoamDwellSeconds(pro)-(Time.realtimeSinceStartup-job.FoamAt[zone]);
                        if (wait>0)
                        {
                            detail.text = L("Ovulmuş • Köpüğün işlemesini bekle","Scrubbed • Let the foam soak")+$"  {Mathf.CeilToInt(wait)} s";
                            redrawAt = Time.unscaledTime+.5f;
                        }
                        else
                        {
                            detail.text = L("Ovulmuş • Tazyikli suyla durula","Scrubbed • Rinse with pressure water");
                            Tool(2,L("Tazyikli suyla yıka","Pressure rinse"));
                        }
                        break;
                    case WashPanelStage.Rinsed:
                        detail.text = L("Durulanmış • Islak, mikrofiber bezle kurula","Rinsed • Wet, dry it with microfiber");
                        Tool(3,L("Mikrofiber bezle sil ve kurula","Wipe dry with microfiber"));
                        break;
                    default:
                        bool waxed = job.WashZones[zone]==WashZoneState.Waxed;
                        detail.text = (waxed ? L("Temiz • Cilalı","Clean • Waxed") : L("Temiz","Clean"))+"\n"+NextTask(1);
                        if (!waxed) Tool(4,job.PackageNeedsDetail ? L("Cilala","Wax") : L("Cilala (isteğe bağlı)","Wax (optional)"));
                        break;
                }
            }
            int next = (selectedArea[side]+1)%areas.Length;
            Option(AreaName(areas[next])+"  ›",()=>selectedArea[side]=next);
        }

        private void Wash(int zone,int tool,string action)
        {
            var job=GetJob(1);
            int spot = zone==10 ? 7 : zone>=8 ? 2 : zone;
            AutoServiceSimPanel.GetWashZoneSpot(spot,out var stand,out var aim,out bool low);
            if (zone==9) aim.y=1.22f;
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(stand,aim,action+" • "+AreaName(zone),
                tool==0 ? Color.white : Color.cyan,low,1.75f,-1,()=>
                {
                    if (GetJob(1)!=job) return;
                    string message;
                    if (zone>=8) TryWashExtra(1,zone-8,out message);
                    else ApplyWash(1,zone,tool,out message,foamAll:false);
                    Report(message);
                },AutoServiceSimPanel.WashTool(tool));
        }
    }
}
