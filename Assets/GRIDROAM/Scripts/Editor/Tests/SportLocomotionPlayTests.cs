using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using OurWorld.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// Live sport matches drive athletes with <see cref="ProceduralHumanoid.SportLocomotion"/>: the Mixamo body follows the
    /// procedural gait (phase-locked to court speed). Measures the visible Mixamo feet while a rig runs forward, side-shuffles
    /// and backpedals at match speeds: a planted (lowest) foot must stay nearly still on the ground, i.e. no ice-skating.
    /// </summary>
    public sealed class SportLocomotionPlayTests
    {
        private const float MaxPlantedFootSlide = 0.9f; // m/s, horizontal speed of the stance foot (body moves 3-6 m/s)

        [UnityTest, Timeout(180000)]
        public IEnumerator SportLocomotion_MixamoFeet_DoNotSlide()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material Mat(Color c) { Material m = new Material(lit); m.color = c; return m; }

            ProceduralHumanoid hum = ProceduralHumanoid.Build(null, Mat(new Color(0.86f, 0.66f, 0.52f)), Mat(Color.blue),
                Mat(Color.gray), Mat(Color.red), Mat(Color.black));
            hum.name = "SportLocomotionTestAthlete";
            MixamoNpcSkin.TryAttach(hum, CharacterArchetype.SportyYouth, Color.yellow, leatherCoat: false, tintStrength: 0.85f);

            Animator mixAnim = null;
            foreach (Animator a in hum.GetComponentsInChildren<Animator>(true))
            {
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (a.isHuman) mixAnim = a;
            }
            if (mixAnim == null)
            {
                yield return new ExitPlayMode();
                Assert.Ignore("No Mixamo humanoid skin available in this project state.");
            }
            Transform lFoot = mixAnim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rFoot = mixAnim.GetBoneTransform(HumanBodyBones.RightFoot);
            Assert.IsNotNull(lFoot);
            Assert.IsNotNull(rFoot);

            var cases = new (string name, Vector3 localDir, float speed)[]
            {
                ("forward-run", Vector3.forward, 4.4f),
                ("sprint", Vector3.forward, 6.1f),
                ("side-shuffle", Vector3.right, 3.0f),
                ("backpedal", Vector3.back, 2.8f),
                ("diagonal-back", new Vector3(-0.7f, 0f, -0.7f).normalized, 3.2f),
            };

            var report = new List<string>();
            var failures = new List<string>();
            // The frame rates of a phone, evenly spaced: free running (thousands of frames a second) the result hung on
            // whatever else the computer was doing, because body and bones then move by different frame times.
            foreach (int fps in new[] { 60, 30 })
            foreach (bool sportFlag in new[] { false, true })
            {
                Time.captureDeltaTime = 1f / fps;
                hum.SportLocomotion = sportFlag;
                foreach (var c in cases)
                {
                    hum.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    hum.SetLocomotion(0f, true, 0f);
                    for (int i = 0; i < 20; i++) yield return null;

                    var samples = new List<(Vector3 l, Vector3 r, float dt)>();
                    float t = 0f;
                    Vector3 worldDir = hum.transform.TransformDirection(c.localDir);
                    while (t < 2.6f)
                    {
                        float dt = Mathf.Max(0.0001f, Time.deltaTime);
                        t += dt;
                        hum.transform.position += worldDir * (c.speed * dt);
                        hum.SetLocomotion(c.speed, true, 0f, worldDir, sampleGround: false);
                        yield return null; // bones now hold the pose rendered for the frame we just moved
                        if (t > 0.8f) samples.Add((lFoot.position, rFoot.position, dt));
                    }

                    float slide = Mathf.Max(PlantedSlide(samples, true), PlantedSlide(samples, false));
                    report.Add($"{(sportFlag ? "sport" : "animator")}/{c.name}: planted-foot slide {slide:0.00} m/s at body {c.speed:0.0} m/s ({fps} fps)");
                    if (sportFlag && slide > MaxPlantedFootSlide) failures.Add(report[report.Count - 1]);
                }
            }

            Time.captureDeltaTime = 0f;
            Debug.Log("[SportLocomotionPlayTests]\n" + string.Join("\n", report));
            Object.Destroy(hum.gameObject);
            yield return new ExitPlayMode();
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator SportLocomotion_ActionToRunTransition_And_SteerCourtMove_AreSmooth()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material Mat(Color c) { Material m = new Material(lit); m.color = c; return m; }

            ProceduralHumanoid hum = ProceduralHumanoid.Build(null, Mat(new Color(0.86f, 0.66f, 0.52f)), Mat(Color.blue),
                Mat(Color.gray), Mat(Color.red), Mat(Color.black));
            hum.name = "SportTransitionTestAthlete";
            MixamoNpcSkin.TryAttach(hum, CharacterArchetype.SportyYouth, Color.cyan, leatherCoat: false, tintStrength: 0.85f);

            Animator mixAnim = null;
            foreach (Animator a in hum.GetComponentsInChildren<Animator>(true))
            {
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (a.isHuman) mixAnim = a;
            }
            if (mixAnim == null)
            {
                Object.Destroy(hum.gameObject);
                yield return new ExitPlayMode();
                Assert.Ignore("No Mixamo humanoid skin available in this project state.");
            }

            // 1. SteerCourtMove must accelerate/brake smoothly across a 180-degree reversal (no single-frame velocity snap).
            hum.SportCourtVelocity = new Vector3(4.5f, 0f, 0f);
            Vector3 pos = Vector3.zero;
            pos = hum.SteerCourtMove(pos, new Vector3(-6f, 0f, 0f), 4.5f, 4.2f, 0.05f, out float speedAfterCut, out _);
            Assert.Greater(hum.SportCourtVelocity.x, 2.0f,
                $"SteerCourtMove snapped velocity on 180-deg cut: vel={hum.SportCourtVelocity}");
            Assert.Less(speedAfterCut, 4.4f,
                $"SteerCourtMove did not brake on 180-deg cut: speed={speedAfterCut}");

            // 2. Shot / Kick -> run transition must recover to locked procedural gait with low planted-foot slide.
            hum.SportLocomotion = true;
            Transform lFoot = mixAnim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rFoot = mixAnim.GetBoneTransform(HumanBodyBones.RightFoot);
            hum.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            hum.SetLocomotion(0f, true, 0f);
            for (int i = 0; i < 15; i++) yield return null;

            hum.PlaySportAnim(SportAnimKind.BasketballJumpShot, 0.55f);
            float t = 0f;
            var postActionSamples = new List<(Vector3 l, Vector3 r, float dt)>();
            while (t < 2.2f)
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                t += dt;
                float runSpd = t < 0.55f ? 0f : 4.2f;
                hum.transform.position += Vector3.forward * (runSpd * dt);
                hum.SetLocomotion(runSpd, true, 0f, Vector3.forward, sampleGround: false);
                yield return null;
                if (t > 0.95f) postActionSamples.Add((lFoot.position, rFoot.position, dt));
            }

            float postSlide = Mathf.Max(PlantedSlide(postActionSamples, true), PlantedSlide(postActionSamples, false));
            Debug.Log($"[SportLocomotionPlayTests] post-jumpshot run planted-foot slide: {postSlide:0.00} m/s");
            Object.Destroy(hum.gameObject);
            yield return new ExitPlayMode();
            Assert.LessOrEqual(postSlide, MaxPlantedFootSlide,
                $"Planted foot slid at {postSlide:0.00} m/s after BasketballJumpShot -> run transition");
        }

        /// <summary>Median horizontal speed of one foot over frames where it is within 2 cm of its lowest height (stance).
        /// The median ignores the heel-strike / toe-off frames that straddle the height window at low frame rates.</summary>
        private static float PlantedSlide(List<(Vector3 l, Vector3 r, float dt)> s, bool left)
        {
            if (s.Count < 4) return 0f;
            float minY = float.MaxValue;
            for (int i = 0; i < s.Count; i++) minY = Mathf.Min(minY, left ? s[i].l.y : s[i].r.y);
            var speeds = new List<float>();
            for (int i = 1; i < s.Count; i++)
            {
                Vector3 a = left ? s[i - 1].l : s[i - 1].r;
                Vector3 b = left ? s[i].l : s[i].r;
                if (a.y > minY + 0.02f || b.y > minY + 0.02f) continue;
                Vector3 d = b - a;
                d.y = 0f;
                speeds.Add(d.magnitude / s[i].dt);
            }
            if (speeds.Count == 0) return 0f;
            speeds.Sort();
            return speeds[speeds.Count / 2];
        }
    }
}
