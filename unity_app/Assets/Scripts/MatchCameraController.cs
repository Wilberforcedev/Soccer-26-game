using UnityEngine;

namespace FC2026
{
    public sealed class MatchCameraController : MonoBehaviour
    {
        public enum CameraMode { Broadcast, FollowPlayer, GoalReplay }
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform followTarget;
        [SerializeField] private BallController ball;
        [SerializeField] private CameraMode mode = CameraMode.Broadcast;
        [SerializeField] private float smooth = 5f;

        public void Configure(Camera cameraToUse, BallController matchBall)
        {
            targetCamera = cameraToUse;
            ball = matchBall;
        }
        public void SetMode(CameraMode next) => mode = next;
        public void SetFollowTarget(Transform target) => followTarget = target;

        private void LateUpdate()
        {
            if (targetCamera == null || ball == null)
                return;
            var target = mode == CameraMode.FollowPlayer && followTarget != null ? followTarget.position : ball.transform.position;
            // Keep both ends of a pass in view as control moves to the receiver.
            var zoom = 1f;
            if (mode == CameraMode.Broadcast && followTarget != null)
            {
                var separation = followTarget.position - target;
                target += separation * .5f;
                // Once the gap exceeds 15 units, zoom moves the camera farther away.
                // The field of view stays constant throughout a long pass.
                zoom = Mathf.Clamp(1f + (separation.magnitude - 15f) / 36f, 1f, 2.8f);
            }
            var desiredPosition = mode == CameraMode.Broadcast
                ? target + new Vector3(0f, 22f, -25f) * zoom
                : target + new Vector3(0f, 8f, -10f);
            var cameraTransform = targetCamera.transform;
            var step = smooth * Time.deltaTime;
            cameraTransform.position = Vector3.Lerp(cameraTransform.position, desiredPosition, step);
            var lookPoint = target + Vector3.up * 0.35f;
            var desiredRotation = Quaternion.LookRotation(lookPoint - cameraTransform.position);
            cameraTransform.rotation = Quaternion.Slerp(cameraTransform.rotation, desiredRotation, step);
        }
    }
}
