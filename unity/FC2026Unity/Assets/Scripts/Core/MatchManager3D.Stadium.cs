using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class MatchManager3D
    {
        private void BuildWorld()
        {
            CreateLighting();
            CreatePitch();
            CreateStadiumShell();
            CreateGoals();
            CreateBall();
            CreateTeams();
            var contacts = new GameObject("Pitch contacts");
            contacts.transform.SetParent(transform);
            contacts.AddComponent<PitchContacts>().Build(playerStarts, ball.transform);
            CreateBroadcastCamera();
        }

        private void CreateLighting()
        {
            StadiumPresentation.ApplyAtmosphere();
            RenderSettings.ambientLight = new Color(0.34f, 0.39f, 0.47f);

            var sun = new GameObject("Stadium Floodlight Sun");
            sun.transform.SetParent(transform);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.72f;
            sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
            RenderSettings.sun = light;

            for (var i = 0; i < 4; i++)
            {
                var flood = new GameObject($"Floodlight {i + 1}");
                flood.transform.SetParent(transform);
                var spot = flood.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 125f;
                spot.intensity = 340f;
                spot.spotAngle = 76f;
                spot.color = new Color(0.9f, 0.95f, 1f);
                spot.shadows = LightShadows.None;
                var x = i % 2 == 0 ? -39f : 39f;
                var z = i < 2 ? -46f : 46f;
                flood.transform.position = new Vector3(x, 24f, z);
                flood.transform.LookAt(Vector3.zero);
            }

            var metal = StadiumPresentation.CreateMetalMaterial();
            var glow = StadiumPresentation.CreateFloodlightMaterial();
            StadiumPresentation.CreateFloodlightTowers(transform, metal, glow);
        }

        private GameObject AddStadiumMesh(string name, StadiumGeometry geometry, Material material,
            Vector3 position, Quaternion rotation)
        {
            var meshObject = new GameObject(name);
            meshObject.transform.SetParent(transform, false);
            meshObject.transform.SetPositionAndRotation(position, rotation);
            var mesh = geometry.Build(name);
            stadiumAssets.Add(mesh);
            meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = meshObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Inspect generated vertices before this call. Uploading with true frees the CPU copy.
            mesh.UploadMeshData(true);
            return meshObject;
        }

        private void CreatePitch()
        {
            var grass = StadiumPresentation.CreateGrassMaterial();
            stadiumAssets.Add(grass.mainTexture);
            stadiumAssets.Add(grass);
            var pitch = GameObject.CreatePrimitive(PrimitiveType.Plane);
            pitch.name = "3D Pitch";
            pitch.transform.SetParent(transform);
            pitch.transform.localScale = new Vector3(PitchWidth / 10f, 1f, PitchLength / 10f);
            pitch.GetComponent<Renderer>().sharedMaterial = grass;

            var paint = new StadiumGeometry();
            const float halfWidth = PitchWidth / 2f;
            const float halfLength = PitchLength / 2f;
            paint.Rectangle(0f, 0f, PitchWidth, 0.11f, 0f);
            paint.Arc(Vector3.zero, 9.15f, 0f, 360f, 128);
            paint.Spot(Vector3.zero);
            var arcAngle = Mathf.Asin(5.5f / 9.15f) * Mathf.Rad2Deg;
            for (var side = -1; side <= 1; side += 2)
            {
                var z = side * halfLength;
                paint.Rectangle(0f, z, PitchWidth, 0.11f, 0f);
                paint.Rectangle(side * halfWidth, 0f, 0.11f, PitchLength, 0f);
                AddBox(paint, side, 40.32f, 16.5f);
                AddBox(paint, side, 18.32f, 5.5f);
                var penalty = Vector3.forward * (z - side * 11f);
                paint.Spot(penalty);
                var start = side < 0 ? 0f : 180f;
                paint.Arc(penalty, 9.15f, start + arcAngle, start + 180f - arcAngle, 48);
                paint.Arc(new Vector3(-side * halfWidth, 0f, z), 1f, start + 90f, start + 180f, 16);
                paint.Arc(new Vector3(side * halfWidth, 0f, z), 1f, start, start + 90f, 16);
            }
            var white = CreateMaterial(new Color(0.95f, 0.97f, 1f), 0.08f);
            stadiumAssets.Add(white);
            AddStadiumMesh("Pitch paint", paint, white, Vector3.up * 0.008f, Quaternion.identity);
        }

        private static void AddBox(StadiumGeometry paint, int side, float width, float depth)
        {
            var goal = side * PitchLength * 0.5f;
            paint.Rectangle(0f, goal - side * depth, width, 0.11f, 0f);
            paint.Rectangle(-width / 2f, goal - side * depth / 2f, 0.11f, depth, 0f);
            paint.Rectangle(width / 2f, goal - side * depth / 2f, 0.11f, depth, 0f);
        }

        private void CreateStadiumShell()
        {
            var crowd = StadiumPresentation.CreateCrowdMaterial();
            crowdMaterial = crowd;
            stadiumAssets.Add(crowd.mainTexture);
            stadiumAssets.Add(crowd);
            var apron = new StadiumGeometry();
            apron.Rectangle(0f, 0f, 76f, 114f, -0.025f);
            AddStadiumMesh("Pitch surround", apron, crowd, Vector3.zero, Quaternion.identity);
            CreateStand("West Stand", Vector3.left, 37f, 112f, crowd, 4, 27);
            CreateStand("East Stand", Vector3.right, 37f, 112f, crowd, 5, 28);
            CreateStand("North Stand", Vector3.forward, 56f, 74f, crowd, 4, 29);
            CreateStand("South Stand", Vector3.back, 56f, 74f, crowd, 5, 30);

            var canopy = CreateMaterial(new Color(0.025f, 0.04f, 0.065f), 0.62f);
            CreateStadiumBlock("West Canopy", new Vector3(-52f, 17.6f, 0f), new Vector3(10f, 0.8f, 112f), canopy);
            CreateStadiumBlock("East Canopy", new Vector3(52f, 17.6f, 0f), new Vector3(10f, 0.8f, 112f), canopy);
            CreateStadiumBlock("North Canopy", new Vector3(0f, 17.6f, 71f), new Vector3(74f, 0.8f, 10f), canopy);
            CreateStadiumBlock("South Canopy", new Vector3(0f, 17.6f, -71f), new Vector3(74f, 0.8f, 10f), canopy);

            var fascia = StadiumPresentation.CreateAdBoardMaterial(new Color(0.12f, 0.68f, 0.9f));
            CreateStadiumBlock("West LED Fascia", new Vector3(-36.7f, 1.15f, 0f), new Vector3(0.35f, 0.7f, 104f), fascia);
            CreateStadiumBlock("East LED Fascia", new Vector3(36.7f, 1.15f, 0f), new Vector3(0.35f, 0.7f, 104f), fascia);
            CreateStadiumBlock("North LED Fascia", new Vector3(0f, 1.15f, 55.3f), new Vector3(66f, 0.7f, 0.35f), fascia);
            CreateStadiumBlock("South LED Fascia", new Vector3(0f, 1.15f, -55.3f), new Vector3(66f, 0.7f, 0.35f), fascia);

            CreateCornerFlags();
        }

        private void CreateCornerFlags()
        {
            var poleMaterial = CreateMaterial(new Color(0.78f, 0.83f, 0.9f), 0.62f);
            var flagMaterial = CreateMaterial(new Color(0.08f, 0.72f, 0.92f), 0.24f);
            stadiumAssets.Add(poleMaterial);
            stadiumAssets.Add(flagMaterial);
            var fabric = gameObject.AddComponent<CornerFlagCloth>().CreateMesh();

            for (var xSide = -1; xSide <= 1; xSide += 2)
            {
                for (var zSide = -1; zSide <= 1; zSide += 2)
                {
                    var x = xSide * PitchWidth * 0.5f;
                    var z = zSide * PitchLength * 0.5f;
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pole.name = "Corner Flag Pole";
                    pole.transform.SetParent(transform);
                    pole.transform.position = new Vector3(x, 0.78f, z);
                    pole.transform.localScale = new Vector3(0.035f, 0.78f, 0.035f);
                    pole.GetComponent<Renderer>().sharedMaterial = poleMaterial;
                    Destroy(pole.GetComponent<Collider>());

                    var flag = new GameObject("Corner Flag");
                    flag.transform.SetParent(transform);
                    flag.transform.position = new Vector3(x, 1.39f, z);
                    flag.transform.rotation = Quaternion.Euler(0f, -24f, 0f);
                    flag.AddComponent<MeshFilter>().sharedMesh = fabric;
                    flag.AddComponent<MeshRenderer>().sharedMaterial = flagMaterial;
                }
            }
        }

        private void CreateStadiumBlock(string name, Vector3 position, Vector3 scale, Material material)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(transform);
            block.transform.position = position;
            block.transform.localScale = scale;
            block.GetComponent<Renderer>().material = material;
            Destroy(block.GetComponent<Collider>());
        }

        private void CreateStand(string name, Vector3 outward, float distance, float span,
            Material material, int teamColor, int seed)
        {
            var geometry = new StadiumGeometry();
            geometry.Stand(span, teamColor, seed);
            var stand = AddStadiumMesh(name, geometry, material, outward * distance, Quaternion.LookRotation(outward));
            // Keep the existing solid boundary independent of the decorative mesh.
            var wall = stand.AddComponent<BoxCollider>();
            wall.center = new Vector3(0f, 6f, 10f);
            wall.size = new Vector3(outward.x == 0f ? 76f : 118f, 12f, 20f);
        }

        internal bool IsGoalFrame(Collider hit) => goalFrame.Contains(hit);

        private void CreateGoals()
        {
            var white = CreateMaterial(Color.white, 0.1f);
            var cords = new Material(Resources.Load<Shader>("GoalMesh"));
            stadiumAssets.Add(white);
            stadiumAssets.Add(cords);
            southNet = CreateGoal(-1, white, cords);
            northNet = CreateGoal(1, white, cords);
        }

        private GoalNet CreateGoal(int side, Material material, Material cords)
        {
            var z = side * PitchLength / 2f;
            // Half a post width puts the inner faces exactly on the scoring limits used by PitchBoundary.
            var left = -GoalWidth / 2f - 0.06f;
            var right = GoalWidth / 2f + 0.06f;

            CreatePost(new Vector3(left, GoalHeight / 2f, z), new Vector3(0.12f, GoalHeight, 0.12f), material);
            CreatePost(new Vector3(right, GoalHeight / 2f, z), new Vector3(0.12f, GoalHeight, 0.12f), material);
            CreatePost(new Vector3(0, GoalHeight + 0.06f, z), new Vector3(GoalWidth + 0.24f, 0.12f, 0.12f), material);

            var net = new GameObject(side < 0 ? "South goal net" : "North goal net");
            net.transform.SetParent(transform, false);
            net.transform.SetPositionAndRotation(Vector3.forward * z, Quaternion.LookRotation(Vector3.forward * side));
            var pocket = net.AddComponent<GoalNet>();
            pocket.Build(cords);
            return pocket;
        }

        private void CreatePost(Vector3 position, Vector3 scale, Material material)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Goal Post";
            goalFrame.Add(post.GetComponent<Collider>());
            post.transform.SetParent(transform);
            post.transform.position = position;
            post.transform.localScale = scale;
            post.GetComponent<Renderer>().material = material;
        }

        private void CreateBall()
        {
            var ballObject = new GameObject("FC2026 Match Ball");
            // Scaling the ball to 0.22 gives the collider a world radius of 0.11 metres for boundary checks.
            ballObject.AddComponent<SphereCollider>().radius = 0.5f;
            ballObject.transform.SetParent(transform);
            ballObject.transform.position = new Vector3(0f, 0.14f, 0f);
            ballObject.transform.localScale = Vector3.one * 0.22f;
            var material = StadiumPresentation.CreateBallMaterial();
            stadiumAssets.Add(material.mainTexture);
            stadiumAssets.Add(material);
            var shell = new GameObject("Match ball panels");
            shell.transform.SetParent(ballObject.transform, false);
            var visual = shell.AddComponent<MatchBallVisual>();
            ballObject.AddComponent<Rigidbody>();
            ball = ballObject.AddComponent<BallController>();
            visual.Build(ball, material);
            previousBallPosition = ballObject.transform.position;
            hasPreviousBallPosition = true;
        }

        private void CreateBroadcastCamera()
        {
            var previousHubCamera = transform.Find("Career Hub Camera");
            if (previousHubCamera != null)
                previousHubCamera.gameObject.SetActive(false);

            var cameraObject = new GameObject("Broadcast Camera");
            cameraObject.transform.SetParent(transform);
            cameraObject.transform.position = new Vector3(0f, 27f, -31f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            camera.depth = 1f;
            cameraObject.AddComponent<AudioListener>();
            broadcastCamera = cameraObject.AddComponent<BroadcastCameraController>();
            broadcastCamera.Configure(ball.transform, userPlayer != null ? userPlayer.transform : null);
        }

        private Material CreateMaterial(Color color, float smoothness)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            return material;
        }
    }
}
