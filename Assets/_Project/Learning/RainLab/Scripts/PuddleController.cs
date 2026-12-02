using UnityEngine;

namespace Study.RainLab
{
    [DisallowMultipleComponent]
    public sealed class PuddleController : MonoBehaviour
    {
        private const int Size = 128;
        private const int MaxPending = 24;
        private const float Tick = 1f / 90f;

        [SerializeField] private RainController weather;
        [SerializeField] private WetSurfaceController wetness;
        [SerializeField] private BoxCollider receiver;
        [SerializeField] private Texture2D depression;
        [SerializeField] private ComputeShader simulation;
        [SerializeField] private Vector2 center = new Vector2(3.95f, -9.15f);
        [SerializeField] private Vector2 areaSize = new Vector2(5.70f, 3.92f);
        [SerializeField, Range(0.45f, 1.65f)] private float waveSpeed = 1.28f;
        [SerializeField, Range(0.94f, 0.999f)] private float velocityRetention = 0.973f;
        [SerializeField, Range(0.2f, 2f)] private float impactStrength = 1.1f;

        private readonly Vector4[] impacts = new Vector4[MaxPending];
        private RenderTexture front;
        private RenderTexture back;
        private int pending;
        private int kernel;
        private float debt;
        private bool previouslyFilled;
        public float Fill { get; private set; }
        public int AcceptedImpacts { get; private set; }
        public long StateBytes => front ? 2L * Size * Size * 8 : 0L;
        public RenderTexture StateTexture => front;

        private static readonly int StateId = Shader.PropertyToID("_RainPuddleState");
        private static readonly int MaskId = Shader.PropertyToID("_RainPuddleMask");
        private static readonly int AreaId = Shader.PropertyToID("_RainPuddleArea");
        private static readonly int FillId = Shader.PropertyToID("_RainPuddleFill");

        public void Configure(RainController controller, WetSurfaceController wet, BoxCollider surface,
            Texture2D mask, ComputeShader compute)
        {
            weather = controller;
            wetness = wet;
            receiver = surface;
            depression = mask;
            simulation = compute;
        }

        private void OnEnable()
        {
            if (!simulation || !depression || !depression.isReadable || !SystemInfo.supportsComputeShaders)
            {
                Debug.LogError("RainLab puddle requires a readable mask and a compute shader.", this);
                enabled = false;
                return;
            }
            kernel = simulation.FindKernel("Advance");
            front = CreateState("Rain Puddle State A");
            back = CreateState("Rain Puddle State B");
            Shader.SetGlobalTexture(MaskId, depression);
            Shader.SetGlobalTexture(StateId, front);
            Shader.SetGlobalFloat(FillId, 0f);
            if (receiver && receiver.TryGetComponent(out Renderer floor))
            {
                // 场景组件保证接收范围即使在材质初次导入或换材质后也正确。
                var materialProperties = new MaterialPropertyBlock();
                floor.GetPropertyBlock(materialProperties);
                materialProperties.SetFloat("_PuddleReceiver", 1f);
                floor.SetPropertyBlock(materialProperties);
            }
        }

        // 只接收庭院顶面交点。CPU 和着色器读取同一张低洼贴图，水花落点与可见水膜对齐。
        public bool TryImpact(RaycastHit hit, Vector3 velocity)
        {
            if (!enabled || hit.collider != receiver || hit.normal.y < 0.8f || Fill <= 0.035f) return false;
            Vector2 origin = center - areaSize * 0.5f;
            Vector2 uv = (new Vector2(hit.point.x, hit.point.z) - origin) / areaSize;
            if (uv.x <= 0f || uv.x >= 1f || uv.y <= 0f || uv.y >= 1f) return false;
            float ground = depression.GetPixelBilinear(uv.x, uv.y).r;
            if (ground < (1f - Fill) * 0.70f + 0.055f) return false;
            if (pending < MaxPending)
            {
                float strength = Mathf.Clamp(-velocity.y * 0.00085f * impactStrength, 0.005f, 0.040f);
                impacts[pending++] = new Vector4(uv.x, uv.y, strength, 0.10f);
                AcceptedImpacts++;
            }
            return true;
        }

        private void LateUpdate()
        {
            if (!weather || !wetness || !front) return;
            Fill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.91f, wetness.Wetness)) *
                weather.puddleAmount;
            Vector2 origin = center - areaSize * 0.5f;
            Shader.SetGlobalVector(AreaId, new Vector4(origin.x, origin.y, areaSize.x, areaSize.y));
            Shader.SetGlobalFloat(FillId, Fill);
            if (Fill <= 0.003f)
            {
                if (previouslyFilled) { Clear(front); Clear(back); }
                previouslyFilled = false;
                debt = 0f;
                pending = 0;
                return;
            }
            previouslyFilled = true;
            debt = Mathf.Min(Tick * 4f, debt + Time.deltaTime);
            if (debt < Tick) return;

            // 二维波动方程的 CFL 条件由两个方向各自的米制像素间距决定。
            Vector2 c = new Vector2(waveSpeed * Tick * Size / areaSize.x, waveSpeed * Tick * Size / areaSize.y);
            float stability = Mathf.Max(1f, c.sqrMagnitude / 0.82f);
            simulation.SetVector("_PuddleStep", new Vector4(c.x * c.x / stability, c.y * c.y / stability,
                velocityRetention, (1f - Fill) * 0.70f));
            simulation.SetVector("_PuddleWorldSize", new Vector4(areaSize.x, areaSize.y, 0, 0));
            simulation.SetTexture(kernel, "_PuddleMask", depression);
            if (pending > 0) simulation.SetVectorArray("_PuddleImpacts", impacts);
            while (debt + 0.0000001f >= Tick)
            {
                simulation.SetInt("_PuddleImpactCount", pending);
                simulation.SetTexture(kernel, "_PuddleRead", front);
                simulation.SetTexture(kernel, "_PuddleWrite", back);
                simulation.Dispatch(kernel, Size / 8, Size / 8, 1);
                (front, back) = (back, front);
                debt -= Tick;
                pending = 0;
            }
            Shader.SetGlobalTexture(StateId, front);
        }

        private static RenderTexture CreateState(string label)
        {
            var image = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = label,
                enableRandomWrite = true,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            image.Create();
            Clear(image);
            return image;
        }

        private static void Clear(RenderTexture texture)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = texture;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = previous;
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(FillId, 0f);
            Shader.SetGlobalTexture(StateId, Texture2D.blackTexture);
            if (front) { front.Release(); Destroy(front); }
            if (back) { back.Release(); Destroy(back); }
            pending = 0;
            previouslyFilled = false;
            debt = 0f;
        }
    }
}
