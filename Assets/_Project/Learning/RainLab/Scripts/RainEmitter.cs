using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    public sealed class RainEmitter : MonoBehaviour
    {
        public const int MaxTracked = 128;
        [StructLayout(LayoutKind.Sequential)]
        public struct Drop
        {
            public Vector4 positionSeed; // 世界 XYZ 和稳定随机数。
            public Vector4 velocityLayer; // 世界 m/s，w 是近/中/远层 (0/1/2)。
        }

        [SerializeField] private RainController weather;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private ComputeShader distribution;
        [SerializeField] private Material streakMaterial;
        [SerializeField] private Vector3 volumeCenter = new Vector3(0f, 0f, -2f);
        [SerializeField, Min(64)] private int nearCapacity = 3500;
        [SerializeField, Min(64)] private int middleCapacity = 15000;
        [SerializeField, Min(64)] private int farCapacity = 23000;

        private GraphicsBuffer gpuDrops;
        private GraphicsBuffer trackedDrops;
        private MaterialPropertyBlock gpuProps;
        private MaterialPropertyBlock trackedProps;
        private int kernel;
        private float fall;
        private Vector2 drift;
        private int allocated;
        private int trackedCount;
        private Mesh bulkMesh, trackedMesh;
        private MeshRenderer bulkRenderer, trackedRenderer;
        private int bulkDrawCount = -1;
        private int trackedDrawCount = -1;

        public int BulkDropCount { get; private set; }
        public int VisibleTrackedCount => trackedCount;
        public long BufferBytes => (long)(allocated + MaxTracked) * (32 + 4 * 12 + 6 * 4);
        public Vector3 WorldWind => weather ? weather.Velocity : Vector3.down;

        private static readonly int DropBuffer = Shader.PropertyToID("_RainDrops");
        private static readonly int WeatherShape = Shader.PropertyToID("_RainShape");

        public void Configure(RainController controller, Camera camera, ComputeShader compute, Material material)
        {
            weather = controller;
            viewCamera = camera;
            distribution = compute;
            streakMaterial = material;
        }

        private void OnEnable()
        {
            if (!weather || !viewCamera || !distribution || !streakMaterial || !SystemInfo.supportsComputeShaders)
            {
                Debug.LogError("RainLab emitter lacks a reference or compute support.", this);
                enabled = false;
                return;
            }
            kernel = distribution.FindKernel("Distribute");
            gpuProps = new MaterialPropertyBlock();
            trackedProps = new MaterialPropertyBlock();
            trackedDrops = new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaxTracked, 32);
            trackedProps.SetBuffer(DropBuffer, trackedDrops);
            trackedRenderer = CreateDrawMesh("Tracked Rain Streaks", MaxTracked, out trackedMesh);
            AllocateBulk();
        }

        private void AllocateBulk()
        {
            int capacity = nearCapacity + middleCapacity + farCapacity;
            if (allocated == capacity && gpuDrops != null) return;
            gpuDrops?.Dispose();
            ReleaseDrawMesh(bulkRenderer, bulkMesh);
            bulkRenderer = CreateDrawMesh("Bulk Rain Streaks", capacity, out bulkMesh);
            bulkDrawCount = -1;
            gpuDrops = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, 32);
            gpuProps.SetBuffer(DropBuffer, gpuDrops);
            allocated = capacity;
        }

        public void SetTrackedDrops(Drop[] drops, int count)
        {
            // 只上传近景真实参与物理检测的子集，与大量 GPU 环境雨共享同一个绘制 Shader。
            trackedCount = Mathf.Clamp(count, 0, MaxTracked);
            if (trackedCount > 0 && trackedDrops != null)
                trackedDrops.SetData(drops, 0, 0, trackedCount);
        }

        private void LateUpdate()
        {
            AllocateBulk();
            float dt = Time.deltaTime;
            Vector3 velocity = weather.Velocity;
            fall = (fall - velocity.y * dt) % 22f;
            drift += new Vector2(velocity.x, velocity.z) * dt;

            int near = Mathf.RoundToInt(nearCapacity * weather.rainIntensity);
            int middle = Mathf.RoundToInt(middleCapacity * weather.rainIntensity);
            int far = Mathf.RoundToInt(farCapacity * weather.rainIntensity);
            BulkDropCount = near + middle + far;
            if (BulkDropCount > 0)
            {
                // Compute 每个线程写一个完整雨滴。位置由稳定种子和积分位移决定，镜头平移不会挪动雨区。
                distribution.SetBuffer(kernel, DropBuffer, gpuDrops);
                distribution.SetInts("_RainCounts", near, middle, far, BulkDropCount);
                distribution.SetVector("_RainTravel", new Vector4(drift.x, drift.y, fall, 0f));
                distribution.SetVector("_RainCenter", volumeCenter);
                distribution.SetVector("_RainVelocity", velocity);
                distribution.Dispatch(kernel, (BulkDropCount + 127) / 128, 1, 1);
            }
            Draw(bulkRenderer, bulkMesh, gpuProps, BulkDropCount, ref bulkDrawCount);
            Draw(trackedRenderer, trackedMesh, trackedProps, trackedCount, ref trackedDrawCount);
        }

        private static readonly MeshUpdateFlags MeshFlags = MeshUpdateFlags.DontRecalculateBounds |
            MeshUpdateFlags.DontValidateIndices;

        private MeshRenderer CreateDrawMesh(string label, int capacity, out Mesh mesh)
        {
            var draw = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            draw.transform.SetParent(transform, false);
            mesh = new Mesh { name = label, indexFormat = IndexFormat.UInt32 };
            // 位置从结构化缓冲读取。占位顶点只提供 SV_VertexID，所有可见雨丝仍合在一个提交中。
            mesh.SetVertexBufferParams(capacity * 4, new VertexAttributeDescriptor(VertexAttribute.Position));
            mesh.SetIndexBufferParams(capacity * 6, IndexFormat.UInt32);
            var indices = new int[capacity * 6];
            for (int i = 0; i < capacity; i++)
            {
                int v = i * 4, j = i * 6;
                indices[j] = v;
                indices[j + 1] = v + 1;
                indices[j + 2] = v + 2;
                indices[j + 3] = v + 2;
                indices[j + 4] = v + 1;
                indices[j + 5] = v + 3;
            }
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, MeshFlags);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0, MeshTopology.Triangles), MeshFlags);
            mesh.bounds = new Bounds(volumeCenter + new Vector3(0f, 9f, 11f), new Vector3(94f, 29f, 96f));
            draw.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = draw.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = streakMaterial;
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private void Draw(MeshRenderer renderer, Mesh mesh, MaterialPropertyBlock properties, int count,
            ref int lastCount)
        {
            if (count != lastCount)
            {
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6, MeshTopology.Triangles), MeshFlags);
                renderer.enabled = count > 0;
                lastCount = count;
            }
            if (count == 0) return;
            properties.SetVector(WeatherShape, new Vector4(weather.dropSize, weather.streakExposure, weather.fogDensity, 0f));
            renderer.SetPropertyBlock(properties);
        }

        private void ReleaseDrawMesh(MeshRenderer renderer, Mesh mesh)
        {
            if (renderer)
            {
                renderer.enabled = false;
                Destroy(renderer.gameObject);
            }
            if (mesh) Destroy(mesh);
        }

        private void OnDisable()
        {
            ReleaseDrawMesh(bulkRenderer, bulkMesh);
            ReleaseDrawMesh(trackedRenderer, trackedMesh);
            bulkDrawCount = trackedDrawCount = -1;
            gpuDrops?.Dispose();
            trackedDrops?.Dispose();
            gpuDrops = null;
            trackedDrops = null;
            allocated = trackedCount = BulkDropCount = 0;
        }
    }
}
