using UnityEngine;

namespace Study.GrassLab
{
    [DisallowMultipleComponent]
    public sealed class GrassController : MonoBehaviour
    {
        [Header("Blade Geometry")]
        [Range(0, 1)] public float density = 0.79f;
        [Range(0.35f, 1.8f)] public float height = 1f;
        [Range(0.45f, 1.8f)] public float width = 1f;
        [Range(0.05f, 1.9f)] public float curvature = 1f;
        public Color grassColor = new Color(0.48f, 0.69f, 0.25f);
        [Range(0, 1)] public float colorVariation = 0.72f;
        [Range(0, 1)] public float speciesMix = 0.42f;
        [Range(0.2f, 1.5f)] public float shortHeight = 0.68f;
        [Range(0.6f, 2.3f)] public float tallHeight = 1.37f;
        [Range(0, 1)] public float shortCoverage = 1f;
        [Range(0, 1)] public float tallCoverage = 0.85f;

        [Header("Weather Appearance")]
        [Range(0, 1)] public float wetness;
        [Range(0, 1)] public float rainAmount;
        public void SetWetWeather(float wet, float rain)
        {
            wetness = Mathf.Clamp01(wet);
            rainAmount = Mathf.Clamp01(rain);
        }

        public Vector4 Geometry => new Vector4(height, width, curvature, speciesMix);
        public Vector4 Species => new Vector4(shortHeight, tallHeight, shortCoverage, tallCoverage);
    }
}
