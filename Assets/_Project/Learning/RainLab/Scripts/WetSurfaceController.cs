using UnityEngine;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    public sealed class WetSurfaceController : MonoBehaviour
    {
        private static readonly int WetnessId = Shader.PropertyToID("_RainLabWetness");
        [SerializeField] private RainController weather;
        [SerializeField, Range(0, 1)] private float startingWetness = 0.12f;

        public float Wetness { get; private set; }

        public void Configure(RainController controller) => weather = controller;

        private void OnEnable()
        {
            Wetness = startingWetness;
            Shader.SetGlobalFloat(WetnessId, Wetness);
        }

        private void LateUpdate()
        {
            if (!weather) return;
            float rain = Mathf.Clamp01(weather.rainIntensity);
            float target = rain > 0.001f ? Mathf.Lerp(0.40f, 1f, rain) : 0f;
            float rate = Wetness < target ? weather.wetnessSpeed * Mathf.Lerp(0.48f, 1f, rain) : weather.dryingSpeed;
            float next = Mathf.MoveTowards(Wetness, target, rate * Time.deltaTime);
            if (next == Wetness) return;
            Wetness = next;
            // 雨实验专用参数。所有材料读同一时间状态，再按各自的响应计算。
            Shader.SetGlobalFloat(WetnessId, Wetness);
        }

        private void OnDisable() => Shader.SetGlobalFloat(WetnessId, 0f);
    }
}
