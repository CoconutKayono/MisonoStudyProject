using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.GrassLab
{
    [DefaultExecutionOrder(-10)]
    public sealed class GrassTestActors : MonoBehaviour
    {
        [SerializeField] private GrassGenerator ground;
        [SerializeField] private Transform walker;
        [SerializeField] private Rigidbody sphere;
        [SerializeField] private Camera view;
        [SerializeField, Range(1, 8)] private float speed = 3.45f;
        private float automaticTime;
        private Vector3 initialWalker, initialSphere;
        private Quaternion initialWalkerRotation, initialSphereRotation;
        public bool AutoWalk { get; set; }
        public Vector3 WalkerPosition => walker ? walker.position : Vector3.zero;
        public Rigidbody RollingBody => sphere;

        public void Configure(GrassGenerator field, Transform player, Rigidbody ball, Camera camera)
        {
            ground = field;
            walker = player;
            sphere = ball;
            view = camera;
        }

        private void Awake()
        {
            if (walker) { initialWalker = walker.position; initialWalkerRotation = walker.rotation; }
            if (sphere) { initialSphere = sphere.position; initialSphereRotation = sphere.rotation; }
        }

        public void ResetDemonstration()
        {
            automaticTime = 0f;
            if (walker) walker.SetPositionAndRotation(initialWalker, initialWalkerRotation);
            if (!sphere) return;
            if (!sphere.isKinematic)
            {
                sphere.linearVelocity = Vector3.zero;
                sphere.angularVelocity = Vector3.zero;
            }
            sphere.isKinematic = true;
            sphere.position = initialSphere;
            sphere.rotation = initialSphereRotation;
        }

        private void Update()
        {
            if (!walker || !ground) return;
            Keyboard key = Keyboard.current;
            if (key != null && key.spaceKey.wasPressedThisFrame) RollSphere();
            if (AutoWalk)
            {
                automaticTime += Time.deltaTime;
                float a = automaticTime * 0.72f;
                Move(new Vector3(2.5f - 3.3f * Mathf.Sin(a), 0, -13.35f + Mathf.Sin(a * 0.68f) * 1.65f));
                return;
            }
            if (key == null) return;
            Vector2 input = new Vector2((key.dKey.isPressed ? 1 : 0) - (key.aKey.isPressed ? 1 : 0),
                (key.wKey.isPressed ? 1 : 0) - (key.sKey.isPressed ? 1 : 0));
            if (input.sqrMagnitude <= 0) return;
            // 输入随视角投影到地面，不随俯仰产生升降。
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 motion = Vector3.ClampMagnitude(side * input.x + forward * input.y, 1f);
            Move(walker.position + motion * speed * Time.deltaTime);
        }

        private void Move(Vector3 goal)
        {
            if (!ground.TrySample(goal.x, goal.z, out float y, out Vector3 n) || y < 0.10f || n.y < 0.72f)
                return;
            Vector3 travel = Vector3.ProjectOnPlane(goal - walker.position, Vector3.up);
            if (travel.sqrMagnitude > 0.00001f)
                walker.rotation = Quaternion.Slerp(walker.rotation, Quaternion.LookRotation(travel), 12f * Time.deltaTime);
            walker.position = new Vector3(goal.x, y, goal.z);
        }

        public void RollSphere()
        {
            if (!sphere || !ground.TrySample(5.8f, -16f, out float y, out _)) return;
            sphere.position = new Vector3(5.8f, y + 0.51f, -16f);
            sphere.isKinematic = false;
            Vector3 velocity = new Vector3(-7.0f, 0.10f, 2.8f);
            sphere.linearVelocity = velocity;
            sphere.angularVelocity = Vector3.Cross(Vector3.up, velocity) / 0.43f;
        }
    }
}
