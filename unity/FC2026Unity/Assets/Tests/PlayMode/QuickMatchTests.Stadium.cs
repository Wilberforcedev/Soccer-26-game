using System.Collections;
using System.Linq;
using FC2026.Core;
using FC2026.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class QuickMatchTests
{
    private static void CheckMatchBall(BallController ball)
    {
        var shell = ball.transform.Find("Match ball panels");
        Assert.That(shell.GetComponent<Collider>(), Is.Null);
        Assert.That(ball.GetComponentsInChildren<Collider>().Length, Is.EqualTo(1));
        Assert.That(ball.WorldRadius, Is.EqualTo(0.11f).Within(0.001f));
        var mesh = shell.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(mesh.subMeshCount, Is.EqualTo(1));
        var vertices = mesh.vertices;
        Assert.That(vertices.All(v => v.magnitude >= 0.4919f && v.magnitude <= 0.5001f));
        var indices = mesh.triangles;
        for (var i = 0; i < indices.Length; i += 3)
        {
            var a = vertices[indices[i]];
            var b = vertices[indices[i + 1]];
            var c = vertices[indices[i + 2]];
            Assert.That(Vector3.Dot(Vector3.Cross(b - a, c - a), a), Is.Positive);
        }

        var start = Vector3.up * 0.12f;
        ball.ResetBall(start);
        // Moving by a quarter circumference should rotate only the visible panels through 90 degrees.
        var quarterTurn = Mathf.PI * ball.WorldRadius * 0.5f;
        ball.transform.position = start + Vector3.forward * quarterTurn;
        shell.SendMessage("LateUpdate", SendMessageOptions.RequireReceiver);
        Assert.That(Vector3.Angle(shell.up, Vector3.forward), Is.LessThan(0.1f));
        Assert.That(ball.Body.angularVelocity, Is.EqualTo(Vector3.zero));
        ball.ResetBall(start);
        Assert.That(Quaternion.Angle(shell.rotation, Quaternion.identity), Is.LessThan(0.01f));
        Assert.That(ball.GetComponent<TrailRenderer>().emitting, Is.False);
    }

    private static void CheckKits(FootballPlayerController[] players)
    {
        var colors = new System.Collections.Generic.List<Color>();
        foreach (var side in players.GroupBy(p => p.TeamId))
        {
            Assert.That(side.Select(p => p.ShirtNumber).Distinct().Count(), Is.EqualTo(11));
            foreach (var group in side.GroupBy(p => p.IsGoalkeeper))
            {
                var shirtColor = group.First().GetComponent<ProceduralHumanoidRig>()
                    .LeftUpperArm.Find("Left Sleeve").GetComponent<Renderer>().sharedMaterial.color;
                foreach (var other in colors)
                {
                    var difference = new Vector3(other.r - shirtColor.r, other.g - shirtColor.g, other.b - shirtColor.b);
                    Assert.That(difference.magnitude, Is.GreaterThanOrEqualTo(0.399f), "Kit clash");
                }
                colors.Add(shirtColor);
            }
        }
        Assert.That(colors.Count, Is.EqualTo(4));

        foreach (var player in players)
        {
            Assert.That(player.ShirtNumber, Is.InRange(1, 99));
            Assert.That(player.FaceVariant, Is.InRange(0, 24));
            Assert.That(player.SkinTone, Is.InRange(0, 4));
            var rig = player.GetComponent<ProceduralHumanoidRig>();
            var face = rig.Head.Find("Photographic Face Texture").GetComponent<MeshRenderer>().sharedMaterial;
            var tile = ProceduralHumanoidRig.PortraitUV(player.FaceVariant);
            var region = face.HasProperty("_FaceRect") ? face.GetVector("_FaceRect") : Vector4.zero;
            var centre = face.HasProperty("_FaceRect") ? new Vector2(region.x, region.y)
                : face.mainTextureOffset + face.mainTextureScale * .5f;
            Assert.That(Vector2.Distance(centre, tile.center), Is.LessThan(.0001f),
                "The player meter must use the face worn on the pitch");
            var torso = rig.Spine.Find("Athletic Torso");
            var material = torso.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(material.mainTexture.name, Is.EqualTo("Match shirt " + player.ShirtNumber));
            Assert.That(material.mainTextureScale, Is.EqualTo(Vector2.one));
            var mesh = torso.GetComponent<MeshFilter>().sharedMesh;
            var positions = mesh.vertices;
            var uv = mesh.uv;
            for (var ring = 0; ring < 7; ring++)
            {
                // Each ring duplicates the seam vertex so the same position can have both texture coordinates.
                var start = ring * 21;
                Assert.That(positions[start], Is.EqualTo(positions[start + 20]));
                Assert.That(uv[start].x, Is.Zero);
                Assert.That(uv[start + 20].x, Is.EqualTo(1f));
                Assert.That(positions[start + 5].z, Is.Positive, "Front print");
                Assert.That(positions[start + 15].z, Is.Negative, "Back print");
            }
        }
    }

    [UnityTest]
    public IEnumerator CornerFabricMovesWithoutDetachingFromPole()
    {
        root = new GameObject("Fabric test");
        var mesh = root.AddComponent<CornerFlagCloth>().CreateMesh();
        var initial = mesh.vertices;
        yield return new WaitForSeconds(0.12f);
        var moved = mesh.vertices;
        Assert.That(moved, Is.Not.EqualTo(initial));
        for (int i = 0; i < moved.Length; i++)
        {
            Assert.That(mesh.bounds.Contains(moved[i]), Is.True);
            // Each row starts with the pinned vertex and has twelve segments across the flag.
            if (i % 13 == 0)
                Assert.That(moved[i], Is.EqualTo(initial[i]));
            else
                Assert.That(Vector3.Distance(moved[i], moved[i - 1]), Is.EqualTo(0.52f / 12f).Within(0.00001f));
        }
        var normals = mesh.normals;
        Assert.That(Vector3.Dot(normals[0], normals[normals.Length / 2]), Is.LessThan(-0.99f));
    }

    private static void CheckStadium(Transform stadium, int playerCount)
    {
        var flags = stadium.Cast<Transform>().Where(t => t.name == "Corner Flag").ToArray();
        Assert.That(flags.Length, Is.EqualTo(4));
        var fabric = flags[0].GetComponent<MeshFilter>().sharedMesh;
        foreach (var flag in flags)
        {
            Assert.That(flag.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(fabric));
            Assert.That(flag.GetComponent<Collider>(), Is.Null);
            Assert.That(Mathf.Abs(flag.position.x), Is.EqualTo(34f));
            Assert.That(Mathf.Abs(flag.position.z), Is.EqualTo(52.5f));
        }
        var paint = stadium.Find("Pitch paint");
        Assert.That(paint.GetComponent<Collider>(), Is.Null);
        var markings = paint.GetComponent<MeshRenderer>().bounds;
        Assert.That(markings.size.y, Is.LessThan(0.001f));
        Assert.That(markings.size.x, Is.EqualTo(68.11f).Within(0.01f));
        Assert.That(markings.size.z, Is.EqualTo(105.11f).Within(0.01f));
        var turf = stadium.Find("3D Pitch").GetComponent<Renderer>().sharedMaterial;
        Assert.That(turf.mainTextureScale, Is.EqualTo(Vector2.one));
        Assert.That(turf.mainTexture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
        var supporters = Resources.Load<Shader>("Supporters");
        Assert.That(supporters, Is.Not.Null);
        var shared = stadium.Find("North Stand").GetComponent<MeshRenderer>().sharedMaterial;
        if (supporters.isSupported)
        {
            Assert.That(shared.shader, Is.EqualTo(supporters));
            Assert.That(shared.GetColor("_HomeKit"), Is.Not.EqualTo(shared.GetColor("_AwayKit")));
            Assert.That(shared.GetVector("_Goal").x, Is.Zero);
        }
        foreach (var side in new[] { "North", "South", "East", "West" })
        {
            var stand = stadium.Find(side + " Stand");
            var mesh = stand.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount, Is.InRange(10000, 65535));
            Assert.That(mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord1),
                Is.EqualTo(4), "Supporter animation data");
            Assert.That(stand.GetComponent<MeshRenderer>().sharedMaterial, Is.EqualTo(shared));
            Assert.That(mesh.subMeshCount, Is.EqualTo(1));
            Assert.That(stand.GetComponent<BoxCollider>(), Is.Not.Null);
        }

        foreach (var end in new[] { "North", "South" })
        {
            var net = stadium.Find(end + " goal net");
            Assert.That(net.GetComponent<Collider>(), Is.Null);
            var bounds = net.GetComponent<MeshRenderer>().bounds;
            Assert.That(bounds.size.x, Is.EqualTo(7.32f).Within(0.001f));
            Assert.That(bounds.size.y, Is.EqualTo(2.44f).Within(0.001f));
            Assert.That(Mathf.Abs(bounds.center.z), Is.EqualTo(53.525f).Within(0.001f));
            Assert.That(net.GetComponent<MeshRenderer>().sharedMaterial.shader,
                Is.EqualTo(Resources.Load<Shader>("GoalMesh")));
        }

        var shader = Resources.Load<Shader>("PitchContacts");
        Assert.That(shader, Is.Not.Null);
        if (!shader.isSupported)
            return;
        var contacts = stadium.Find("Pitch contacts").GetComponent<MeshFilter>().sharedMesh;
        Assert.That(contacts.vertexCount, Is.EqualTo(4 * (playerCount + 1)));
        var attributes = new System.Collections.Generic.List<Vector4>();
        contacts.GetUVs(0, attributes);
        Assert.That(attributes.Count(v => v.w > 0.5f), Is.EqualTo(4), "Only one selected player");
        Assert.That(attributes.Last().z, Is.Positive, "Ball shadow is visible");
    }
}
