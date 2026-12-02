using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Study.WaterLab.Editor
{
    public static class WaterLabSceneBuilder
    {
        internal const string Root = "Assets/_Project/Learning/WaterLab";
        internal const string ScenePath = Root + "/Scenes/SpringPool.unity";

        [MenuItem("Tools/Water Lab/Open Spring Pool")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                EditorSceneManager.OpenScene(ScenePath);
            else
                Create();
        }

        // 也可通过 Unity -executeMethod 调用。场景已存在时只打开，避免覆盖学习者的修改。
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Meshes");
            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var basin = NewMaterial("Basin", "WaterLab/Basin Surface");
            var ground = NewMaterial("Pool Floor", "WaterLab/Basin Surface");
            ground.SetFloat("_Grain", 0.08f);
            var plants = NewMaterial("Bankside Plants", "WaterLab/Basin Surface");
            plants.SetFloat("_Grain", 0.12f);
            plants.SetFloat("_CausticStrength", 0f);
            var water = NewMaterial("Spring Water", "WaterLab/Stylized Water");

            var environment = new GameObject("Spring Pool Environment").transform;
            AddMesh("Basin and Banks", WaterLabGeometry.Basin(), ground, environment);
            AddMesh("Shore and Shallow Stones", WaterLabGeometry.Stones(), basin, environment);
            AddMesh("Bank Grasses and Flowers", WaterLabGeometry.Plants(), plants, environment);
            GameObject surface = AddMesh("Spring Water", WaterLabGeometry.WaterGrid(), water, null);
            surface.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var sky = NewMaterial("Spring Sky", "Skybox/Procedural");
            sky.SetColor("_SkyTint", new Color(0.55f, 0.73f, 0.84f));
            sky.SetColor("_GroundColor", new Color(0.43f, 0.51f, 0.56f));
            sky.SetFloat("_AtmosphereThickness", 0.88f);
            sky.SetFloat("_Exposure", 1.12f);
            sky.SetFloat("_SunSize", 0.036f);
            RenderSettings.skybox = sky;
            RenderSettings.fog = false;

            var sun = new GameObject("Late Morning Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.81f);
            sun.intensity = 1.16f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.71f, -0.62f, -0.33f));
            RenderSettings.sun = sun;

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(10.6f, 11.9f, -15.9f);
            camera.transform.LookAt(new Vector3(0f, -0.18f, 0.55f));
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 100f;
            camera.allowHDR = true;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.requiresDepthTexture = true;
            cameraData.requiresColorTexture = true;
            water.EnableKeyword("_WATER_OPTICS");
            ConfigureInteraction(surface, camera);
            ConfigureDropDemo(surface.GetComponent<WaterLabSurface>());
            ConfigurePresentation(camera);

            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("未能保存 WaterLab 场景。");
            BakeReflectionForScene();
            Debug.Log("[WaterLab] SpringPool scene created.");
        }

        internal static void ConfigureInteraction(GameObject surface, Camera camera)
        {
            var floor = GameObject.Find("Basin and Banks");
            var stones = GameObject.Find("Shore and Shallow Stones");
            var floorCollider = floor.GetComponent<MeshCollider>();
            if (!floorCollider) floorCollider = floor.AddComponent<MeshCollider>();
            floorCollider.sharedMesh = floor.GetComponent<MeshFilter>().sharedMesh;
            var rockCollider = stones.GetComponent<MeshCollider>();
            if (!rockCollider) rockCollider = stones.AddComponent<MeshCollider>();
            rockCollider.sharedMesh = stones.GetComponent<MeshFilter>().sharedMesh;
            var component = surface.GetComponent<WaterLabSurface>();
            if (!component) component = surface.AddComponent<WaterLabSurface>();
            component.ConfigureScene(camera, floorCollider, rockCollider);
        }

        internal static void ConfigureDropDemo(WaterLabSurface water)
        {
            if (GameObject.Find("Water Drop Demo")) return;
            var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            stone.name = "Water Drop Demo";
            stone.transform.position = new Vector3(2.4f, 2.3f, -0.35f);
            stone.transform.localScale = Vector3.one * 0.45f;
            var renderer = stone.GetComponent<MeshRenderer>();
            var stoneMaterial = NewMaterial("Drop Stone", "Universal Render Pipeline/Lit");
            stoneMaterial.SetColor("_BaseColor", new Color(0.92f, 0.65f, 0.37f));
            stoneMaterial.SetFloat("_Smoothness", 0.47f);
            renderer.sharedMaterial = stoneMaterial;
            // 演示石默认隐藏，保留原场景构图。按 Space 后才从上方落入水池。
            renderer.enabled = false;

            var body = stone.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ |
                RigidbodyConstraints.FreezeRotation;
            body.linearDamping = 0.14f;
            stone.AddComponent<WaterContactEmitter>().ConfigureScene(water, body);
            stone.AddComponent<WaterDropDemo>().ConfigureScene(water);
        }

        internal static void ConfigurePresentation(Camera camera)
        {
            camera.transform.position = new Vector3(10.8f, 12.4f, -16.7f);
            camera.transform.LookAt(new Vector3(0.55f, -0.12f, 0.42f));
            camera.fieldOfView = 41f;
            var settings = camera.GetUniversalAdditionalCameraData();
            settings.renderPostProcessing = true;
            settings.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            settings.antialiasingQuality = AntialiasingQuality.High;

            if (!GameObject.Find("Spring Grove"))
            {
                var leaves = NewMaterial("Grove Foliage", "WaterLab/Basin Surface");
                leaves.SetFloat("_Grain", 0.06f);
                leaves.SetFloat("_CausticStrength", 0f);
                AddMesh("Spring Grove", WaterLabGeometry.Grove(), leaves, GameObject.Find("Spring Pool Environment").transform);
            }

            if (GameObject.Find("Spring Pool Post Processing")) return;
            Directory.CreateDirectory(Root + "/Lighting");
            AssetDatabase.Refresh();
            string path = Root + "/Lighting/SpringFinishing.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(0.98f);
                bloom.intensity.Override(0.24f);
                bloom.scatter.Override(0.58f);
                AssetDatabase.AddObjectToAsset(bloom, profile);
                var grade = profile.Add<ColorAdjustments>();
                grade.contrast.Override(5f);
                grade.saturation.Override(3f);
                AssetDatabase.AddObjectToAsset(grade, profile);
                EditorUtility.SetDirty(profile);
            }

            var volume = new GameObject("Spring Pool Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1;
            volume.sharedProfile = profile;
        }

        [MenuItem("Tools/Water Lab/Bake Spring Reflection")]
        public static void BakeReflectionForScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != ScenePath)
            {
                Debug.LogWarning("请先在编辑模式中打开 SpringPool。");
                return;
            }

            Renderer water = GameObject.Find("Spring Water").GetComponent<Renderer>();
            Directory.CreateDirectory(Root + "/Lighting");
            string path = Root + "/Lighting/SpringEnvironment.exr";
            AssetDatabase.Refresh();
            var capture = new GameObject("Temporary WaterLab Capture");
            bool wasEnabled = water.enabled;
            try
            {
                // 从水线附近记录静态岸石与天空。烘焙时隐藏水，避免递归反射。
                capture.transform.position = new Vector3(0.45f, 0.50f, 0.15f);
                var probe = capture.AddComponent<ReflectionProbe>();
                probe.resolution = 128;
                probe.nearClipPlane = 0.20f;
                probe.farClipPlane = 80f;
                probe.hdr = true;
                water.enabled = false;
                if (!Lightmapping.BakeReflectionProbe(probe, path))
                    throw new IOException("WaterLab 环境图烘焙失败。请确认编辑器运行于支持的图形设备。");
            }
            finally
            {
                water.enabled = wasEnabled;
                Object.DestroyImmediate(capture);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (!cubemap) throw new IOException("WaterLab 环境图未导入为 Cubemap。");
            water.sharedMaterial.SetTexture("_PoolReflection", cubemap);
            EditorUtility.SetDirty(water.sharedMaterial);
            AssetDatabase.SaveAssets();
            Debug.Log($"[WaterLab] Baked {cubemap.width}px HDR environment ({cubemap.mipmapCount} mips).");
        }

        private static Material NewMaterial(string name, string shaderName)
        {
            string path = Root + "/Materials/" + name.Replace(" ", "") + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            Shader shader = Shader.Find(shaderName);
            if (!shader) throw new System.InvalidOperationException("找不到 Shader " + shaderName);
            var material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject AddMesh(string name, Mesh mesh, Material material, Transform parent)
        {
            string path = Root + "/Meshes/" + mesh.name.Replace(" ", "") + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, path);
            }

            var entity = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            entity.transform.SetParent(parent, false);
            entity.GetComponent<MeshFilter>().sharedMesh = mesh;
            entity.GetComponent<MeshRenderer>().sharedMaterial = material;
            return entity;
        }
    }
}
