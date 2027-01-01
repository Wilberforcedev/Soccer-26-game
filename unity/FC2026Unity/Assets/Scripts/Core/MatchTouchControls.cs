using UnityEngine;

namespace FC2026.Core
{
    public enum MatchControl
    {
        Stick, Radar, Pause, Shoot, Pass, Tackle, Through, Press, Sprint, Switch,
        Chip, Cross, Finesse, Shield, Low, Jockey, Dink, Run, Follow, Deliver, Avoid, CornerShield, Count
    }

    public enum TouchContext { LooseBall, Defending, Carrying, Supporting, Corner }

    // GUI coordinates (origin at the top left). Each control owns the finger that
    // started there. Reordering touches or dragging onto a neighbour cannot retarget it.
    public sealed class MatchTouchControls
    {
        private struct Contact
        {
            public Rect Area;
            public int? Finger;
            public int? PreviousFinger;
            public bool Inside;
            public bool Tapped;
            public bool Canceled;
        }

        private readonly Contact[] contacts = new Contact[(int)MatchControl.Count];
        private Rect safe;
        private float radius;
        public Vector2 StickCenter { get; private set; }
        public Vector2 StickOffset { get; private set; }
        public float ActionSize { get; private set; }
        public Rect Area(MatchControl control) => contacts[(int)control].Area;
        public bool Held(MatchControl control) => contacts[(int)control].Finger.HasValue;
        public bool Tapped(MatchControl control) => contacts[(int)control].Tapped;
        public bool Canceled(MatchControl control) => contacts[(int)control].Canceled;

        // A tap only fires if released inside its button. Holds and charges
        // remain active while the thumb drifts outside.
        public bool Highlighted(MatchControl control)
        {
            if (!Held(control))
                return false;
            return control switch
            {
                MatchControl.Radar or MatchControl.Pause or MatchControl.Tackle or MatchControl.Through or
                MatchControl.Switch or MatchControl.Chip or MatchControl.Finesse or MatchControl.Low or
                MatchControl.Run or MatchControl.Follow or MatchControl.Deliver => contacts[(int)control].Inside,
                _ => true
            };
        }

        // The camera looks north in both halves. Only drawing uses downward-positive Y.
        public Vector2 Move => radius > 0f ? new Vector2(StickOffset.x, -StickOffset.y) / radius : Vector2.zero;

        public static Rect Scoreboard(Rect safe)
        {
            float width = Mathf.Min(Mathf.Clamp(safe.width * .62f, 320f, 720f), Mathf.Max(0f, safe.width - 24f));
            return new Rect(safe.center.x - width * .5f, safe.y + 8f, width, Mathf.Clamp(safe.height * .115f, 78f, 102f));
        }

        public static Rect PauseButton(Rect safe)
        {
            float size = Mathf.Clamp(safe.height * .08f, 42f, 56f);
            return new Rect(safe.xMax - size - 12f, safe.y + 12f, size, size);
        }

        public void Reset()
        {
            System.Array.Clear(contacts, 0, contacts.Length);
            StickOffset = Vector2.zero;
            ActionSize = 0f;
        }

        // Keep the steering thumb and sprint when switching manually. A charge
        // or tap meant for the previous player must not fire on the next one.
        public void CancelActions()
        {
            for (int i = (int)MatchControl.Shoot; i < contacts.Length; i++)
            {
                if (i == (int)MatchControl.Sprint)
                    continue;
                contacts[i].Finger = contacts[i].PreviousFinger = null;
                contacts[i].Tapped = false;
            }
        }

        public void BeginFrame(Rect safeArea, float stickRadius, Rect radarButton,
            TouchContext context, bool crossAvailable = false, bool canQueueFinish = false)
        {
            safe = safeArea;
            radius = stickRadius;
            StickCenter = new Vector2(safe.x + radius + 28f, safe.yMax - radius - 30f);
            StickOffset = Vector2.zero;
            for (int i = 0; i < contacts.Length; i++)
                contacts[i] = new Contact { PreviousFinger = contacts[i].Finger };

            contacts[(int)MatchControl.Radar].Area = radarButton;
            var pause = PauseButton(safe);
            if (context != TouchContext.Corner)
                contacts[(int)MatchControl.Pause].Area = pause;

            // Two columns below Pause, with the last two skills beside the bottom
            // rows. This keeps the top action clear of Pause on a 320px-high screen.
            float height = safe.yMax - 12f - (pause.yMax + 8f);
            var board = Scoreboard(safe);
            float width = safe.xMax - 16f - board.xMax;
            bool compact = width < 42f * 2.1f;
            // When there is no space beside the score, move the fifth row into
            // the third column and keep the entire grid below the player strip.
            float fit = compact ? (safe.yMax - 64f - board.yMax) / 4.3f : Mathf.Min(height / 5.4f, width / 2.1f);
            ActionSize = Mathf.Max(0f, Mathf.Min(Mathf.Clamp(safe.height * .105f, 52f, 88f), fit));

            if (context == TouchContext.Corner)
            {
                Place(MatchControl.Deliver, 0, 0);
                Place(MatchControl.Avoid, 1, 0);
                Place(MatchControl.CornerShield, 0, 1);
                return;
            }

            bool defending = context == TouchContext.Defending;
            bool carrying = context == TouchContext.Carrying;
            Place(MatchControl.Shoot, 0, 0);
            Place(MatchControl.Pass, 1, 0);
            Place(MatchControl.Tackle, 0, 1);
            Place(defending ? MatchControl.Press : MatchControl.Through, 1, 1);
            Place(MatchControl.Sprint, 0, 2);
            Place(MatchControl.Switch, 1, 2);
            Place(carrying && crossAvailable ? MatchControl.Cross : MatchControl.Chip, 0, 3);
            Place(MatchControl.Finesse, 1, 3);
            if (carrying)
                Place(MatchControl.Shield, compact ? 2 : 0, compact ? 2 : 4);
            if (carrying || canQueueFinish)
                Place(MatchControl.Low, compact ? 2 : 1, compact ? 3 : 4);
            if (defending)
                Place(MatchControl.Jockey, 2, 0);
            if (context == TouchContext.Supporting)
                Place(MatchControl.Run, 2, 0);
            if (carrying)
            {
                Place(MatchControl.Dink, 2, 0);
                Place(MatchControl.Follow, 2, 1);
            }
        }

        private void Place(MatchControl control, int column, int row)
        {
            float size = ActionSize;
            contacts[(int)control].Area = new Rect(safe.xMax - 12f - size * (1f + 1.1f * column),
                safe.yMax - 12f - size * (1f + 1.1f * row), size, size);
        }

        public void Read(int finger, TouchPhase phase, Vector2 point)
        {
            bool began = phase == TouchPhase.Began;
            for (int i = 0; i < contacts.Length; i++)
            {
                ref Contact contact = ref contacts[i];
                bool stick = i == (int)MatchControl.Stick;
                if (began)
                {
                    if (contact.Finger.HasValue)
                        continue;
                    if (stick)
                    {
                        if (!safe.Contains(point) || point.x >= safe.x + safe.width * .44f ||
                            (point - StickCenter).sqrMagnitude > radius * radius * 2.6f)
                            continue;
                    }
                    else if (!contact.Area.Contains(point))
                        continue;
                }
                else if (contact.PreviousFinger == finger)
                    contact.PreviousFinger = null;
                else if (contact.Finger != finger)
                    continue;

                // A control can disappear during a hold. Treat the missing hit area like a canceled touch.
                bool canceled = phase == TouchPhase.Canceled || (!stick && contact.Area.width <= 0f);
                if (canceled || phase == TouchPhase.Ended)
                {
                    contact.Canceled = canceled;
                    contact.Tapped = !canceled && !stick && contact.Area.Contains(point);
                    if (contact.Finger == finger)
                        contact.Finger = null;
                    return;
                }

                // A continuing hold wins even if Unity listed a new press first.
                contact.Finger = finger;
                if (stick)
                {
                    var offset = Vector2.ClampMagnitude(point - StickCenter, radius);
                    StickOffset = offset.sqrMagnitude < radius * radius * .0064f ? Vector2.zero : offset;
                }
                else
                    contact.Inside = contact.Area.Contains(point);
                return;
            }
        }

        public void EndFrame()
        {
            // A dropped finger can be replaced immediately, even with the same ID.
            // Cancel its charge without discarding the new press.
            for (int i = 0; i < contacts.Length; i++)
                if (contacts[i].PreviousFinger.HasValue)
                    contacts[i].Canceled = true;

            if (!Held(MatchControl.Stick))
                StickOffset = Vector2.zero;
        }
    }
}
