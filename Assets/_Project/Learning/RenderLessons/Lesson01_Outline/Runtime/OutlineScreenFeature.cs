using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace RenderingLab.Outline
{
    public sealed class OutlineScreenFeature : ScriptableRendererFeature
    {
        public enum EdgeMode { Off, DepthOnlyBuffer, NormalOnlyBuffer, BothBuffers, Depth, Normal, Combined }

        EdgePass pass;

        public override void Create()
        {
            pass = new EdgePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Camera camera = renderingData.cameraData.camera;
            if (camera.cameraType != CameraType.Game ||
                !camera.TryGetComponent(out OutlineCamera settings) || settings.Mode == EdgeMode.Off)
                return;

            bool depth = settings.Mode == EdgeMode.Depth || settings.Mode == EdgeMode.Combined ||
                         settings.Mode == EdgeMode.DepthOnlyBuffer || settings.Mode == EdgeMode.BothBuffers;
            bool normal = settings.Mode == EdgeMode.Normal || settings.Mode == EdgeMode.Combined ||
                          settings.Mode == EdgeMode.NormalOnlyBuffer || settings.Mode == EdgeMode.BothBuffers;
            // URP 根据声明生成或复制缓冲。Normal 只显式请求法线，URP 仍可能由预通道生成深度。
            ScriptableRenderPassInput inputs = (depth ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None)
                | (normal ? ScriptableRenderPassInput.Normal : ScriptableRenderPassInput.None);
            // ConfigureInput 让 URP 在安排渲染步骤时知道相机需要哪些输入纹理。
            pass.ConfigureInput(inputs);
            renderer.EnqueuePass(pass);
        }

        sealed class EdgePass : ScriptableRenderPass
        {
            sealed class Data
            {
                public Material Material;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var settings = frame.Get<UniversalCameraData>().camera.GetComponent<OutlineCamera>();
                bool depth = settings.Mode == EdgeMode.Depth || settings.Mode == EdgeMode.Combined;
                bool normal = settings.Mode == EdgeMode.Normal || settings.Mode == EdgeMode.Combined;
                // 三个缓冲基准仍通过 ConfigureInput 请求对应输入，但此处不登记全屏绘制。
                if (!depth && !normal)
                    return;

                // AddRasterRenderPass 先登记通道。UseTexture 声明读依赖，让 Render Graph 排好生产者与消费者。
                using var builder = graph.AddRasterRenderPass<Data>("Outline / " + settings.Mode, out var data);
                if (depth) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                if (normal) builder.UseTexture(resources.cameraNormalsTexture, AccessFlags.Read);
                // 混合器需要加载当前颜色。保留颜色附件，无需另取一张颜色副本。
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                data.Material = settings.EdgeMaterial;
                // SetRenderFunc 登记真正执行的命令。DrawProcedural 调用材质第 0 个 Pass，
                // 不传网格，直接让 GPU 运行三个顶点，再由 Shader 的 SV_VertexID 生成全屏三角形。
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, 0, MeshTopology.Triangles, 3, 1));
            }
        }
    }
}
