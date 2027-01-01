using System.Collections.Generic;
using UnityEngine;

namespace FC2026.Gameplay
{
    // The visual shell rolls independently of the Rigidbody's angular speed limit.
    internal sealed class MatchBallVisual : MonoBehaviour
    {
        private BallController ball;
        private Vector3 previousPosition;
        private Quaternion orientation;
        private Vector3 flightSpin;
        private Mesh shell;

        internal void Build(BallController source, Material material)
        {
            ball = source;
            shell = BuildPanels();
            gameObject.AddComponent<MeshFilter>().sharedMesh = shell;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            ResetPose(ball.Position);
        }

        internal void ResetPose(Vector3 position)
        {
            previousPosition = position;
            flightSpin = Vector3.zero;
            transform.rotation = orientation = Quaternion.identity;
        }

        internal void Launch(Vector3 direction, float speed, float lift)
        {
            // Lofted deliveries show backspin. The Rigidbody still supplies actual sidespin.
            var roll = Mathf.Lerp(0.6f, -0.9f, Mathf.InverseLerp(0.06f, 0.28f, lift));
            flightSpin = Vector3.Cross(Vector3.up, direction) * (speed * roll);
        }

        private void LateUpdate()
        {
            if (ball == null)
                return;
            var position = ball.Position;
            if (ball.IsHeldByKeeper)
            {
                previousPosition = position;
                return;
            }
            var travel = position - previousPosition;
            previousPosition = position;
            var radius = ball.WorldRadius;
            var dt = Time.deltaTime;
            // A restart can move the ball across the pitch in one frame. Skip that distance when rolling the panels.
            if (dt > 0f && travel.sqrMagnitude <= Mathf.Pow(40f * dt + 0.3f, 2f))
            {
                var spin = ball.Body.angularVelocity;
                Vector3 angle;
                if (position.y <= radius + 0.07f && ball.Velocity.y <= 0.6f)
                {
                    // A full circumference of travel gives exactly one revolution.
                    angle = Vector3.Cross(Vector3.up, travel) / radius + Vector3.up * (spin.y * dt);
                    flightSpin = Vector3.zero;
                }
                else
                {
                    angle = (spin + flightSpin) * dt;
                    flightSpin *= Mathf.Exp(-0.35f * dt);
                }
                if (angle.sqrMagnitude > 0.0000001f)
                    orientation = Quaternion.AngleAxis(angle.magnitude * Mathf.Rad2Deg, angle.normalized) * orientation;
            }
            transform.rotation = orientation;
        }

        private static Mesh BuildPanels()
        {
            // Truncating each edge of an icosahedron at one third gives
            // twelve pentagons at its corners and twenty hexagonal faces.
            var corners = new List<Vector3>(12);
            const float phi = 1.618034f;
            for (var a = -1; a <= 1; a += 2)
                for (var b = -1; b <= 1; b += 2)
                {
                    corners.Add(new Vector3(0f, a, b * phi));
                    corners.Add(new Vector3(a, b * phi, 0f));
                    corners.Add(new Vector3(b * phi, 0f, a));
                }
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            bool Neighbours(int i, int j) => i != j && (corners[i] - corners[j]).sqrMagnitude < 4.01f;
            Vector3 Cut(int i, int j) => (2f * corners[i] + corners[j]).normalized;

            for (var i = 0; i < corners.Count; i++)
            {
                var face = new List<Vector3>(5);
                var axis = corners[i].normalized;
                var right = Vector3.Cross(axis, Vector3.up).normalized;
                var up = Vector3.Cross(axis, right);
                float Angle(Vector3 p) => Mathf.Atan2(Vector3.Dot(p, up), Vector3.Dot(p, right));
                for (var j = 0; j < corners.Count; j++)
                    if (Neighbours(i, j))
                        face.Add(Cut(i, j));
                face.Sort((a, b) => Angle(a).CompareTo(Angle(b)));
                Panel(face, axis, i == 0 || i == 9 ? 3 : 2);

                for (var j = i + 1; j < corners.Count; j++)
                    for (var k = j + 1; k < corners.Count; k++)
                    {
                        if (!Neighbours(i, j) || !Neighbours(j, k) || !Neighbours(k, i))
                            continue;
                        var center = (corners[i] + corners[j] + corners[k]).normalized;
                        var hex = new List<Vector3> { Cut(i, j), Cut(j, i), Cut(j, k), Cut(k, j), Cut(k, i), Cut(i, k) };
                        Panel(hex, center, 0);
                    }
            }

            var mesh = new Mesh { name = "32 panel match ball" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return mesh;

            int Point(Vector3 normal, float radius, int color)
            {
                vertices.Add(normal * radius);
                normals.Add(normal);
                uv.Add(new Vector2((color + 0.5f) / 5f, 0.5f));
                return vertices.Count - 1;
            }

            void Panel(List<Vector3> face, Vector3 center, int accent)
            {
                if (Vector3.Dot(Vector3.Cross(face[0], face[1]), center) < 0f)
                    face.Reverse();
                var perimeter = new List<Vector3>(face.Count * 3);
                for (var i = 0; i < face.Count; i++)
                    for (var j = 0; j < 3; j++)
                        perimeter.Add(Vector3.Lerp(face[i], face[(i + 1) % face.Count], j / 3f).normalized);

                var baseColor = accent == 0 ? 0 : 1;
                var hub = Point(center, 0.5f, baseColor);
                foreach (var edge in perimeter)
                    Point(Vector3.Lerp(center, edge, 0.42f).normalized, 0.5f, baseColor);
                for (var i = 0; i < perimeter.Count; i++)
                {
                    triangles.Add(hub);
                    triangles.Add(hub + 1 + i);
                    triangles.Add(hub + 1 + (i + 1) % perimeter.Count);
                }
                Band(0.42f, 0.72f, baseColor);
                Band(0.72f, 0.81f, accent);
                Band(0.81f, 0.96f, baseColor);
                Band(0.96f, 1f, 4);

                void Band(float inner, float outer, int color)
                {
                    var first = vertices.Count;
                    foreach (var edge in perimeter)
                    {
                        Point(Vector3.Lerp(center, edge, inner).normalized, 0.5f, color);
                        Point(Vector3.Lerp(center, edge, outer).normalized, outer == 1f ? 0.492f : 0.5f, color);
                    }
                    for (var i = 0; i < perimeter.Count; i++)
                    {
                        var a = first + i * 2;
                        var b = first + ((i + 1) % perimeter.Count) * 2;
                        triangles.Add(a);
                        triangles.Add(a + 1);
                        triangles.Add(b + 1);
                        triangles.Add(a);
                        triangles.Add(b + 1);
                        triangles.Add(b);
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (shell != null)
                Destroy(shell);
        }
    }
}
