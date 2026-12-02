using UnityEngine;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    public sealed class RainAtmosphere : MonoBehaviour
    {
        [SerializeField] private RainController weather;
        [SerializeField] private MeshRenderer mist;
        [SerializeField] private Light skyLight;
        [SerializeField] private Color air = new Color(0.53f, 0.67f, 0.74f);
        private static readonly int Air = Shader.PropertyToID("_RainFogTint");
        private static readonly int Density = Shader.PropertyToID("_RainFogDensity");
        private MaterialPropertyBlock properties;

        public void Configure(RainController controller, MeshRenderer overlay, Light key)
        {
            weather = controller;
            mist = overlay;
            skyLight = key;
        }

        private void OnEnable() => properties ??= new MaterialPropertyBlock();

        private void LateUpdate()
        {
            if (!weather || !mist || !skyLight) return;
            mist.enabled = weather.fogDensity > 0.0001f;
            if (mist.enabled)
            {
                properties.SetColor(Air, air);
                properties.SetFloat(Density, weather.fogDensity);
                mist.SetPropertyBlock(properties);
            }
            // 以场景独有的主光模拟云层加厚。设置仍由面板雨量和雾浓度控制。
            skyLight.intensity = Mathf.Lerp(0.94f, 0.54f, weather.rainIntensity);
            skyLight.shadowStrength = Mathf.Lerp(0.85f, 0.56f, weather.rainIntensity);
        }
    }
}
