using System.Collections.Generic;
using UnityEngine;

namespace FC2026.Gameplay
{
    // Local +Z always points into the goal. No collider can interfere with a live shot.
    internal sealed class GoalNet : MonoBehaviour
    {
        private const float HalfWidth = PitchBoundary.GoalWidth * 0.5f;
        private const float Height = PitchBoundary.GoalHeight;
        private const float Depth = 2.05f;
        private const float Duration = 1.05f;
        private Mesh mesh;
        private Vector3[] rest;
        private Vector3[] points;
        private BallController captured;
        private Vector3 impact;
        private Vector3 impulse;
        private float elapsed = Duration;

        internal void Build(Material material)
        {
            var vertices = new List<Vector3>();
            var grid = new List<Vector2>();
            var triangles = new List<int>();
            var across = Vector3.right * (2f * HalfWidth);
            var up = Vector3.up * Height;
            var back = Vector3.forward * Depth;
            var left = Vector3.left * HalfWidth;
            AddPanel(left + back, across, up, 36, 12);
            AddPanel(left + up, across, back, 36, 10);
            AddPanel(left, back, up, 10, 12);
            AddPanel(-left, back, up, 10, 12);

            rest = vertices.ToArray();
            points = (Vector3[])rest.Clone();
            mesh = new Mesh { name = "Woven goal net" };
            mesh.MarkDynamic();
            mesh.vertices = rest;
            mesh.SetUVs(0, grid);
            mesh.SetTriangles(triangles, 0);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            enabled = false;

            void AddPanel(Vector3 origin, Vector3 horizontal, Vector3 vertical, int columns, int rows)
            {
                for (var y = 0; y <= rows; y++)
                    for (var x = 0; x <= columns; x++)
                    {
                        var i = vertices.Count;
                        vertices.Add(origin + horizontal * (x / (float)columns) + vertical * (y / (float)rows));
                        grid.Add(new Vector2(x, y));
                        if (x == 0 || y == 0)
                            continue;
                        triangles.Add(i - columns - 2);
                        triangles.Add(i - 1);
                        triangles.Add(i);
                        triangles.Add(i - columns - 2);
                        triangles.Add(i);
                        triangles.Add(i - columns - 1);
                    }
            }
        }

        internal void Catch(BallController ball)
        {
            ball.ReleasePossession(false);
            captured = ball;
            enabled = true;
            // Resolve the first impact now so a fast shot cannot travel another physics step behind the net.
            FixedUpdate();
        }

        internal void Clear()
        {
            captured = null;
            elapsed = Duration;
            mesh.vertices = rest;
            enabled = false;
        }

        private void FixedUpdate()
        {
            if (captured == null)
                return;
            var body = captured.Body;
            var localPosition = transform.InverseTransformPoint(body.position);
            var localVelocity = transform.InverseTransformDirection(body.linearVelocity);
            var p = localPosition;
            var v = localVelocity;
            var radius = captured.WorldRadius;
            var normal = Vector3.zero;
            if (p.z >= Depth - radius)
                normal.z = 1f;
            if (Mathf.Abs(p.x) >= HalfWidth - radius)
                normal.x = Mathf.Sign(p.x);
            if (p.y >= Height - radius)
                normal.y = 1f;

            // The pitch collider ends at the goal line. Let the ball settle on the apron.
            if (p.y < radius)
            {
                p.y = radius;
                v.y = Mathf.Abs(v.y) > 0.8f ? Mathf.Abs(v.y) * 0.36f : 0f;
                var friction = Mathf.Exp(-2.5f * Time.fixedDeltaTime);
                v.x *= friction;
                v.z *= friction;
            }
            p.x = Mathf.Clamp(p.x, radius - HalfWidth, HalfWidth - radius);
            p.y = Mathf.Min(p.y, Height - radius);
            p.z = Mathf.Clamp(p.z, radius, Depth - radius);
            if (p.z <= radius && v.z < 0f)
                v.z = 0f;
            if (normal.sqrMagnitude > 0f)
            {
                normal.Normalize();
                var speed = Vector3.Dot(v, normal);
                // Positive speed means the ball is pushing into the cords. A returning ball needs no second impulse.
                if (speed > 0f)
                {
                    if (speed > 0.6f && elapsed >= 0.18f)
                    {
                        impact = p + normal * radius;
                        impulse = normal * Mathf.Clamp(speed * 0.024f, 0.06f, 0.48f);
                        elapsed = 0f;
                    }
                    v = (v - normal * speed) * 0.38f - normal * Mathf.Min(1.25f, speed * 0.12f);
                    body.angularVelocity *= 0.35f;
                }
            }
            if (p != localPosition)
                body.position = transform.TransformPoint(p);
            if (v != localVelocity)
                body.linearVelocity = transform.TransformDirection(v);
        }

        private void LateUpdate()
        {
            if (elapsed >= Duration)
                return;
            elapsed += Time.deltaTime;
            if (elapsed >= Duration)
            {
                mesh.vertices = rest;
                return;
            }

            for (var i = 0; i < rest.Length; i++)
            {
                var point = rest[i];
                var distance = (point - impact).magnitude;
                var time = Mathf.Max(0f, elapsed - distance / 12f);
                var pinned = Mathf.Clamp01(point.z / 0.55f) * Mathf.Clamp01(point.y / 0.35f);
                var wave = Mathf.Sin(time * 23f) * Mathf.Exp(-time * 5f - distance * 1.5f);
                points[i] = point + impulse * (pinned * wave);
            }
            mesh.vertices = points;
        }

        private void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }
    }
}
