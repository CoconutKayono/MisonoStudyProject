using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.RainLab
{
    public sealed class RainCameraRig : MonoBehaviour
    {
        [SerializeField] private Vector3 pivot = new Vector3(0.8f, 0.22f, -1.9f);
        [SerializeField, Range(8, 80)] private float orbitRate = 24f;
        [SerializeField, Range(1, 12)] private float dollyRate = 6f;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            float spin = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float dolly = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            if (spin != 0f) transform.RotateAround(pivot, Vector3.up, spin * orbitRate * Time.deltaTime);
            if (dolly == 0f) return;
            Vector3 offset = transform.position - pivot;
            float distance = Mathf.Clamp(offset.magnitude - dolly * dollyRate * Time.deltaTime, 12f, 32f);
            transform.position = pivot + offset.normalized * distance;
            transform.LookAt(pivot);
        }
    }
}
