#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OurWorld.UI;
using OurWorld.World;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.Editor.Tests
{
    public sealed class DrawPassRegressionEditTests
    {
        private static readonly Regex BlockCommentRegex = new Regex(@"/\*[\s\S]*?\*/", RegexOptions.Compiled);
        private static readonly Regex LineCommentRegex = new Regex(@"//[^\r\n]*", RegexOptions.Compiled);
        private static readonly Regex HlslIncludeRegex = new Regex(@"\bHLSLINCLUDE\b", RegexOptions.Compiled);

        [Test]
        public void AllResourcesShaders_CompileWithoutErrors_AndContainAtMostOneHlslInclude()
        {
            string[] shaderPaths = Directory.GetFiles("Assets", "*.shader", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .Where(p => p.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToArray();

            Assert.That(shaderPaths.Length, Is.GreaterThan(0), "Expected at least one .shader asset under a Resources folder.");

            foreach (string assetPath in shaderPaths)
            {
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(assetPath);
                Assert.That(shader, Is.Not.Null, $"Failed to load Shader asset at '{assetPath}'.");

                string errors = string.Join(
                    "; ",
                    ShaderUtil.GetShaderMessages(shader)
                        .Where(m => m.severity == ShaderCompilerMessageSeverity.Error)
                        .Select(m => $"L{m.line}: {m.message}"));

                Assert.That(
                    ShaderUtil.ShaderHasError(shader),
                    Is.False,
                    $"Shader '{assetPath}' ({shader.name}) has compile errors: {errors}");

                string src = File.ReadAllText(assetPath);
                string stripped = LineCommentRegex.Replace(BlockCommentRegex.Replace(src, string.Empty), string.Empty);
                int hlslIncludeCount = HlslIncludeRegex.Matches(stripped).Count;

                Assert.That(
                    hlslIncludeCount,
                    Is.LessThanOrEqualTo(1),
                    $"Shader '{assetPath}' has {hlslIncludeCount} HLSLINCLUDE blocks; Unity appends each HLSLINCLUDE to all subsequent programs in the file, causing redefinition errors.");
            }
        }

        [Test]
        public void RuntimeMaterialCache_SmoothnessVariant_FollowsRepaintedSource_AndStaysBounded()
        {
            Material source = CreateTestLitMaterial(Color.blue);
            if (source == null || !source.HasProperty("_BaseColor") || !source.HasProperty("_Smoothness"))
            {
                if (source != null) UnityEngine.Object.DestroyImmediate(source);
                Assert.Inconclusive("Default lit shader lacks _BaseColor or _Smoothness.");
                return;
            }

            try
            {
                Material blueSmooth = RuntimeMaterialCache.GetSmoothnessVariant(source, 0.88f);
                Assert.That(blueSmooth, Is.Not.Null);
                Assert.That(blueSmooth.GetColor("_BaseColor").b, Is.GreaterThan(0.8f));

                // Mutate source color in place (repaint car/house) and request smoothness variant again.
                source.SetColor("_BaseColor", Color.red);
                Material redSmooth = RuntimeMaterialCache.GetSmoothnessVariant(source, 0.88f);
                Assert.That(redSmooth, Is.Not.Null);
                Assert.That(redSmooth, Is.Not.EqualTo(blueSmooth), "Repainted source must not reuse stale pre-repaint cached variant.");
                Assert.That(redSmooth.GetColor("_BaseColor").r, Is.GreaterThan(0.8f));
                Assert.That(redSmooth.GetColor("_BaseColor").b, Is.LessThan(0.2f));

                // Continuous ramp must stay strictly bounded by MaxVariantEntries.
                for (int i = 0; i < RuntimeMaterialCache.MaxVariantEntries + 200; i++)
                {
                    float t = i / 1000f;
                    Color c = Color.HSVToRGB(Mathf.Repeat(t * 3.7f, 1f), 0.85f, 0.9f);
                    RuntimeMaterialCache.GetTintedVariant(source, c);
                }
                Assert.That(RuntimeMaterialCache.VariantCount, Is.LessThanOrEqualTo(RuntimeMaterialCache.MaxVariantEntries));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
                RuntimeMaterialCache.ClearCacheForTests();
            }
        }

        [Test]
        public void NeighborhoodSports_MaterialForAndTextured_SameColorMaterialsRemainIsolated()
        {
            Shader sh = RuntimeMaterialCache.DefaultLitShader ?? Shader.Find("Sprites/Default");
            if (sh == null)
            {
                Assert.Inconclusive("No lit or fallback shader available in test environment.");
                return;
            }

            MethodInfo materialFor = typeof(NeighborhoodSports).GetMethod(
                "MaterialFor",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo materialForTextured = typeof(NeighborhoodSports).GetMethod(
                "MaterialForTextured",
                BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo ownedAssetsField = typeof(NeighborhoodSports).GetField(
                "_ownedAssets",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(materialFor, Is.Not.Null, "NeighborhoodSports.MaterialFor method must exist.");
            Assert.That(materialForTextured, Is.Not.Null, "NeighborhoodSports.MaterialForTextured method must exist.");
            Assert.That(ownedAssetsField, Is.Not.Null, "NeighborhoodSports._ownedAssets field must exist.");

            GameObject go = new GameObject("Test_NeighborhoodSports_MatIsolation");
            Texture2D turfTex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Test_TurfTex" };
            Texture2D sandTex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Test_SandTex" };
            Material matA = null;
            Material matB = null;
            Material turfMat = null;
            Material sandMat = null;

            try
            {
                NeighborhoodSports sports = go.AddComponent<NeighborhoodSports>();

                // Two materials created with the exact same color and smoothness must be distinct instances.
                matA = (Material)materialFor.Invoke(sports, new object[] { sh, "Surface_A", Color.white, 0.12f });
                matB = (Material)materialFor.Invoke(sports, new object[] { sh, "Surface_B", Color.white, 0.12f });

                Assert.That(matA, Is.Not.Null);
                Assert.That(matB, Is.Not.Null);
                Assert.That(matA, Is.Not.SameAs(matB), "Same-color MaterialFor calls must not return a shared mutable Material.");

                // Attaching a texture to matA must never mutate matB.
                matA.mainTexture = turfTex;
                if (matA.HasProperty("_BaseMap")) matA.SetTexture("_BaseMap", turfTex);

                Assert.That(matA.mainTexture, Is.EqualTo(turfTex));
                Assert.That(matB.mainTexture, Is.Null, "Assigning a texture to one material must not affect the other.");
                if (matB.HasProperty("_BaseMap"))
                {
                    Assert.That(matB.GetTexture("_BaseMap"), Is.Null, "Assigning _BaseMap on one material must not affect the other.");
                }

                // Exact regression path: turf (0.12f) and sand (0.08f) share Color.white tint and must keep separate textures & tilings.
                Vector2 turfTile = new Vector2(5f, 1.2f);
                Vector2 sandTile = new Vector2(5f, 8f);
                turfMat = (Material)materialForTextured.Invoke(sports, new object[] { sh, "Halı Saha Dark Turf", turfTex, Color.white, 0.12f, turfTile });
                sandMat = (Material)materialForTextured.Invoke(sports, new object[] { sh, "Volleyball Warm Sand", sandTex, Color.white, 0.08f, sandTile });

                Assert.That(turfMat, Is.Not.Null);
                Assert.That(sandMat, Is.Not.Null);
                Assert.That(turfMat, Is.Not.SameAs(sandMat));
                Assert.That(turfMat.mainTexture, Is.EqualTo(turfTex), "Turf material must keep turf texture after creating sand material.");
                Assert.That(sandMat.mainTexture, Is.EqualTo(sandTex));
                if (turfMat.HasProperty("_BaseMap"))
                {
                    Assert.That(turfMat.GetTexture("_BaseMap"), Is.EqualTo(turfTex));
                    Assert.That(turfMat.GetTextureScale("_BaseMap"), Is.EqualTo(turfTile));
                    Assert.That(sandMat.GetTexture("_BaseMap"), Is.EqualTo(sandTex));
                    Assert.That(sandMat.GetTextureScale("_BaseMap"), Is.EqualTo(sandTile));
                }

                List<UnityEngine.Object> owned = (List<UnityEngine.Object>)ownedAssetsField.GetValue(sports);
                Assert.That(owned, Is.Not.Null);
                Assert.That(owned.Contains(matA), Is.True);
                Assert.That(owned.Contains(matB), Is.True);
                Assert.That(owned.Contains(turfMat), Is.True);
                Assert.That(owned.Contains(sandMat), Is.True);
            }
            finally
            {
                NeighborhoodSports sports = go != null ? go.GetComponent<NeighborhoodSports>() : null;
                if (sports != null)
                {
                    List<UnityEngine.Object> owned = (List<UnityEngine.Object>)ownedAssetsField.GetValue(sports);
                    if (owned != null)
                    {
                        for (int i = 0; i < owned.Count; i++)
                        {
                            if (owned[i] != null) UnityEngine.Object.DestroyImmediate(owned[i]);
                        }
                        owned.Clear();
                    }
                }
                if (matA != null) UnityEngine.Object.DestroyImmediate(matA);
                if (matB != null) UnityEngine.Object.DestroyImmediate(matB);
                if (turfMat != null) UnityEngine.Object.DestroyImmediate(turfMat);
                if (sandMat != null) UnityEngine.Object.DestroyImmediate(sandMat);
                if (turfTex != null) UnityEngine.Object.DestroyImmediate(turfTex);
                if (sandTex != null) UnityEngine.Object.DestroyImmediate(sandTex);
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UiCanvasOptimizer_FirstOpenRegistersRaycastableGraphic_AndAngularPadCovers90DegTurn()
        {
            GameObject canvasGo = new GameObject("Test_ToggleCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            GraphicRaycaster raycaster = canvasGo.GetComponent<GraphicRaycaster>();

            GameObject panelGo = new GameObject("PanelRoot", typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            GameObject btnGo = new GameObject("ButtonImg", typeof(RectTransform), typeof(Image));
            btnGo.transform.SetParent(panelGo.transform, false);
            Image img = btnGo.GetComponent<Image>();
            img.raycastTarget = true;

            try
            {
                // Start closed (Canvas & Raycaster disabled, panel inactive) just like modal panels at boot.
                UiCanvasOptimizer.SetPanelActive(canvas, raycaster, panelGo, active: false);
                Assert.That(canvas.enabled, Is.False);
                Assert.That(raycaster.enabled, Is.False);
                Assert.That(panelGo.activeSelf, Is.False);

                // First open must enable Canvas before activating panelRoot so GraphicRegistry registers img immediately.
                UiCanvasOptimizer.SetPanelActive(canvas, raycaster, panelGo, active: true);
                Assert.That(canvas.enabled, Is.True);
                Assert.That(raycaster.enabled, Is.True);
                Assert.That(panelGo.activeSelf, Is.True);

                IList<Graphic> graphics = GraphicRegistry.GetGraphicsForCanvas(canvas);
                Assert.That(graphics, Is.Not.Null);
                Assert.That(graphics.Contains(img), Is.True, "Graphic must be registered with Canvas immediately on first open.");

                // At 90 deg/s over a 0.25s interval (22.5 deg sweep), a sign 80m away sweeps ~30.6m.
                float pad90 = UiCanvasOptimizer.ComputeAngularPadMeters(80f, 90f);
                Assert.That(pad90, Is.GreaterThan(30f), "Angular velocity padding must cover a 90 deg/s sweep at 80 m.");
                Assert.That(UiCanvasOptimizer.ComputeAngularPadMeters(80f, 0f), Is.EqualTo(0f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        private static MeshRenderer CreateDecorativeChild(string name, Transform parent, Vector3 localPos, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return mr;
        }

        private static Mesh CreateReadableBoxMesh()
        {
            Mesh m = new Mesh { name = "TestReadableBox" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 1f, -0.5f),
                new Vector3(-0.5f, 1f, -0.5f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Material CreateTestLitMaterial(Color color)
        {
            Shader sh = RuntimeMaterialCache.DefaultLitShader ?? Shader.Find("Sprites/Default");
            if (sh == null) return null;
            Material m = new Material(sh) { name = "TestMat" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            return m;
        }
    }
}
#endif
