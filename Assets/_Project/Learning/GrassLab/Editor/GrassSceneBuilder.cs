using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Study.GrassLab.Editor
{
    public static class GrassSceneBuilder
    {
        internal const string Root = "Assets/_Project/Learning/GrassLab";
        internal const string Water = "Assets/_Project/Learning/WaterLab";
        internal const string ScenePath = Root + "/Scenes/WindwardMeadow.unity";

        [MenuItem("Tools/Grass Lab/Open Windward Meadow")]
        public static void Open()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Create();
        }

        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }
            foreach (string folder in new[] { "Scenes", "Materials", "Meshes", "Lighting" })
                Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera camera = new GameObject("Meadow Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.10f;
            camera.farClipPlane = 135f;
            camera.fieldOfView = 50f;
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.64f, 0.77f, 0.84f);
            NearCamera(camera);
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.requiresDepthTexture = true;
            cameraData.requiresColorTexture = true;

            var sun = new GameObject("Meadow Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.74f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.79f;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.53f, -0.72f, -0.40f));
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.53f, 0.64f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.46f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.21f, 0.29f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.63f, 0.75f, 0.80f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 28;
            RenderSettings.fogEndDistance = 90;

            var area = new GameObject("Meadow Environment").transform;
            Mesh ground = GrassGeometry.Ground(Load<Mesh>(Water + "/Meshes/Basin.asset"));
            Material groundMaterial = MaterialAsset("Meadow Ground", "WaterLab/Basin Surface");
            groundMaterial.SetFloat("_Grain", 0.10f);
            var terrain = AddMesh("Meadow Terrain", ground, groundMaterial, area, true);
            var stones = Borrow("Existing Shore Stones", "ShoreandShallowStones", "Basin", area, true);
            Borrow("Existing Pool Surface", "WaterGrid", "SpringWater", area, false)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Borrow("Tree Silhouettes", "SpringGrove", "GroveFoliage", area, false);

            var root = new GameObject("Grass Lab");
            var controller = root.AddComponent<GrassController>();
            var generator = root.AddComponent<GrassGenerator>();
            generator.Configure(ground, stones.GetComponent<MeshCollider>(), 225, 193);
            var selection = Load<ComputeShader>(Root + "/ComputeShaders/GrassSelection.compute");
            var grass = MaterialAsset("Ridged Grass", "GrassLab/Ridged Blades");
            grass.enableInstancing = true;
            EditorUtility.SetDirty(grass);
            root.AddComponent<GrassIndirectRenderer>().Configure(controller, generator, camera, selection, grass,
                GrassGeometry.Cluster("Ridged Grass Near", 6, 5));
            ConfigureWind();
            ConfigureActors();
            GrassDecorations.Configure();
            ConfigureLOD();
            GrassEnvironmentSetup.Configure();
            ConfigureControls();
            Save(scene);
        }

        internal static void ConfigureWind()
        {
            var render = UnityEngine.Object.FindAnyObjectByType<GrassIndirectRenderer>();
            var wind = render.GetComponent<GrassWindController>();
            if (!wind) wind = render.gameObject.AddComponent<GrassWindController>();
            render.SetWindSource(wind);
        }

        internal static void ConfigureActors()
        {
            var field = UnityEngine.Object.FindAnyObjectByType<GrassGenerator>();
            if (field.GetComponent<GrassTestActors>()) return;
            var contact = field.gameObject.AddComponent<GrassInteraction>();
            contact.Configure(field, Load<ComputeShader>(Root + "/ComputeShaders/GrassContact.compute"));
            field.GetComponent<GrassIndirectRenderer>().SetInteraction(contact);

            var walker = new GameObject("Meadow Walker").transform;
            field.TrySample(2.5f, -13.35f, out float groundY, out _);
            walker.position = new Vector3(2.5f, groundY, -13.35f);
            var cloak = ActorMaterial("Walker Cloak", new Color(0.18f, 0.47f, 0.63f));
            var face = ActorMaterial("Walker Face", new Color(0.91f, 0.72f, 0.56f));
            var hat = ActorMaterial("Walker Hat", new Color(0.85f, 0.64f, 0.31f));
            var boots = ActorMaterial("Walker Boots", new Color(0.24f, 0.23f, 0.29f));
            ActorPart("Coat", PrimitiveType.Capsule, new Vector3(0, 0.81f, 0), new Vector3(0.52f, 0.58f, 0.44f), cloak, walker);
            ActorPart("Head", PrimitiveType.Sphere, new Vector3(0, 1.48f, 0), Vector3.one * 0.38f, face, walker);
            ActorPart("Hat Brim", PrimitiveType.Cylinder, new Vector3(0, 1.61f, 0), new Vector3(0.63f, 0.030f, 0.59f), hat, walker);
            ActorPart("Hat Crown", PrimitiveType.Cylinder, new Vector3(0, 1.67f, 0), new Vector3(0.39f, 0.068f, 0.36f), hat, walker);
            ActorPart("Left Boot", PrimitiveType.Capsule, new Vector3(-0.13f, 0.23f, 0.018f), new Vector3(0.19f, 0.21f, 0.23f), boots, walker);
            ActorPart("Right Boot", PrimitiveType.Capsule, new Vector3(0.13f, 0.23f, 0.018f), new Vector3(0.19f, 0.21f, 0.23f), boots, walker);
            walker.gameObject.AddComponent<GrassInteractor>().Configure(contact, field, null, 0.87f, 0.93f);

            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Interactive Rolling Sphere";
            field.TrySample(5.8f, -16f, out float floor, out _);
            ball.transform.position = new Vector3(5.8f, floor + 0.44f, -16f);
            ball.transform.localScale = Vector3.one * 0.86f;
            ball.GetComponent<Renderer>().sharedMaterial = ActorMaterial("Copper Test Sphere", new Color(0.88f, 0.37f, 0.17f));
            var body = ball.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.linearDamping = 0.45f;
            body.angularDamping = 0.21f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            ball.AddComponent<GrassInteractor>().Configure(contact, field, body, 0.69f, 0.92f);
            field.gameObject.AddComponent<GrassTestActors>().Configure(field, walker, body, Camera.main);
        }

        private static Material ActorMaterial(string name, Color color)
        {
            var material = MaterialAsset(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.29f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ActorPart(string name, PrimitiveType primitive, Vector3 at, Vector3 scale,
            Material material, Transform parent)
        {
            var piece = GameObject.CreatePrimitive(primitive);
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = at;
            piece.transform.localScale = scale;
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(piece.GetComponent<Collider>());
        }

        internal static void ConfigureLOD()
        {
            var render = UnityEngine.Object.FindAnyObjectByType<GrassIndirectRenderer>();
            var lod = render.GetComponent<GrassLODController>();
            if (!lod) lod = render.gameObject.AddComponent<GrassLODController>();
            render.SetLOD(lod, GrassGeometry.Cluster("Ridged Grass Middle", 4, 3),
                GrassGeometry.Cluster("Ridged Grass Far", 2, 2));
        }

        internal static void ConfigureControls()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<GrassController>();
            if (controller.GetComponent<GrassLabPanel>()) return;
            controller.gameObject.AddComponent<GrassLabPanel>().Configure(controller,
                controller.GetComponent<GrassWindController>(), controller.GetComponent<GrassInteraction>(),
                controller.GetComponent<GrassLODController>(), Camera.main.GetComponent<GrassCameraRig>(),
                controller.GetComponent<GrassEnvironmentAdapter>());
            controller.gameObject.AddComponent<GrassBenchmark>();
        }

        internal static void NearCamera(Camera camera)
        {
            camera.transform.position = new Vector3(9.85f, 5.14f, -17.9f);
            camera.transform.LookAt(new Vector3(-0.34f, 0.94f, -1.30f));
        }

        internal static void WideCamera(Camera camera)
        {
            camera.transform.position = new Vector3(14.0f, 15.0f, -22.5f);
            camera.transform.LookAt(new Vector3(-2.35f, 0.35f, -0.8f));
        }

        internal static void Save(Scene scene)
        {
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("WindwardMeadow could not be saved.");
        }

        internal static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset ? asset : throw new InvalidOperationException("GrassLab: missing " + path);
        }

        internal static Material MaterialAsset(string name, string shaderName)
        {
            string path = Root + "/Materials/" + name.Replace(" ", "") + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            Shader shader = Shader.Find(shaderName);
            if (!shader) throw new InvalidOperationException("Missing Shader " + shaderName);
            var material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        internal static GameObject Borrow(string label, string mesh, string material, Transform parent, bool collision) =>
            AddMesh(label, Load<Mesh>(Water + "/Meshes/" + mesh + ".asset"),
                Load<Material>(Water + "/Materials/" + material + ".mat"), parent, collision);

        internal static GameObject AddMesh(string label, Mesh mesh, Material material, Transform parent, bool collision)
        {
            var o = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(parent, false);
            o.GetComponent<MeshFilter>().sharedMesh = mesh;
            o.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (collision) o.AddComponent<MeshCollider>().sharedMesh = mesh;
            return o;
        }
    }
}
