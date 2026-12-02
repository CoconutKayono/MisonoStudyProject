using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.WaterLab
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class WaterLabSurface : MonoBehaviour
    {
        // 与 WaterRipples.hlsl 的定长数组一致。每条记录是 X、Z、Time.time、波高（米）。
        public const int MaxRipples = 8;
        private static readonly int RippleSourcesId = Shader.PropertyToID("_RippleSources");
        private static readonly int RippleParamsId = Shader.PropertyToID("_RippleParams");
        private static readonly int RippleCountId = Shader.PropertyToID("_RippleCount");
        private static readonly int CausticStateId = Shader.PropertyToID("_WaterLabCausticState");
        private static readonly int WaveScaleId = Shader.PropertyToID("_WaveScale");
        private static readonly int WaveSpeedId = Shader.PropertyToID("_WaveSpeed");
        private static readonly int WaveHeightId = Shader.PropertyToID("_WaveHeight");

        [Header("Scene References")]
        [SerializeField] private Camera inputCamera;
        [SerializeField] private MeshCollider basin;
        [SerializeField] private MeshCollider rocks;
        [Header("Click Ripples")]
        [SerializeField] private bool clickEnabled = true;
        [SerializeField, Range(0.01f, 0.12f)] private float clickHeight = 0.088f;
        [SerializeField, Range(0.5f, 5f)] private float speed = 2.9f;
        [SerializeField, Range(0.25f, 1.2f)] private float wavelength = 0.64f;
        [SerializeField, Range(0.1f, 2f)] private float damping = 0.64f;
        [SerializeField, Range(1f, 8f)] private float lifetime = 4.5f;

        private readonly Vector4[] sources = new Vector4[MaxRipples];
        private MeshRenderer waterRenderer;
        private MaterialPropertyBlock properties;
        private MaterialPropertyBlock receiverProperties;
        private Renderer basinReceiver;
        private Renderer rockReceiver;
        private Vector4 causticState = new Vector4(float.NaN, 0f, 0f, 0f);
        private int count;
        private bool dirty;

        public float SurfaceLevel => transform.position.y;
        public int ActiveRippleCount => count;

        // 供场景生成器设置序列化引用。已有场景可直接在 Inspector 指派。
        public void ConfigureScene(Camera camera, MeshCollider basinCollider, MeshCollider rocksCollider)
        {
            inputCamera = camera;
            basin = basinCollider;
            rocks = rocksCollider;
        }

        private void OnEnable()
        {
            waterRenderer = GetComponent<MeshRenderer>();
            properties ??= new MaterialPropertyBlock();
            receiverProperties ??= new MaterialPropertyBlock();
            basinReceiver = basin ? basin.GetComponent<Renderer>() : null;
            rockReceiver = rocks ? rocks.GetComponent<Renderer>() : null;
            causticState.x = float.NaN;
            SyncCaustics();
            dirty = true;
            UploadRipples();
        }

        private void OnDisable()
        {
            count = 0;
            if (waterRenderer && properties != null)
                UploadRipples();
        }

        private void OnValidate() => dirty = true;

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (clickEnabled && mouse != null && mouse.leftButton.wasPressedThisFrame &&
                TryPickWater(mouse.position.ReadValue(), out Vector3 point))
                AddRipple(point, clickHeight);
        }

        private void LateUpdate()
        {
            SyncCaustics();
            // 只搬运存活的波源。没有 RT，也不需要创建列表或每帧发新数组。
            int write = 0;
            float now = Time.time;
            for (int i = 0; i < count; i++)
                if (now - sources[i].z < lifetime)
                    sources[write++] = sources[i];

            dirty |= count != write;
            count = write;
            if (dirty)
                UploadRipples();
        }

        public bool TryPickWater(Vector2 screenPosition, out Vector3 point)
        {
            point = default;
            if (!inputCamera || !inputCamera.pixelRect.Contains(screenPosition)) return false;
            Ray ray = inputCamera.ScreenPointToRay(screenPosition);
            // 交互使用平均水位，足以定位涟漪的世界 XZ，不把摄像机距离混入传播单位。
            var meanPlane = new Plane(Vector3.up, new Vector3(0f, SurfaceLevel, 0f));
            if (!meanPlane.Raycast(ray, out float distance) || distance > inputCamera.farClipPlane)
                return false;
            point = ray.GetPoint(distance);
            if (!ContainsWaterAt(point))
                return false;

            // 斜视时，仍可能有不在点正上方的岸石挡在鼠标与水之间。
            return !OpaqueHit(ray, Mathf.Max(0f, distance - 0.045f));
        }

        public bool ContainsWaterAt(Vector3 point)
        {
            if (!waterRenderer || !basin) return false;
            Bounds bounds = waterRenderer.bounds;
            if (point.x < bounds.min.x || point.x > bounds.max.x ||
                point.z < bounds.min.z || point.z > bounds.max.z)
                return false;
            // 从盆地上方开始竖直射线。若岸或石头在平均水面上，不能在那里发波。
            float startY = Mathf.Max(basin.bounds.max.y, rocks ? rocks.bounds.max.y : SurfaceLevel) + 1f;
            var ray = new Ray(new Vector3(point.x, startY, point.z), Vector3.down);
            return !OpaqueHit(ray, startY - SurfaceLevel + 0.025f) &&
                basin.Raycast(ray, out _, startY - basin.bounds.min.y + 1f);
        }

        private bool OpaqueHit(Ray ray, float length) =>
            (basin && basin.Raycast(ray, out _, length)) ||
            (rocks && rocks.Raycast(ray, out _, length));

        // 落物、动画事件等通过同一入口进入渲染。振幅为米，可用负值做退出时的反相环。
        public bool TryAddImpulse(Vector3 worldPoint, float waveHeight)
        {
            if (!isActiveAndEnabled || !ContainsWaterAt(worldPoint))
                return false;
            AddRipple(worldPoint, Mathf.Clamp(waveHeight, -0.13f, 0.13f));
            return true;
        }

        private void AddRipple(Vector3 point, float waveHeight)
        {
            if (count == MaxRipples)
            {
                // 满载时淘汰时间最早的波源，保留最近的交互反馈。通常每帧远少于 8 个。
                for (int i = 1; i < MaxRipples; i++)
                    sources[i - 1] = sources[i];
                count--;
            }
            sources[count++] = new Vector4(point.x, point.z, Time.time, waveHeight);
            dirty = true;
        }

        private void SyncCaustics()
        {
            Material material = waterRenderer.sharedMaterial;
            if (!material) return;
            // 读取水面材质作为波参数的唯一来源。仅在变化时更新两个接收面的 MPB。
            var state = new Vector4(SurfaceLevel, material.GetFloat(WaveScaleId),
                material.GetFloat(WaveSpeedId), material.GetFloat(WaveHeightId));
            if (state == causticState) return;
            causticState = state;
            SetCausticReceiver(basinReceiver);
            SetCausticReceiver(rockReceiver);
        }

        private void SetCausticReceiver(Renderer receiver)
        {
            if (!receiver) return;
            receiver.GetPropertyBlock(receiverProperties);
            receiverProperties.SetVector(CausticStateId, causticState);
            receiver.SetPropertyBlock(receiverProperties);
        }

        private void UploadRipples()
        {
            waterRenderer.GetPropertyBlock(properties);
            properties.SetVectorArray(RippleSourcesId, sources);
            properties.SetVector(RippleParamsId, new Vector4(speed, wavelength, damping, lifetime));
            properties.SetFloat(RippleCountId, count);
            waterRenderer.SetPropertyBlock(properties);
            dirty = false;
        }
    }
}
