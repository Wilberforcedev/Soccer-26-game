using System;

namespace FC2026.Gameplay
{
    // A snapshot of a free ball. The keeper and the shot counter can sample
    // different depths without moving the Rigidbody or advancing the game.
    internal readonly struct ShotFlight
    {
        internal const float AirCurve = 0.026f;
        internal const float RollingCurve = 0.055f;
        internal const float SpinDamping = 0.35f;
        internal const float TurfSpinRetention = 0.985f;

        private readonly (float x, float y, float z) position;
        private readonly (float x, float y, float z) velocity;
        private readonly float radius, gravity, spin, magnus;

        internal ShotFlight((float x, float y, float z) position, (float x, float y, float z) velocity,
            float radius, float gravity, float spin = 0f, float magnus = AirCurve)
        {
            this.position = position;
            this.velocity = velocity;
            this.radius = radius;
            this.gravity = gravity;
            this.spin = spin;
            this.magnus = magnus;
        }

        // Near the byline a full bend can carry the ball out before it
        // reaches the post. Keep full curl once a quarter of the aim is forward.
        internal static float FinesseSpin(float requestedSpin, float forwardFraction) =>
            requestedSpin * Math.Min(1f, Math.Abs(forwardFraction) / 0.25f);

        internal bool TryAtGoal(int direction, out (float time, float x, float height) arrival)
        {
            arrival = default;
            var plane = direction * (PitchBoundary.PitchLength / 2 + radius);
            return velocity.z * direction >= 0.01f && TryAtDepth(plane, out arrival) &&
                   PitchBoundary.FitsGoal(arrival.x, arrival.height, radius);
        }

        internal bool TryAtDepth(float depth, out (float time, float x, float height) arrival)
        {
            arrival = default;
            var (x, y, z) = position;
            var (vx, vy, vz) = velocity;
            if (y < 0f || Math.Abs(vz) < 0.01f || (depth - z) * vz <= 0f)
                return false;

            // A straight shot needs only the final calculation. For curl, project
            // sideways acceleration for up to four seconds at the current pace.
            const float step = 0.02f;
            var direction = Math.Sign(vz);
            var speed = (float)Math.Sqrt(vx * vx + vz * vz);
            var spinY = spin;
            var time = 0f;
            for (var i = 0; i < 200 && Math.Abs(spinY) > 0.01f; i++)
            {
                var grounded = HeightAt(time) <= radius + 0.07f && vy + gravity * time <= 0.6f;
                if (grounded && (Math.Abs(spinY) <= 0.4f || speed <= 1.2f))
                    break;

                // Cross(up, velocity) points right for a shot travelling along +Z.
                var turn = spinY * (grounded ? RollingCurve / speed : magnus) * step;
                var nextX = vx + vz * turn;
                vz -= vx * turn;
                vx = nextX;
                if (vz * direction <= 0.01f)
                    return false;
                if ((depth - z) / vz <= step)
                    break;

                x += vx * step;
                z += vz * step;
                time += step;
                spinY *= 1f - SpinDamping * step;
                if (grounded)
                    spinY *= TurfSpinRetention;
            }

            // Include the final fraction of a step. The turf supports a low
            // shot after it lands, so the keeper never reaches below ground.
            var remaining = (depth - z) / vz;
            time += remaining;
            arrival = (time, x + vx * remaining, HeightAt(time));
            return true;
        }

        private float HeightAt(float time) =>
            Math.Max(radius, position.y + velocity.y * time + 0.5f * gravity * time * time);
    }
}
