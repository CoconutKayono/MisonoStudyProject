using UnityEngine;

namespace Study.WaterLab
{
    [DisallowMultipleComponent]
    public sealed class WaterContactEmitter : MonoBehaviour
    {
        [SerializeField] private WaterLabSurface water;
        [SerializeField] private Rigidbody body;
        [SerializeField, Range(0f, 0.20f)] private float hysteresis = 0.055f;
        [SerializeField, Range(0.01f, 0.13f)] private float entryHeight = 0.102f;
        [SerializeField, Range(0.01f, 0.13f)] private float exitHeight = 0.063f;
        [SerializeField, Min(0f)] private float minimumSpeed = 0.45f;
        [SerializeField, Min(0f)] private float cooldown = 0.18f;

        private Vector3 previous;
        private bool wasBelow;
        private float nextEmission;
        private Vector3 Position => body ? body.position : transform.position;

        public void ConfigureScene(WaterLabSurface target, Rigidbody rigidBody)
        {
            water = target;
            body = rigidBody;
        }

        private void OnEnable() => ResetContact();

        // 传送或复用对象时重置追踪。否则瞬移也会被视为越过水面。
        public void ResetContact()
        {
            previous = Position;
            wasBelow = water && previous.y < water.SurfaceLevel;
            nextEmission = 0f;
        }

        private void FixedUpdate()
        {
            if (!water) return;
            Vector3 current = Position;
            float level = water.SurfaceLevel;
            float relativeHeight = current.y - level;
            bool below = wasBelow ? relativeHeight <= hysteresis : relativeHeight < -hysteresis;
            if (below != wasBelow)
            {
                float travel = current.y - previous.y;
                float speed = Mathf.Abs(travel) / Time.fixedDeltaTime;
                if (Mathf.Abs(travel) > 0.0001f && speed >= minimumSpeed && Time.fixedTime >= nextEmission)
                {
                    // 线段与平均水位相交时取插值，快速物体也能留下接近水面的 XZ 落点。
                    float fraction = Mathf.Clamp01((level - previous.y) / travel);
                    Vector3 crossing = Vector3.Lerp(previous, current, fraction);
                    crossing.y = level;
                    float response = Mathf.Lerp(0.40f, 1f, Mathf.InverseLerp(minimumSpeed, 7f, speed));
                    float amplitude = (below ? entryHeight : -exitHeight) * response;
                    if (water.TryAddImpulse(crossing, amplitude))
                        nextEmission = Time.fixedTime + cooldown;
                }
                // 即使岸上空间拒绝了波源，也记录状态，避免每个 FixedUpdate 重试同一次过线。
                wasBelow = below;
            }
            previous = current;
        }
    }
}
