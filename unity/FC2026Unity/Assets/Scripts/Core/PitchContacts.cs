using System.Collections.Generic;
using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    // Keep the projected shadows and selection ring in one transparent draw.
    [DefaultExecutionOrder(100)]
    internal sealed class PitchContacts : MonoBehaviour
    {
        private Transform[] players;
        private Transform[] hips;
        private Transform ball;
        private Vector3[] corners;
        private List<Vector4> data;
        private Material material;
        private Mesh mesh;

        public void Build(List<(Transform transform, Vector3 start)> lineup, Transform matchBall)
        {
            var shader = Resources.Load<Shader>("PitchContacts");
            if (shader == null || !shader.isSupported)
            {
                enabled = false;
                return;
            }
            ball = matchBall;
            players = new Transform[lineup.Count];
            hips = new Transform[lineup.Count];
            for (var i = 0; i < lineup.Count; i++)
            {
                players[i] = lineup[i].transform;
                var rig = players[i].GetComponent<ProceduralHumanoidRig>();
                hips[i] = rig != null ? rig.Hips : null;
            }

            // Each player keeps a fixed quad, even when inactive. The ball always uses the last one.
            var count = players.Length + 1;
            corners = new Vector3[count * 4];
            var indices = new int[count * 6];
            data = new List<Vector4>(corners.Length);
            for (var i = 0; i < count; i++)
            {
                var v = i * 4;
                var t = i * 6;
                indices[t] = v;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 2;
                indices[t + 3] = v;
                indices[t + 4] = v + 2;
                indices[t + 5] = v + 3;
                data.Add(new Vector4(-1f, -1f, 0f, 0f));
                data.Add(new Vector4(-1f, 1f, 0f, 0f));
                data.Add(new Vector4(1f, 1f, 0f, 0f));
                data.Add(new Vector4(1f, -1f, 0f, 0f));
            }

            mesh = new Mesh { name = "Pitch contact quads" };
            mesh.MarkDynamic();
            mesh.vertices = corners;
            mesh.triangles = indices;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(shader);
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (mesh == null || ball == null)
                return;

            var active = FootballPlayerController.ActiveUserPlayer;
            for (var i = 0; i < players.Length; i++)
            {
                var player = players[i];
                if (player == null || !player.gameObject.activeInHierarchy)
                {
                    Project(i, Vector3.zero, 0f, 0f, false);
                    continue;
                }
                // A slide or dive can carry the visible body away from its physics capsule.
                var point = hips[i] != null ? hips[i].position : player.position;
                Project(i, point, 0.79f, 0.44f, active != null && active.transform == player);
            }
            var height = Mathf.Max(0f, ball.position.y - 0.11f);
            Project(players.Length, ball.position, 0.22f + Mathf.Min(height * 0.075f, 0.36f),
                0.7f / (1f + height * 0.58f), false);
            mesh.vertices = corners;
            mesh.SetUVs(0, data);
        }

        private void Project(int index, Vector3 point, float radius, float opacity, bool selected)
        {
            point.y = 0.016f;
            var center = transform.InverseTransformPoint(point);
            var first = index * 4;
            for (var i = first; i < first + 4; i++)
            {
                // The PitchContacts shader reads the corner from xy, shadow opacity from z and the
                // selection ring flag from w.
                var uv = data[i];
                uv.z = opacity;
                uv.w = selected ? 1f : 0f;
                data[i] = uv;
                corners[i] = center + new Vector3(uv.x * radius, 0f, uv.y * radius);
            }
        }

        private void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
            if (material != null)
                Destroy(material);
        }
    }
}
