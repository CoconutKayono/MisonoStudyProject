using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Study.RainLab.Editor
{
    public static class RainLabSceneBuilder
    {
        internal const string Root = "Assets/_Project/Learning/RainLab";
        internal const string Water = "Assets/_Project/Learning/WaterLab";
        internal const string ScenePath = Root + "/Scenes/RainCourtyard.unity";

        [MenuItem("Tools/Rain Lab/Open Rain Courtyard")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Create();
        }

        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Populate();
            Save(scene);
            RainLabFinishing.BakeReflection();
        }

        internal static void Save(Scene scene)
        {
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("RainCourtyard scene could not be saved.");
        }

        private static void Populate()
        {
            var camera = new GameObject("Rain Camera").AddComponent<Camera>();
            camera.gameObject.tag = "MainCamera";
            camera.transform.SetPositionAndRotation(new Vector3(10.5f, 7.8f, -17.3f), Quaternion.identity);
            camera.transform.LookAt(new Vector3(0.8f, 0.12f, -1.8f));
            camera.fieldOfView = 43f;
            camera.nearClipPlane = 0.18f;
            camera.farClipPlane = 110f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.25f, 0.32f, 0.38f);
            camera.allowHDR = true;
            var data = camera.GetUniversalAdditionalCameraData();
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;

            var sun = new GameObject("Overcast Key").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.56f, -0.72f, 0.39f));
            sun.color = new Color(0.76f, 0.86f, 1f);
            sun.intensity = 0.88f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.59f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.39f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.19f, 0.23f, 0.26f);
            // 场景引用既有几何、池底和水材质。只实例化必要的对象，未打开或保存 SpringPool 场景。
            var pool = new GameObject("WaterLab Shared Assets").transform;
            SharedMesh("Borrowed Basin", "Basin", "PoolFloor", pool, true);
            SharedMesh("Borrowed Shore Stones", "ShoreandShallowStones", "Basin", pool, true);
            GameObject water = SharedMesh("Borrowed Water Surface", "WaterGrid", "SpringWater", pool, false);
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            SharedMesh("Distant Grove", "SpringGrove", "GroveFoliage", null, false);
            SharedMesh("Bank Grasses", "BankGrassesandFlowers", "BanksidePlants", null, false);

            Transform yard = new GameObject("Rain Material Courtyard").transform;
            var ground = MaterialAsset("Courtyard", "Universal Render Pipeline/Lit", new Color(0.41f, 0.45f, 0.47f));
            var wood = MaterialAsset("Walkway", "Universal Render Pipeline/Lit", new Color(0.45f, 0.30f, 0.19f));
            var stone = MaterialAsset("Basalt", "Universal Render Pipeline/Lit", new Color(0.31f, 0.37f, 0.43f));
            var leaf = MaterialAsset("Glade Leaves", "Universal Render Pipeline/Lit", new Color(0.28f, 0.52f, 0.36f));
            Box("Flood Court", new Vector3(3.8f, 1.84f, -9.25f), new Vector3(6.65f, 0.54f, 4.45f), ground, yard);
            var deck = new GameObject("Cedar Walkway").transform;
            deck.SetParent(yard, false);
            deck.position = new Vector3(-2.65f, 2.05f, -9.05f);
            var deckCollider = deck.gameObject.AddComponent<BoxCollider>();
            deckCollider.size = new Vector3(6.35f, 0.16f, 4.28f);
            for (int i = 0; i < 16; i++)
            {
                var plank = Box("Wet Cedar Plank", deck.position + new Vector3(0f, 0f, (i - 7.5f) * 0.27f),
                    new Vector3(6.35f, 0.16f, 0.256f), wood, deck);
                UnityEngine.Object.DestroyImmediate(plank.GetComponent<Collider>());
            }

            MakeStone("Basalt Sample", new Vector3(6.1f, 2.18f, -9.02f), new Vector3(1.76f, 1.07f, 1.36f), stone, yard);
            MakeStone("Stone Chip", new Vector3(5.68f, 2.20f, -10.02f), new Vector3(0.95f, 0.54f, 0.85f), stone, yard);
            MakeStone("Walkway Anchor", new Vector3(-5.22f, 2.12f, -8.2f), new Vector3(1.46f, 0.68f, 1.12f), stone, yard);
            MakeFerns(leaf, yard);

            var lab = new GameObject("Rain Lab");
            var controller = lab.AddComponent<RainController>();
            controller.ApplyPreset(RainPreset.Heavy);
            var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(Root + "/ComputeShaders/RainDistribution.compute");
            var rain = MaterialAsset("Rain Streak", "RainLab/Rain Streak", Color.white);
            rain.SetFloat("_Opacity", 0.64f);
            lab.AddComponent<RainEmitter>().Configure(controller, camera, compute, rain);
            ConfigureCollisions();
            ConfigurePoolLink();
            ConfigureWetSurfaces();
            ConfigurePuddle();
            RainLabFinishing.Configure();
        }

        internal static void ConfigureCollisions()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<RainController>();
            if (controller.GetComponent<RainCollisionManager>()) return;
            foreach (Collider collider in GameObject.Find("Rain Material Courtyard").GetComponentsInChildren<Collider>())
            {
                string name = collider.name;
                var kind = name == "Cedar Walkway" ? RainSurfaceKind.Wood : name == "Broad Leaf" ? RainSurfaceKind.Foliage :
                    name == "Flood Court" ? RainSurfaceKind.Ground : RainSurfaceKind.Stone;
                collider.gameObject.AddComponent<RainSurface>().kind = kind;
            }
            GameObject.Find("Borrowed Shore Stones").AddComponent<RainSurface>().kind = RainSurfaceKind.Stone;

            var splash = new GameObject("Surface Splash Pool").AddComponent<ParticleSystem>();
            splash.transform.SetParent(controller.transform, false);
            var main = splash.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 1400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.68f;
            var emission = splash.emission;
            emission.enabled = false;
            var shape = splash.shape;
            shape.enabled = false;
            var size = splash.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var renderer = splash.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = MaterialAsset("Splash Droplets", "RainLab/Splash Droplets", Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            controller.gameObject.AddComponent<RainCollisionManager>().Configure(controller,
                controller.GetComponent<RainEmitter>(), splash.gameObject.AddComponent<RainSplashEmitter>());
        }

        internal static void ConfigurePoolLink()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<RainController>();
            if (controller.GetComponent<RainToWaterAdapter>()) return;
            var surface = GameObject.Find("Borrowed Water Surface").AddComponent<Study.WaterLab.WaterLabSurface>();
            surface.ConfigureScene(Camera.main, GameObject.Find("Borrowed Basin").GetComponent<MeshCollider>(),
                GameObject.Find("Borrowed Shore Stones").GetComponent<MeshCollider>());
            // 只调整 RainCourtyard 组件实例，原 SpringPool 的单击交互保持原样。
            var component = new SerializedObject(surface);
            component.FindProperty("clickEnabled").boolValue = false;
            component.ApplyModifiedPropertiesWithoutUndo();
            var adapter = controller.gameObject.AddComponent<RainToWaterAdapter>();
            adapter.Configure(controller, surface, Camera.main);
            controller.GetComponent<RainCollisionManager>().SetWaterAdapter(adapter);
        }

        internal static void ConfigureWetSurfaces()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<RainController>();
            if (controller.GetComponent<WetSurfaceController>()) return;
            controller.gameObject.AddComponent<WetSurfaceController>().Configure(controller);
            WetMaterial("Courtyard", new Color(0.55f, 0.52f, 0.45f), 0, 1.0f, 0.50f, 0.93f, 0.34f);
            WetMaterial("Basalt", new Color(0.38f, 0.43f, 0.51f), 1, 1.03f, 0.47f, 0.80f, 0.24f);
            WetMaterial("Walkway", new Color(0.52f, 0.35f, 0.24f), 2, 0.89f, 0.52f, 0.76f, 0.29f);
            WetMaterial("Glade Leaves", new Color(0.34f, 0.57f, 0.38f), 3, 1.28f, 0.70f, 0.53f, 0.19f);
        }

        internal static void ConfigurePuddle()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<RainController>();
            var puddles = controller.GetComponent<PuddleController>();
            if (!puddles) puddles = controller.gameObject.AddComponent<PuddleController>();
            var court = GameObject.Find("Flood Court");
            var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(Root + "/ComputeShaders/PuddleHeight.compute");
            puddles.Configure(controller, controller.GetComponent<WetSurfaceController>(),
                court.GetComponent<BoxCollider>(), RainLabGeometry.PuddleMask(), compute);
            controller.GetComponent<RainCollisionManager>().SetPuddle(puddles);
            Material material = court.GetComponent<Renderer>().sharedMaterial;
            material.SetFloat("_PuddleReceiver", 1f);
            EditorUtility.SetDirty(material);
        }

        private static void WetMaterial(string name, Color color, float look, float gain, float dark,
            float dryRoughness, float wetRoughness)
        {
            Material material = MaterialAsset(name, "RainLab/Wet Surface", color);
            // M4 使用已有静态环境作为光学测试，M6 将为雨天庭院生成自己的环境捕捉。
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(Water + "/Lighting/SpringEnvironment.exr");
            material.SetTexture("_RainEnvironment", cube);
            material.SetFloat("_Look", look);
            material.SetFloat("_WetResponse", gain);
            material.SetFloat("_WetDarken", dark);
            material.SetFloat("_DryRoughness", dryRoughness);
            material.SetFloat("_WetRoughness", wetRoughness);
            EditorUtility.SetDirty(material);
        }

        internal static Material MaterialAsset(string name, string shaderName, Color color)
        {
            string path = Root + "/Materials/" + name.Replace(" ", "") + ".mat";
            Shader shader = Shader.Find(shaderName);
            if (!shader) throw new InvalidOperationException("Missing Shader " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader) material.shader = shader;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static GameObject SharedMesh(string name, string meshName, string materialName, Transform parent, bool collision)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Water + "/Meshes/" + meshName + ".asset");
            var material = AssetDatabase.LoadAssetAtPath<Material>(Water + "/Materials/" + materialName + ".mat");
            if (!mesh || !material) throw new InvalidOperationException("Missing WaterLab source asset " + meshName);
            var entity = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            entity.transform.SetParent(parent, false);
            entity.GetComponent<MeshFilter>().sharedMesh = mesh;
            entity.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (collision) entity.AddComponent<MeshCollider>().sharedMesh = mesh;
            return entity;
        }

        internal static GameObject Box(string name, Vector3 position, Vector3 scale, Material material, Transform parent)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static void MakeStone(string name, Vector3 position, Vector3 scale, Material material, Transform parent)
        {
            // 用同一不规则低面数岩石网格产生几块尺度不同的样本，供落点材质对照。
            var entity = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            entity.transform.SetParent(parent, false);
            entity.transform.position = position - Vector3.up * 0.19f;
            entity.transform.localScale = scale;
            entity.transform.rotation = Quaternion.Euler(0f, position.x * 18f, 0f);
            var mesh = RainLabGeometry.Rock();
            entity.GetComponent<MeshFilter>().sharedMesh = mesh;
            entity.GetComponent<MeshCollider>().sharedMesh = mesh;
            entity.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void MakeFerns(Material material, Transform parent)
        {
            var mesh = RainLabGeometry.Leaf();
            for (int plant = 0; plant < 3; plant++)
            for (int blade = 0; blade < 9; blade++)
            {
                float yaw = (blade * 137.5f + plant * 23f) * Mathf.Deg2Rad;
                Vector3 root = new Vector3(-4.5f + plant * 0.69f, 2.11f, -7.36f + (plant % 2) * 0.27f);
                var leaf = new GameObject("Broad Leaf", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                leaf.transform.SetParent(parent, false);
                leaf.transform.position = root;
                leaf.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)));
                leaf.transform.localScale = Vector3.one * (0.74f + 0.073f * (blade % 4));
                leaf.GetComponent<MeshFilter>().sharedMesh = mesh;
                leaf.GetComponent<MeshCollider>().sharedMesh = mesh;
                leaf.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }
    }
}
