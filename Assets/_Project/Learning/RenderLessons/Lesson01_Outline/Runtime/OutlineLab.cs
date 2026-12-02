using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RenderingLab.Outline
{
    [DisallowMultipleComponent]
    public sealed partial class OutlineLab : MonoBehaviour
    {
        public enum Stage { Comparison2D, Comparison3D, Benchmark }

        [Tooltip("在 Play 中生成独立实验对象。停止后 Unity 会回收场景。")]
        public Stage stage;
        [HideInInspector] public UniversalRenderPipelineAsset lessonPipeline;
        // 顺序对应对照表的六行。每行直接绑定自己的 Shader 资源。
        [HideInInspector] public Shader[] alphaShaders;
        [HideInInspector] public Shader hullShader, occludedHullShader, stencilShader, litShader;
        [HideInInspector] public Shader depthEdgeShader, normalEdgeShader, depthNormalEdgeShader;
        [HideInInspector] public Texture2D[] sourceTextures, distanceTextures, bakedTextures;

        internal static readonly string[] AlphaNames = { "Baseline", "4 directions", "8 directions", "3 radii × 8", "SDF", "Baked" };
        internal static readonly string[] ShapeNames = { "Circle", "Rectangle", "Point", "Diagonal", "Hole", "55% alpha", "Transparent" };
        static readonly string[] spatialNames = { "Baseline", "Inverted Hull", "Depth", "Normals", "Depth + Normals" };
        static readonly Color backdrop = new(.21f, .25f, .31f);
        const float tile = 1.34f;

        readonly List<Object> owned = new();
        readonly List<AlphaItem> alphaItems = new();
        readonly List<Room> rooms = new();
        Camera alphaCamera;
        Volume bloomVolume;
        RenderPipelineAsset previousPipeline;
        bool pipelineApplied;
        Material body, wall, stencil;
        Material depthEdge, normalEdge, depthNormalEdge;
        Mesh smoothCube;
        float alphaWidth = 5, hullWidth = .075f, screenWidth = 2, distance = 7.5f, yaw = 24;
        float depthThreshold = .035f, normalThreshold = .18f;
        int colorIndex, placement;
        bool pulse, gradient, hdrAccent, bloom, trim, occlusion = true, showWall = true;
        Color customColor = new(.1f, .85f, .9f);
        static readonly string[] colorNames = { "Black", "White", "Custom" };
        static readonly string[] placementNames = { "Outer", "Inner", "Both" };

        Color Ink => colorIndex == 0 ? Color.black : colorIndex == 1 ? Color.white : customColor;

        sealed class AlphaItem
        {
            public Transform Transform;
            public Material Material;
        }

        sealed class Room
        {
            public Transform Root;
            public Camera Camera;
            public OutlineCamera Settings;
            public RenderTexture Image;
            public Material Hull, OccludedHull;
            public GameObject Wall;
            public readonly List<Transform> Objects = new();
            public readonly List<GameObject> Shells = new();
            public readonly List<GameObject> HiddenShells = new();
            public readonly List<GameObject> Masks = new();
            public readonly List<Renderer> Bodies = new();
        }

        void Awake()
        {
            if (lessonPipeline == null || alphaShaders?.Length != AlphaNames.Length ||
                System.Array.Exists(alphaShaders, shader => shader == null) ||
                hullShader == null || occludedHullShader == null || stencilShader == null || litShader == null ||
                depthEdgeShader == null || normalEdgeShader == null || depthNormalEdgeShader == null)
            {
                Debug.LogError("Outline lesson references missing. Run the lesson rebuild command.", this);
                enabled = false;
                return;
            }
            // Quality 的管线覆盖优先于 Graphics 默认值。只在此 Play 会话借用专用管线。
            // OnDestroy 恢复进入前的覆盖值，不写入项目设置资源。
            previousPipeline = QualitySettings.renderPipeline;
            QualitySettings.renderPipeline = lessonPipeline;
            pipelineApplied = true;

            if (stage == Stage.Comparison2D) BuildAlphaComparison();
            if (stage == Stage.Comparison3D)
            {
                PrepareSpatialMaterials();
                for (int i = 0; i < spatialNames.Length; i++)
                {
                    Room room = BuildRoom(i, 480, 270, 4, true);
                    SetRoomMode(room, i == 1, i switch
                    {
                        2 => OutlineScreenFeature.EdgeMode.Depth,
                        3 => OutlineScreenFeature.EdgeMode.Normal,
                        4 => OutlineScreenFeature.EdgeMode.Combined,
                        _ => OutlineScreenFeature.EdgeMode.Off
                    }, occlusion);
                }
                UpdateRooms();
            }
            if (stage == Stage.Benchmark)
            {
                PrepareSpatialMaterials();
                BuildBenchmark();
            }
        }

        void OnDestroy()
        {
            RestoreBenchmarkTiming();
            if (pipelineApplied && QualitySettings.renderPipeline == lessonPipeline)
                QualitySettings.renderPipeline = previousPipeline;
            foreach (Object item in owned)
                if (item != null) Destroy(item);
            foreach (Material material in benchMaterials)
                if (material != null) Destroy(material);
        }

        T Own<T>(T item) where T : Object
        {
            owned.Add(item);
            return item;
        }

        Camera MakeCamera(Transform parent, string label)
        {
            var cameraObject = new GameObject(label);
            cameraObject.transform.SetParent(parent, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = backdrop;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 60;
            camera.allowMSAA = false;
            camera.allowDynamicResolution = false;
            camera.allowHDR = true;
            var extra = camera.GetUniversalAdditionalCameraData();
            extra.requiresColorOption = CameraOverrideOption.Off;
            extra.requiresDepthOption = CameraOverrideOption.Off;
            extra.renderShadows = false;
            return camera;
        }

        RenderTexture MakeTarget(int width, int height, string label)
        {
            // 显式申请深度和模板。遮挡版本要读实体深度并用模板掩蔽原始投影。
            var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGBHalf, 24)
            {
                depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.D24_UNorm_S8_UInt,
                msaaSamples = 1
            };
            var texture = Own(new RenderTexture(descriptor));
            texture.name = label;
            texture.Create();
            return texture;
        }

        void BuildAlphaComparison()
        {
            alphaCamera = MakeCamera(transform, "Alpha comparison camera");
            alphaCamera.orthographic = true;
            alphaCamera.transform.localPosition = new Vector3(0, 0, -10);
            for (int row = 0; row < AlphaNames.Length; row++)
            for (int shape = 0; shape < ShapeNames.Length; shape++)
                MakeAlphaQuad(transform, row, shape, AlphaPosition(row, shape));
            bloomVolume = gameObject.AddComponent<Volume>();
            bloomVolume.isGlobal = true;
            bloomVolume.priority = 100;
            var profile = Own(ScriptableObject.CreateInstance<VolumeProfile>());
            var glow = profile.Add<Bloom>(true);
            glow.intensity.value = .8f;
            glow.threshold.value = 1.1f;
            glow.scatter.value = .65f;
            bloomVolume.sharedProfile = profile;
            ResizeAlphaView();
            UpdateAlpha();
        }

        static Vector3 AlphaPosition(int row, int column)
        {
            return new Vector3((column - 2.55f) * tile, (2.12f - row) * tile, 0);
        }

        void ResizeAlphaView()
        {
            alphaCamera.orthographicSize = Mathf.Max(5.0f, 6.6f / Mathf.Max(.1f, alphaCamera.aspect));
        }

        MeshRenderer MakeAlphaQuad(Transform parent, int method, int shape, Vector3 position, Material shared = null)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = AlphaNames[method] + " / " + ShapeNames[shape];
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = position;
            Destroy(quad.GetComponent<Collider>());
            var material = shared != null ? shared : CreateAlphaMaterial(method, shape);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (shared == null)
                alphaItems.Add(new AlphaItem { Transform = quad.transform, Material = material });
            return renderer;
        }

        Material CreateAlphaMaterial(int method, int shape)
        {
            var material = Own(new Material(alphaShaders[method]));
            material.name = AlphaNames[method] + " / " + ShapeNames[shape];
            material.SetTexture("_MainTex", method == 5 ? bakedTextures[shape] : sourceTextures[shape]);
            if (method == 4) material.SetTexture("_DistanceTex", distanceTextures[shape]);
            return material;
        }

        void UpdateAlpha()
        {
            // 相同参数应用到所有实时算法。基准和烘焙变体没有可调轮廓。
            foreach (AlphaItem item in alphaItems)
            {
                item.Transform.localScale = Vector3.one * (trim ? .67f : 1);
                item.Material.SetFloat("_Gap", trim ? .165f : 0);
                // HasProperty 检查当前 Shader 是否声明宽度。基准和预烘焙只有 UV 裁切参数。
                if (!item.Material.HasProperty("_Width")) continue;
                item.Material.SetFloat("_Width", alphaWidth);
                item.Material.SetColor("_OuterColor", Ink);
                item.Material.SetColor("_InnerColor", colorIndex == 1 ? Color.black : Color.white);
                item.Material.SetColor("_GradientColor", new Color(.25f, .8f, 1));
                item.Material.SetFloat("_Placement", placement);
                item.Material.SetFloat("_Gradient", gradient ? 1 : 0);
                item.Material.SetFloat("_Pulse", pulse ? 1 : 0);
                item.Material.SetFloat("_Intensity", hdrAccent ? 4 : 1);
            }
            bloomVolume.enabled = bloom;
            alphaCamera.GetUniversalAdditionalCameraData().renderPostProcessing = bloom;
        }

        void PrepareSpatialMaterials()
        {
            body = Own(new Material(litShader));
            body.SetColor("_BaseColor", new Color(.36f, .68f, .84f));
            body.SetFloat("_Smoothness", .27f);
            wall = Own(new Material(litShader));
            wall.SetColor("_BaseColor", new Color(.65f, .45f, .34f));
            wall.SetFloat("_Smoothness", .06f);
            stencil = Own(new Material(stencilShader));
            depthEdge = Own(new Material(depthEdgeShader));
            normalEdge = Own(new Material(normalEdgeShader));
            depthNormalEdge = Own(new Material(depthNormalEdgeShader));
        }

        Room BuildRoom(int index, int width, int height, int count, bool comparison)
        {
            var root = new GameObject("3D set " + index).transform;
            root.SetParent(transform, false);
            // 各相机处于完全相同的局部空间。组间间距大于各相机的 far clip。
            root.localPosition = Vector3.right * (index * 150);
            var room = new Room { Root = root, Camera = MakeCamera(root, "3D camera") };
            room.Camera.fieldOfView = 38;
            room.Image = MakeTarget(width, height, "3D image " + index);
            room.Camera.targetTexture = room.Image;
            room.Settings = room.Camera.gameObject.AddComponent<OutlineCamera>();
            room.Hull = Own(new Material(hullShader));
            room.OccludedHull = Own(new Material(occludedHullShader));
            rooms.Add(room);

            var compass = new GameObject("Key light");
            compass.transform.SetParent(root, false);
            compass.transform.localRotation = Quaternion.Euler(30, -33, 0);
            var light = compass.AddComponent<Light>();
            // 点光源把光照限制在各组局部，方向光会同时照亮其他对照组。
            light.type = LightType.Point;
            light.intensity = 27;
            light.range = 15;
            compass.transform.localPosition = new Vector3(-3, 4, -4);
            light.shadows = LightShadows.None;

            int columns = comparison ? 2 : Mathf.CeilToInt(Mathf.Sqrt(count * 1.7f));
            int rows = Mathf.CeilToInt(count / (float)columns);
            float gap = comparison ? 1.52f : 1.25f;
            for (int i = 0; i < count; i++)
            {
                PrimitiveType type = (i % 4) switch
                {
                    0 => PrimitiveType.Sphere,
                    2 => PrimitiveType.Cylinder,
                    _ => PrimitiveType.Cube
                };
                var item = GameObject.CreatePrimitive(type);
                item.name = (i % 4) switch { 1 => "Hard cube", 3 => "Smooth cube", _ => type.ToString() };
                item.transform.SetParent(root, false);
                item.transform.localPosition = new Vector3((i % columns - (columns - 1) * .5f) * gap,
                    ((rows - 1) * .5f - i / columns) * gap, 0);
                item.transform.localScale = type == PrimitiveType.Cylinder
                    ? new Vector3(.83f, .52f, .83f) : Vector3.one * .91f;
                Destroy(item.GetComponent<Collider>());
                var bodyRenderer = item.GetComponent<MeshRenderer>();
                bodyRenderer.sharedMaterial = body;
                room.Bodies.Add(bodyRenderer);
                Mesh mesh = item.GetComponent<MeshFilter>().sharedMesh;
                if (i % 4 == 3)
                {
                    if (smoothCube == null)
                    {
                        // 复用工程中的同位顶点法线平均工具。同一立方体几何保留两份法线供比较。
                        smoothCube = Own(Instantiate(mesh));
                        smoothCube.name = "Cube with averaged normals";
                        smoothCube.normals = global::OutlineNormalUtility.GenerateSmoothNormals(smoothCube);
                    }
                    mesh = smoothCube;
                    item.GetComponent<MeshFilter>().sharedMesh = mesh;
                }
                room.Objects.Add(item.transform);
                room.Shells.Add(AddMesh(item.transform, "Visible hull", mesh, room.Hull));
                if (comparison)
                {
                    room.Masks.Add(AddMesh(item.transform, "Stencil silhouette", mesh, stencil));
                    room.HiddenShells.Add(AddMesh(item.transform, "Occluded hull", mesh, room.OccludedHull));
                }
            }

            if (comparison)
            {
                room.Wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                room.Wall.name = "Opaque occluder";
                room.Wall.transform.SetParent(root, false);
                room.Wall.transform.localPosition = new Vector3(.75f, -.5f, -1.25f);
                room.Wall.transform.localScale = new Vector3(.9f, .59f, .12f);
                Destroy(room.Wall.GetComponent<Collider>());
                room.Wall.GetComponent<Renderer>().sharedMaterial = wall;
            }
            return room;
        }

        static GameObject AddMesh(Transform parent, string label, Mesh mesh, Material material)
        {
            var item = new GameObject(label);
            item.transform.SetParent(parent, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
            return item;
        }

        void SetRoomMode(Room room, bool hull, OutlineScreenFeature.EdgeMode edge, bool hidden)
        {
            room.Settings.Mode = edge;
            // 每个边缘算法自己的材质随相机传入 Render Graph。只请求缓冲时没有边缘材质。
            room.Settings.EdgeMaterial = edge switch
            {
                OutlineScreenFeature.EdgeMode.Depth => depthEdge,
                OutlineScreenFeature.EdgeMode.Normal => normalEdge,
                OutlineScreenFeature.EdgeMode.Combined => depthNormalEdge,
                _ => null
            };
            foreach (GameObject shell in room.Shells) shell.SetActive(hull);
            foreach (GameObject mask in room.Masks) mask.SetActive(hull && hidden);
            foreach (GameObject shell in room.HiddenShells) shell.SetActive(hull && hidden);
        }

        void UpdateRooms()
        {
            foreach (Room room in rooms)
            {
                room.Camera.transform.localPosition = new Vector3(0, 0, -distance);
                foreach (Transform item in room.Objects)
                    item.localRotation = Quaternion.Euler(16, yaw, 0);
                if (room.Wall != null) room.Wall.SetActive(showWall);
                room.Hull.SetColor("_OutlineColor", Ink);
                room.Hull.SetFloat("_Width", hullWidth);
                room.OccludedHull.SetColor("_OutlineColor", new Color(1, .43f, .12f));
                room.OccludedHull.SetFloat("_Width", hullWidth);
            }

            SetScreenAppearance(depthEdge);
            SetScreenAppearance(normalEdge);
            SetScreenAppearance(depthNormalEdge);
            depthEdge.SetFloat("_DepthThreshold", depthThreshold);
            normalEdge.SetFloat("_NormalThreshold", normalThreshold);
            depthNormalEdge.SetFloat("_DepthThreshold", depthThreshold);
            depthNormalEdge.SetFloat("_NormalThreshold", normalThreshold);

            if (stage == Stage.Comparison3D)
                SetRoomMode(rooms[1], true, OutlineScreenFeature.EdgeMode.Off, occlusion && showWall);
        }

        void SetScreenAppearance(Material material)
        {
            material.SetColor("_OutlineColor", Ink);
            material.SetFloat("_Width", screenWidth);
        }
    }
}
