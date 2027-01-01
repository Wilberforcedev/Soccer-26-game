using UnityEngine;

namespace FC2026.Core
{
    // All four poles share one small, double-sided cloth mesh and one wind update.
    public sealed class CornerFlagCloth : MonoBehaviour
    {
        private const int Columns = 12;
        private const int Rows = 3;
        private const int Stride = Columns + 1;
        private const int FaceSize = Stride * (Rows + 1);
        private readonly Vector3[] points = new Vector3[FaceSize * 2];
        private Mesh cloth;

        public Mesh CreateMesh()
        {
            if (cloth != null)
                return cloth;
            cloth = new Mesh { name = "Corner flag fabric" };
            cloth.MarkDynamic();
            var triangles = new int[Columns * Rows * 12];
            var index = 0;
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                {
                    int a = row * Stride + column;
                    int b = a + Stride;
                    triangles[index++] = a;
                    triangles[index++] = a + 1;
                    triangles[index++] = b;
                    triangles[index++] = b;
                    triangles[index++] = a + 1;
                    triangles[index++] = b + 1;
                }
            // Separate vertices keep the normals on opposite faces from cancelling.
            for (int i = 0; i < index; i++)
                triangles[index + i] = triangles[index - 1 - i] + FaceSize;

            Sample(Time.time);
            cloth.vertices = points;
            cloth.triangles = triangles;
            cloth.RecalculateNormals();
            cloth.bounds = new Bounds(Vector3.right * 0.26f, new Vector3(0.56f, 0.52f, 0.46f));
            return cloth;
        }

        private void Sample(float time)
        {
            float gust = 0.26f + 0.12f * Mathf.Sin(time * 1.7f);
            for (int row = 0; row <= Rows; row++)
            {
                float v = (float)row / Rows;
                var point = Vector3.up * ((v - 0.5f) * 0.34f);
                for (int column = 0; column <= Columns; column++)
                {
                    int i = row * Stride + column;
                    // Both faces share the same bend. Updating just one copy would split the flag when
                    // viewed from behind.
                    points[i] = points[i + FaceSize] = point;
                    if (column == Columns)
                        break;
                    // Integrate unit tangents so the fabric bends without stretching.
                    float u = (column + 0.5f) / Columns;
                    float phase = 8f * u - time * 6f + v * 0.7f;
                    float bend = gust * Mathf.Sin(phase) + 0.14f * u * Mathf.Sin(phase * 2.2f);
                    float lift = u * (0.09f * Mathf.Cos(phase) - 0.14f);
                    point += new Vector3(1f, lift, bend).normalized * (0.52f / Columns);
                }
            }
        }

        private void Update()
        {
            if (cloth == null || Time.deltaTime <= 0f)
                return;
            Sample(Time.time);
            cloth.SetVertices(points, 0, points.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            cloth.RecalculateNormals();
        }

        private void OnDestroy()
        {
            if (cloth != null)
                Destroy(cloth);
        }
    }
}
