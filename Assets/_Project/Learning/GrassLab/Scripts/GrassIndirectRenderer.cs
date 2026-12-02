using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Study.GrassLab
{
    [DefaultExecutionOrder(20)]
    [DisallowMultipleComponent]
    public sealed class GrassIndirectRenderer : MonoBehaviour
    {
        internal static readonly ProfilerMarker CullMarker = new ProfilerMarker("Grass Lab / Selection Submit");
        [SerializeField] private GrassController settings;
        [SerializeField] private GrassGenerator generator;
        [SerializeField] private Camera view;
        [SerializeField] private ComputeShader selection;
        [SerializeField] private Material material;
        [SerializeField] private Mesh nearMesh;
        [SerializeField] private Mesh middleMesh;
        [SerializeField] private Mesh farMesh;
        [SerializeField] private GrassWindController wind;
        [SerializeField] private GrassInteraction interaction;
        [SerializeField] private GrassLODController lod;

        private sealed class Batch
        {
            public GraphicsBuffer data, args;
            public MaterialPropertyBlock properties;
            public Mesh mesh;

            public void Dispose()
            {
                data?.Dispose();
                args?.Dispose();
            }
        }

        private readonly Plane[] clip = new Plane[6];
        private readonly Vector4[] planeVectors = new Vector4[6];
        private GraphicsBuffer roots;
        private Batch near, middle, far, shadow;
        private bool detailedShadow;
        private int kernel;
        public int CandidateCount { get; private set; }
        public bool ReuseSelectionForBenchmark { get; set; }
        public GraphicsBuffer NearArguments => near?.args;
        public GraphicsBuffer MiddleArguments => middle?.args;
        public GraphicsBuffer FarArguments => far?.args;
        public GraphicsBuffer ShadowArguments => shadow?.args;
        public GraphicsBuffer NearVisible => near?.data;
        public int NearTrianglesPerCluster => nearMesh ? (int)nearMesh.GetIndexCount(0) / 3 : 0;
        public int MiddleTrianglesPerCluster => middleMesh ? (int)middleMesh.GetIndexCount(0) / 3 : 0;
        public int FarTrianglesPerCluster => farMesh ? (int)farMesh.GetIndexCount(0) / 3 : 0;
        public long BufferBytes => (long)CandidateCount * (48 + 32 * 4) + GraphicsBuffer.IndirectDrawIndexedArgs.size * 4;

        public void Configure(GrassController controller, GrassGenerator source, Camera camera,
            ComputeShader compute, Material surface, Mesh mesh)
        {
            settings = controller; generator = source; view = camera;
            selection = compute; material = surface; nearMesh = mesh;
        }

        public void SetWindSource(GrassWindController source) => wind = source;
        public void SetInteraction(GrassInteraction source) => interaction = source;
        public void SetLOD(GrassLODController config, Mesh mid, Mesh distant)
        {
            lod = config; middleMesh = mid; farMesh = distant;
        }

        private void OnEnable()
        {
            if (!settings || !generator || !view || !selection || !material || !nearMesh ||
                !middleMesh || !farMesh || !lod || !SystemInfo.supportsComputeShaders)
            {
                Debug.LogError("GrassLab GPU renderer is missing an asset or compute support.", this);
                enabled = false;
                return;
            }
            kernel = selection.FindKernel("SelectRoots");
            GrassGenerator.Root[] data = generator.Generate();
            CandidateCount = data.Length;
            if (CandidateCount == 0) return;
            roots = new GraphicsBuffer(GraphicsBuffer.Target.Structured, CandidateCount, 48);
            roots.SetData(data);
            near = CreateBatch(nearMesh);
            middle = CreateBatch(middleMesh);
            far = CreateBatch(farMesh);
            detailedShadow = lod.highQualityShadows;
            shadow = CreateBatch(detailedShadow ? nearMesh : middleMesh);
        }

        private Batch CreateBatch(Mesh mesh)
        {
            var result = new Batch
            {
                mesh = mesh,
                data = new GraphicsBuffer(GraphicsBuffer.Target.Append, CandidateCount, 32),
                args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1,
                    GraphicsBuffer.IndirectDrawIndexedArgs.size),
                properties = new MaterialPropertyBlock()
            };
            SetArguments(result, mesh);
            result.properties.SetBuffer("_GrassRoots", roots);
            result.properties.SetBuffer("_GrassVisible", result.data);
            return result;
        }

        private static void SetArguments(Batch batch, Mesh mesh)
        {
            batch.mesh = mesh;
            batch.args.SetData(new[]
            {
                new GraphicsBuffer.IndirectDrawIndexedArgs
                {
                    indexCountPerInstance = mesh.GetIndexCount(0),
                    startIndex = mesh.GetIndexStart(0),
                    baseVertexIndex = (uint)mesh.GetBaseVertex(0)
                }
            });
        }

        private void LateUpdate()
        {
            if (roots == null) return;
            if (!ReuseSelectionForBenchmark) UpdateSelection();
            Draw(near, 1.0f, ShadowCastingMode.Off);
            Draw(middle, 1.12f, ShadowCastingMode.Off);
            Draw(far, 1.49f, ShadowCastingMode.Off);
            if (lod.shadowDistance > 0.1f)
                Draw(shadow, detailedShadow ? 1f : 1.12f, ShadowCastingMode.ShadowsOnly);
        }

        private void UpdateSelection()
        {
            using var scope = CullMarker.Auto();
            if (detailedShadow != lod.highQualityShadows)
            {
                detailedShadow = lod.highQualityShadows;
                SetArguments(shadow, detailedShadow ? nearMesh : middleMesh);
            }

            // 固定数组传递当前相机的裁剪面，计算阶段不需读取回 CPU。
            GeometryUtility.CalculateFrustumPlanes(view, clip);
            for (int i = 0; i < clip.Length; i++)
                planeVectors[i] = new Vector4(clip[i].normal.x, clip[i].normal.y, clip[i].normal.z, clip[i].distance);
            selection.SetVectorArray("_GrassPlanes", planeVectors);
            selection.SetVector("_GrassView", view.transform.position);
            selection.SetVector("_GrassBands", lod.Bands);
            selection.SetVector("_GrassVisibility", new Vector4(lod.farDensity, lod.shadowDistance,
                detailedShadow ? 1f : 0.69f, settings.height));
            selection.SetBuffer(kernel, "_GrassRoots", roots);
            Bind(near, "_Near");
            Bind(middle, "_Middle");
            Bind(far, "_Far");
            Bind(shadow, "_Shadows");
            selection.SetInt("_GrassRootCount", CandidateCount);
            selection.SetFloat("_GrassDensity", settings.density);
            selection.SetVector("_GrassSpecies", settings.Species);
            selection.SetFloat("_GrassMix", settings.speciesMix);
            selection.SetVector("_GrassWindFlow", wind ? wind.Flow : Vector4.zero);
            selection.SetVector("_GrassWindDetail", wind ? wind.Detail : Vector4.zero);
            bool contact = interaction && interaction.isActiveAndEnabled && interaction.Field;
            selection.SetTexture(kernel, "_GrassContactRead", contact ? interaction.Field : Texture2D.blackTexture);
            selection.SetVector("_GrassContactArea", contact ? interaction.Area : Vector4.one);
            selection.SetFloat("_GrassContactEnabled", contact ? 1 : 0);
            selection.Dispatch(kernel, (CandidateCount + 63) / 64, 1, 1);

            // DX12 DrawIndexedArguments 第二个 uint 是 instanceCount。计数留在 GPU。
            GraphicsBuffer.CopyCount(near.data, near.args, sizeof(uint));
            GraphicsBuffer.CopyCount(middle.data, middle.args, sizeof(uint));
            GraphicsBuffer.CopyCount(far.data, far.args, sizeof(uint));
            GraphicsBuffer.CopyCount(shadow.data, shadow.args, sizeof(uint));
        }

        private void Bind(Batch batch, string slot)
        {
            batch.data.SetCounterValue(0);
            selection.SetBuffer(kernel, slot, batch.data);
        }

        private void Draw(Batch batch, float widthCompensation, ShadowCastingMode shadows)
        {
            var props = batch.properties;
            props.SetVector("_GrassGeometry", settings.Geometry);
            props.SetVector("_GrassSpecies", settings.Species);
            props.SetColor("_GrassTint", settings.grassColor);
            props.SetFloat("_GrassColorVariation", settings.colorVariation);
            props.SetFloat("_GrassLODWidth", widthCompensation);
            props.SetVector("_GrassWeather", new Vector4(settings.wetness, settings.rainAmount, 0f, 0f));
            var render = new RenderParams(material)
            {
                worldBounds = generator.FieldBounds,
                matProps = props,
                shadowCastingMode = shadows,
                receiveShadows = true
            };
            Graphics.RenderMeshIndirect(in render, batch.mesh, batch.args);
        }

        private void OnDisable()
        {
            roots?.Dispose();
            near?.Dispose(); middle?.Dispose(); far?.Dispose(); shadow?.Dispose();
            roots = null;
            near = middle = far = shadow = null;
            CandidateCount = 0;
            ReuseSelectionForBenchmark = false;
        }
    }
}
