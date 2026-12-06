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
        private Transform controlledPlayer;
        private Transform cinematicTarget;
        private Camera broadcastCamera;
        private Vector3 previousBallPosition;
        private Vector3 smoothedBallVelocity;
        private float cinematicUntil;

        public void Configure(Transform ballTarget, Transform playerTarget)
        {
            ball = ballTarget;
            controlledPlayer = playerTarget;
            previousBallPosition = ballTarget != null ? ballTarget.position : Vector3.zero;
            smoothedBallVelocity = Vector3.zero;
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
            cinematicUntil = Time.time + Mathf.Max(1.2f, seconds);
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

            var deltaTime = Time.deltaTime;
            if (deltaTime > 0f)
            {
                var measuredVelocity = (ball.position - previousBallPosition) / deltaTime;
                smoothedBallVelocity = Vector3.Lerp(
                    smoothedBallVelocity,
                    measuredVelocity,
                    1f - Mathf.Exp(-5f * deltaTime));
            }
            previousBallPosition = ball.position;

            if (cinematicTarget != null && Time.time < cinematicUntil)
            {
                UpdateCelebrationCamera();
                return;
            }

            if (Time.time >= cinematicUntil)
                cinematicTarget = null;

            var focus = ball.position;
            if (controlledPlayer != null)
                focus = Vector3.Lerp(ball.position, controlledPlayer.position, 0.24f);

            // Give the camera a small look-ahead so a fast pass or clearance stays in frame.
            var lead = Vector3.ClampMagnitude(smoothedBallVelocity * ballLeadTime, maximumLeadDistance);
            lead.y = Mathf.Clamp(lead.y, -1.5f, 2.5f);
            focus += lead;

            var playerBallSeparation = controlledPlayer == null
                ? 0f
                : Vector3.Distance(ball.position, controlledPlayer.position);
            var ballSpeed = smoothedBallVelocity.magnitude;
            var dynamicHeight = Mathf.Clamp((playerBallSeparation - 12f) * 0.08f, 0f, 3f) +
                                Mathf.Clamp(ballSpeed * 0.08f, 0f, 2f);

            // Keep the broadcast angle on the touchline while allowing play to travel
            // through the full length of the regulation pitch.
            var desired = new Vector3(
                Mathf.Clamp(focus.x * 0.55f, -22f, 22f),
                broadcastOffset.y + dynamicHeight,
                Mathf.Clamp(focus.z * 0.46f + broadcastOffset.z, -58f, 30f));

            transform.position = Vector3.Lerp(
                transform.position, desired, 1f - Mathf.Exp(-positionSmooth * deltaTime));

            var lookPoint = new Vector3(focus.x * 0.6f, 0.9f, focus.z * 0.9f + 7f);
            var desiredRotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, desiredRotation, 1f - Mathf.Exp(-rotationSmooth * deltaTime));

            var distanceZoom = Mathf.Lerp(minFieldOfView, maxFieldOfView,
                Mathf.InverseLerp(2f, 30f, playerBallSeparation));
            var paceZoom = Mathf.Clamp(ballSpeed * 0.12f, 0f, 3f);
            var targetFov = Mathf.Clamp(distanceZoom + paceZoom, minFieldOfView, maxFieldOfView);
            broadcastCamera.fieldOfView = Mathf.Lerp(
                broadcastCamera.fieldOfView, targetFov, 1f - Mathf.Exp(-3f * deltaTime));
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
