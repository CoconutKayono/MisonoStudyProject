using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Study.GrassLab
{
    public sealed class GrassLabPanel : MonoBehaviour
    {
        [SerializeField] private GrassController settings;
        [SerializeField] private GrassWindController wind;
        [SerializeField] private GrassInteraction contact;
        [SerializeField] private GrassLODController lod;
        [SerializeField] private GrassCameraRig cameraRig;
        [SerializeField] private GrassEnvironmentAdapter environment;

        private static readonly Color Panel = new Color(0.062f, 0.106f, 0.095f, 0.96f);
        private static readonly Color Rail = new Color(0.16f, 0.26f, 0.22f, 1f);
        private static readonly Color Ink = new Color(0.88f, 0.93f, 0.86f);
        private static readonly Color Accent = new Color(0.78f, 0.86f, 0.48f);
        private readonly RectTransform[] pages = new RectTransform[3];
        private readonly Slider[] linked = new Slider[4];
        private readonly Text[] linkedValues = new Text[4];
        private RectTransform panel;
        private Text rainCaption, linkCaption;
        private GameObject ownedEvent;
        private Font font;
        private float nextUiRead, palette = 0.5f;
        private int page;
        public bool Visible => panel && panel.gameObject.activeSelf;

        public void Configure(GrassController grass, GrassWindController flow, GrassInteraction interaction,
            GrassLODController distances, GrassCameraRig rig, GrassEnvironmentAdapter weather)
        {
            settings = grass; wind = flow; contact = interaction; lod = distances; cameraRig = rig; environment = weather;
        }

        private void Start()
        {
            if (!settings || !wind || !contact || !lod || !cameraRig) return;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("Grass Lab HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 900);
            scaler.matchWidthOrHeight = 0.6f;
            if (!EventSystem.current)
            {
                ownedEvent = new GameObject("Grass Lab UI Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                ownedEvent.transform.SetParent(transform, false);
                ownedEvent.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            panel = Box(canvas.transform, "Grass Controls", 18, 18, 278, 455, Panel);
            TextAt(panel, "Windward Meadow", 13, 10, 252, 28, 21, Ink).fontStyle = FontStyle.Bold;
            TextAt(panel, "WASD move   Space roll   Tab hide   F9 test", 14, 42, 255, 17, 11, Accent);
            ButtonAt(panel, "1 Close View", 13, 68, 121, 26, () => cameraRig.UseWide(false), out _);
            ButtonAt(panel, "2 Wide View", 140, 68, 124, 26, () => cameraRig.UseWide(true), out _);
            string[] labels = { "Grass", "Wind / Rain", "Contact / LOD" };
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                ButtonAt(panel, labels[i], 13 + i * 84, 103, 82, 25, () => Show(index), out _);
                pages[i] = Rect(panel, labels[i], 0, 133, 278, 314);
            }

            SliderAt(0, 0, "Grass Density", 0, 1, settings.density, v => settings.density = v);
            SliderAt(0, 1, "Grass Height", 0.35f, 1.8f, settings.height, v => settings.height = v);
            SliderAt(0, 2, "Grass Width", 0.45f, 1.8f, settings.width, v => settings.width = v);
            SliderAt(0, 3, "Grass Curvature", 0.05f, 1.9f, settings.curvature, v => settings.curvature = v);
            SliderAt(0, 4, "Grass Color", 0, 1, palette, SetColor);
            SliderAt(0, 5, "Color Variation", 0, 1, settings.colorVariation, v => settings.colorVariation = v);
            SliderAt(0, 6, "Grass Species Mix", 0, 1, settings.speciesMix, v => settings.speciesMix = v);

            SliderAt(1, 0, "Wind Direction", -180, 180, wind.windDirection, v => wind.windDirection = v, 0);
            SliderAt(1, 1, "Wind Speed", 0, 8, wind.windSpeed, v => wind.windSpeed = v, 1);
            SliderAt(1, 2, "Wind Strength", 0, 2, wind.windStrength, v => wind.windStrength = v, 2);
            SliderAt(1, 3, "Gust Strength", 0, 2, wind.gustStrength, v => wind.gustStrength = v);
            SliderAt(1, 4, "Gust Frequency", 0.05f, 2, wind.gustFrequency, v => wind.gustFrequency = v);
            SliderAt(1, 5, "Local Turbulence", 0, 1.5f, wind.localTurbulence, v => wind.localTurbulence = v);
            SliderAt(1, 6, "Wetness", 0, 1, settings.wetness, v => settings.wetness = v, 3);
            var rainLink = ButtonAt(pages[1], "Link RainLab", 13, 270, 123, 26,
                () => { environment.SetLinked(!environment.Linked); SyncWeather(); }, out linkCaption);
            var rainSwitch = ButtonAt(pages[1], "Stop Rain Source", 140, 270, 124, 26,
                () => { environment.SetRainOn(environment.LastRain <= 0.001f); SyncWeather(); }, out rainCaption);
            rainLink.interactable = rainSwitch.interactable = environment && environment.HasRainSource;

            SliderAt(2, 0, "Interaction Radius", 0.45f, 3, contact.interactionRadius, v => contact.interactionRadius = v);
            SliderAt(2, 1, "Bend Strength", 0, 1.5f, contact.bendStrength, v => contact.bendStrength = v);
            SliderAt(2, 2, "Recovery Speed", 0.2f, 5, contact.recoverySpeed, v => contact.recoverySpeed = v);
            SliderAt(2, 3, "LOD Distance", 0.55f, 1.65f, lod.lodDistance, v => lod.lodDistance = v);
            SliderAt(2, 4, "Shadow Distance", 0, 42, lod.shadowDistance, v => lod.shadowDistance = v);
            ButtonAt(pages[2], "Shadow Geometry: Medium", 13, 204, 251, 27, ToggleShadowQuality, out Text shadowLabel);
            shadowQualityLabel = shadowLabel;
            Show(0);
            SyncWeather();
        }

        private Text shadowQualityLabel;
        private void ToggleShadowQuality()
        {
            lod.highQualityShadows = !lod.highQualityShadows;
            shadowQualityLabel.text = lod.highQualityShadows ? "Shadow Geometry: Detailed" : "Shadow Geometry: Medium";
        }

        private void Update()
        {
            if (!panel) return;
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) SetVisible(!Visible);
            if (!Visible || page != 1 || Time.unscaledTime < nextUiRead) return;
            nextUiRead = Time.unscaledTime + 0.16f;
            SyncWeather();
        }

        private void OnDestroy()
        {
            if (ownedEvent) Destroy(ownedEvent);
        }

        public void SetVisible(bool visible)
        {
            if (panel) panel.gameObject.SetActive(visible);
        }

        private void Show(int index)
        {
            page = index;
            for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(i == index);
        }

        private void SetColor(float value)
        {
            palette = value;
            settings.grassColor = value < 0.5f
                ? Color.Lerp(new Color(0.25f, 0.67f, 0.40f), new Color(0.48f, 0.69f, 0.25f), value * 2f)
                : Color.Lerp(new Color(0.48f, 0.69f, 0.25f), new Color(0.77f, 0.72f, 0.33f), (value - 0.5f) * 2f);
        }

        private void SyncWeather()
        {
            bool isLinked = environment && environment.Linked;
            if (linkCaption) linkCaption.text = isLinked ? "RainLab Linked" : "Link RainLab";
            if (rainCaption && environment) rainCaption.text = environment.LastRain > 0.001f ? "Stop Rain Source" : "Start Rain Source";
            SetWeatherSlider(0, wind.windDirection, isLinked);
            SetWeatherSlider(1, wind.windSpeed, isLinked);
            SetWeatherSlider(2, wind.windStrength, isLinked);
            SetWeatherSlider(3, settings.wetness, isLinked);
        }

        private void SetWeatherSlider(int index, float value, bool isLinked)
        {
            var slider = linked[index];
            if (!slider) return;
            slider.interactable = !isLinked;
            if (Mathf.Abs(slider.value - value) < 0.006f) return;
            slider.SetValueWithoutNotify(value);
            linkedValues[index].text = value.ToString("0.00");
        }

        private void SliderAt(int p, int row, string name, float min, float max, float value,
            Action<float> set, int source = -1)
        {
            RectTransform root = pages[p];
            float y = 12 + row * 35;
            TextAt(root, name, 14, y, 197, 16, 12, Ink);
            Text number = TextAt(root, value.ToString("0.00"), 197, y, 63, 16, 12, Accent);
            number.alignment = TextAnchor.MiddleRight;
            var area = Box(root, name + " Slider", 14, y + 17, 248, 14, Color.clear);
            Box(area, "Track", 0, 5, 248, 3, Rail).GetComponent<Image>().raycastTarget = false;
            var handleArea = Rect(area, "Travel", 5, 0, 238, 14);
            var knob = Box(handleArea, "Knob", 0, 0, 9, 12, Accent);
            knob.anchorMin = new Vector2(0f, 0f);
            knob.anchorMax = new Vector2(0f, 1f);
            knob.pivot = new Vector2(0.5f, 0.5f);
            knob.anchoredPosition = Vector2.zero;
            knob.sizeDelta = new Vector2(9f, -2f);
            var slider = area.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.handleRect = knob;
            slider.targetGraphic = knob.GetComponent<Image>();
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => { set(v); number.text = v.ToString("0.00"); });
            if (source >= 0) { linked[source] = slider; linkedValues[source] = number; }
        }

        private Button ButtonAt(Transform parent, string name, float x, float y, float w, float h, Action press, out Text caption)
        {
            var body = Box(parent, name, x, y, w, h, Rail);
            var button = body.gameObject.AddComponent<Button>();
            button.targetGraphic = body.GetComponent<Image>();
            button.onClick.AddListener(() => press());
            caption = TextAt(body, name, 0, 0, w, h, 11, Ink);
            caption.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        private Text TextAt(Transform parent, string content, float x, float y, float w, float h, int size, Color color)
        {
            var label = Rect(parent, content, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.text = content;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            RectTransform owner = Rect(parent, name, x, y, w, h);
            owner.gameObject.AddComponent<Image>().color = color;
            return owner;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
