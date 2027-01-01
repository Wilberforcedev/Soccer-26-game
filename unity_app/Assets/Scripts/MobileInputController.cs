using System;
using UnityEngine;

namespace FC2026
{
    public sealed class MobileInputController : MonoBehaviour
    {
        private const float DeadZone = 0.1f;
        private int? stickPointer;
        private int? sprintPointer;
        private Vector2 keyboardMove;
        private Vector2 stickMove;
        private bool keyboardSprint;

        // A held stick takes priority even at its centre. Releasing that pointer
        // reveals any keyboard direction that is still held.
        public Vector2 Move => stickPointer.HasValue ? stickMove : keyboardMove;
        public bool SprintHeld => sprintPointer.HasValue || keyboardSprint;
        public event Action PassPressed;
        public event Action ShootPressed;
        public event Action TacklePressed;
        public event Action SwitchPlayerPressed;

        public void SetMove(Vector2 value) => keyboardMove = Vector2.ClampMagnitude(value, 1f);
        public void SetSprint(bool value) => keyboardSprint = value;
        public void PressPass() => PassPressed?.Invoke();
        public void PressShoot() => ShootPressed?.Invoke();
        public void PressTackle() => TacklePressed?.Invoke();
        public void PressSwitchPlayer() => SwitchPlayerPressed?.Invoke();

        // Pointer IDs can be negative for a mouse. Keep each finger on the
        // control it started on, even if it moves outside the control's bounds.
        public void BeginStick(int pointer, Vector2 offset)
        {
            if (stickPointer.HasValue || sprintPointer == pointer)
                return;

            stickPointer = pointer;
            DragStick(pointer, offset);
        }

        public void DragStick(int pointer, Vector2 offset)
        {
            if (stickPointer != pointer)
                return;

            stickMove = offset.sqrMagnitude <= DeadZone * DeadZone
                ? Vector2.zero
                : Vector2.ClampMagnitude(offset, 1f);
        }

        public void BeginSprint(int pointer)
        {
            if (!sprintPointer.HasValue && stickPointer != pointer)
                sprintPointer = pointer;
        }

        public void ReleasePointer(int pointer)
        {
            if (stickPointer == pointer)
            {
                stickPointer = null;
                stickMove = Vector2.zero;
            }
            if (sprintPointer == pointer)
                sprintPointer = null;
        }

        public void ResetInput()
        {
            stickPointer = null;
            sprintPointer = null;
            keyboardMove = stickMove = Vector2.zero;
            keyboardSprint = false;
        }

        private void OnDisable() => ResetInput();
    }
}
