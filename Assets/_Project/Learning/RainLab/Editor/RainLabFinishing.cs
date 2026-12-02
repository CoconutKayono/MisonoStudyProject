using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Study.RainLab.Editor
{
    internal static class RainLabFinishing
    {
        private static readonly string Lighting = RainLabSceneBuilder.Root + "/Lighting";

        internal static void Configure()
        {
            var weather = UnityEngine.Object.FindAnyObjectByType<RainController>();
            if (weather.GetComponent<RainAtmosphere>()) return;
            Directory.CreateDirectory(Lighting);
            AssetDatabase.Refresh();

            Camera camera = Camera.main;
            camera.gameObject.AddComponent<RainCameraRig>();
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;

            var mist = CreateAtmosphereMesh();
            weather.gameObject.AddComponent<RainAtmosphere>().Configure(weather, mist, RenderSettings.sun);
            var panel = weather.gameObject.AddComponent<RainLabPanel>();
            panel.Configure(weather);
            var benchmark = weather.gameObject.AddComponent<RainLabBenchmark>();
            benchmark.Configure(weather, panel);

            RenderSettings.sun.color = new Color(0.76f, 0.85f, 0.97f);
            RenderSettings.sun.intensity = 0.66f;
            RenderSettings.sun.shadowStrength = 0.60f;
            var sky = RainLabSceneBuilder.MaterialAsset("Rain Cloud Sky", "Skybox/Procedural", Color.white);
            sky.SetFloat("_SunDisk", 0f);
            sky.SetFloat("_AtmosphereThickness", 0.76f);
            sky.SetFloat("_Exposure", 0.79f);
            sky.SetColor("_SkyTint", new Color(0.45f, 0.56f, 0.66f));
            sky.SetColor("_GroundColor", new Color(0.26f, 0.32f, 0.37f));
            RenderSettings.skybox = sky;
            camera.clearFlags = CameraClearFlags.Skybox;
            EditorUtility.SetDirty(sky);

            RainLabSceneBuilder.SharedMesh("Forest Beyond the Rain", "SpringGrove", "GroveFoliage", null, false)
                .transform.SetPositionAndRotation(new Vector3(-4.8f, -0.4f, 19.5f), Quaternion.Euler(0, -21f, 0));
            GameObject.Find("Forest Beyond the Rain").transform.localScale = Vector3.one * 1.65f;

            var fixtures = new GameObject("Courtyard Lanterns").transform;
            Lantern(new Vector3(2.10f, 2.1f, -7.22f), 1.36f, fixtures);
            Lantern(new Vector3(-5.42f, 2.11f, -7.12f), 1.02f, fixtures);
            Lantern(new Vector3(-6.62f, 0.84f, -0.55f), 1.18f, fixtures);
            AddPostProcessing();

            var streak = AssetDatabase.LoadAssetAtPath<Material>(RainLabSceneBuilder.Root + "/Materials/RainStreak.mat");
            streak.SetFloat("_Opacity", 0.48f);
            EditorUtility.SetDirty(streak);
        }

        private static MeshRenderer CreateAtmosphereMesh()
        {
            string path = RainLabSceneBuilder.Root + "/Meshes/AtmosphereTriangle.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh
                {
                    name = "Atmosphere Triangle",
                    vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                    triangles = new[] { 0, 1, 2 },
                    bounds = new Bounds(Vector3.zero, Vector3.one * 310f)
                };
                AssetDatabase.CreateAsset(mesh, path);
            }

            var overlay = new GameObject("Depth Rain Mist", typeof(MeshFilter), typeof(MeshRenderer));
            overlay.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = overlay.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = RainLabSceneBuilder.MaterialAsset("Rain Mist", "RainLab/Depth Atmosphere", Color.white);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private static void Lantern(Vector3 ground, float height, Transform parent)
        {
            var frame = RainLabSceneBuilder.MaterialAsset("Lantern Metal", "Universal Render Pipeline/Lit",
                new Color(0.16f, 0.20f, 0.23f));
            var core = RainLabSceneBuilder.MaterialAsset("Lantern Glass", "RainLab/Lantern Glow", Color.white);
            FixtureBox("Foot", ground + Vector3.up * 0.08f, new Vector3(0.37f, 0.16f, 0.37f), frame, parent);
            FixtureBox("Stem", ground + Vector3.up * (height * 0.43f), new Vector3(0.11f, height * 0.75f, 0.11f), frame, parent);
            Vector3 glass = ground + Vector3.up * height;
            FixtureBox("Warm Glass", glass, new Vector3(0.23f, 0.35f, 0.23f), core, parent);
            FixtureBox("Roof", glass + Vector3.up * 0.20f, new Vector3(0.39f, 0.09f, 0.39f), frame, parent);
            FixtureBox("Tray", glass - Vector3.up * 0.22f, new Vector3(0.34f, 0.10f, 0.34f), frame, parent);
            for (int z = -1; z <= 1; z += 2)
            for (int x = -1; x <= 1; x += 2)
                FixtureBox("Mullion", glass + new Vector3(x * 0.129f, 0, z * 0.129f),
                    new Vector3(0.03f, 0.41f, 0.03f), frame, parent);
        }

        private static void FixtureBox(string name, Vector3 p, Vector3 scale, Material mat, Transform parent)
        {
            var box = RainLabSceneBuilder.Box(name, p, scale, mat, parent);
            UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
        }

        private static void AddPostProcessing()
        {
            string path = Lighting + "/RainCourtyardGrade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(1.08f);
                bloom.intensity.Override(0.34f);
                bloom.scatter.Override(0.58f);
                AssetDatabase.AddObjectToAsset(bloom, profile);
                var grade = profile.Add<ColorAdjustments>();
                grade.contrast.Override(8f);
                grade.saturation.Override(-16f);
                grade.postExposure.Override(-0.06f);
                grade.colorFilter.Override(new Color(0.90f, 0.96f, 1f));
                AssetDatabase.AddObjectToAsset(grade, profile);
                EditorUtility.SetDirty(profile);
            }
            var volume = new GameObject("Rain Courtyard Grade").AddComponent<Volume>();
            volume.priority = 4;
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        [MenuItem("Tools/Rain Lab/Bake Courtyard Reflection")]
        internal static void BakeReflection()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                SceneManager.GetActiveScene().path != RainLabSceneBuilder.ScenePath)
            {
                Debug.LogWarning("Open RainCourtyard in Edit Mode before baking its environment.");
                return;
            }
            Directory.CreateDirectory(Lighting);
            AssetDatabase.Refresh();
            const string name = "CourtyardEnvironment.exr";
            string path = Lighting + "/" + name;
            var capture = new GameObject("Rain Reflection Capture");
            MeshRenderer water = GameObject.Find("Borrowed Water Surface").GetComponent<MeshRenderer>();
            bool original = water.enabled;
            try
            {
                // 从水坑中心附近取静态环境，池塘仍保留自己的现成 WaterLab 反射源。
                water.enabled = false;
                capture.transform.position = new Vector3(3.87f, 2.27f, -9.03f);
                var probe = capture.AddComponent<ReflectionProbe>();
                probe.hdr = true;
                probe.resolution = 128;
                probe.nearClipPlane = 0.16f;
                probe.farClipPlane = 80f;
                if (!Lightmapping.BakeReflectionProbe(probe, path))
                    throw new IOException("Rain Courtyard reflection cannot be baked.");
            }
            finally
            {
                water.enabled = original;
                UnityEngine.Object.DestroyImmediate(capture);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var environment = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (!environment) throw new InvalidOperationException("Rain environment import did not produce a Cubemap.");
            foreach (string mat in new[] { "Courtyard", "Walkway", "Basalt", "GladeLeaves" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<Material>(RainLabSceneBuilder.Root + "/Materials/" + mat + ".mat");
                asset.SetTexture("_RainEnvironment", environment);
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[RainLab] Courtyard HDR reflection baked.");
        }
    }
}
