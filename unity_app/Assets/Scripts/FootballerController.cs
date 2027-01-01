using UnityEngine;

namespace FC2026
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FootballerController : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 4.2f;
        [SerializeField] private float sprintSpeed = 7.2f;
        [SerializeField] private float acceleration = 18f;
        [SerializeField] private Transform ballContact;
        [SerializeField] private float controlRadius = 1.45f;
        private CharacterController motor;
        private MobileInputController input;
        private Vector3 currentVelocity;
        private float actionCooldown;

        public PlayerData Player { get; private set; }
        public bool IsUserControlled { get; set; }

        public void Initialize(PlayerData player, MobileInputController mobileInput = null)
        {
            Player = player;
            input = mobileInput;
            IsUserControlled = input != null;
        }

        public void ResetAt(Vector3 position, Vector3 facing)
        {
            currentVelocity = Vector3.zero;
            actionCooldown = 0f;
            motor.enabled = false;
            transform.position = position;
            transform.forward = facing;
            motor.enabled = true;
        }

        private void Awake() => motor = GetComponent<CharacterController>();

        private void Update()
        {
            actionCooldown -= Time.deltaTime;
            bool hasInput = IsUserControlled && input != null;
            var move = hasInput ? input.Move : Vector2.zero;
            var desired = new Vector3(move.x, 0f, move.y);
            var speed = hasInput && input.SprintHeld ? sprintSpeed : walkSpeed;
            currentVelocity = Vector3.MoveTowards(currentVelocity, desired * speed, acceleration * Time.deltaTime);
            if (currentVelocity.sqrMagnitude > 0.04f)
                transform.forward = Vector3.Slerp(transform.forward, currentVelocity.normalized, 12f * Time.deltaTime);
            var step = currentVelocity * Time.deltaTime;
            var position = transform.position;
            // Clamp the destination, then convert it back to a displacement for Move.
            // This lets a diagonal run continue along the touchline.
            step.x = Mathf.Clamp(position.x + step.x, -ArenaBoundary.HalfWidth, ArenaBoundary.HalfWidth) - position.x;
            step.z = Mathf.Clamp(position.z + step.z, -ArenaBoundary.HalfLength, ArenaBoundary.HalfLength) - position.z;
            motor.Move(step + Physics.gravity * Time.deltaTime);
        }

        public bool CanControlBall(BallController ball)
        {
            if (ball == null)
                return false;
            var contact = ballContact != null ? ballContact.position : transform.position;
            return Vector3.Distance(ball.transform.position, contact) <= controlRadius;
        }

        // The cooldown gates dribbling too. Otherwise Carry could pull a pass back
        // toward the player on the very next step.
        public bool CanKick(BallController ball) => actionCooldown <= 0f && CanControlBall(ball);

        public void Dribble(BallController ball)
        {
            if (!IsUserControlled || !CanKick(ball))
                return;

            var direction = currentVelocity.sqrMagnitude > .04f ? currentVelocity.normalized : transform.forward;
            ball.Carry(transform.position, direction, currentVelocity.magnitude);
        }

        public void Pass(BallController ball, Vector3 target)
        {
            if (!CanKick(ball))
                return;

            float distance = Vector3.Distance(ball.Position, target);
            ball.Pass(target, Mathf.Clamp(6f + .86f * distance, 9f, 31f));
            ball.LeaveFoot(motor);
            actionCooldown = .25f;
        }

        public void Shoot(BallController ball, Vector3 target)
        {
            if (!CanKick(ball))
                return;

            ball.Shoot(target);
            ball.LeaveFoot(motor);
            actionCooldown = .45f;
        }
    }
}
