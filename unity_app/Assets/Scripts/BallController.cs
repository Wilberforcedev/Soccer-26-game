using UnityEngine;

namespace FC2026
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class BallController : MonoBehaviour
    {
        [SerializeField] private float maxSpeed = 32f;
        [SerializeField] private float groundFriction = 0.985f;
        private Rigidbody body;
        private SphereCollider sphere;
        private CharacterController kicker;
        private float kickedAt;

        public Vector3 Position => body.position;
        public Vector3 Velocity => body != null ? body.linearVelocity : Vector3.zero;
        public bool IsMoving => Velocity.sqrMagnitude > 0.08f;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            sphere = GetComponent<SphereCollider>();
            body.mass = 0.43f;
            body.linearDamping = 0.08f;
            body.angularDamping = 0.12f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        public void ResetAt(Vector3 position)
        {
            RestoreKicker();
            body.position = position;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        public void Carry(Vector3 playerPosition, Vector3 direction, float pace)
        {
            // Skip the dribble correction during a fast rise or fall. Otherwise a nearby
            // player can pull a lofted pass sideways in flight.
            if (body.linearVelocity.y > 1.5f || body.linearVelocity.y < -1.5f)
                return;

            var offset = playerPosition + direction * .9f - body.position;
            offset.y = 0f;
            var horizontal = Vector3.ClampMagnitude(direction * pace + offset * 8f, pace + 2f);
            body.linearVelocity = horizontal + Vector3.up * body.linearVelocity.y;
        }

        public void Kick(Vector3 direction, float power, float lift = 0.08f, float curve = 0f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
                direction = transform.forward;
            direction.Normalize();
            var launch = direction * Mathf.Clamp(power, 0f, maxSpeed);
            launch.y = Mathf.Clamp(lift, 0f, 1f) * power;
            body.linearVelocity = launch;
            body.angularVelocity = Vector3.up * curve;
        }

        public void Pass(Vector3 target, float power = 12f)
        {
            var direction = target - transform.position;
            Kick(direction, power, 0.025f, 0.3f);
        }

        public void Shoot(Vector3 target, float power = 24f)
        {
            var direction = target - transform.position;
            Kick(direction, power, 0.18f, 1.2f);
        }

        // A pass back to midfield may cross the passer's own capsule. Let
        // the ball clear that player while it can still hit everyone else.
        public void LeaveFoot(CharacterController player)
        {
            RestoreKicker();
            kicker = player;
            kickedAt = Time.time;
            Physics.IgnoreCollision(sphere, kicker, true);
        }

        private void RestoreKicker()
        {
            if (kicker != null)
                Physics.IgnoreCollision(sphere, kicker, false);
            kicker = null;
        }

        private void OnDisable() => RestoreKicker();

        private void FixedUpdate()
        {
            if (body == null)
                return;
            if (kicker != null)
            {
                float elapsed = Time.time - kickedAt;
                bool clear = (body.position - kicker.transform.position).sqrMagnitude > 1.6f * 1.6f;
                // The timeout restores contact even if a blocked shot never clears the kicker.
                if (elapsed >= .6f || (elapsed >= .1f && clear))
                    RestoreKicker();
            }

            var velocity = body.linearVelocity;
            if (Mathf.Abs(velocity.y) > .15f)
                return;
            velocity.x *= groundFriction;
            velocity.z *= groundFriction;
            body.linearVelocity = velocity;
        }
    }
}
