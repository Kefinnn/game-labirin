using UnityEngine;

namespace LabirinLompat
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class PlayerMotor : MonoBehaviour
    {
        public Transform visualDirection;
        public Animator animator;
        public LayerMask groundMask;
        public float moveSpeed = 3f;
        public float acceleration = 22f;
        public float jumpSpeed = 4.2f;
        public float groundRadius = 0.14f;
        public float groundOffset = 0.10f;
        public bool CanMove { get; private set; } = true;
        public bool Grounded { get; private set; }
        private Rigidbody body;
        private Vector2 input;
        private float jumpRequestUntil = -1f;
        private float ignoreGroundUntil = -1f;
        private Vector3 spawnPosition;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            spawnPosition = transform.position;
        }

        void Update()
        {
            input = Vector2.zero;
            if (CanMove)
            {
                float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
                        - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
                float z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0)
                        - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
                input = Vector2.ClampMagnitude(new Vector2(x, z), 1f);
                if (Input.GetKeyDown(KeyCode.Space)) jumpRequestUntil = Time.time + 0.12f;
                if (Input.GetKeyDown(KeyCode.R)) Respawn();
            }
            Vector3 direction = new Vector3(input.x, 0, input.y);
            if (visualDirection != null && direction.sqrMagnitude > 0.01f)
                visualDirection.rotation = Quaternion.Slerp(visualDirection.rotation,
                    Quaternion.LookRotation(direction), 15f * Time.deltaTime);
            if (animator != null)
            {
                Vector3 v = body.velocity;
                animator.SetFloat("Speed", CanMove ? new Vector2(v.x, v.z).magnitude : 0f);
                animator.SetBool("Grounded", !CanMove || Grounded);
            }
        }

        void FixedUpdate()
        {
            if (!CanMove) return;
            Grounded = Time.time >= ignoreGroundUntil && body.velocity.y <= 0.2f &&
                Physics.CheckSphere(body.position + Vector3.up * groundOffset,
                    groundRadius, groundMask, QueryTriggerInteraction.Ignore);
            Vector3 planar = new Vector3(body.velocity.x, 0f, body.velocity.z);
            Vector3 target = new Vector3(input.x, 0f, input.y) * moveSpeed;
            Vector3 change = Vector3.ClampMagnitude((target - planar) / Time.fixedDeltaTime,
                acceleration * (Grounded ? 1f : 0.6f));
            body.AddForce(change, ForceMode.Acceleration);
            if (Grounded && Time.time <= jumpRequestUntil)
            {
                body.AddForce(Vector3.up * (jumpSpeed - body.velocity.y), ForceMode.VelocityChange);
                Grounded = false;
                ignoreGroundUntil = Time.time + 0.15f;
                jumpRequestUntil = -1f;
            }
            if (body.position.y < -4f) Respawn();
        }

        public void SetCanMove(bool value)
        {
            CanMove = value;
            input = Vector2.zero;
            jumpRequestUntil = -1f;
            if (!value)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = !value;
        }

        public void Respawn()
        {
            body.position = spawnPosition;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            jumpRequestUntil = -1f;
            ignoreGroundUntil = Time.time + 0.1f;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * groundOffset, groundRadius);
        }
    }
}
