using Unity.Profiling;
using UnityEngine;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    public sealed class RainCollisionManager : MonoBehaviour
    {
        internal static readonly ProfilerMarker CollisionMarker = new ProfilerMarker("Rain Lab / Tracked Rain Collision");
        [SerializeField] private RainController weather;
        [SerializeField] private RainEmitter emitter;
        [SerializeField] private RainSplashEmitter splashes;
        [SerializeField] private RainToWaterAdapter pool;
        [SerializeField] private PuddleController puddle;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField, Range(8, 360)] private int stormsPerSecond = 210;

        private readonly RainEmitter.Drop[] drops = new RainEmitter.Drop[RainEmitter.MaxTracked];
        private readonly int[] impactCounts = new int[6];
        private readonly System.Random random = new System.Random(8797);
        private float spawnDebt;
        private int count;

        public int RaycastsLastFrame { get; private set; }
        public int TrackedCount => count;
        public int ImpactCount(RainSurfaceKind kind) => impactCounts[(int)kind];

        public void Configure(RainController controller, RainEmitter bulk, RainSplashEmitter splash)
        {
            weather = controller;
            emitter = bulk;
            splashes = splash;
        }

        public void SetWaterAdapter(RainToWaterAdapter adapter) => pool = adapter;
        public void SetPuddle(PuddleController controller) => puddle = controller;

        private void Update()
        {
            using var scope = CollisionMarker.Auto();
            if (!weather || !emitter) return;
            float dt = Mathf.Min(Time.deltaTime, 0.06f);
            RaycastsLastFrame = 0;
            Vector3 velocity = weather.Velocity;
            float step = velocity.magnitude * dt;
            if (step <= 0.0001f) return;
            Vector3 direction = velocity / velocity.magnitude;

            // 只有这批可见的近景样本进入物理。用扫掠线段而非离散点，避免高速雨滴穿过薄木板。
            for (int i = count - 1; i >= 0; i--)
            {
                Vector3 position = drops[i].positionSeed;
                Vector3 end = position + velocity * dt;
                RaycastsLastFrame++;
                bool found = Physics.Raycast(position, direction, out RaycastHit hit, step,
                    collisionMask, QueryTriggerInteraction.Ignore);
                if (pool && pool.TrySegmentHit(position, end, found ? hit.distance : step + 0.01f, out Vector3 waterHit))
                {
                    pool.Offer(waterHit, velocity);
                    Impact(waterHit, Vector3.up, velocity, RainSurfaceKind.Water);
                    Remove(i);
                }
                else if (found)
                {
                    RainSurfaceKind kind = hit.collider.TryGetComponent(out RainSurface surface)
                        ? surface.kind : RainSurfaceKind.Ground;
                    if (kind == RainSurfaceKind.Ground && puddle && puddle.TryImpact(hit, velocity))
                        kind = RainSurfaceKind.Puddle;
                    Impact(hit.point, hit.normal, velocity, kind);
                    Remove(i);
                }
                else if (end.y < -3f)
                    Remove(i);
                else
                {
                    drops[i].positionSeed = new Vector4(end.x, end.y, end.z, drops[i].positionSeed.w);
                    drops[i].velocityLayer = new Vector4(velocity.x, velocity.y, velocity.z, -1f);
                }
            }

            spawnDebt += dt * weather.rainIntensity * stormsPerSecond;
            int desired = Mathf.FloorToInt(spawnDebt);
            spawnDebt -= desired; // 超出数组容量的出生当帧丢弃，避免恢复时堆积事件。
            for (int i = 0; i < desired && count < drops.Length; i++) Spawn(velocity);
            emitter.SetTrackedDrops(drops, count);
        }

        private void Impact(Vector3 point, Vector3 normal, Vector3 velocity, RainSurfaceKind kind)
        {
            impactCounts[(int)kind]++;
            if (splashes) splashes.Emit(point, normal, velocity, kind, weather.splashIntensity);
        }

        private void Remove(int index) => drops[index] = drops[--count];

        private void Spawn(Vector3 velocity)
        {
            // 样本分区把一部分物理预算给到可观察的小型材质样本。落点仍由真实轨迹和碰撞决定。
            float choose = Random01();
            Vector2 target;
            float expectedY;
            if (choose < 0.13f)
            {
                target = new Vector2(Range(-5.25f, -1.65f), Range(-8.15f, -6.0f));
                expectedY = 2.55f;
            }
            else if (choose < 0.25f)
            {
                target = new Vector2(Range(5.14f, 7.28f), Range(-10.48f, -8.28f));
                expectedY = 2.49f;
            }
            else if (choose < 0.65f)
            {
                target = new Vector2(Range(-5.72f, 7.05f), Range(-11.26f, -7.21f));
                expectedY = 2.12f;
            }
            else
            {
                target = new Vector2(Range(-6.5f, 6.5f), Range(-4.20f, 4.1f));
                expectedY = 0f;
            }
            float startY = Range(5.5f, 8.9f);
            float expectedTime = (startY - expectedY) / -velocity.y;
            Vector2 at = target - new Vector2(velocity.x, velocity.z) * expectedTime;
            drops[count++] = new RainEmitter.Drop
            {
                positionSeed = new Vector4(at.x, startY, at.y, Random01()),
                velocityLayer = new Vector4(velocity.x, velocity.y, velocity.z, -1f)
            };
        }

        private float Random01() => (float)random.NextDouble();
        private float Range(float a, float b) => Mathf.Lerp(a, b, Random01());
    }
}
