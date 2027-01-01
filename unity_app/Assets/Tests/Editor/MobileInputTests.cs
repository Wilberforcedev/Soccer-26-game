using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class MobileInputTests
    {
        private MobileInputController input;

        [SetUp]
        public void CreateController()
        {
            input = new GameObject("Input test").AddComponent<MobileInputController>();
        }

        [TearDown]
        public void DestroyController() => Object.DestroyImmediate(input.gameObject);

        [Test]
        public void MovingAndSprintingUseIndependentFingers()
        {
            input.BeginStick(3, new Vector2(.6f, .8f));
            input.BeginSprint(4);
            input.ReleasePointer(4);
            Assert.That(input.SprintHeld, Is.False);
            Assert.That(input.Move.y, Is.EqualTo(.8f).Within(.001f));

            input.BeginSprint(5);
            input.ReleasePointer(3);
            Assert.That(input.Move.sqrMagnitude, Is.Zero);
            Assert.That(input.SprintHeld, Is.True);
        }

        [Test]
        public void OtherTouchesCannotStealOrCancelTheStick()
        {
            input.BeginStick(7, new Vector2(0, 1));
            input.BeginStick(9, new Vector2(1, 0));
            input.DragStick(9, new Vector2(-1, 0));
            input.ReleasePointer(9);
            input.BeginSprint(7);
            Assert.That(input.Move.y, Is.EqualTo(1f));
            Assert.That(input.SprintHeld, Is.False);
        }

        [Test]
        public void MouseDragIgnoresSmallJitterAndClampsDiagonalSpeed()
        {
            input.BeginStick(-1, new Vector2(.05f, .05f));
            Assert.That(input.Move.sqrMagnitude, Is.Zero);
            input.DragStick(-1, new Vector2(3, -4));
            Assert.That(input.Move.x, Is.EqualTo(.6f).Within(.001f));
            Assert.That(input.Move.y, Is.EqualTo(-.8f).Within(.001f));
            input.ReleasePointer(-1);
            Assert.That(input.Move.sqrMagnitude, Is.Zero);
        }

        [Test]
        public void ResetCancelsHeldControlsAndIgnoresStaleDrags()
        {
            input.SetMove(new Vector2(1, 0));
            input.SetSprint(true);
            input.BeginStick(0, new Vector2(0, 1));
            input.BeginSprint(1);
            // A pause can clear the controls before the finger lifts. A late drag from
            // that press must stay inert until a new press claims the pointer.
            input.ResetInput();
            input.DragStick(0, new Vector2(-1, 0));
            Assert.That(input.Move.sqrMagnitude, Is.Zero);
            Assert.That(input.SprintHeld, Is.False);

            input.BeginStick(0, new Vector2(-1, 0));
            Assert.That(input.Move.x, Is.EqualTo(-1f));
        }

        [Test]
        public void ReleasingTheStickRestoresTheHeldKeyboardDirection()
        {
            input.SetMove(new Vector2(1, 0));
            input.BeginStick(6, new Vector2(-1, 0));
            Assert.That(input.Move.x, Is.EqualTo(-1f));
            input.ReleasePointer(6);
            Assert.That(input.Move.x, Is.EqualTo(1f));
        }
    }
}
