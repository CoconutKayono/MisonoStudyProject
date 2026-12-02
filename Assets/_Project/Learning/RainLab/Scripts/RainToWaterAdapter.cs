using UnityEngine;
using Study.WaterLab;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    public sealed class RainToWaterAdapter : MonoBehaviour
    {
        [SerializeField] private RainController weather;
        [SerializeField] private WaterLabSurface water;
        [SerializeField] private Camera viewCamera;
        [SerializeField, Range(0, 1)] private float coupling = 0.74f;
        [SerializeField, Range(1, 10)] private float stormImpulsesPerSecond = 7f;
        [SerializeField, Range(0.25f, 2)] private float mergeRadius = 0.82f;
        [SerializeField, Range(6, 45)] private float maxDistance = 27f;

        private struct Candidate
        {
            public Vector3 point;
            public float amplitude;
            public float arrival;
        }

        private readonly Candidate[] candidates = new Candidate[12];
        private int pending;
        private float nextSend;
        public int AcceptedCount { get; private set; }
        public Vector3 LastSubmittedPoint { get; private set; }
        public int PeakWaterRipples { get; private set; }
        public WaterLabSurface Water => water;

        public void Configure(RainController controller, WaterLabSurface surface, Camera camera)
        {
            weather = controller;
            water = surface;
            viewCamera = camera;
        }

        public bool TrySegmentHit(Vector3 from, Vector3 to, float limit, out Vector3 point)
        {
            point = default;
            if (!water || !water.isActiveAndEnabled || coupling <= 0f) return false;
            float y = water.SurfaceLevel;
            if (from.y < y || to.y >= y) return false;
            point = Vector3.Lerp(from, to, (from.y - y) / (from.y - to.y));
            if ((point - from).sqrMagnitude >= limit * limit) return false;
            if (viewCamera && (point - viewCamera.transform.position).sqrMagnitude > maxDistance * maxDistance)
                return false;
            // WaterLab 的世界 XZ 判定包含盆地和凸出岸石。前方碰撞的 limit 另行排除了屋檐或树叶。
            return water.ContainsWaterAt(point);
        }

        public void Offer(Vector3 position, Vector3 velocity)
        {
            float amplitude = Mathf.Clamp(-velocity.y * 0.00285f * coupling, 0.001f, 0.071f);
            float now = Time.time;
            int oldest = 0;
            for (int i = 0; i < pending; i++)
            {
                if ((candidates[i].point - position).sqrMagnitude < mergeRadius * mergeRadius &&
                    now - candidates[i].arrival < 0.28f)
                {
                    // 选最近一次真实落点。合并能量但不会把波源平均到干地或石头内。
                    candidates[i].point = position;
                    candidates[i].amplitude = Mathf.Min(0.085f, candidates[i].amplitude * 0.55f + amplitude);
                    candidates[i].arrival = now;
                    return;
                }
                if (candidates[i].arrival < candidates[oldest].arrival) oldest = i;
            }

            int slot = pending < candidates.Length ? pending++ : oldest;
            candidates[slot] = new Candidate { point = position, amplitude = amplitude, arrival = now };
        }

        private void Update()
        {
            if (!water || !weather || !viewCamera) return;
            PeakWaterRipples = Mathf.Max(PeakWaterRipples, water.ActiveRippleCount);
            if (weather.rainIntensity <= 0.001f || coupling <= 0f)
            {
                pending = 0;
                nextSend = 0;
                return;
            }

            float now = Time.time;
            if (now < nextSend || pending == 0) return;
            int selected = -1;
            float best = -float.MaxValue;
            for (int i = pending - 1; i >= 0; i--)
            {
                Candidate candidate = candidates[i];
                if (now - candidate.arrival > 0.26f)
                {
                    candidates[i] = candidates[--pending];
                    if (selected == pending) selected = i;
                    continue;
                }
                // 分数取新鲜度和合并后的振幅，避免单纯按队列次序持续刷同一片区域。
                float score = candidate.arrival + candidate.amplitude * 3f;
                if (score <= best) continue;
                best = score;
                selected = i;
            }
            if (selected < 0) return;
            Candidate chosen = candidates[selected];
            candidates[selected] = candidates[--pending];
            nextSend = now + 1f / Mathf.Max(0.15f, stormImpulsesPerSecond * weather.rainIntensity);
            // 仍由 WaterLab 做最终有效水域复查、振幅钳制和满载淘汰。
            if (water.TryAddImpulse(chosen.point, chosen.amplitude))
            {
                AcceptedCount++;
                LastSubmittedPoint = chosen.point;
            }
        }
    }
}
