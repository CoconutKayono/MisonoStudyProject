using UnityEngine;

namespace Study.GrassLab
{
    [DisallowMultipleComponent]
    public sealed class GrassInteractor : MonoBehaviour
    {
        [SerializeField] private GrassInteraction contact;
        [SerializeField] private GrassGenerator ground;
        [SerializeField] private Rigidbody body;
        [SerializeField, Range(0.2f, 2)] private float radiusFactor = 1f;
        [SerializeField, Range(0, 1)] private float pressure = 1f;
        [SerializeField, Range(0.1f, 2)] private float maxAirGap = 0.8f;
        private Vector3 last;

        public void Configure(GrassInteraction interaction, GrassGenerator field, Rigidbody rigidbodySource,
            float sizeFactor, float strength)
        {
            contact = interaction;
            ground = field;
            body = rigidbodySource;
            radiusFactor = sizeFactor;
            pressure = strength;
        }

        private void OnEnable() => last = transform.position;

        private void Update()
        {
            Vector3 current = body ? body.position : transform.position;
            Vector3 velocity = body ? body.linearVelocity :
                Vector3.ClampMagnitude((current - last) / Mathf.Max(Time.deltaTime, 0.0001f), 9f);
            last = current;
            if (!contact || !ground || (body && body.isKinematic)) return;
            if (!ground.TrySample(current.x, current.z, out float y, out _) ||
                current.y > y + maxAirGap || y < 0.04f) return;
            contact.Offer(current, velocity, radiusFactor, pressure);
        }
    }
}
