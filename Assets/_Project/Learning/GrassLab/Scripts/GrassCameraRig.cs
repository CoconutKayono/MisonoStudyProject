using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.GrassLab
{
    [RequireComponent(typeof(Camera))]
    public sealed class GrassCameraRig : MonoBehaviour
    {
        [SerializeField] private Vector3 closePosition = new Vector3(9.85f, 5.14f, -17.9f);
        [SerializeField] private Vector3 closeLook = new Vector3(-0.34f, 0.94f, -1.30f);
        [SerializeField] private Vector3 widePosition = new Vector3(14f, 15f, -22.5f);
        [SerializeField] private Vector3 wideLook = new Vector3(-2.35f, 0.35f, -0.8f);
        public bool IsWide { get; private set; }

        public void UseWide(bool wide)
        {
            IsWide = wide;
            transform.position = wide ? widePosition : closePosition;
            transform.LookAt(wide ? wideLook : closeLook);
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.digit1Key.wasPressedThisFrame) UseWide(false);
            if (keys.digit2Key.wasPressedThisFrame) UseWide(true);
        }
    }
}
