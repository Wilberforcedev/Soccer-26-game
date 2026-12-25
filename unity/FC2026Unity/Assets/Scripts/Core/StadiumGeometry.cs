using System.Collections.Generic;
using UnityEngine;

namespace FC2026.Core
{
    // One mesh per stand. Each face samples a single swatch of the shared palette.
    internal sealed class StadiumGeometry
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector2> uv = new();
        private readonly List<int> indices = new();

        private int Vertex(Vector3 point, int swatch)
        {
            vertices.Add(point);
            uv.Add(new Vector2((swatch + 0.5f) / 16f, 0.5f));
            return vertices.Count - 1;
        }

        private void Quad(int a, int b, int c, int d)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }

        public void Strip(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int swatch = 0)
        {
            Quad(Vertex(a, swatch), Vertex(b, swatch), Vertex(c, swatch), Vertex(d, swatch));
        }

        public void Rectangle(float x, float z, float width, float length, float y, int swatch = 0)
        {
            var origin = new Vector3(x - width / 2f, y, z - length / 2f);
            var across = Vector3.right * width;
            var along = Vector3.forward * length;
            Strip(origin, origin + along, origin + along + across, origin + across, swatch);
        }

        public void Arc(Vector3 center, float radius, float start, float end, int segments)
        {
            for (var i = 0; i <= segments; i++)
            {
                var angle = Mathf.Lerp(start, end, (float)i / segments) * Mathf.Deg2Rad;
                var ray = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var inner = Vertex(center + ray * (radius - 0.055f), 0);
                Vertex(center + ray * (radius + 0.055f), 0);
                if (i > 0)
                    Quad(inner - 2, inner, inner + 1, inner - 1);
            }
        }

        public void Spot(Vector3 center)
        {
            var first = Vertex(center, 0);
            for (var i = 0; i <= 24; i++)
            {
                var angle = i * Mathf.PI / 12f;
                var edge = Vertex(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.17f, 0);
                if (i == 0) continue;
                indices.Add(first); indices.Add(edge); indices.Add(edge - 1);
            }
        }

        // A tapered body with a closed top. The underside is hidden by the row.
        private void Block(Vector3 bottom, Vector3 top, float width, float depth, float taper, int color)
        {
            var x = Vector3.right * (width * 0.5f);
            var z = Vector3.forward * (depth * 0.5f);
            var first = Vertex(bottom - x - z, color);
            Vertex(bottom - x + z, color);
            Vertex(bottom + x + z, color);
            Vertex(bottom + x - z, color);
            x *= taper;
            z *= taper;
            Vertex(top - x - z, color);
            Vertex(top - x + z, color);
            Vertex(top + x + z, color);
            Vertex(top + x - z, color);
            for (var i = 0; i < 4; i++)
            {
                var a = first + i;
                var b = first + (i + 1) % 4;
                Quad(a, b, b + 4, a + 4);
            }
            Quad(first + 4, first + 5, first + 6, first + 7);
        }

        public void Stand(float span, int teamColor, int seed)
        {
            var random = new System.Random(seed);
            const int rows = 16;
            const float depth = 1.2f;
            var seats = Mathf.FloorToInt(span / 0.73f);
            var half = span * 0.5f;
            for (var row = 0; row < rows; row++)
            {
                var z = row * depth;
                var y = 1.25f + row * 0.75f;
                var step = new Vector3(-half, y, z);
                var end = new Vector3(half, y, z);
                var down = Vector3.down * (row == 0 ? y : 0.75f);
                Strip(step, end, end + down, step + down, row % 5 == 0 ? teamColor : 1);
                Rectangle(0f, z + depth / 2f, span, depth, y, 2);
                for (var seat = 0; seat < seats; seat++)
                {
                    var x = ((seat + 0.5f) / seats - 0.5f) * span;
                    if (seat % 24 < 2)
                    {
                        Rectangle(x, z + 0.06f, 0.72f, 0.1f, y + 0.01f, 3);
                        continue;
                    }

                    var basePoint = new Vector3(x, y, z + 0.62f);
                    if (random.Next(12) == 0)
                    {
                        Block(basePoint, basePoint + Vector3.up * 0.5f, 0.5f, 0.35f, 1f, 1);
                        continue;
                    }

                    var shirt = random.Next(10) < 5 ? teamColor : random.Next(6, 12);
                    var shoulder = basePoint + new Vector3((float)random.NextDouble() * 0.14f - 0.07f,
                        0.88f + (float)random.NextDouble() * 0.32f, -0.1f);
                    Block(basePoint, shoulder, 0.38f, 0.32f, 1.28f, shirt);
                    var crown = shoulder + new Vector3(0f, 0.23f, -0.045f);
                    Block(shoulder, crown, 0.21f, 0.23f, 1.12f, random.Next(12, 16));
                    var cap = random.Next(5) == 0 ? teamColor : 11;
                    Block(crown, crown + Vector3.up * 0.08f, 0.25f, 0.27f, 0.63f, cap);
                }
            }

            // Rear columns carry the roof above the upper tier.
            for (var column = 0; column <= 8; column++)
            {
                var foot = new Vector3(Mathf.Lerp(-half + 0.25f, half - 0.25f, column / 8f),
                    12.5f, rows * depth - 0.2f);
                Block(foot, foot + Vector3.up * 4.8f, 0.35f, 0.35f, 1f, 2);
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
