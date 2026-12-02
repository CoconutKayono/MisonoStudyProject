using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    public sealed class RainLabPanel : MonoBehaviour
    {
        [SerializeField] private RainController weather;
        private static readonly Color Ink = new Color(0.055f, 0.088f, 0.114f, 0.94f);
        private static readonly Color Raised = new Color(0.095f, 0.155f, 0.19f, 0.99f);
        private static readonly Color Pale = new Color(0.77f, 0.87f, 0.90f);
        private static readonly Color Accent = new Color(0.34f, 0.78f, 0.78f);
        private readonly Slider[] sliders = new Slider[10];
        private readonly Text[] amounts = new Text[10];
        private readonly Func<float>[] source = new Func<float>[10];
        private Font font;
        private RectTransform panel;
        private Text pauseCaption;
        private GameObject canvasObject;
        private GameObject eventObject;
        private float previousIntensity = 0.65f;
        public bool ControlsVisible => panel && panel.gameObject.activeSelf;
        public int ParameterCount => sliders.Length;

        public void Configure(RainController controller) => weather = controller;

        private void Start()
        {
            if (!weather) return;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvasObject = new GameObject("Rain Lab HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            var scaling = canvasObject.GetComponent<CanvasScaler>();
            scaling.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaling.referenceResolution = new Vector2(1440, 900);
            scaling.matchWidthOrHeight = 0.55f;
            if (!EventSystem.current)
            {
                eventObject = new GameObject("Rain Lab Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventObject.transform.SetParent(transform, false);
                eventObject.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            panel = Block(canvas.transform, "Controls", 18, 20, 256, 494, Ink);
            Label(panel, "Rain Courtyard", 14, 10, 223, 27, 21, Pale).fontStyle = FontStyle.Bold;
            Label(panel, "A/D orbit    W/S dolly    Tab hide    F9 test", 15, 41, 224, 18, 11, Accent);
            string[] presets = { "Light", "Moderate", "Heavy", "Storm" };
            for (int i = 0; i < presets.Length; i++)
            {
                RainPreset preset = (RainPreset)i;
                var button = MakeButton(panel, presets[i], 13 + i * 58, 69, 56, 24, out _);
                button.onClick.AddListener(() => ApplyPreset(preset));
            }

            Control(0, "Rain Intensity", 0, 1, () => weather.rainIntensity, v => weather.rainIntensity = v);
            Control(1, "Rain Speed", 6, 36, () => weather.rainSpeed, v => weather.rainSpeed = v);
            Control(2, "Wind Direction", -180, 180, () => weather.windDirection, v => weather.windDirection = v);
            Control(3, "Wind Strength", 0, 15, () => weather.windStrength, v => weather.windStrength = v);
            Control(4, "Drop Size", 0.45f, 2, () => weather.dropSize, v => weather.dropSize = v);
            Control(5, "Splash Intensity", 0, 2, () => weather.splashIntensity, v => weather.splashIntensity = v);
            Control(6, "Wetness Speed", 0, 0.8f, () => weather.wetnessSpeed, v => weather.wetnessSpeed = v);
            Control(7, "Drying Speed", 0, 0.8f, () => weather.dryingSpeed, v => weather.dryingSpeed = v);
            Control(8, "Puddle Amount", 0, 1, () => weather.puddleAmount, v => weather.puddleAmount = v);
            Control(9, "Fog Density", 0, 0.12f, () => weather.fogDensity, v => weather.fogDensity = v);
            MakeButton(panel, "Stop rain", 14, 450, 228, 27, out pauseCaption).onClick.AddListener(ToggleRain);
            Refresh();
        }

        public void SetVisible(bool visible)
        {
            if (panel) panel.gameObject.SetActive(visible);
        }

        public void ApplyPreset(RainPreset preset)
        {
            weather.ApplyPreset(preset);
            Refresh();
        }

        private void Update()
        {
            if (panel && Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
                SetVisible(!ControlsVisible);
        }

        private void OnDestroy()
        {
            if (canvasObject) Destroy(canvasObject);
            if (eventObject) Destroy(eventObject);
        }

        private void ToggleRain()
        {
            if (weather.rainIntensity > 0.001f)
            {
                previousIntensity = weather.rainIntensity;
                weather.rainIntensity = 0f;
            }
            else weather.rainIntensity = previousIntensity;
            Refresh();
        }

        private void Control(int index, string title, float min, float max, Func<float> read, Action<float> write)
        {
            float y = 106 + 34 * index;
            Label(panel, title, 15, y, 182, 16, 12, Pale);
            amounts[index] = Label(panel, "", 188, y, 53, 16, 12, Accent);
            amounts[index].alignment = TextAnchor.MiddleRight;
            RectTransform holder = Rect(panel, title + " Slider", 14, y + 17, 228, 14);
            Block(holder, "Rail", 0, 5, 228, 4, Raised).GetComponent<Image>().raycastTarget = false;
            var handleArea = Rect(holder, "Handle Area", 5, 0, 218, 14);
            var handle = Block(handleArea, "Handle", 0, 0, 10, 12, Accent);
            // Slider 会把非控制轴的锚点拉满。减去两像素让手柄居中在 14 像素轨道内。
            handle.anchorMin = new Vector2(0f, 0f);
            handle.anchorMax = new Vector2(0f, 1f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = new Vector2(10f, -2f);
            var slider = holder.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.handleRect = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = index == 2;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            // 排除游戏视图里非手柄部分无 UI hit 的情况，整条轨道都能点击。
            var hitArea = holder.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;
            sliders[index] = slider;
            source[index] = read;
            slider.onValueChanged.AddListener(value =>
            {
                write(value);
                amounts[index].text = Format(index, value);
                if (index == 0 && pauseCaption) pauseCaption.text = value > 0.001f ? "Stop rain" : "Resume rain";
            });
        }

        private void Refresh()
        {
            for (int i = 0; i < sliders.Length; i++)
            {
                if (!sliders[i]) continue;
                float value = source[i]();
                sliders[i].SetValueWithoutNotify(value);
                amounts[i].text = Format(i, value);
            }
            if (pauseCaption) pauseCaption.text = weather.rainIntensity > 0.001f ? "Stop rain" : "Resume rain";
        }

        private static string Format(int index, float value) => index == 2 ? value.ToString("0°") :
            index == 9 ? value.ToString("0.000") : value.ToString("0.00");

        private Button MakeButton(Transform parent, string caption, float x, float y, float w, float h, out Text text)
        {
            RectTransform body = Block(parent, caption, x, y, w, h, Raised);
            var button = body.gameObject.AddComponent<Button>();
            button.targetGraphic = body.GetComponent<Image>();
            text = Label(body, caption, 0, 0, w, h, 11, Pale);
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        private Text Label(Transform parent, string content, float x, float y, float w, float h, int size, Color color)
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

        private static RectTransform Block(Transform parent, string label, float x, float y, float w, float h, Color color)
        {
            RectTransform target = Rect(parent, label, x, y, w, h);
            var image = target.gameObject.AddComponent<Image>();
            image.color = color;
            return target;
        }

        private static RectTransform Rect(Transform parent, string label, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
