using UnityEngine;

namespace Study.RainLab
{
    public enum RainPreset { Light, Moderate, Heavy, Storm }

    [DisallowMultipleComponent]
    public sealed class RainController : MonoBehaviour
    {
        [Header("Rain")]
        [Range(0, 1)] public float rainIntensity = 0.65f;
        [Range(6, 36)] public float rainSpeed = 18f; // 下落速度，米/秒。
        [Range(-180, 180)] public float windDirection = -27f; // 从世界 +Z 朝 +X 旋转。
        [Range(0, 15)] public float windStrength = 3.7f;      // 水平速度，米/秒。
        [Range(0.45f, 2)] public float dropSize = 1f;
        [Range(0.008f, 0.065f)] public float streakExposure = 0.034f; // 可见拖尾对应的秒数。

        [Header("Interaction and Weather")]
        [Range(0, 2)] public float splashIntensity = 0.92f;
        [Range(0, 0.8f)] public float wetnessSpeed = 0.22f;
        [Range(0, 0.8f)] public float dryingSpeed = 0.16f;
        [Range(0, 1)] public float puddleAmount = 0.75f;
        [Range(0, 0.12f)] public float fogDensity = 0.034f;

        public Vector3 Velocity
        {
            get
            {
                float yaw = windDirection * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(yaw) * windStrength, -rainSpeed, Mathf.Cos(yaw) * windStrength);
            }
        }

        // 同时设置天气强度、风和拖尾观感。面板仍允许从预设继续单项调整。
        public void ApplyPreset(RainPreset preset)
        {
            switch (preset)
            {
                case RainPreset.Light: Set(0.18f, 12f, -12f, 1.15f, 0.76f, 0.024f, 0.48f, 0.37f, 0.010f); break;
                case RainPreset.Moderate: Set(0.40f, 16f, -21f, 2.6f, 0.90f, 0.030f, 0.75f, 0.62f, 0.022f); break;
                case RainPreset.Heavy: Set(0.65f, 18f, -27f, 3.7f, 1f, 0.034f, 0.92f, 0.75f, 0.034f); break;
                case RainPreset.Storm: Set(1f, 25f, -56f, 10.6f, 1.17f, 0.037f, 1.26f, 1f, 0.056f); break;
            }
        }

        private void Set(float intensity, float speed, float direction, float wind, float size,
            float exposure, float splash, float puddles, float fog)
        {
            rainIntensity = intensity;
            rainSpeed = speed;
            windDirection = direction;
            windStrength = wind;
            dropSize = size;
            streakExposure = exposure;
            splashIntensity = splash;
            puddleAmount = puddles;
            fogDensity = fog;
        }
    }
}
