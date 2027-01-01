using System.Collections.Generic;
using UnityEngine;

namespace FC2026.Gameplay
{
    public sealed class ProceduralHumanoidRig : MonoBehaviour
    {
        private readonly List<UnityEngine.Object> runtimeAssets = new();

        private static Texture2D skinGrainTexture;
        private static Texture2D kitWeaveTexture;
        private const int PortraitGrid = 5;
        private const int PortraitCount = PortraitGrid * PortraitGrid;
        private int faceVariantIndex;

        // Average cheek colours in the source atlas, in top-to-bottom row order.
        // These keep the lighting detail while matching each player's neck and ears.
        private static readonly Color32[] PortraitMidtones =
        {
            new(202,156,153,255), new(197,152,141,255), new(196,144,138,255), new(201,155,147,255), new(200,151,145,255),
            new(204,150,133,255), new(198,144,129,255), new(202,155,142,255), new(196,145,132,255), new(202,151,133,255),
            new(190,138,119,255), new(196,144,128,255), new(188,134,111,255), new(191,136,119,255), new(205,151,134,255),
            new(186,134,112,255), new(187,135,118,255), new(162,113,99,255), new(175,124,107,255), new(190,138,120,255),
            new(127,96,94,255), new(143,106,100,255), new(126,98,98,255), new(152,113,104,255), new(136,106,106,255)
        };

        private bool useOwnerFace;

        public Transform VisualRoot { get; private set; }
        public Transform Hips { get; private set; }
        public Transform Spine { get; private set; }
        public Transform Chest { get; private set; }
        public Transform Head { get; private set; }
        public Transform LeftUpperArm { get; private set; }
        public Transform LeftLowerArm { get; private set; }
        public Transform RightUpperArm { get; private set; }
        public Transform RightLowerArm { get; private set; }
        public Transform LeftUpperLeg { get; private set; }
        public Transform LeftLowerLeg { get; private set; }
        public Transform RightUpperLeg { get; private set; }
        public Transform RightLowerLeg { get; private set; }
        public Transform LeftHand { get; private set; }
        public Transform RightHand { get; private set; }
        public Transform LeftFoot { get; private set; }
        public Transform RightFoot { get; private set; }

        public float HeightScale { get; private set; } = 1f;
        public float WidthScale { get; private set; } = 1f;
        public bool IsGoalkeeper { get; private set; }
        public bool IsReady => VisualRoot != null;

        public void Build(
            Material shirt,
            Material shorts,
            Material skin,
            Material hair,
            Material socks,
            Material boots,
            float heightScale,
            float widthScale,
            bool goalkeeper,
            bool ownerLikeness = false,
            int skinTone = -1,
            int hairColor = -1,
            int faceVariant = -1,
            int shirtNumber = 0,
            float styleSeed = 0f,
            int hairStyle = -1)
        {
            HeightScale = Mathf.Clamp(heightScale, 0.88f, 1.18f);
            WidthScale = Mathf.Clamp(widthScale, 0.82f, 1.18f);
            IsGoalkeeper = goalkeeper;
            faceVariantIndex = faceVariant >= 0
                ? faceVariant % PortraitCount
                : Mathf.FloorToInt(Mathf.Repeat(styleSeed, 1f) * PortraitCount);
            useOwnerFace = ownerLikeness;

            // These source materials are created per player; team kit materials remain shared.
            TrackRuntimeAsset(skin);
            TrackRuntimeAsset(hair);
            TrackRuntimeAsset(boots);

            var detailedShirt = CreateTexturedMaterial(shirt, GetKitWeaveTexture());
            var detailedShorts = CreateTexturedMaterial(shorts, GetKitWeaveTexture());
            var detailedSkin = CreateTexturedMaterial(skin, GetSkinGrainTexture());
            var detailedSocks = CreateTexturedMaterial(socks, GetKitWeaveTexture());
            var detailedHair = CreateTexturedMaterial(hair, GetSkinGrainTexture());
            if (hairColor >= 0)
                detailedHair.color = HairColorFor(hairColor);
            detailedSkin.color = useOwnerFace
                ? new Color(0.64f, 0.42f, 0.30f)
                : SkinColorFor(skinTone >= 0 ? skinTone : faceVariantIndex / PortraitGrid);

            VisualRoot = CreateBone("Visual Rig", transform, Vector3.zero);
            Hips = CreateBone("Hips", VisualRoot, new Vector3(0f, 0.91f * HeightScale, 0f));
            Spine = CreateBone("Spine", Hips, new Vector3(0f, 0.27f * HeightScale, 0f));
            Chest = CreateBone("Chest", Spine, new Vector3(0f, 0.28f * HeightScale, 0f));
            var neck = CreateBone("Neck", Chest, new Vector3(0f, 0.17f * HeightScale, 0f));
            Head = CreateBone("Head", neck, new Vector3(0f, 0.14f * HeightScale, 0f));

            LeftUpperArm = CreateBone("Left Upper Arm", Chest, new Vector3(-0.30f * WidthScale, 0.12f * HeightScale, 0f));
            LeftLowerArm = CreateBone("Left Lower Arm", LeftUpperArm, new Vector3(0f, -0.29f * HeightScale, 0f));
            RightUpperArm = CreateBone("Right Upper Arm", Chest, new Vector3(0.30f * WidthScale, 0.12f * HeightScale, 0f));
            RightLowerArm = CreateBone("Right Lower Arm", RightUpperArm, new Vector3(0f, -0.29f * HeightScale, 0f));

            // The foot solver reads the knee and ankle offsets as bone lengths. Scale those offsets with the mesh.
            LeftUpperLeg = CreateBone("Left Upper Leg", Hips, new Vector3(-0.13f * WidthScale, -0.09f * HeightScale, 0f));
            LeftLowerLeg = CreateBone("Left Lower Leg", LeftUpperLeg, new Vector3(0f, -0.40f * HeightScale, 0f));
            LeftFoot = CreateBone("Left Foot", LeftLowerLeg, new Vector3(0f, -0.35f * HeightScale, 0f));
            RightUpperLeg = CreateBone("Right Upper Leg", Hips, new Vector3(0.13f * WidthScale, -0.09f * HeightScale, 0f));
            RightLowerLeg = CreateBone("Right Lower Leg", RightUpperLeg, new Vector3(0f, -0.40f * HeightScale, 0f));
            RightFoot = CreateBone("Right Foot", RightLowerLeg, new Vector3(0f, -0.35f * HeightScale, 0f));

            // The shirt and shorts overlap at the waist when the player leans.
            CreatePart("Pelvis / Shorts", PrimitiveType.Sphere, Hips, new Vector3(0f, -0.035f * HeightScale, 0f), new Vector3(0.48f * WidthScale, 0.31f * HeightScale, 0.37f * WidthScale), detailedShorts);
            var print = TrackRuntimeAsset(MatchShirt.Create(shirt.color, shorts.color,
                Mathf.Clamp(shirtNumber, 0, 99), goalkeeper));
            var torsoMaterial = TrackRuntimeAsset(new Material(shirt)
            {
                color = Color.white,
                mainTexture = print,
                mainTextureScale = Vector2.one,
                mainTextureOffset = Vector2.zero
            });
            AttachMesh("Athletic Torso", Spine, torsoMaterial, BuildProfile("Shirt", 20,
                new(-0.32f, 0.22f, 0.13f, 0f), new(-0.23f, 0.245f, 0.145f, 0f),
                new(-0.10f, 0.255f, 0.15f, 0f), new(0.08f, 0.28f, 0.16f, 0f),
                new(0.24f, 0.32f, 0.17f, 0f), new(0.39f, 0.335f, 0.175f, 0f),
                new(0.51f, 0.235f, 0.13f, 0f)));

            CreatePart("Neck", PrimitiveType.Capsule, Chest, new Vector3(0f, 0.14f * HeightScale, 0f), new Vector3(0.105f * WidthScale, 0.14f * HeightScale, 0.105f * WidthScale), detailedSkin);
            CreatePart("Head Mesh", PrimitiveType.Sphere, Head, Vector3.zero, new Vector3(0.30f, 0.34f, 0.29f), detailedSkin);
            CreatePart("Left Ear", PrimitiveType.Sphere, Head, new Vector3(-0.145f, 0.005f, 0f), new Vector3(0.075f, 0.105f, 0.075f), detailedSkin);
            CreatePart("Right Ear", PrimitiveType.Sphere, Head, new Vector3(0.145f, 0.005f, 0f), new Vector3(0.075f, 0.105f, 0.075f), detailedSkin);
            CreatePart("Left Ear Fold", PrimitiveType.Sphere, Head, new Vector3(-0.15f, 0.01f, 0.058f), new Vector3(0.035f, 0.063f, 0.018f), detailedSkin);
            CreatePart("Right Ear Fold", PrimitiveType.Sphere, Head, new Vector3(0.15f, 0.01f, 0.058f), new Vector3(0.035f, 0.063f, 0.018f), detailedSkin);
            // Match the roster even when two players have the same display name.
            int style = hairStyle >= 0 && hairStyle < 6
                ? hairStyle : Mathf.FloorToInt(Mathf.Repeat(styleSeed, 1f) * 6f);
            CreateHair(detailedHair, style);
            CreateTexturedFace(detailedSkin.color, Mathf.Repeat(styleSeed * 17f, 1f));

            // Pair each left and right part on the same mesh. Rounded ends overlap
            // the adjacent bone so the elbows and knees stay covered in flexion.
            Pair("Sleeve", LeftUpperArm, RightUpperArm, detailedShirt, BuildProfile("Sleeve", 12,
                new(-0.195f, .087f, .093f, 0f), new(-.18f, .089f, .095f, 0f),
                new(-.16f, .085f, .091f, 0f), new(-.06f, .105f, .116f, 0f),
                new(.012f, .109f, .121f, 0f), new(.065f, .082f, .096f, 0f),
                new(.097f, .037f, .045f, 0f)));
            Pair("Upper Arm", LeftUpperArm, RightUpperArm, detailedSkin, BuildProfile("Upper arm", 12,
                new(-.345f, .022f, .024f, 0f), new(-.316f, .053f, .054f, 0f),
                new(-.282f, .059f, .061f, 0f), new(-.218f, .068f, .075f, .006f),
                new(-.15f, .069f, .076f, 0f)));
            Pair("Forearm", LeftLowerArm, RightLowerArm, detailedSkin, BuildProfile("Forearm", 12,
                new(-.255f, .039f, .041f, .009f), new(-.195f, .042f, .044f, .006f),
                new(-.082f, .062f, .064f, 0f), new(-.04f, .063f, .064f, 0f),
                new(0f, .056f, .059f, 0f), new(.042f, .034f, .032f, 0f)));
            Pair("Shorts Leg", LeftUpperLeg, RightUpperLeg, detailedShorts, BuildProfile("Shorts", 14,
                new(-.235f, .112f, .126f, .008f), new(-.218f, .114f, .129f, .008f),
                new(-.193f, .11f, .128f, .007f), new(-.06f, .124f, .152f, -.006f),
                new(.045f, .112f, .146f, -.012f), new(.097f, .079f, .107f, -.012f)));
            Pair("Thigh", LeftUpperLeg, RightUpperLeg, detailedSkin, BuildProfile("Thigh", 14,
                new(-.465f, .032f, .038f, 0f), new(-.438f, .066f, .069f, .003f),
                new(-.399f, .076f, .084f, .008f), new(-.354f, .078f, .083f, .004f),
                new(-.278f, .094f, .105f, .009f), new(-.19f, .102f, .116f, .008f)));
            Pair("Sock", LeftLowerLeg, RightLowerLeg, detailedSocks, BuildProfile("Calf", 14,
                new(-.36f, .046f, .048f, 0f), new(-.302f, .046f, .051f, 0f),
                new(-.245f, .052f, .058f, -.006f), new(-.135f, .074f, .083f, -.016f),
                new(-.089f, .073f, .079f, -.011f), new(-.065f, .069f, .072f, -.005f),
                new(-.061f, .074f, .076f, -.005f), new(-.033f, .074f, .076f, -.004f),
                new(-.029f, .062f, .063f, 0f)));
            Pair("Boot", LeftFoot, RightFoot, boots, BuildProfile("Boot", 16,
                new(-.07f, .068f, .139f, .07f), new(-.055f, .071f, .144f, .07f),
                new(-.046f, .069f, .142f, .07f), new(-.019f, .066f, .135f, .065f),
                new(.007f, .061f, .109f, .043f), new(.032f, .055f, .074f, .014f),
                new(.049f, .051f, .06f, .005f)));

            var handMaterial = detailedSkin;
            if (goalkeeper)
            {
                handMaterial = TrackRuntimeAsset(new Material(detailedShirt));
                handMaterial.color = new Color(0.95f, 0.98f, 1f);
            }
            LeftHand = BuildHand(LeftLowerArm, "Left", -1f, handMaterial, detailedShorts);
            RightHand = BuildHand(RightLowerArm, "Right", 1f, handMaterial, detailedShorts);
        }

        private Transform BuildHand(Transform arm, string side, float sign, Material palm, Material trim)
        {
            var size = IsGoalkeeper ? new Vector3(0.16f, 0.21f, 0.105f) : new Vector3(0.105f, 0.14f, 0.08f);
            var hand = CreatePart(side + " Hand", PrimitiveType.Sphere, arm,
                new Vector3(0f, -0.28f * HeightScale, 0.015f), size, palm);
            if (IsGoalkeeper)
            {
                CreatePart(side + " Glove cuff", PrimitiveType.Cylinder, arm,
                    new Vector3(0f, -0.205f * HeightScale, 0f), new Vector3(0.14f, 0.04f, 0.13f), trim);
                CreatePart(side + " Glove thumb", PrimitiveType.Sphere, arm,
                    new Vector3(-sign * 0.07f, -0.27f * HeightScale, 0.045f), new Vector3(0.066f, 0.11f, 0.073f), palm);
            }
            return hand.transform;
        }

        private void OnDestroy()
        {
            foreach (var asset in runtimeAssets)
            {
                if (asset != null)
                    UnityEngine.Object.Destroy(asset);
            }

            runtimeAssets.Clear();
        }

        private T TrackRuntimeAsset<T>(T asset) where T : UnityEngine.Object
        {
            if (asset != null && !runtimeAssets.Contains(asset))
                runtimeAssets.Add(asset);

            return asset;
        }

        // A fitted cap follows the scalp from the nape to the forehead.
        // Extra volume tapers into the hairline to avoid a floating rim.
        private void CreateHair(Material material, int style)
        {
            const int sides = 32;
            const int rows = 9;
            var vertices = new Vector3[rows * sides + 1];
            var uv = new Vector2[vertices.Length];
            var indices = new int[(2 * rows - 1) * sides * 3];
            float height = style switch
            {
                1 => .042f, // raised top
                2 => .027f, // side sweep
                3 => .035f, // curls
                4 => .061f, // centre strip
                5 => .031f, // swept-back quiff
                _ => .006f  // close crop
            };
            int top = vertices.Length - 1;
            vertices[top] = Vector3.up * (.175f + height);
            uv[top] = Vector2.one * .5f;
            int index = 0;
            for (int side = 0; side < sides; side++)
            {
                float angle = side * 2f * Mathf.PI / sides;
                float x = Mathf.Cos(angle);
                float z = Mathf.Sin(angle);
                float hairline = .18f + .54f * z + .06f * Mathf.Cos(4f * angle);
                float start = Mathf.Asin(hairline);
                for (int row = 0; row < rows; row++)
                {
                    float t = row / (float)rows;
                    float latitude = Mathf.Lerp(start, Mathf.PI * .5f, t);
                    float radius = Mathf.Cos(latitude);
                    float lift = Mathf.Sin(t * Mathf.PI * .5f);
                    float volume = style == 3
                        ? (.013f + .005f * Mathf.Cos(10f * angle + row * 2f)) * Mathf.Clamp01(4f * t)
                        : 0f;
                    float rise = height * lift;
                    if (style == 4)
                    {
                        // Measure distance from the sagittal plane so both sides
                        // converge on one crest as the rings approach the crown.
                        float across = x * radius;
                        rise *= Mathf.Exp(-13f * across * across);
                    }
                    else if (style == 5)
                    {
                        float front = Mathf.Max(0f, z);
                        rise += .042f * front * front * Mathf.Sin(t * Mathf.PI);
                    }
                    float sweep = style == 2 ? .012f * Mathf.Sin(t * Mathf.PI) * (1f + x) : 0f;
                    int i = row * sides + side;
                    int next = row * sides + (side + 1) % sides;
                    vertices[i] = new Vector3(
                        x * radius * (.154f + volume) + sweep,
                        .175f * Mathf.Sin(latitude) + rise + .65f * sweep,
                        z * radius * (.149f + volume));
                    uv[i] = new Vector2(.5f + x * radius * .5f, .5f + z * radius * .5f);
                    indices[index++] = i;
                    indices[index++] = row == rows - 1 ? top : i + sides;
                    indices[index++] = next;
                    if (row == rows - 1)
                        continue;
                    indices[index++] = next;
                    indices[index++] = i + sides;
                    indices[index++] = next + sides;
                }
            }
            var mesh = TrackRuntimeAsset(new Mesh { name = "Hairstyle " + style });
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            AttachMesh("Hair", Head, material, mesh);
        }

        // Shared by the match shader and career thumbnails. Rows run from
        // top to bottom, with a small inset to avoid sampling adjacent faces.
        public static Rect PortraitUV(int variant)
        {
            variant = Mathf.Clamp(variant, 0, PortraitCount - 1);
            const float cell = 1f / PortraitGrid;
            return new Rect((variant % PortraitGrid + .03f) * cell,
                1f - (variant / PortraitGrid + .97f) * cell, .94f * cell, .94f * cell);
        }

        internal static void SetPortraitColors(Material material, int variant, int skinTone)
        {
            material.SetColor("_Skin", SkinColorFor(skinTone));
            material.SetColor("_Reference", PortraitMidtones[Mathf.Clamp(variant, 0, PortraitCount - 1)]);
        }

        private void CreateTexturedFace(Color skin, float variation)
        {
            var faceTexture = useOwnerFace ? Resources.Load<Texture2D>("PlayerFaces/owner_face") : null;
            bool atlas = false;
            if (faceTexture == null)
            {
                faceTexture = Resources.Load<Texture2D>("PlayerFaces/SquadFaces");
                atlas = faceTexture != null;
            }
            if (faceTexture == null)
                faceTexture = Resources.Load<Texture2D>("PlayerFaces/face_02");
            if (faceTexture == null)
                return;

            // Only SquadFaces is a grid. Both standalone images use the same fixed crop.
            var region = atlas ? PortraitUV(faceVariantIndex) : new Rect(.12f, .06f, .76f, .88f);
            var centre = region.center;
            var crop = region.size;

            // Primitive spheres use diameters, so match half the Head Mesh scale.
            const int rings = 12;
            const int sides = 32;
            float faceRadiusX = Mathf.Lerp(.116f, .128f, variation);
            const float faceRadiusY = .136f;
            const float faceCenterY = -.009f;
            Vector3 Surface(float x, float y)
            {
                float baseZ = .145f * Mathf.Sqrt(Mathf.Max(0f,
                    1f - x * x / (.15f * .15f) - y * y / (.17f * .17f)));
                float bridge = x / Mathf.Lerp(.019f, .029f, variation);
                float tip = (y + .031f) / .036f;
                float nose = Mathf.Lerp(.016f, .025f, variation) * Mathf.Exp(-bridge * bridge - tip * tip);
                return new Vector3(x, y, baseZ + .002f + nose);
            }
            var vertices = new Vector3[1 + rings * sides];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[sides * 3 + (rings - 1) * sides * 6];
            vertices[0] = Surface(0f, faceCenterY);
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (var ring = 1; ring <= rings; ring++)
            {
                var radius = ring / (float)rings;
                for (var side = 0; side < sides; side++)
                {
                    var angle = side * Mathf.PI * 2f / sides;
                    var x = Mathf.Cos(angle) * faceRadiusX * radius;
                    var y = faceCenterY + Mathf.Sin(angle) * faceRadiusY * radius;
                    var index = 1 + (ring - 1) * sides + side;
                    vertices[index] = Surface(x, y);
                    uvs[index] = new Vector2(0.5f + x / (2f * faceRadiusX), 0.5f + (y - faceCenterY) / (2f * faceRadiusY));
                }
            }

            var triangle = 0;
            for (var side = 0; side < sides; side++)
            {
                triangles[triangle++] = 0;
                triangles[triangle++] = 1 + side;
                triangles[triangle++] = 1 + (side + 1) % sides;
            }

            for (var ring = 1; ring < rings; ring++)
                for (var side = 0; side < sides; side++)
                {
                    var next = (side + 1) % sides;
                    var inner = 1 + (ring - 1) * sides;
                    var outer = 1 + ring * sides;
                    triangles[triangle++] = inner + side;
                    triangles[triangle++] = outer + side;
                    triangles[triangle++] = outer + next;
                    triangles[triangle++] = inner + side;
                    triangles[triangle++] = outer + next;
                    triangles[triangle++] = inner + next;
                }

            var mesh = TrackRuntimeAsset(new Mesh { name = "Textured Player Face" });
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var shader = Resources.Load<Shader>("FaceDetail");
            bool blend = shader != null && shader.isSupported && shader.name == "Soccer/FaceDetail";
            var faceMaterial = TrackRuntimeAsset(new Material(blend ? shader : Shader.Find("Standard")));
            faceMaterial.mainTexture = faceTexture;
            if (blend)
            {
                faceMaterial.SetColor("_Skin", skin);
                Color reference = atlas ? (Color)PortraitMidtones[faceVariantIndex] : new Color(.54f, .35f, .26f);
                faceMaterial.SetColor("_Reference", reference);
                faceMaterial.SetVector("_FaceRect", new Vector4(centre.x, centre.y, crop.x, crop.y));
            }
            else
            {
                faceMaterial.mainTextureScale = crop;
                faceMaterial.mainTextureOffset = centre - crop * .5f;
            }
            var face = new GameObject("Photographic Face Texture");
            face.transform.SetParent(Head, false);
            face.AddComponent<MeshFilter>().sharedMesh = mesh;
            face.AddComponent<MeshRenderer>().sharedMaterial = faceMaterial;
        }

        private static Color SkinColorFor(int skinTone)
        {
            switch (Mathf.Clamp(skinTone, 0, 4))
            {
                case 0:
                    return new Color(0.86f, 0.68f, 0.55f);
                case 1:
                    return new Color(0.76f, 0.56f, 0.42f);
                case 2:
                    return new Color(0.64f, 0.44f, 0.31f);
                case 3:
                    return new Color(0.45f, 0.29f, 0.20f);
                default:
                    return new Color(0.32f, 0.20f, 0.14f);
            }
        }

        private static Color HairColorFor(int hairColor)
        {
            switch (Mathf.Clamp(hairColor, 0, 3))
            {
                case 0:
                    return new Color(0.035f, 0.025f, 0.02f);
                case 1:
                    return new Color(0.13f, 0.08f, 0.05f);
                case 2:
                    return new Color(0.26f, 0.16f, 0.08f);
                default:
                    return new Color(0.62f, 0.48f, 0.24f);
            }
        }

        private Material CreateTexturedMaterial(Material source, Texture2D detailTexture)
        {
            var material = TrackRuntimeAsset(new Material(source));
            material.mainTexture = detailTexture;
            material.mainTextureScale = new Vector2(2f, 2f);
            return material;
        }

        private static Texture2D GetSkinGrainTexture()
        {
            if (skinGrainTexture != null)
                return skinGrainTexture;

            skinGrainTexture = CreateFineTexture("Subtle Skin Grain", 64, (x, y) =>
            {
                var smallPores = Mathf.Sin(x * Mathf.PI * 2f / 8f) * Mathf.Sin(y * Mathf.PI * 2f / 8f);
                var broadVariation = Mathf.Sin(x * Mathf.PI * 14f / 64f) * Mathf.Sin(y * Mathf.PI * 22f / 64f);
                var value = 0.975f + smallPores * 0.012f + broadVariation * 0.01f;
                return new Color(value, value, value, 1f);
            });
            return skinGrainTexture;
        }

        private static Texture2D GetKitWeaveTexture()
        {
            if (kitWeaveTexture != null)
                return kitWeaveTexture;

            kitWeaveTexture = CreateFineTexture("Fine Kit Weave", 32, (x, y) =>
            {
                var thread = ((x + y) & 1) == 0 ? 0.96f : 1f;
                var seam = x % 8 == 0 || y % 8 == 0 ? 0.94f : 1f;
                var value = thread * seam;
                return new Color(value, value, value, 1f);
            });
            return kitWeaveTexture;
        }

        private static Texture2D CreateFineTexture(string name, int size, System.Func<int, int, Color> pixel)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var colors = new Color[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    colors[y * size + x] = pixel(x, y);
            texture.SetPixels(colors);
            texture.Apply(true, true);
            return texture;
        }

        // Bottom to top, each ring stores height, half-width, half-depth and
        // forward offset. The offset moves the calf back and the boot toe forward.
        private Mesh BuildProfile(string name, int sides, params Vector4[] rings)
        {
            // Duplicate the seam so the last quad only samples the final UV interval.
            int stride = sides + 1;
            var vertices = new Vector3[rings.Length * stride + 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[(rings.Length - 1) * sides * 6 + sides * 6];

            for (var ring = 0; ring < rings.Length; ring++)
                for (var side = 0; side <= sides; side++)
                {
                    var angle = (side % sides) * Mathf.PI * 2f / sides;
                    vertices[ring * stride + side] = new Vector3(
                        Mathf.Cos(angle) * rings[ring].y * WidthScale,
                        rings[ring].x * HeightScale,
                        (Mathf.Sin(angle) * rings[ring].z + rings[ring].w) * WidthScale);
                    uvs[ring * stride + side] = new Vector2(side / (float)sides, ring / (float)(rings.Length - 1));
                }

            // The final two vertices close the ends. Keep their indices outside the side rings.
            var bottomCenter = vertices.Length - 2;
            var topCenter = vertices.Length - 1;
            vertices[bottomCenter] = new Vector3(0f, rings[0].x * HeightScale, rings[0].w * WidthScale);
            var lastRing = rings[rings.Length - 1];
            vertices[topCenter] = new Vector3(0f, lastRing.x * HeightScale, lastRing.w * WidthScale);
            uvs[bottomCenter] = new Vector2(0.5f, 0f);
            uvs[topCenter] = new Vector2(0.5f, 1f);

            var index = 0;
            for (var ring = 0; ring < rings.Length - 1; ring++)
                for (var side = 0; side < sides; side++)
                {
                    var next = side + 1;
                    var lower = ring * stride + side;
                    var lowerNext = ring * stride + next;
                    var upper = (ring + 1) * stride + side;
                    var upperNext = (ring + 1) * stride + next;
                    triangles[index++] = lower;
                    triangles[index++] = upper;
                    triangles[index++] = upperNext;
                    triangles[index++] = lower;
                    triangles[index++] = upperNext;
                    triangles[index++] = lowerNext;
                }

            for (var side = 0; side < sides; side++)
            {
                var next = side + 1;
                triangles[index++] = bottomCenter;
                triangles[index++] = side;
                triangles[index++] = next;
                var top = (rings.Length - 1) * stride;
                triangles[index++] = topCenter;
                triangles[index++] = top + next;
                triangles[index++] = top + side;
            }

            var mesh = TrackRuntimeAsset(new Mesh { name = name + " Mesh" });
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (var ring = 0; ring < rings.Length; ring++)
            {
                var first = ring * stride;
                var last = first + sides;
                normals[first] = normals[last] = (normals[first] + normals[last]).normalized;
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();

            return mesh;
        }

        private static void Pair(string part, Transform left, Transform right, Material material, Mesh mesh)
        {
            AttachMesh("Left " + part, left, material, mesh);
            AttachMesh("Right " + part, right, material, mesh);
        }

        private static void AttachMesh(string name, Transform parent, Material material, Mesh mesh)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Transform CreateBone(string name, Transform parent, Vector3 localPosition)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent, false);
            bone.localPosition = localPosition;
            bone.localRotation = Quaternion.identity;
            bone.localScale = Vector3.one;
            return bone;
        }

        private static GameObject CreatePart(string name, PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;

            var collider = part.GetComponent<Collider>();
            if (collider != null)
                Object.Destroy(collider);

            return part;
        }
    }
}
