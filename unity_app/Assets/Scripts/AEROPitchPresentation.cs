using UnityEngine;
using static FC2026.ArenaBoundary;

namespace FC2026
{
    /// <summary>Pitch markings, goal frames and stands owned by the runtime arena.</summary>
    public sealed class AEROPitchPresentation : MonoBehaviour
    {
        private Material white;
        private Material standMaterial;

        public void BuildPresentation()
        {
            if (white != null)
                return;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            white = new Material(shader) { color = new Color(.88f, .96f, .9f) };
            standMaterial = new Material(shader) { color = new Color(.035f, .055f, .09f) };

            Line("West Touchline", Point(-HalfWidth, -HalfLength), Point(-HalfWidth, HalfLength));
            Line("East Touchline", Point(HalfWidth, -HalfLength), Point(HalfWidth, HalfLength));
            Line("Halfway Line", Point(-HalfWidth, 0f), Point(HalfWidth, 0f));
            Circle("Centre Circle", 0f, 9.15f, 64);
            Circle("Centre Spot", 0f, .22f, 16);
            BuildEnd(-1);
            BuildEnd(1);
            BuildStands();

            var sun = new GameObject("AERO Matchday Lighting").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.transform.localRotation = Quaternion.Euler(48f, -32f, 0f);
            sun.type = LightType.Directional;
            sun.intensity = 1.05f;
            sun.color = new Color(.78f, .86f, 1f);
        }

        private void BuildEnd(int side)
        {
            float z = side * HalfLength;
            Line("Goal Line", Point(-HalfWidth, z), Point(HalfWidth, z));
            MarkArea("Penalty Area", side, 16.5f);
            MarkArea("Goal Area", side, 5.5f);
            Circle("Penalty Spot", z - side * 11f, .18f, 16);

            var goal = new GameObject(side < 0 ? "South Goal" : "North Goal").transform;
            goal.SetParent(transform, false);
            goal.localPosition = new Vector3(0f, GroundY, z);
            BuildGoalFrame(goal, 0f, .12f);
            BuildGoalFrame(goal, side * 2.2f, .08f);
        }

        private void MarkArea(string name, int side, float depth)
        {
            var halfWidth = GoalHalfWidth + depth;
            var end = side * HalfLength;
            var edge = end - side * depth;
            Line(name, Point(-halfWidth, end), Point(-halfWidth, edge), Point(halfWidth, edge), Point(halfWidth, end));
        }

        private void BuildGoalFrame(Transform goal, float z, float thickness)
        {
            // Keep the inner faces of the posts and bar on the scoring limits.
            var postX = GoalHalfWidth + thickness / 2f;
            var upright = new Vector3(thickness, GoalHeight, thickness);
            var bar = new Vector3(2f * (GoalHalfWidth + thickness), thickness, thickness);
            Cube("Left Post", new Vector3(-postX, GoalHeight / 2f, z), upright, white, goal);
            Cube("Right Post", new Vector3(postX, GoalHeight / 2f, z), upright, white, goal);
            Cube("Crossbar", new Vector3(0f, GoalHeight + thickness / 2f, z), bar, white, goal);
        }

        private void BuildStands()
        {
            var scale = new Vector3(8f, 1.6f, HalfLength * 2f + 15f);
            for (int tier = 0; tier < 3; tier++)
            {
                var height = 2.2f + tier * 1.1f;
                Cube("West Stand Tier " + tier, new Vector3(-HalfWidth - 5f, height, 0f), scale, standMaterial, transform);
                Cube("East Stand Tier " + tier, new Vector3(HalfWidth + 5f, height, 0f), scale, standMaterial, transform);
            }
        }

        private static Vector3 Point(float x, float z) => new(x, GroundY + .025f, z);

        private void Circle(string name, float z, float radius, int segments)
        {
            var points = new Vector3[segments + 1];
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                points[i] = Point(Mathf.Cos(angle) * radius, z + Mathf.Sin(angle) * radius);
            }
            points[segments] = points[0];
            Line(name, points);
        }

        private void Line(string name, params Vector3[] points)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = false;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.startWidth = line.endWidth = .11f;
            line.sharedMaterial = white;
            line.generateLightingData = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void Cube(string name, Vector3 position, Vector3 scale, Material material, Transform parent)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            // Unity gives every primitive a collider. The frame and stands are scenery,
            // so disable those colliders before they can deflect a shot.
            var collider = cube.GetComponent<Collider>();
            collider.enabled = false;
            Release(collider);
        }

        private void OnDestroy()
        {
            Release(white);
            Release(standMaterial);
        }

        private static void Release(Object item)
        {
            if (item == null)
                return;
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }
    }
}
