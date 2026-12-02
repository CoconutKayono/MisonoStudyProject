using UnityEngine;

namespace Study.GrassLab
{
    [DisallowMultipleComponent]
    public sealed class GrassWindController : MonoBehaviour
    {
        [Range(-180, 180)] public float windDirection = 43f;
        [Range(0, 8)] public float windSpeed = 2.15f;
        [Range(0, 2)] public float windStrength = 0.66f;
        [Range(0, 2)] public float gustStrength = 0.52f;
        [Range(0.05f, 2)] public float gustFrequency = 0.64f;
        [Range(0, 1.5f)] public float localTurbulence = 0.52f;

        private float windPhase, gustPhase, flutter;
        public Vector4 Flow
        {
            get
            {
                float rad = windDirection * Mathf.Deg2Rad;
                return new Vector4(Mathf.Sin(rad), Mathf.Cos(rad), windPhase, windStrength);
            }
        }
        public Vector4 Detail => new Vector4(gustPhase, gustStrength, localTurbulence, flutter);

        private void Update()
        {
            // 积分推进相位，改变速度时保留上一帧相位，避免阵风时钟突然跳变。
            float dt = Time.deltaTime;
            windPhase += windSpeed * dt;
            gustPhase += gustFrequency * (0.42f + 0.58f * windSpeed) * dt;
            flutter += dt * (0.31f + windSpeed * 0.9f);
        }

        public void SetWind(float directionDegrees, float speed, float strength)
        {
            windDirection = Mathf.DeltaAngle(0, directionDegrees);
            windSpeed = Mathf.Clamp(speed, 0, 8);
            windStrength = Mathf.Clamp(strength, 0, 2);
        }
    }
}
