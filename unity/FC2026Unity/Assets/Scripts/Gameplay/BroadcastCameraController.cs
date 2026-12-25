using UnityEngine;

namespace FC2026.Gameplay
{
    /// <summary>
    /// Broadcast-style match camera that anticipates play, frames the selected player
    /// and ball together, and widens slightly for fast or developing attacks.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BroadcastCameraController : MonoBehaviour
    {
        [SerializeField] private Vector3 broadcastOffset = new Vector3(0f, 22.5f, -30f);
        [SerializeField] private float positionSmooth = 4.5f;
        [SerializeField] private float rotationSmooth = 7f;
        [SerializeField] private float minFieldOfView = 40f;
        [SerializeField] private float maxFieldOfView = 54f;
        [SerializeField] private float ballLeadTime = 0.32f;
        [SerializeField] private float maximumLeadDistance = 7f;

        private Transform ball;
        private BallController matchBall;
        private Vector3 lookPoint;
        private Transform controlledPlayer;
        private Transform cinematicTarget;
        private Camera broadcastCamera;
        private Vector3 previousBallPosition;
        private Vector3 smoothedBallVelocity;
        private float cinematicUntil;
        private float cinematicStart;

        public void Configure(Transform ballTarget, Transform playerTarget)
        {
            ball = ballTarget;
            controlledPlayer = playerTarget;
            matchBall = ballTarget != null ? ballTarget.GetComponent<BallController>() : null;
            ResetView();
        }

        public void ResetView()
        {
            cinematicTarget = null;
            if (ball == null)
                return;

            previousBallPosition = ball.position;
            smoothedBallVelocity = Vector3.zero;
            FramePlay(0f, true);
        }

        public void SetControlledPlayer(Transform playerTarget)
        {
            controlledPlayer = playerTarget;
        }

        public void FocusCelebration(Transform scorer, float seconds = 2.4f)
        {
            if (scorer == null)
                return;

            cinematicTarget = scorer;
            // Allow the shot to hit the net before closing in on the scorer.
            cinematicStart = Time.time + 0.42f;
            cinematicUntil = cinematicStart + Mathf.Max(1.2f, seconds);
        }

        private void Awake()
        {
            broadcastCamera = GetComponent<Camera>();
            broadcastCamera.fieldOfView = 49f;
            broadcastCamera.nearClipPlane = 0.15f;
            broadcastCamera.farClipPlane = 350f;
        }

        private void LateUpdate()
        {
            if (ball == null)
                return;

            var travel = ball.position - previousBallPosition;
            // A relocation is a restart, never a high-speed clearance.
            if (travel.sqrMagnitude > 12f * 12f || (cinematicTarget != null && Time.time >= cinematicUntil))
            {
                ResetView();
                return;
            }
            previousBallPosition = ball.position;
            if (cinematicTarget != null && Time.time >= cinematicStart)
            {
                UpdateCelebrationCamera();
                return;
            }

            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            travel.y = 0f;
            smoothedBallVelocity = Vector3.Lerp(smoothedBallVelocity, travel / dt, 1f - Mathf.Exp(-5f * dt));
            FramePlay(dt, false);
        }

        private void FramePlay(float dt, bool snap)
        {
            var receiver = matchBall != null ? matchBall.IntendedReceiver : null;
            var support = receiver != null ? receiver.transform : controlledPlayer;
            var gap = support != null ? support.position - ball.position : Vector3.zero;
            gap.y = 0f;
            var lead = Vector3.ClampMagnitude(smoothedBallVelocity * ballLeadTime, maximumLeadDistance);
            if (receiver != null)
                lead = Vector3.Lerp(lead, gap * 0.45f, 0.75f);
            else
            {
                lead += Vector3.ClampMagnitude(gap * 0.24f, 3f);
                if (matchBall != null && matchBall.Owner != null)
                    lead.z += 4f * matchBall.Owner.TeamDirection;
            }

            var focus = ball.position + Vector3.ClampMagnitude(lead, receiver != null ? 10f : maximumLeadDistance);
            focus.y = 0.9f + Mathf.Clamp(ball.position.y * 0.25f, 0f, 3f);
            const float halfLength = PitchBoundary.PitchLength / 2f;
            var end = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfLength - 30f, halfLength - 16f, Mathf.Abs(ball.position.z)));
            var goal = new Vector3(0f, focus.y, Mathf.Sign(ball.position.z) * halfLength);
            focus = Vector3.Lerp(focus, goal, end * 0.5f);
            focus.z = Mathf.Clamp(focus.z, -halfLength, halfLength);
            focus.x = Mathf.Clamp(focus.x, -PitchBoundary.PitchWidth / 2f, PitchBoundary.PitchWidth / 2f);

            // Rise above the near penalty area without crossing the south stand canopy.
            var desired = focus + broadcastOffset;
            var lostDepth = Mathf.Max(0f, -54.5f - desired.z);
            desired.z += lostDepth;
            desired.y += lostDepth * 0.6f + Mathf.Min(gap.magnitude * 0.1f, 3f);
            transform.position = Vector3.Lerp(transform.position, desired, snap ? 1f : 1f - Mathf.Exp(-positionSmooth * dt));
            lookPoint = Vector3.Lerp(lookPoint, focus, snap ? 1f : 1f - Mathf.Exp(-rotationSmooth * dt));
            transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);

            var spread = Mathf.Max(gap.magnitude, end * Mathf.Abs(ball.position.x));
            var zoom = Mathf.Lerp(minFieldOfView, maxFieldOfView, Mathf.InverseLerp(2f, 30f, spread));
            zoom = Mathf.Min(maxFieldOfView, zoom + Mathf.Min(smoothedBallVelocity.magnitude * 0.12f, 3f));
            broadcastCamera.fieldOfView = Mathf.Lerp(broadcastCamera.fieldOfView, zoom, snap ? 1f : 1f - Mathf.Exp(-3f * dt));
        }

        private void UpdateCelebrationCamera()
        {
            var deltaTime = Time.deltaTime;
            var forward = cinematicTarget.forward;
            var side = cinematicTarget.right;
            var desired = cinematicTarget.position - forward * 5.2f + side * 2.2f + Vector3.up * 2.3f;
            transform.position = Vector3.Lerp(
                transform.position, desired, 1f - Mathf.Exp(-7.5f * deltaTime));

            var lookPoint = cinematicTarget.position + Vector3.up * 1.35f;
            var desiredRotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, desiredRotation, 1f - Mathf.Exp(-10f * deltaTime));
            broadcastCamera.fieldOfView = Mathf.Lerp(
                broadcastCamera.fieldOfView, 33f, 1f - Mathf.Exp(-7f * deltaTime));
        }
    }
}
