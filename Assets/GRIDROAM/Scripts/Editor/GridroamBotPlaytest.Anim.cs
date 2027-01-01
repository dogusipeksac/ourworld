#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Animation QA in the real world scene. Every mode writes contact sheets (top row whole body, bottom row close-up
    /// of the hands) and measurements. -botMode animactions|animshop|animjobs|animprops|animloco -animOut DIR [-animFilter a,b]
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private const int AnimTile = 340;

        /// <summary>Renders after every pose, prop and camera script of the frame has run.</summary>
        [DefaultExecutionOrder(32000)]
        private sealed class AnimEye : MonoBehaviour
        {
            public Camera Cam;
            public Animator Body;
            public Transform Root;
            public string File;
            public float Every, Next;
            public int Max;
            public Vector3 Side = new Vector3(1.15f, 0.25f, 1.45f);
            public bool FrameHands = true;
            /// <summary>Adds a third row seen from the left side.</summary>
            public bool AndSide;
            private int Rows => AndSide ? 3 : 2;
            public Action<float> Probe;
            private readonly List<Texture2D> _tiles = new List<Texture2D>();
            private float _start;

            public void Begin(string file, float every, int max)
            {
                Flush();
                File = file; Every = every; Max = max; _start = Time.time; Next = 0f;
            }

            private void LateUpdate()
            {
                if (File == null || Root == null) return;
                Probe?.Invoke(Time.time - _start);
                if (Time.time - _start < Next || _tiles.Count >= Max * Rows) return;
                Next += Every;
                Vector3 mid = Root.position + Vector3.up * 0.98f;
                Quaternion yaw = Quaternion.Euler(0f, Root.eulerAngles.y, 0f);
                _tiles.Add(Shoot(mid, mid + yaw * (Side * 1.75f), 42f));
                Vector3 hands = mid;
                if (Body != null && Body.isHuman)
                {
                    Vector3 l = Body.GetBoneTransform(HumanBodyBones.LeftMiddleProximal).position, r = Body.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position;
                    hands = FrameHands ? Vector3.Lerp(l, r, 0.62f) : (Body.GetBoneTransform(HumanBodyBones.LeftFoot).position + Body.GetBoneTransform(HumanBodyBones.RightFoot).position) * 0.5f;
                }
                _tiles.Add(Shoot(hands, hands + yaw * (Side * 0.62f), 40f));
                if (AndSide) _tiles.Add(Shoot(mid, mid + yaw * new Vector3(-3.1f, 0.15f, 0.2f), 42f));
            }

            private Texture2D Shoot(Vector3 focus, Vector3 eye, float fov)
            {
                Cam.transform.position = eye;
                Cam.transform.LookAt(focus);
                Cam.fieldOfView = fov;
                RenderTexture rt = RenderTexture.GetTemporary(AnimTile, AnimTile, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
                Cam.targetTexture = rt;
                Cam.Render();
                RenderTexture.active = rt;
                Texture2D t = new Texture2D(AnimTile, AnimTile, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, AnimTile, AnimTile), 0, 0);
                t.Apply();
                Cam.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                return t;
            }

            public void Flush()
            {
                if (File != null && _tiles.Count > 1)
                {
                    int rows = Rows, n = _tiles.Count / rows;
                    Texture2D sheet = new Texture2D(AnimTile * n, AnimTile * rows, TextureFormat.RGB24, false);
                    for (int i = 0; i < n; i++)
                        for (int r = 0; r < rows; r++)
                            sheet.SetPixels(i * AnimTile, (rows - 1 - r) * AnimTile, AnimTile, AnimTile, _tiles[i * rows + r].GetPixels());
                    sheet.Apply();
                    System.IO.File.WriteAllBytes(Path.Combine(AnimDir, File + ".jpg"), sheet.EncodeToJPG(88));
                    Destroy(sheet);
                }
                foreach (Texture2D t in _tiles) Destroy(t);
                _tiles.Clear();
                File = null;
            }
        }

        private static string AnimDir => Arg("-animOut", Path.GetFullPath("Logs/anim"));
        private static AnimEye _eye;

        private static bool AnimWanted(string name)
        {
            string f = Arg("-animFilter", "");
            return f.Length == 0 || f.Split(',').Any(x => name.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static IEnumerator AnimBoot()
        {
            _context = "boot";
            Directory.CreateDirectory(AnimDir);
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            DayNightCycle.Instance?.SetTimeOfDay(11f);
            Mode.SetOnFootMode(true);
            BuildAnimStage();
            Mode.FootController.TeleportTo(AnimSpot, Quaternion.identity);
            yield return 2f;
            GameObject go = new GameObject("AnimEye");
            _eye = go.AddComponent<AnimEye>();
            _eye.Cam = go.AddComponent<Camera>();
            _eye.Cam.enabled = false;
            _eye.Cam.nearClipPlane = 0.03f;
            _eye.Cam.farClipPlane = 220f;
            Time.captureFramerate = 60;
            AimEyeAtPlayer();
        }

        // A clean floor above the town: nothing in the way of the camera or of the walk.
        private static Vector3 AnimSpot = new Vector3(-62f, 90f, 4f);
        private static void BuildAnimStage()
        {
            NeighborhoodWeatherSystem.Instance?.SetWeather(NeighborhoodWeatherState.Clear);
            for (int i = 0; i < 400 && NpcSmartNavigation.IsOnVehicleRoadway(AnimSpot, out _, out _, extraMargin: 4f); i++)
                AnimSpot = new Vector3(-62f + i % 20 * 5f, 90f, 4f + i / 20 * 5f);
            Note("stage at " + AnimSpot);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "AnimQA_Floor";
            floor.transform.position = AnimSpot + Vector3.down * 0.25f;
            floor.transform.localScale = new Vector3(120f, 0.5f, 120f);
            floor.GetComponent<Renderer>().material.color = new Color(0.55f, 0.57f, 0.6f);
            Physics.SyncTransforms();
        }

        /// <summary>One wait step is one rendered frame: the bot itself is stepped several times per frame.</summary>
        private static IEnumerator NextFrame()
        {
            int f = Time.frameCount;
            while (Time.frameCount == f) yield return null;
        }

        private static IEnumerator Walk(Vector2 move, float gameSeconds)
        {
            float end = Time.time + gameSeconds;
            while (Time.time < end) { Hub.SetTouchMove(move); yield return NextFrame(); }
        }

        private static void AimEyeAtPlayer()
        {
            _eye.Root = Mode.FootController.transform;
            _eye.Body = Mode.FootController.CharacterAnimator;
        }

        private static IEnumerator Frames(float gameSeconds)
        {
            float end = Time.time + gameSeconds;
            while (Time.time < end) yield return null;
        }

        private static IEnumerator Play_animactions()
        {
            yield return AnimBoot();
            foreach (PlayerActionKind kind in Enum.GetValues(typeof(PlayerActionKind)))
            {
                if (!AnimWanted(kind.ToString())) continue;
                _context = "action " + kind;
                yield return Frames(0.5f);
                _eye.Begin("action_" + kind, 0.24f, 8);
                bool climax = false, finished = false;
                PlayerActionAnimator.Play(Mode, null, kind, () => climax = true, () => finished = true);
                float limit = Time.time + 14f;
                yield return null;
                while (PlayerActionAnimator.IsBusyOn(Mode) && Time.time < limit) yield return null;
                _eye.Flush();
                Note($"climax={climax} finished={finished}");
                if (!climax || !finished) Note("BUG: action did not complete");
            }
        }

        private static IEnumerator Play_animshop()
        {
            yield return AnimBoot();
            PlayerShoppingCart cart = PlayerShoppingCart.GetOrCreate(Mode);
            foreach (ShopPropVisual v in Enum.GetValues(typeof(ShopPropVisual)))
            {
                if (!AnimWanted(v.ToString())) continue;
                _context = "carry " + v;
                Transform f = Mode.FootController.transform;
                _eye.Begin("carry_" + v, 0.4f, 5);
                cart.TryAddItem(Mode, new ShopCartItem { Name = v.ToString(), NameTr = v.ToString(), NameEn = v.ToString(), Visual = v, Price = 1 }, f.position + f.forward * 0.6f + Vector3.up * 1.2f);
                yield return Frames(1.1f);
                yield return Walk(new Vector2(0f, 1f), 1.0f);
                Hub.SetTouchMove(Vector2.zero);
                _eye.Flush();
                cart.ClearCart(true);
                yield return Frames(0.4f);
            }
            foreach (ConsumeAnimKind k in Enum.GetValues(typeof(ConsumeAnimKind)))
            {
                if (k == ConsumeAnimKind.None || !AnimWanted(k.ToString())) continue;
                _context = "consume " + k;
                ShopPropVisual v = k == ConsumeAnimKind.DrinkWater ? ShopPropVisual.WaterBottle : k == ConsumeAnimKind.DrinkHotCup ? ShopPropVisual.TurkishTea :
                    k == ConsumeAnimKind.EatIceCream ? ShopPropVisual.IceCreamCone : ShopPropVisual.Simit;
                _eye.Begin("consume_" + k, 0.2f, 14);
                PlayerConsumeAnimator.PlayFromBackpack(Mode.FootController, v, k, k.ToString(), 1f, 1f, 0f);
                PlayerConsumeAnimator c = Mode.FootController.GetComponent<PlayerConsumeAnimator>();
                float limit = Time.time + 12f;
                yield return null;
                while (c.IsPlaying && Time.time < limit) yield return null;
                _eye.Flush();
                yield return Frames(0.4f);
            }
        }

        private static ProceduralHumanoid AnimCitizen(string key, Vector3 at, float scale)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(lit);
            ProceduralHumanoid h = ProceduralHumanoid.Build(null, m, m, m, m, m);
            h.name = "AnimQA_" + key;
            h.transform.position = at;
            h.transform.localScale = Vector3.one * scale;
            // A failed model lookup must never label another avatar's measurements as this one.
            var skin = MixamoNpcSkin.TryAttachExact(h, key, 17, key == "Selim" || key == "Ayla");
            if (skin == null || h.transform.Find("MixamoSkin_" + key) == null)
                throw new InvalidOperationException("Animation test could not load NPC_" + key);
            return h;
        }

        private static readonly string[] AnimSkins = { "Emre", "Baris", "Kaan", "Selim", "Elif", "Defne", "Ayla" };

        /// <summary>Every NPC body doing every street job next to real geometry (wall, shelf) and in the open.</summary>
        private static IEnumerator Play_animjobs()
        {
            yield return AnimBoot();
            Vector3 spot = AnimSpot;
            Mode.FootController.TeleportTo(spot + new Vector3(0f, 0f, -7f), Quaternion.identity);
            GameObject shelf = new GameObject("AnimQA_Shelf");
            void Slab(Vector3 p, Vector3 s)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.transform.SetParent(shelf.transform, false);
                g.transform.localPosition = p; g.transform.localScale = s;
                g.GetComponent<Renderer>().material.color = new Color(0.62f, 0.5f, 0.38f);
            }
            Slab(new Vector3(0f, 1.1f, 0.2f), new Vector3(2.4f, 2.2f, 0.12f));
            Slab(new Vector3(0f, 1.05f, 0f), new Vector3(2.4f, 0.05f, 0.34f));
            Transform ledge = shelf.transform.GetChild(1);
            string[] skins = AnimSkins;
            for (int i = 0; i < skins.Length; i++)
            {
                float scale = i % 3 == 1 ? 1.06f : i % 3 == 2 ? 0.92f : 1f;
                ProceduralHumanoid h = AnimCitizen(skins[i], Vector3.zero, scale);
                TownPedestrian ped = new GameObject("AnimQA Worker").AddComponent<TownPedestrian>();
                ped.transform.position = spot;
                h.transform.SetParent(ped.transform, false);
                h.transform.localPosition = Vector3.zero;
                ped.ConfigureSchedule(null, null, h);
                foreach (string cooldown in new[] { "_socialChatCooldown", "_curiosityCooldown", "_playerGreetCooldown" })
                    typeof(TownPedestrian).GetField(cooldown, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(ped, 9999f);
                yield return Frames(0.8f);
                _eye.Root = ped.transform;
                _eye.Body = h.GetComponentInChildren<Animator>();
                foreach (CitizenWorkPose pose in Enum.GetValues(typeof(CitizenWorkPose)))
                {
                    if (pose == CitizenWorkPose.None || !AnimWanted(skins[i] + pose)) continue;
                    _context = $"job {skins[i]} {pose}";
                    bool surface = pose == CitizenWorkPose.Hammer || pose == CitizenWorkPose.Arrange;
                    ped.transform.SetPositionAndRotation(spot, Quaternion.identity);
                    shelf.transform.position = spot + new Vector3(0f, 0f, surface ? 1.05f : 60f);
                    ledge.gameObject.SetActive(pose == CitizenWorkPose.Arrange);
                    Physics.SyncTransforms();
                    float free = Time.time + 20f;
                    while (!ped.CanBeginWorkActivity && Time.time < free) yield return null;
                    ped.transform.SetPositionAndRotation(spot, Quaternion.identity);
                    yield return Frames(0.4f);
                    _eye.Side = surface ? new Vector3(1.7f, 0.35f, -0.35f) : new Vector3(1.15f, 0.25f, 1.45f);
                                        NeighborhoodWeatherSystem.Instance?.SetWeather(NeighborhoodWeatherState.Clear);
                    bool started = false;
                    // The citizen may pick an errand of his own in between: wait for that to end and ask again.
                    for (float until = Time.time + 25f; !started && Time.time < until;)
                    {
                        started = ped.BeginWorkActivity(spot + Vector3.forward * 2f, 3f, pose, null);
                        if (!started) { yield return null; ped.transform.SetPositionAndRotation(spot, Quaternion.identity); }
                    }
                    if (!started) Note($"BUG: job did not start (free={ped.CanBeginWorkActivity} brain={ped.CurrentBrainState} y={ped.transform.position.y:F2})");
                    if (surface) yield return Frames(1.5f);
                    _eye.Begin($"job_{pose}_{skins[i]}", surface ? 0.17f : 0.3f, 8);
                    // Worst gap of the whole steady hold, not one lucky or unlucky frame; the hands leave in the last half second.
                    float[] worst = new float[2], bent = new float[2];
                    float from = Time.time, settle = surface ? 0f : 1.1f;
                    _eye.Probe = _ =>
                    {
                        if (h.Grip == null || Time.time < from + settle) return;
                        for (int side = 0; side < 2; side++)
                            if (h.Grip.Measure(side == 0, out float gap, out float bend)) { worst[side] = Mathf.Max(worst[side], gap); bent[side] = Mathf.Max(bent[side], bend); }
                    };
                    yield return Frames(surface ? 1.0f : 2.3f);
                    _eye.Probe = null;
                    Note($"steady hold: left palm {worst[0] * 1000f:F0} mm, wrist {bent[0]:F0} deg; right palm {worst[1] * 1000f:F0} mm, wrist {bent[1]:F0} deg{(Mathf.Max(worst[0], worst[1]) > 0.03f ? "  <-- FAR" : "")}");
                    yield return Frames(1.4f);
                    _eye.Flush();
                }
                UnityEngine.Object.Destroy(ped.gameObject);
                yield return Frames(0.1f);
            }
            UnityEngine.Object.Destroy(shelf);
        }

        private static void NoteGrip(ProceduralHumanoid h)
        {
            if (h == null || h.Grip == null) { Note("no grip layer"); return; }
            foreach (bool left in new[] { true, false })
                if (h.Grip.Measure(left, out float gap, out float bend)) Note($"{(left ? "left" : "right")} palm gap {gap * 1000f:F0} mm, wrist {bend:F0} deg{(gap > 0.03f ? "  <-- FAR" : "")}");
        }

        /// <summary>Wheel, handlebars, racket and every farm hand tool on a male and a female body.</summary>
        private static IEnumerator Play_animprops()
        {
            yield return AnimBoot();
            Mode.FootController.TeleportTo(AnimSpot + new Vector3(0f, 0f, -7f), Quaternion.identity);
            Material dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.12f, 0.12f, 0.14f) };
            Transform Part(PrimitiveType type, Transform parent, Vector3 p, Quaternion q, Vector3 size)
            {
                GameObject g = GameObject.CreatePrimitive(type);
                UnityEngine.Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(parent, false);
                g.transform.localPosition = p; g.transform.localRotation = q; g.transform.localScale = size;
                g.GetComponent<Renderer>().sharedMaterial = dark;
                return g.transform;
            }
            string[] cases = { "Wheel", "WheelTurn", "Bicycle", "Motorcycle", "Racket", "Rifle", "Pistol", "Hoe", "Seed", "Fertilizer", "Can", "Weeder", "Basket", "Scythe", "Fork",
                "Gun0", "Gun1", "Gun2", "Gun3", "Gun4", "Gun5", "GunReload3", "GunReload1", "GunAim4", "GunLob3", "GunLob0" };
            foreach (string key in new[] { "Emre", "Elif" })
                foreach (string c in cases)
                {
                    if (!AnimWanted(key + c)) continue;
                    _context = $"prop {key} {c}";
                    ProceduralHumanoid h = AnimCitizen(key, AnimSpot, 1f);
                    Transform rig = new GameObject("AnimQA_Prop").transform;
                    rig.position = AnimSpot;
                    Transform tool = null;
                    bool agro = Enum.TryParse(c, out OurWorld.Agro.HandTool farm);
                    if (c.StartsWith("Wheel"))
                    {
                        Transform wheel = new GameObject("SteeringWheel").transform;
                        wheel.SetParent(rig, false);
                        wheel.localPosition = new Vector3(0f, 0.55f, 0.42f);
                        wheel.localRotation = Quaternion.Euler(-62f, 0f, 0f);
                        for (int i = 0; i < 28; i++)
                        {
                            float a = i / 28f * Mathf.PI * 2f;
                            Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.162f + Vector3.down * 0.024f;
                            Part(PrimitiveType.Capsule, wheel, p, Quaternion.LookRotation(Vector3.up, new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))), new Vector3(0.026f, 0.024f, 0.026f));
                        }
                        h.SetSitting(true, true);
                        h.SetSteeringWheel(wheel);
                    }
                    else if (c == "Racket")
                    {
                        tool = rig;
                        Part(PrimitiveType.Cylinder, rig, Vector3.up * 0.13f, Quaternion.identity, new Vector3(0.032f, 0.13f, 0.032f));
                        Part(PrimitiveType.Cylinder, rig, Vector3.up * 0.45f, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.26f, 0.008f, 0.32f));
                        h.SetTennisRacket(rig);
                    }
                    else if (c.StartsWith("Gun"))
                    {
                        TacticalWeaponDef def = TacticalWeaponCatalog.All[c[c.Length - 1] - '0'];
                        GameObject gun = TacticalWeaponCatalog.InstantiateConfiguredWeapon(def.Id, rig, def.Scale);
                        WeaponSpec spec = LiveShootingRange.Weapons[(int)def.VisualBase];
                        h.ActiveWeaponTransform = gun.transform;
                        h.ActiveWeaponGripOffset = spec.GripLocalOffset; h.ActiveWeaponGripEuler = spec.GripLocalEuler;
                        h.WeaponForegripForward = def.ForegripFwd;
                        Transform muzzle = OurWorldModelLibrary.FindPart(gun.transform, "Part_Muzzle"), mesh = gun.transform.GetChild(0);
                        Bounds all = new Bounds(gun.transform.position, Vector3.zero);
                        foreach (Renderer part in gun.GetComponentsInChildren<Renderer>()) all.Encapsulate(part.bounds);
                        Note($"{def.ModelName} root rot {mesh.localEulerAngles} scale {mesh.localScale.x}, muzzle {(muzzle != null ? gun.transform.InverseTransformPoint(muzzle.position).ToString("F2") : "none")}, extent z {all.min.z - gun.transform.position.z:F2}..{all.max.z - gun.transform.position.z:F2} y {all.min.y - gun.transform.position.y:F2}..{all.max.y - gun.transform.position.y:F2} | " +
                             string.Join(" ", gun.GetComponentsInChildren<Transform>().Where(x => x.name.StartsWith("Part_")).Select(x => x.name + gun.transform.InverseTransformPoint(x.position).ToString("F2"))));
                    }
                    else if (agro) tool = OurWorld.Agro.AgroHands.Prop(farm, rig);
                    else if (c == "Bicycle" || c == "Motorcycle")
                        foreach (float x in new[] { -1f, 1f })
                            Part(PrimitiveType.Capsule, rig, c == "Bicycle" ? new Vector3(x * 0.24f, 0.98f, 0.36f) : new Vector3(x * 0.35f, 1.02f, 0.32f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.034f, 0.07f, 0.034f));
                    yield return Frames(0.2f);
                    _eye.Root = h.transform;
                    _eye.Body = h.GetComponentInChildren<Animator>();
                    _eye.Side = new Vector3(1.15f, 0.35f, 1.35f);
                    float start = Time.time;
                    bool begun = false;
                    while (Time.time - start < 2.8f)
                    {
                        float t = Time.time - start;
                        Transform b = h.transform;
                        if (c == "WheelTurn") h.SetSteeringAngle(Mathf.Sin(t * 2f) * 36f);
                        else if (c == "Bicycle" || c == "Motorcycle")
                        {
                            Vector3 g = c == "Bicycle" ? new Vector3(0.24f, 0.98f, 0.36f) : new Vector3(0.35f, 1.02f, 0.32f);
                            Vector3 l = b.TransformPoint(new Vector3(-g.x, g.y, g.z)), r = b.TransformPoint(g);
                            if (c == "Bicycle") h.SetCycling(true, b.TransformPoint(new Vector3(-0.16f, 0.28f, -0.1f)), b.TransformPoint(new Vector3(0.16f, 0.28f, 0.1f)), l, r, 1f, 1f, 0f, 0f);
                            else h.SetMotorcyclePose(b.TransformPoint(new Vector3(-0.235f, 0.355f, -0.12f)), b.TransformPoint(new Vector3(0.235f, 0.355f, -0.12f)), l, r, 1f, 1f, 0f, 0f);
                        }
                        else if (c == "Rifle" || c == "Pistol") h.SetWeaponAimPose(true, c == "Rifle", 0f);
                        else if (c.StartsWith("Gun"))
                        {
                            int id = c[c.Length - 1] - '0';
                            if (c.Contains("Lob") && h.WeaponLobPhase >= 1f && t > 0.9f && t < 2.3f) h.PlayGrenadeLob();
                            h.SetWeaponAimPose(true, TacticalWeaponCatalog.All[id].IsLongGun, c.Contains("Aim") ? Mathf.Sin(t * 2f) * 28f : 0f, 0f,
                                c.Contains("Reload") ? Mathf.Clamp01((t - 0.8f) / 1.8f) : 0f, 0, 0f, TacticalWeaponCatalog.GetReloadStyle((TacticalWeaponId)id));
                        }
                        else if (agro)
                        {
                            OurWorld.Agro.AgroHands.Reach(b, farm, t / 1.1f, out Vector3 l, out Vector3 r, out float lean, out float drop);
                            OurWorld.Agro.AgroHands.Place(farm, tool, l, r, b.forward, true);
                            h.SetKneel(farm == OurWorld.Agro.HandTool.Weeder || farm == OurWorld.Agro.HandTool.Basket ? 1f : 0f);
                            h.SetDualHandAction(true, l, r, 1f, 1f, lean, 16f, drop);
                            OurWorld.Agro.AgroHands.Grasp(h.Grip, farm, tool, l, r);
                        }
                        if (!begun && t > 1f) { begun = true; _eye.Begin($"prop_{c}_{key}", 0.25f, 7); }
                        yield return NextFrame();
                    }
                    NoteGrip(h);
                    _eye.Flush();
                    UnityEngine.Object.Destroy(h.gameObject);
                    UnityEngine.Object.Destroy(rig.gameObject);
                    yield return Frames(0.05f);
                }
        }

        /// <summary>The game's own systems with their own props: farm plot runner, car service runner, carried objects, two wheelers.</summary>
        private static IEnumerator Play_animreal()
        {
            yield return AnimBoot();
            ProceduralHumanoid Me() => Mode.FootController.Humanoid;
            foreach (FarmToolKind kind in Enum.GetValues(typeof(FarmToolKind)))
            {
                if (!AnimWanted("Farm" + kind)) continue;
                _context = "farm " + kind;
                FarmPlotInteractable plot = UnityEngine.Object.FindObjectsByType<FarmPlotInteractable>(FindObjectsSortMode.None).FirstOrDefault();
                if (plot == null) { Note("BUG: no farm plot"); break; }
                Mode.FootController.TeleportTo(Ground(plot.transform.position + new Vector3(0f, 0f, -2.2f)), Quaternion.identity);
                yield return Frames(0.8f);
                AimEyeAtPlayer();
                bool climax = false;
                FarmLiveActionRunner run = FarmLiveActionRunner.EnsureInstance();
                run.RunPlotAction(plot, kind, "QA", Color.green, 2.4f, false, () => climax = true);
                yield return Frames(1.5f);
                _eye.Begin("real_farm_" + kind, 0.24f, 8);
                float end = Time.time + 6f; int n = 0;
                while (run.IsRunning && Time.time < end) { if (++n == 50) NoteGrip(Me()); yield return NextFrame(); }
                _eye.Flush();
                Note($"climax={climax} running={run.IsRunning}");
            }
            foreach (ServiceTool kind in Enum.GetValues(typeof(ServiceTool)))
            {
                if (kind == ServiceTool.Lift || !AnimWanted("Service" + kind)) continue;
                _context = "service " + kind;
                Mode.FootController.TeleportTo(AnimSpot + Vector3.back * 1.5f, Quaternion.identity);
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bool low = kind == ServiceTool.Ratchet;
                body.transform.position = AnimSpot + new Vector3(0f, 0.55f, 1.35f);
                body.transform.localScale = new Vector3(1.8f, 1.1f, 0.9f);
                Physics.SyncTransforms();
                yield return Frames(0.6f);
                AimEyeAtPlayer();
                bool done = false;
                AutoServiceLiveActionRunner run = AutoServiceLiveActionRunner.EnsureInstance();
                run.RunAction(AnimSpot, AnimSpot + new Vector3(0f, low ? 0.45f : 0.95f, 0.9f), "QA", Color.cyan, low, 2.4f, () => done = true, kind);
                yield return Frames(1f);
                _eye.Begin("real_service_" + kind, 0.24f, 8);
                float end = Time.time + 8f; int n = 0;
                while (run.IsRunning && Time.time < end) { if (++n == 70) { NoteGrip(Me()); Note($"tip gap {run.LastTipGap * 1000f:F0} mm, grip gap {run.LastGripGap * 1000f:F0} mm"); } yield return NextFrame(); }
                _eye.Flush();
                Note($"done={done} running={run.IsRunning}");
                UnityEngine.Object.Destroy(body);
            }
            var seen = new HashSet<string>();
            foreach (CarryableProp prop in UnityEngine.Object.FindObjectsByType<CarryableProp>(FindObjectsSortMode.None))
            {
                Bounds b = new Bounds(); bool any = false;
                foreach (Renderer r in prop.GetComponentsInChildren<Renderer>()) { if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } }
                string id = "Carry" + prop.PropLabel.Replace(' ', '_') + "_" + Mathf.RoundToInt(b.size.y * 20f);
                if (!AnimWanted(id) || seen.Count >= 6 || !seen.Add(id)) continue;
                _context = id;
                Mode.FootController.TeleportTo(AnimSpot, Quaternion.identity);
                prop.transform.SetPositionAndRotation(AnimSpot + new Vector3(0f, 0.05f, 1.3f), Quaternion.identity);
                Physics.SyncTransforms();
                yield return Frames(0.8f);
                AimEyeAtPlayer();
                _eye.Begin("real_" + id, 0.28f, 12);
                prop.ToggleCarry(Mode);
                yield return Frames(1.6f);
                Note("held " + CarryableProp.IsHoldingProp); NoteGrip(Me());
                yield return Walk(new Vector2(0f, 1f), 0.8f);
                NoteGrip(Me());
                Hub.SetTouchMove(Vector2.zero);
                yield return Frames(0.3f);
                prop.ToggleCarry(Mode);
                yield return Frames(1.4f);
                Note("released " + !CarryableProp.IsHoldingProp);
                _eye.Flush();
                CarryableProp.DropHeldPropIfAny();
                prop.gameObject.SetActive(false);
            }
            foreach (bool motor in new[] { false, true })
            {
                string id = motor ? "RideMotorcycle" : "RideBicycle";
                if (!AnimWanted(id)) continue;
                _context = id;
                BicycleController bike = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsSortMode.None).FirstOrDefault(b => b.IsMotorcycle == motor);
                if (bike == null) { Note("BUG: none in the world"); continue; }
                Mode.FootController.TeleportTo(AnimSpot + Vector3.right, Quaternion.identity);
                yield return Frames(0.4f);
                AimEyeAtPlayer();
                _eye.Begin("real_mount_" + id, 0.14f, 8);
                bool ok = Mode.ForceMountBicycle(bike, AnimSpot + Vector3.up * 0.05f, Quaternion.identity);
                yield return Frames(1.4f);
                _eye.Flush();
                Note($"mounted {ok} mode {Mode.CurrentMode}");
                _eye.Begin("real_" + id, 0.24f, 8);
                yield return Walk(new Vector2(0.25f, 1f), 2.2f);
                NoteGrip(Me());
                _eye.Flush();
                Hub.SetTouchMove(Vector2.zero);
                yield return Frames(1.5f);
                Mode.TryExitVehicle();
                yield return Frames(1.4f);
                Note("after exit " + Mode.CurrentMode);
            }
        }

        /// <summary>A mixed crowd: does anyone move in step, and what does the hand layer cost and allocate.</summary>
        private static IEnumerator Play_animcrowd()
        {
            yield return AnimBoot();
            Mode.FootController.TeleportTo(AnimSpot + new Vector3(0f, 0f, -4f), Quaternion.identity);
            var people = new List<ProceduralHumanoid>();
            var brooms = new List<Transform>();
            for (int i = 0; i < 28; i++)
            {
                ProceduralHumanoid h = AnimCitizen(AnimSkins[i % 7], AnimSpot + new Vector3((i % 7 - 3) * 1.25f, 0f, i / 7 * 1.6f), 0.82f + i * 5 % 9 * 0.035f);
                h.transform.rotation = Quaternion.Euler(0f, 180f + (i * 37 % 40 - 20), 0f);
                people.Add(h);
                Transform broom = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
                UnityEngine.Object.Destroy(broom.GetComponent<Collider>());
                broom.localScale = new Vector3(0.028f, 0.7f, 0.028f);
                broom.gameObject.SetActive(i % 2 == 0);
                brooms.Add(broom);
            }
            yield return Frames(2f);
            var phases = new HashSet<int>(); var tempos = new HashSet<int>();
            foreach (ProceduralHumanoid h in people)
            {
                Animator a = h.GetComponentInChildren<Animator>();
                phases.Add(Mathf.RoundToInt(a.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f * 100f)); tempos.Add(Mathf.RoundToInt(a.speed * 100f));
            }
            _context = "crowd idle";
            Note($"{people.Count} people, {phases.Count} different idle phases, {tempos.Count} tempos");
            Camera cam = Camera.main;
            foreach (bool grip in new[] { false, true, false, true })
            {
                _context = grip ? "crowd with hand layer" : "crowd without hand layer";
                foreach (ProceduralHumanoid h in people) h.GetComponentInChildren<HandGripLayer>().enabled = grip;
                yield return Frames(0.3f);
                double ms = 0, worst = 0; long gc = 0; int frames = 0, calls = 0;
                using (var alloc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
                    for (int f = 0; f < 200; f++)
                    {
                        for (int i = 0; i < people.Count; i += 2)
                        {
                            Transform b = people[i].transform; float s = b.lossyScale.y, w = Mathf.Sin(Time.time * 3f + i) * 0.1f;
                            brooms[i].SetPositionAndRotation(b.TransformPoint(new Vector3(w, 0.9f, 0.34f)), b.rotation * Quaternion.Euler(-12f, 0f, w * 60f));
                            Vector3 hi = brooms[i].position + brooms[i].up * (0.32f * s), lo = brooms[i].position + brooms[i].up * (0.04f * s);
                            people[i].SetDualHandAction(true, hi, lo, 1f, 1f, 10f, 12f, 0.02f);
                            people[i].Grip.Hold(true, HandHold.Rod(null, hi, brooms[i].up, 0.014f)); people[i].Grip.Hold(false, HandHold.Rod(null, lo, brooms[i].up, 0.014f));
                        }
                        HandGripLayer.CostTicks = 0; HandGripLayer.CostCalls = 0;
                        yield return NextFrame();
                        if (f < 20) continue;
                        double one = HandGripLayer.CostTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        frames++; ms += one; calls += HandGripLayer.CostCalls; worst = Math.Max(worst, one); gc += alloc.LastValue;
                    }
                Note($"hand layer {ms / frames:F3} ms/frame avg, {worst:F3} ms worst, {(float)calls / frames:F0} calls; whole scene GC {gc / frames} B/frame (editor)");
            }
            _eye.Root = people[10].transform; _eye.Body = people[10].GetComponentInChildren<Animator>();
            _eye.FrameHands = false; _eye.Side = new Vector3(0.9f, 0.7f, 4.4f);
            _eye.Begin("crowd", 0.3f, 6);
            yield return Frames(2.2f);
            _eye.Flush();
        }

        private sealed class SlideMeter
        {
            private readonly Animator _a;
            private Vector3 _l, _r;
            private bool _has;
            public float Slide, Time, Travel, Signed;
            private float _minL = 9f, _minR = 9f;
            public SlideMeter(Animator a) { _a = a; }
            public void Tick(float groundY, float dt, Vector3 rootStep)
            {
                Vector3 l = _a.GetBoneTransform(HumanBodyBones.LeftToes).position, r = _a.GetBoneTransform(HumanBodyBones.RightToes).position;
                _minL = Mathf.Min(_minL, l.y - groundY); _minR = Mathf.Min(_minR, r.y - groundY);
                if (_has && dt > 0f)
                {
                    // the lower toe is the planted one; anything it moves horizontally is visible skating
                    bool left = l.y < r.y;
                    float h = left ? l.y - groundY - _minL : r.y - groundY - _minR;
                    if (h < 0.022f)
                    {
                        Vector3 d = left ? l - _l : r - _r;
                        d.y = 0f;
                        Slide += d.magnitude; Signed += Vector3.Dot(d, rootStep.sqrMagnitude > 1e-9f ? rootStep.normalized : _a.transform.forward); Time += dt; Travel += rootStep.magnitude;
                    }
                }
                _l = l; _r = r; _has = true;
            }
            public override string ToString() => Time < 0.05f ? "no contact" : $"slide {Slide / Time:F2} m/s of {Travel / Time:F2} m/s ({(Travel > 0.01f ? 100f * Slide / Travel : 0f):F0}%), native {(Travel - Signed) / Time:F2} m/s, contact {Time:F2}s, toe min {_minL:F3}/{_minR:F3}, humanScale {_a.humanScale:F3}";
        }

        /// <summary>Every body state that has no prop of its own, one strip each, front three-quarter view.</summary>
        private static IEnumerator Play_animstates()
        {
            yield return AnimBoot();
            Mode.FootController.TeleportTo(AnimSpot + new Vector3(0f, 0f, -7f), Quaternion.identity);
            _eye.FrameHands = true;
            var states = new Dictionary<string, (float span, Action<ProceduralHumanoid> start, Action<ProceduralHumanoid, float> tick)>
            {
                ["Wave"] = (1.6f, h => h.PlayWave(), null),
                ["Talk"] = (2.4f, h => h.SetTalking(true, 3f), null),
                ["Punch"] = (0.6f, h => h.PlayPunch(), null),
                ["Kick"] = (0.7f, h => h.PlayCombatMove(2), null),
                ["Jab"] = (0.6f, h => h.PlayCombatMove(0), null),
                ["Door"] = (0.7f, h =>
                {
                    Transform leaf = GameObject.CreatePrimitive(PrimitiveType.Cube).transform, knob = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
                    leaf.SetParent(h.transform, false); leaf.localPosition = new Vector3(-0.15f, 1.05f, 0.62f); leaf.localScale = new Vector3(0.9f, 2.1f, 0.05f);
                    knob.SetParent(h.transform, false); knob.localPosition = new Vector3(0.2f, 1.02f, 0.55f); knob.localScale = Vector3.one * 0.06f;
                    h.PlayDoorReach(knob, 0.6f);
                }, null),
                ["HitReact"] = (0.7f, h => h.PlayHitReact(), null),
                ["Knockdown"] = (2.6f, h => h.PlayKnockdown(), null),
                ["Startled"] = (1.1f, h => h.PlayStartled(), null),
                ["DodgeRoll"] = (0.6f, h => h.PlayDodgeRoll(), null),
                ["Vault"] = (0.7f, h => h.PlayVault(), null),
                ["Landing"] = (0.5f, h => h.PlayLanding(), null),
                ["Sit"] = (1.6f, h => h.SetSitting(true), null),
                ["SeatedCheer"] = (1.5f, h => { h.SetSitting(true); h.PlaySeatedCheer(); }, null),
                ["Lie"] = (1.6f, h => h.SetLyingDown(true), null),
                ["Pray"] = (3.0f, null, (h, t) => h.SetPrayerPose(1 + Mathf.Min(5, (int)(t * 2f)))),
                ["Swim"] = (1.6f, null, (h, t) => h.SetSwimming(true, 1.4f)),
                ["Dive"] = (1.6f, null, (h, t) => { h.SetSwimming(true, 1.2f); h.SetDiving(true, 10f, 0.6f, null); }),
                ["Slide"] = (0.7f, null, (h, t) => { h.SetLocomotion(5f, true, 0f, Vector3.forward); h.SetSprintSlide(true); }),
                ["Crouch"] = (1.2f, null, (h, t) => { h.SetCrouch(true); h.SetLocomotion(0f, true, 0f, Vector3.forward); }),
                ["Idle"] = (4.8f, null, (h, t) => h.SetLocomotion(0f, true, 0f, Vector3.forward)),
            };
            foreach (SportAnimKind kind in Enum.GetValues(typeof(SportAnimKind)))
                if (kind != SportAnimKind.None) states["Sport" + kind] = (0.7f, h => h.PlaySportAnim(kind, 0.7f), null);
            string[] who = { "Emre", "Elif", "Kaan", "Defne", "Baris", "Ayla", "Selim" };
            int turn = 0;
            foreach (var state in states)
            {
                string key = who[turn++ % who.Length];
                if (!AnimWanted(state.Key)) continue;
                _context = $"state {state.Key} {key}";
                ProceduralHumanoid h = AnimCitizen(key, AnimSpot, 1f);
                yield return Frames(0.5f);
                _eye.Root = h.transform; _eye.Body = h.GetComponentInChildren<Animator>();
                _eye.Body.cullingMode = AnimatorCullingMode.AlwaysAnimate;      // nothing renders between strips in batch mode
                _eye.Side = new Vector3(1.5f, 0.3f, 1.1f);
                var trace = new List<float>(); int peak = 0; Vector3[] last = new Vector3[2]; float jump = 0f; bool has = false; string where = "";
                _eye.Probe = t =>
                {
                    // Pops: a hand or the hips crossing more than a real limb could in one frame.
                    Vector3 hip = h.transform.InverseTransformPoint(_eye.Body.GetBoneTransform(HumanBodyBones.Hips).position), hand = h.transform.InverseTransformPoint(_eye.Body.GetBoneTransform(HumanBodyBones.RightHand).position);
                    float dt = Mathf.Max(0.008f, Time.deltaTime);
                    if (has) { float v = Mathf.Max((hip - last[0]).magnitude * 2f, (hand - last[1]).magnitude) / dt; trace.Add(v); if (v > jump) { jump = v; peak = trace.Count - 1; AnimatorStateInfo now = _eye.Body.GetCurrentAnimatorStateInfo(0); where = $"{t:F2}s (hand moved {(hand - last[1]).magnitude * 100f:F0} cm in {Time.deltaTime * 1000f:F0} ms, clip {(_eye.Body.GetCurrentAnimatorClipInfoCount(0) > 0 ? _eye.Body.GetCurrentAnimatorClipInfo(0)[0].clip.name : "-")} at {now.normalizedTime:F2} of {now.length:F2}s, blending {_eye.Body.IsInTransition(0)})"; } }
                    last[0] = hip; last[1] = hand; has = true;
                };
                state.Value.start?.Invoke(h);
                _eye.Begin("state_" + state.Key, state.Value.span / 8f, 8);
                float begin = Time.time;
                while (Time.time - begin < state.Value.span + 0.1f) { state.Value.tick?.Invoke(h, Time.time - begin); yield return NextFrame(); }
                Note($"fastest hand/hip {jump:F1} m/s at {where}; around it {string.Join(" ", trace.Skip(Mathf.Max(0, peak - 5)).Take(11).Select(x => x.ToString("F0")))}");
                _eye.Probe = null;
                _eye.Flush();
                UnityEngine.Object.Destroy(h.gameObject);
                yield return Frames(0.05f);
            }
        }

        /// <summary>Ramp and steps: sole height over the surface under each foot while walking and while standing still.</summary>
        private static IEnumerator Play_animslope()
        {
            yield return AnimBoot();
            _eye.FrameHands = false;
            _eye.Side = new Vector3(2.0f, 0.1f, 0.15f);
            GameObject Block(Vector3 at, Vector3 size, float tilt)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.transform.SetPositionAndRotation(at, Quaternion.Euler(-tilt, 0f, 0f)); g.transform.localScale = size;
                return g;
            }
            Vector3 b = AnimSpot;
            foreach (string ground in new[] { "ramp", "steps", "side" })
            {
                _context = "ground " + ground;
                var made = new List<GameObject>();
                if (ground == "steps") for (int i = 0; i < 14; i++) made.Add(Block(b + new Vector3(0f, 0.075f + i * 0.15f - 1f, 1.2f + i * 0.36f), new Vector3(4f, 2.15f, 0.36f), 0f));
                else made.Add(Block(b + new Vector3(0f, -0.25f, 0f), new Vector3(12f, 0.5f, 14f), 14f));
                Physics.SyncTransforms();
                Vector3 start = ground == "steps" ? b : b + new Vector3(0f, 0.1f, -2f);
                if (ground != "steps" && Physics.Raycast(b + new Vector3(0f, 6f, -2f), Vector3.down, out RaycastHit on, 12f)) start = on.point;
                Mode.FootController.TeleportTo(start, ground == "side" ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity);
                yield return Frames(0.6f);
                AimEyeAtPlayer();
                _eye.Body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (bool walking in new[] { true, false })
                {
                    var under = new List<float>();
                    var lower = new List<float>();
                    _eye.Probe = _ =>
                    {
                        float low = 9f;
                        foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
                        {
                            Vector3 p = _eye.Body.GetBoneTransform(bone).position;
                            float best = float.NegativeInfinity;
                            foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * 0.4f, Vector3.down, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                                if (!hit.collider.transform.IsChildOf(_eye.Root)) best = Mathf.Max(best, hit.point.y);
                            if (float.IsNegativeInfinity(best)) continue;
                            under.Add(p.y - best); low = Mathf.Min(low, p.y - best);
                        }
                        lower.Add(low);
                    };
                    _eye.Begin($"slope_{ground}_{(walking ? "walk" : "stand")}", walking ? 0.16f : 0.1f, 8);
                    if (walking) { yield return Walk(ground == "side" ? new Vector2(1f, 0f) : new Vector2(0f, 1f), 1.6f); Hub.SetTouchMove(Vector2.zero); }
                    else yield return Frames(0.8f);
                    _eye.Probe = null;
                    _eye.Flush();
                    Note($"{(walking ? "walk" : "stand")}: toe bone over surface lowest {under.Min() * 1000f:F0} mm, planted foot median {lower.OrderBy(x => x).ElementAt(lower.Count / 2) * 1000f:F0} mm, highest planted {lower.Max() * 1000f:F0} mm");
                    if (walking) yield return Frames(0.8f);
                }
                foreach (GameObject g in made) UnityEngine.Object.Destroy(g);
                yield return Frames(0.1f);
            }
        }

        /// <summary>Foot skating of the visible body at every gameplay speed: player through real input, NPC bodies on their own path.</summary>
        private static IEnumerator Play_animloco()
        {
            yield return AnimBoot();
            _eye.FrameHands = false;
            _eye.Side = new Vector3(2.0f, 0.1f, 0.15f);
            Vector3 spot = AnimSpot;
            foreach (string gait in new[] { "slow", "walk", "run", "crouch" })
            {
                if (!AnimWanted("player" + gait)) continue;
                _context = "player " + gait;
                Mode.FootController.TeleportTo(spot, Quaternion.identity);
                yield return Frames(0.5f);
                AimEyeAtPlayer();
                _eye.Body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (gait == "crouch") Hub.TriggerTouchCrouchSlide();
                Vector2 stick = new Vector2(0f, gait == "slow" ? 0.5f : 1f);
                Hub.SetTouchSprint(gait == "run");
                yield return Walk(stick, 1.4f);
                SlideMeter m = new SlideMeter(_eye.Body);
                Vector3 prev = _eye.Root.position;
                float dist = 0f, t = 0f;
                _eye.Probe = _ =>
                {
                    Vector3 step = _eye.Root.position - prev; step.y = 0f; prev = _eye.Root.position;
                    dist += step.magnitude; t += Time.deltaTime;
                    m.Tick(_eye.Root.position.y, Time.deltaTime, step);
                };
                _eye.Begin("loco_player_" + gait, 0.1f, 8);
                yield return Walk(stick, 1.6f);
                Note($"speed {dist / Mathf.Max(0.01f, t):F2}: {m}");
                _eye.Probe = null;
                _eye.Flush();
                Hub.SetTouchMove(Vector2.zero);
                Hub.SetTouchSprint(false);
                _eye.Begin("loco_player_stop_" + gait, 0.08f, 8);
                yield return Frames(0.8f);
                _eye.Flush();
                if (gait == "crouch") Hub.TriggerTouchCrouchSlide();
                yield return Frames(0.4f);
            }
            Mode.FootController.TeleportTo(spot + new Vector3(-6f, 0f, 0f), Quaternion.identity);
            for (int i = 0; i < AnimSkins.Length; i++)
            {
                if (!AnimWanted(AnimSkins[i])) continue;
                ProceduralHumanoid h = AnimCitizen(AnimSkins[i], spot, i % 3 == 2 ? 0.92f : 1f);
                yield return Frames(0.5f);
                _eye.Root = h.transform;
                _eye.Body = h.GetComponentInChildren<Animator>();
                _eye.Body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (float speed in new[] { 0.8f, 1.3f, 2.0f, 2.75f, 3.8f })
                {
                    _context = $"npc {AnimSkins[i]} {speed}";
                    h.transform.SetPositionAndRotation(spot, Quaternion.identity);
                    SlideMeter m = new SlideMeter(_eye.Body);
                    _eye.Probe = time => { if (time > 1.2f) m.Tick(spot.y, Time.deltaTime, Vector3.forward * (speed * Time.deltaTime)); };
                    _eye.Begin($"loco_{AnimSkins[i]}_{speed:F1}", 0.12f, 1);
                    float end = Time.time + 2.8f;
                    while (Time.time < end)
                    {
                        h.transform.position += Vector3.forward * (speed * Time.deltaTime);
                        h.SetLocomotion(speed, true, 0f, Vector3.forward);
                        yield return NextFrame();
                    }
                    Note(m.ToString());
                    _eye.Probe = null;
                    _eye.File = null;
                    _eye.Flush();
                }
                yield return LocoTransitions(h, AnimSkins[i], spot);
                UnityEngine.Object.Destroy(h.gameObject);
            }
        }

        /// <summary>First step, a turn while running and the stop: planted-foot slide and the sharpest one-frame jolt of a toe.</summary>
        private static IEnumerator LocoTransitions(ProceduralHumanoid h, string who, Vector3 spot)
        {
            _context = "npc " + who + " start-turn-stop";
            h.transform.SetPositionAndRotation(spot, Quaternion.identity);
            h.SetLocomotion(0f, true, 0f);
            yield return Frames(0.6f);
            Transform[] toes = { _eye.Body.GetBoneTransform(HumanBodyBones.LeftToes), _eye.Body.GetBoneTransform(HumanBodyBones.RightToes) };
            Vector3[] last = new Vector3[2], lastV = new Vector3[2];
            string[] parts = { "start", "turn", "stop" };
            float[] jolt = new float[3], slide = new float[3], planted = new float[3];
            int part = 0, seen = 0;
            _eye.Probe = _ =>
            {
                float dt = Mathf.Max(0.008f, Time.deltaTime);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 p = toes[i].position, v = (p - last[i]) / dt;
                    if (seen > 1) jolt[part] = Mathf.Max(jolt[part], (v - lastV[i]).magnitude);
                    if (seen > 0 && p.y - spot.y < 0.035f * h.transform.lossyScale.y) { Vector3 flat = v; flat.y = 0f; slide[part] += Mathf.Min(flat.magnitude, 1.5f) * dt; planted[part] += dt; }
                    last[i] = p; lastV[i] = v;
                }
                seen++;
            };
            _eye.Begin("loco_turn_" + who, 0.2f, 12);
            float speed = 0f;
            for (float t = 0f; t < 3.2f; t += Time.deltaTime)
            {
                part = t < 1f ? 0 : t < 2f ? 1 : 2;
                speed = Mathf.MoveTowards(speed, t < 2f ? 3.8f : 0f, (t < 2f ? 5f : 7f) * Time.deltaTime);
                if (part == 1) h.transform.rotation = Quaternion.Slerp(h.transform.rotation, Quaternion.Euler(0f, 120f, 0f), 1f - Mathf.Exp(-7f * Time.deltaTime));
                h.transform.position += h.transform.forward * (speed * Time.deltaTime);
                h.SetLocomotion(speed, true, 0f, h.transform.forward);
                yield return NextFrame();
            }
            _eye.Probe = null;
            _eye.Flush();
            for (int i = 0; i < 3; i++)
                Note($"{parts[i]}: sharpest toe jolt {jolt[i]:F1} m/s in one frame, planted toes slid {slide[i] * 100f:F0} cm in {planted[i]:F2} s");
        }
    }
}
#endif
