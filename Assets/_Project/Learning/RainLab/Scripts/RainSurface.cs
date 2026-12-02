using UnityEngine;

namespace Study.RainLab
{
    public enum RainSurfaceKind { Ground, Stone, Wood, Foliage, Water, Puddle }

    // 标记与 Collider 同一对象，命中时一次 TryGetComponent 即可决定表面反馈。
    public sealed class RainSurface : MonoBehaviour
    {
        public RainSurfaceKind kind;
    }
}
