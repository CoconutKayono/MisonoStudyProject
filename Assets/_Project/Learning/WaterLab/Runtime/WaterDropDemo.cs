using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.WaterLab
{
    [RequireComponent(typeof(Rigidbody), typeof(WaterContactEmitter), typeof(MeshRenderer))]
    public sealed class WaterDropDemo : MonoBehaviour
    {
        [SerializeField] private WaterLabSurface water;
        [SerializeField, Min(0.5f)] private float releaseHeight = 2.3f;
        [SerializeField, Min(1f)] private float liftSpeed = 8.8f;
        private Rigidbody body;
        private MeshRenderer visual;
        private WaterContactEmitter contact;
        private Vector2 dropPoint;

        public void ConfigureScene(WaterLabSurface target) => water = target;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            visual = GetComponent<MeshRenderer>();
            contact = GetComponent<WaterContactEmitter>();
            dropPoint = new Vector2(body.position.x, body.position.z);
            body.isKinematic = true;
            visual.enabled = false;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.spaceKey.wasPressedThisFrame) Drop();
            if (keyboard.rKey.wasPressedThisFrame) Lift();
        }

        public void Drop()
        {
            if (!water) return;
            // 重投沿用同一个刚体与发波器，只重置位置、速度及接触状态。
            body.position = new Vector3(dropPoint.x, water.SurfaceLevel + releaseHeight, dropPoint.y);
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            contact.ResetContact();
            visual.enabled = true;
        }

        public void Lift()
        {
            if (!water || body.isKinematic || body.position.y >= water.SurfaceLevel) return;
            // 演示用向上速度，方便在同一点验证离水波；发波器也能接收任意其他刚体。
            body.linearVelocity = Vector3.up * liftSpeed;
        }
    }
}
