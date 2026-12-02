using UnityEngine;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class RainSplashEmitter : MonoBehaviour
    {
        private ParticleSystem particles;
        private readonly System.Random random = new System.Random(325);

        public int ParticleCount => particles ? particles.particleCount : 0;

        private void Awake()
        {
            particles = GetComponent<ParticleSystem>();
            particles.Play();
        }

        public void Emit(Vector3 position, Vector3 normal, Vector3 incident, RainSurfaceKind kind, float intensity)
        {
            if (!particles || intensity <= 0f) return;
            // 法向速度决定水花能量。切向速度帮助模拟擦过石面或木纹的薄飞溅。
            float normalSpeed = Mathf.Max(0f, -Vector3.Dot(incident, normal));
            float response = Mathf.Clamp(normalSpeed * 0.055f, 0.2f, 1.4f);
            Vector3 drift = Vector3.ProjectOnPlane(incident, normal) * 0.085f;
            int shards = 3;
            float jet = 0.82f, spread = 1.22f, size = 0.075f, life = 0.19f;
            Color tint = new Color(0.77f, 0.88f, 0.96f, 0.76f);
            switch (kind)
            {
                case RainSurfaceKind.Stone:
                    shards = 5; jet = 1.9f; spread = 1.55f; size = 0.086f; life = 0.25f;
                    break;
                case RainSurfaceKind.Wood:
                    shards = 4; jet = 0.53f; spread = 2.1f; size = 0.077f; life = 0.17f;
                    tint = new Color(0.94f, 0.81f, 0.65f, 0.74f);
                    drift += Vector3.ProjectOnPlane(Vector3.right, normal) * 0.58f;
                    break;
                case RainSurfaceKind.Foliage:
                    shards = 2; jet = 0.45f; spread = 1f; size = 0.108f; life = 0.28f;
                    tint = new Color(0.72f, 0.96f, 0.79f, 0.82f);
                    break;
                case RainSurfaceKind.Water:
                case RainSurfaceKind.Puddle:
                    shards = 2; jet = 0.78f; spread = 0.69f; size = 0.062f; life = 0.14f;
                    break;
            }

            int count = Mathf.Clamp(Mathf.CeilToInt(shards * intensity * response), 1, 8);
            Vector3 tangent = Vector3.Cross(normal, Vector3.forward);
            if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(normal, Vector3.right);
            tangent.Normalize();
            Vector3 bitangent = Vector3.Cross(normal, tangent);
            for (int i = 0; i < count; i++)
            {
                float angle = Random01() * Mathf.PI * 2f;
                Vector3 outward = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                var parameters = new ParticleSystem.EmitParams
                {
                    position = position + normal * 0.018f,
                    velocity = drift + normal * (jet * response * (0.38f + Random01())) +
                        outward * (spread * (0.28f + Random01() * 0.75f)),
                    startSize = size * Mathf.Lerp(0.66f, 1.28f, Random01()) * Mathf.Lerp(0.6f, 1.15f, intensity),
                    startLifetime = life * Mathf.Lerp(0.68f, 1.18f, Random01()),
                    startColor = tint
                };
                particles.Emit(parameters, 1);
            }
        }

        private float Random01() => (float)random.NextDouble();
    }
}
