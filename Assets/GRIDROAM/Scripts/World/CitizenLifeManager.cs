using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Gives every townsperson an occupation and a daily rhythm so the neighbourhood feels alive:
    /// during working hours citizens stop on their routes to do their job (the sweeper sweeps, the builder hammers,
    /// the courier phones customers, the shopkeeper arranges goods…), and late at night most people go home —
    /// they quietly leave the streets while out of the player's sight and come back in the morning.
    /// </summary>
    public sealed class CitizenLifeManager : MonoBehaviour
    {
        public enum Job
        {
            Shopkeeper, Baker, TeaMaker, Sweeper, Builder, Courier, Clerk, Student, Retiree, Homemaker, Imam, NightWatch
        }

        private sealed class JobDef
        {
            public string Tr, En;
            public float WorkStart, WorkEnd;     // hours; WorkEnd may be < WorkStart for night shifts
            public float SleepStart, SleepEnd;   // when this person is off the streets
            public CitizenWorkPose[] Poses;
            public string[] LinesTr, LinesEn;
        }

        private static readonly Dictionary<Job, JobDef> Defs = new Dictionary<Job, JobDef>
        {
            [Job.Shopkeeper] = new JobDef { Tr = "Esnaf", En = "Shopkeeper", WorkStart = 8, WorkEnd = 21, SleepStart = 23.5f, SleepEnd = 6.5f,
                Poses = new[] { CitizenWorkPose.Arrange, CitizenWorkPose.Carry },
                LinesTr = new[] { "Mallar yeni geldi, rafları dizeyim.", "Buyurun, taze taze!", "Bugün siftah yapamadık daha." },
                LinesEn = new[] { "New stock arrived, let me fill the shelves.", "Come on in, all fresh!", "No sale yet today." } },
            [Job.Baker] = new JobDef { Tr = "Fırıncı", En = "Baker", WorkStart = 4, WorkEnd = 13, SleepStart = 20.5f, SleepEnd = 3.5f,
                Poses = new[] { CitizenWorkPose.Carry, CitizenWorkPose.Arrange },
                LinesTr = new[] { "Ekmekler fırından yeni çıktı!", "Pide tepsisini taşıyayım.", "Sabah dörtte kalktım, yorgunum." },
                LinesEn = new[] { "Fresh bread out of the oven!", "Let me carry the pide tray.", "Up since four, I'm beat." } },
            [Job.TeaMaker] = new JobDef { Tr = "Çaycı", En = "Tea Server", WorkStart = 7, WorkEnd = 20, SleepStart = 23, SleepEnd = 6,
                Poses = new[] { CitizenWorkPose.Carry, CitizenWorkPose.Arrange },
                LinesTr = new[] { "Çaylar geldi, tavşan kanı!", "Esnafa çay götürüyorum.", "İki çay, bir oralet!" },
                LinesEn = new[] { "Tea's here, nice and strong!", "Taking tea to the shops.", "Two teas, one oralet!" } },
            [Job.Sweeper] = new JobDef { Tr = "Temizlik İşçisi", En = "Street Sweeper", WorkStart = 6, WorkEnd = 15, SleepStart = 22, SleepEnd = 5,
                Poses = new[] { CitizenWorkPose.Sweep },
                LinesTr = new[] { "Sokağı tertemiz yapalım.", "Çöpü yere atmayın kardeşim!", "Yapraklar yine dolmuş." },
                LinesEn = new[] { "Let's get this street spotless.", "Don't litter, friend!", "Leaves everywhere again." } },
            [Job.Builder] = new JobDef { Tr = "Usta", En = "Builder", WorkStart = 8, WorkEnd = 18, SleepStart = 22.5f, SleepEnd = 6,
                Poses = new[] { CitizenWorkPose.Hammer, CitizenWorkPose.Carry },
                LinesTr = new[] { "Şu duvarı bugün bitirmemiz lazım.", "Çimento az kaldı.", "Usta, terazi nerede?" },
                LinesEn = new[] { "We need to finish this wall today.", "We're low on cement.", "Boss, where's the level?" } },
            [Job.Courier] = new JobDef { Tr = "Kurye", En = "Courier", WorkStart = 9, WorkEnd = 22, SleepStart = 0.5f, SleepEnd = 8,
                Poses = new[] { CitizenWorkPose.Phone, CitizenWorkPose.Carry },
                LinesTr = new[] { "Abi kapıdayım, paketiniz geldi.", "Bu adres hangi sokak ya?", "Üç teslimat daha kaldı." },
                LinesEn = new[] { "I'm at your door with the package.", "Which street is this address?", "Three more deliveries." } },
            [Job.Clerk] = new JobDef { Tr = "Memur", En = "Clerk", WorkStart = 8.5f, WorkEnd = 17.5f, SleepStart = 23, SleepEnd = 6.5f,
                Poses = new[] { CitizenWorkPose.Phone, CitizenWorkPose.Carry },
                LinesTr = new[] { "Evraklar yarına yetişmeli.", "Müdür bey aradı, geç kalıyorum.", "Mesai bitse de eve gitsem." },
                LinesEn = new[] { "These papers are due tomorrow.", "The manager called, I'm late.", "Can't wait for the shift to end." } },
            [Job.Student] = new JobDef { Tr = "Öğrenci", En = "Student", WorkStart = 8, WorkEnd = 15.5f, SleepStart = 23.5f, SleepEnd = 7,
                Poses = new[] { CitizenWorkPose.Phone, CitizenWorkPose.Carry },
                LinesTr = new[] { "Yarın matematik sınavı var.", "Ödev hâlâ bitmedi…", "Okul servisi kaçtı!" },
                LinesEn = new[] { "Maths exam tomorrow.", "Homework still not done…", "Missed the school bus!" } },
            [Job.Retiree] = new JobDef { Tr = "Emekli", En = "Retiree", WorkStart = 9, WorkEnd = 18, SleepStart = 22, SleepEnd = 6,
                Poses = new[] { CitizenWorkPose.Arrange, CitizenWorkPose.Phone },
                LinesTr = new[] { "Eskiden buralar hep tarlaydı.", "Torunlar akşam gelecek.", "Doktor yürü dedi, yürüyoruz." },
                LinesEn = new[] { "This was all fields back in my day.", "The grandkids visit tonight.", "Doctor said walk, so I walk." } },
            [Job.Homemaker] = new JobDef { Tr = "Ev Hanımı", En = "Homemaker", WorkStart = 9, WorkEnd = 19, SleepStart = 23, SleepEnd = 6.5f,
                Poses = new[] { CitizenWorkPose.Carry, CitizenWorkPose.Phone },
                LinesTr = new[] { "Pazardan domates aldım.", "Akşama mercimek çorbası var.", "Çocuklar okuldan gelecek." },
                LinesEn = new[] { "Got tomatoes at the market.", "Lentil soup for dinner.", "The kids will be home soon." } },
            [Job.Imam] = new JobDef { Tr = "İmam", En = "Imam", WorkStart = 5, WorkEnd = 21, SleepStart = 22.5f, SleepEnd = 4.5f,
                Poses = new[] { CitizenWorkPose.Arrange },
                LinesTr = new[] { "Hayırlı günler, cemaat bekliyor.", "Cuma hutbesini hazırlıyorum." },
                LinesEn = new[] { "Good day, the congregation awaits.", "Preparing Friday's sermon." } },
            [Job.NightWatch] = new JobDef { Tr = "Bekçi", En = "Night Watchman", WorkStart = 21, WorkEnd = 5, SleepStart = 8, SleepEnd = 17,
                Poses = new[] { CitizenWorkPose.Phone, CitizenWorkPose.Arrange },
                LinesTr = new[] { "Mahalle emin ellerde.", "Kapınızı kilitlemeyi unutmayın!", "Bu saatte sokakta ne işin var?" },
                LinesEn = new[] { "The neighbourhood is in safe hands.", "Don't forget to lock your doors!", "What are you doing out at this hour?" } },
        };

        private static readonly Job[] GenericPool =
        {
            Job.Sweeper, Job.Builder, Job.Courier, Job.Clerk, Job.Student, Job.Retiree, Job.Homemaker, Job.Clerk, Job.Builder, Job.NightWatch, Job.Homemaker, Job.Student
        };

        public static CitizenLifeManager Instance { get; private set; }

        private readonly Dictionary<TownPedestrian, Job> _jobs = new Dictionary<TownPedestrian, Job>();
        private readonly Dictionary<TownPedestrian, float> _nextWorkAt = new Dictionary<TownPedestrian, float>();
        private readonly List<TownPedestrian> _sleeping = new List<TownPedestrian>();
        private readonly List<TownPedestrian> _scratch = new List<TownPedestrian>();
        private float _tick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("OurWorld_CitizenLifeManager");
            DontDestroyOnLoad(go);
            go.AddComponent<CitizenLifeManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            WakeEveryone();
            Instance = null;
        }

        public static string OccupationName(TownPedestrian p, bool en)
        {
            if (Instance == null || p == null || !Instance._jobs.TryGetValue(p, out Job j)) return string.Empty;
            return en ? Defs[j].En : Defs[j].Tr;
        }

        private static float Hour => DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;

        private static bool InRange(float h, float start, float end) => start <= end ? h >= start && h < end : h >= start || h < end;

        private Camera _cachedMainCam;

        private Camera GetMainCamera()
        {
            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled) _cachedMainCam = Camera.main;
            return _cachedMainCam;
        }

        private void Update()
        {
            _tick -= Time.deltaTime;
            if (_tick > 0f) return;
            _tick = 1.5f;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            Vector3 player = mode.ActiveWorldPosition;
            Camera cam = GetMainCamera();
            float hour = Hour;
            bool en = LocalizationService.IsEnglish;

            // Citizens going home for the night / heading out for work.
            _scratch.Clear();
            _scratch.AddRange(TownPedestrian.ActiveCitizens);
            foreach (TownPedestrian p in _scratch)
            {
                if (p == null) continue;
                Job job = JobOf(p);
                JobDef def = Defs[job];
                float distSq = (p.transform.position - player).sqrMagnitude;

                if (InRange(hour, def.SleepStart, def.SleepEnd) && CanSendHome(p, job))
                {
                    if (distSq > 32f * 32f && !Visible(cam, p.transform.position))
                    {
                        _sleeping.Add(p);
                        p.gameObject.SetActive(false);
                    }
                    continue;
                }

                if (!InRange(hour, def.WorkStart, def.WorkEnd)) continue;
                if (distSq > 28f * 28f) continue;
                if (_nextWorkAt.TryGetValue(p, out float next) && Time.time < next) continue;
                _nextWorkAt[p] = Time.time + UnityEngine.Random.Range(22f, 48f);
                if (!p.CanBeginWorkActivity || UnityEngine.Random.value > 0.55f) continue;

                CitizenWorkPose pose = def.Poses[UnityEngine.Random.Range(0, def.Poses.Length)];
                string[] lines = en ? def.LinesEn : def.LinesTr;
                string line = UnityEngine.Random.value < 0.6f ? lines[UnityEngine.Random.Range(0, lines.Length)] : null;
                Vector3 look = p.transform.position + p.transform.forward * 2f;
                if (pose == CitizenWorkPose.Hammer || pose == CitizenWorkPose.Arrange)
                {
                    // Face the closest wall / shelf if there is one.
                    if (Physics.Raycast(p.transform.position + Vector3.up * 1.1f, p.transform.right, out RaycastHit hit, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                        look = hit.point;
                    else if (Physics.Raycast(p.transform.position + Vector3.up * 1.1f, -p.transform.right, out hit, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                        look = hit.point;
                }
                p.BeginWorkActivity(look, UnityEngine.Random.Range(4.5f, 8f), pose, line);
            }

            // Morning: bring sleepers back once their sleep window ends (only where the player can't see them pop in).
            for (int i = _sleeping.Count - 1; i >= 0; i--)
            {
                TownPedestrian p = _sleeping[i];
                if (p == null) { _sleeping.RemoveAt(i); continue; }
                JobDef def = Defs[JobOf(p)];
                if (InRange(hour, def.SleepStart, def.SleepEnd)) continue;
                Vector3 pos = p.transform.position;
                if ((pos - player).sqrMagnitude < 20f * 20f && Visible(cam, pos)) continue;
                _sleeping.RemoveAt(i);
                p.gameObject.SetActive(true);
            }
        }

        /// <summary>Vendors, mission givers and anyone the player is dealing with stay out on the street.</summary>
        private static bool CanSendHome(TownPedestrian p, Job job)
        {
            if (!string.IsNullOrEmpty(p.VendorShopId)) return false;
            if (p.IsFollowingPlayer) return false;
            // Keep a few night owls around so the streets are never completely empty.
            return HouseLockSystem.StableHash(p.CitizenName + p.name) % 5 != 0;
        }

        private static bool Visible(Camera cam, Vector3 pos)
        {
            if (cam == null) return false;
            Vector3 vp = cam.WorldToViewportPoint(pos + Vector3.up);
            return vp.z > 0f && vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f;
        }

        private Job JobOf(TownPedestrian p)
        {
            if (_jobs.TryGetValue(p, out Job j)) return j;
            j = Assign(p);
            _jobs[p] = j;
            p.Occupation = Defs[j].Tr;
            return j;
        }

        private static Job Assign(TownPedestrian p)
        {
            string role = (p.CitizenRole ?? string.Empty).ToLowerInvariant();
            string name = (p.CitizenName ?? string.Empty).ToLowerInvariant();
            string all = role + " " + name;
            if (Has(all, "fırın", "firin", "ekmek", "simit")) return Job.Baker;
            if (Has(all, "çay", "cay", "kahve")) return Job.TeaMaker;
            if (Has(all, "imam", "müezzin", "hoca")) return Job.Imam;
            if (Has(all, "bekçi", "bekci")) return Job.NightWatch;
            if (Has(all, "öğrenci", "ogrenci", "student", "çocuk")) return Job.Student;
            if (Has(all, "emekli", "amca", "teyze", "dede", "nine")) return Job.Retiree;
            if (Has(all, "kurye", "kargo")) return Job.Courier;
            if (Has(all, "usta", "inşaat", "tesisat", "tamir")) return Job.Builder;
            if (Has(all, "temizlik", "çöp")) return Job.Sweeper;
            if (!string.IsNullOrEmpty(p.VendorShopId) || Has(all, "esnaf", "bakkal", "manav", "kasap", "market", "satıcı", "dükkan")) return Job.Shopkeeper;
            return GenericPool[HouseLockSystem.StableHash(p.CitizenName + "|" + p.name) % GenericPool.Length];
        }

        private static bool Has(string s, params string[] keys)
        {
            foreach (string k in keys) if (s.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private void WakeEveryone()
        {
            foreach (TownPedestrian p in _sleeping) if (p != null) p.gameObject.SetActive(true);
            _sleeping.Clear();
        }
    }
}
