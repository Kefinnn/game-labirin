using UnityEngine;

namespace LabirinLompat
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public class GateController : MonoBehaviour
    {
        public float liftHeight = 2.85f;
        public float duration = 1.2f;
        public bool IsFullyOpen { get; private set; }
        private Rigidbody body;
        private Vector3 closedPosition;
        private bool opening;
        private float elapsed;
        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            closedPosition = body.position;
        }
        public void OpenGate()
        {
            if (!IsFullyOpen) opening = true;
        }
        void FixedUpdate()
        {
            if (!opening || IsFullyOpen) return;
            elapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
            body.MovePosition(closedPosition + Vector3.up * (Mathf.SmoothStep(0, 1, t) * liftHeight));
            if (t >= 1f)
            {
                IsFullyOpen = true;
                GetComponent<BoxCollider>().enabled = false;
            }
        }
    }
}
