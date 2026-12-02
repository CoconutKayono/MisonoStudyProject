using UnityEngine;

namespace RenderingLab.Outline
{
    // 每台相机记录当前模式及其算法材质。只请求缓冲的 Benchmark 模式没有边缘材质。
    public sealed class OutlineCamera : MonoBehaviour
    {
        public OutlineScreenFeature.EdgeMode Mode { get; set; }
        public Material EdgeMaterial { get; set; }
    }
}
