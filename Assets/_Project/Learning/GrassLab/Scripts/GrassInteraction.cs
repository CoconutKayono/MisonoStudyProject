using Unity.Profiling;
using UnityEngine;

namespace Study.GrassLab
{
    [DefaultExecutionOrder(12)]
    [DisallowMultipleComponent]
    public sealed class GrassInteraction : MonoBehaviour
    {
        internal static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("Grass Lab / Interaction Submit");
        public const int MaxSources = 8;
        private const int Size = 192;
        [SerializeField] private GrassGenerator generator;
        [SerializeField] private ComputeShader solver;
        [Range(0.45f, 3f)] public float interactionRadius = 1.68f;
        [Range(0, 1.5f)] public float bendStrength = 0.88f;
        [Range(0.2f, 5f)] public float recoverySpeed = 1.42f;

        private readonly Vector4[] sites = new Vector4[MaxSources];
        private readonly Vector4[] motion = new Vector4[MaxSources];
        private int pending, kernel;
        private RenderTexture front, back;
        public int ActiveSources { get; private set; }
        public Texture Field => front;
        public Vector4 Area { get; private set; }
        public long Bytes => front ? 2L * Size * Size * 8 : 0;

        public void Configure(GrassGenerator field, ComputeShader compute)
        {
            generator = field;
            solver = compute;
        }

        private void OnEnable()
        {
            if (!generator || !solver || !SystemInfo.supportsComputeShaders) { enabled = false; return; }
            Bounds box = generator.FieldBounds;
            Area = new Vector4(box.min.x, box.min.z, box.size.x, box.size.z);
            kernel = solver.FindKernel("AdvanceContact");
            front = Create("Grass Contact A");
            back = Create("Grass Contact B");
            ClearContact();
        }

        public void Offer(Vector3 position, Vector3 velocity, float radiusFactor, float pressure)
        {
            if (!isActiveAndEnabled || pending >= MaxSources || pressure <= 0 || bendStrength <= 0) return;
            float radius = interactionRadius * radiusFactor;
            if (position.x + radius < Area.x || position.x - radius > Area.x + Area.z ||
                position.z + radius < Area.y || position.z - radius > Area.y + Area.w) return;
            var planar = new Vector2(velocity.x, velocity.z);
            float speed = planar.magnitude;
            Vector2 heading = planar / Mathf.Max(0.001f, speed);
            sites[pending] = new Vector4(position.x, position.z, radius, Mathf.Clamp01(pressure));
            motion[pending++] = new Vector4(heading.x, heading.y, Mathf.Clamp01(speed / 6f), 0);
        }

        private void LateUpdate()
        {
            if (!front) return;
            using var scope = UpdateMarker.Auto();
            ActiveSources = pending;
            solver.SetInt("_GrassContactCount", pending);
            solver.SetVector("_GrassContactArea", Area);
            solver.SetVector("_GrassContactStep", new Vector4(Mathf.Min(0.10f, Time.deltaTime),
                bendStrength, recoverySpeed, 0));
            if (pending > 0)
            {
                solver.SetVectorArray("_GrassContactSites", sites);
                solver.SetVectorArray("_GrassContactMotion", motion);
            }
            solver.SetTexture(kernel, "_GrassContactPrevious", front);
            solver.SetTexture(kernel, "_GrassContactNext", back);
            solver.Dispatch(kernel, Size / 8, Size / 8, 1);
            (front, back) = (back, front);
            pending = 0;
        }

        public void ClearContact()
        {
            if (!front || !back) return;
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = front;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = back;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = old;
            pending = ActiveSources = 0;
        }

        private static RenderTexture Create(string name)
        {
            var texture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = name, enableRandomWrite = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            texture.Create();
            return texture;
        }

        private void OnDisable()
        {
            if (front) { front.Release(); Destroy(front); }
            if (back) { back.Release(); Destroy(back); }
            front = back = null;
            ActiveSources = pending = 0;
        }
    }
}
