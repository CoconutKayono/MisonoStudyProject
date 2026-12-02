using System;
using System.Linq.Expressions;
using System.Reflection;
using UnityEngine;

namespace Study.GrassLab
{
    [DisallowMultipleComponent]
    public sealed class GrassEnvironmentAdapter : MonoBehaviour
    {
        [SerializeField] private GrassController grass;
        [SerializeField] private GrassWindController wind;
        [SerializeField] private MonoBehaviour optionalRainSettings;
        [SerializeField] private MonoBehaviour optionalRainWetness;

        private Func<float> readWindDirection, readWindStrength, readRain, readWetness;
        private FieldInfo rainField;
        private Vector4 savedWindAndWetness;
        private float savedRainAmount;
        private float savedDensity = 0.65f;
        public bool HasRainSource => readWetness != null && readWindDirection != null;
        public bool Linked { get; private set; }
        public float LastRain => readRain == null ? 0f : readRain();
        public float SourceDirection => readWindDirection == null ? 0f : readWindDirection();
        public float SourceStrength => readWindStrength == null ? 0f : readWindStrength();

        public void Configure(GrassController appearance, GrassWindController flow, MonoBehaviour rain, MonoBehaviour wet)
        {
            grass = appearance;
            wind = flow;
            optionalRainSettings = rain;
            optionalRainWetness = wet;
        }

        private void Awake()
        {
            if (!optionalRainSettings || !optionalRainWetness) return;
            try
            {
                // 只在可选桥接初始化时绑定。主体程序集不包含 RainLab 类型，采样时也无需反射装箱。
                Type type = optionalRainSettings.GetType();
                readWindDirection = ReadFloat(optionalRainSettings, type.GetField("windDirection"));
                readWindStrength = ReadFloat(optionalRainSettings, type.GetField("windStrength"));
                rainField = type.GetField("rainIntensity");
                readRain = ReadFloat(optionalRainSettings, rainField);
                var property = optionalRainWetness.GetType().GetProperty("Wetness");
                readWetness = (Func<float>)property?.GetMethod?.CreateDelegate(typeof(Func<float>), optionalRainWetness);
            }
            catch (Exception e)
            {
                readWindDirection = readWindStrength = readRain = readWetness = null;
                Debug.LogWarning("Optional RainLab binding unavailable: " + e.Message, this);
            }
        }

        private static Func<float> ReadFloat(MonoBehaviour owner, FieldInfo field)
        {
            if (field == null || field.FieldType != typeof(float))
                throw new InvalidOperationException("RainLab float parameter not found.");
            return Expression.Lambda<Func<float>>(Expression.Field(Expression.Constant(owner), field)).Compile();
        }

        public void SetLinked(bool on)
        {
            if (!grass || !wind || on == Linked || (on && !HasRainSource)) return;
            if (on)
            {
                savedWindAndWetness = new Vector4(wind.windDirection, wind.windSpeed, wind.windStrength, grass.wetness);
                savedRainAmount = grass.rainAmount;
            }
            else
            {
                wind.SetWind(savedWindAndWetness.x, savedWindAndWetness.y, savedWindAndWetness.z);
                grass.SetWetWeather(savedWindAndWetness.w, savedRainAmount);
            }
            Linked = on;
        }

        public void SetRainOn(bool raining)
        {
            if (rainField == null || !optionalRainSettings) return;
            if (!raining && LastRain > 0.001f) savedDensity = LastRain;
            rainField.SetValue(optionalRainSettings, raining ? savedDensity : 0f);
        }

        private void LateUpdate()
        {
            if (!Linked || !optionalRainSettings || !optionalRainWetness) return;
            float metersPerSecond = SourceStrength;
            // RainLab 用米/秒描述水平风速。草实验用映射速度推进相位、用归一化强度计算弯曲。
            wind.SetWind(SourceDirection, Mathf.Clamp(0.42f + metersPerSecond * 0.44f, 0.42f, 7f),
                metersPerSecond / 6.8f);
            grass.SetWetWeather(readWetness(), LastRain);
        }

        private void OnDisable() => SetLinked(false);
    }
}
