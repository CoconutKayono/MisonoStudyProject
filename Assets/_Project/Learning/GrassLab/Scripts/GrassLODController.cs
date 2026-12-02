using UnityEngine;

namespace Study.GrassLab
{
    [DisallowMultipleComponent]
    public sealed class GrassLODController : MonoBehaviour
    {
        [Range(0.55f, 1.65f)] public float lodDistance = 1f;
        [Range(7, 20)] public float nearLimit = 12.8f;
        [Range(21, 36)] public float middleLimit = 27.2f;
        [Range(37, 75)] public float drawLimit = 57f;
        [Range(1.0f, 5f)] public float transitionHalfWidth = 3.0f;
        [Range(0.18f, 1f)] public float farDensity = 0.58f;
        [Range(0, 42)] public float shadowDistance = 16f;
        public bool highQualityShadows;

        // 通过缩放距离带操作视距，保留三个相邻 LOD 的宽度和顺序。
        public Vector4 Bands => new Vector4(nearLimit, middleLimit, drawLimit, transitionHalfWidth) * lodDistance;
    }
}
