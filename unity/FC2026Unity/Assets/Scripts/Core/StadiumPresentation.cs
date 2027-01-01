using UnityEngine;

namespace FC2026.Core
{
    public static class StadiumPresentation
    {
        public static void ApplyAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0024f;
            RenderSettings.fogColor = new Color(0.52f, 0.63f, 0.75f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.5f, 0.63f);
            RenderSettings.ambientEquatorColor = new Color(0.25f, 0.3f, 0.37f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.13f, 0.15f);
            RenderSettings.reflectionIntensity = 0.6f;

            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null)
                return;

            var sky = new Material(skyShader) { name = "FC2026 Dusk Sky" };
            sky.SetFloat("_SunSize", 0.04f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 1.12f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.64f, 0.84f));
            sky.SetColor("_GroundColor", new Color(0.14f, 0.17f, 0.2f));
            sky.SetFloat("_Exposure", 1.1f);
            RenderSettings.skybox = sky;
        }

        public static Material CreateGrassMaterial()
        {
            const int width = 512;
            const int height = 1024;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Stadium turf",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            var pixels = new Color32[width * height];
            var dark = new Color(0.085f, 0.365f, 0.17f);
            var light = new Color(0.15f, 0.455f, 0.215f);
            var worn = new Color(0.48f, 0.44f, 0.23f);
            // Use a local seed so the grass grain repeats across matches without consuming gameplay
            // random numbers.
            var random = new System.Random(27);
            for (var y = 0; y < height; y++)
            {
                var v = (y + 0.5f) / height;
                var z = Mathf.Abs(v - 0.5f) * Gameplay.PitchBoundary.PitchLength;
                var band = Mathf.FloorToInt(v * 16f) % 2;
                var depth = Gameplay.PitchBoundary.PitchLength * 0.5f - z;
                for (var x = 0; x < width; x++)
                {
                    var u = (x + 0.5f) / width;
                    var lateral = Mathf.Abs(u - 0.5f) * Gameplay.PitchBoundary.PitchWidth;
                    var grain = (float)random.NextDouble() - 0.5f;
                    var patch = Mathf.PerlinNoise(u * 28f + 0.3f, v * 44f + 0.1f);
                    var crossCut = Mathf.FloorToInt(u * 10f) % 2;
                    var color = Color.Lerp(dark, light, 0.08f + band * 0.62f + crossCut * 0.13f);
                    color *= 0.92f + patch * 0.16f + grain * 0.15f;
                    var goal = Mathf.Clamp01(1f - lateral * lateral / 31f - depth * depth / 19f);
                    var centre = Mathf.Clamp01(1f - (lateral * lateral + z * z) / 21f);
                    var wear = (goal * 0.64f + centre * 0.22f) * (0.23f + patch + grain * 0.5f);
                    color = Color.Lerp(color, worn, wear);
                    color.a = 1f;
                    pixels[y * width + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            var material = CreateStandardMaterial(Color.white, 0.12f);
            material.name = "Match grass";
            material.mainTexture = texture;
            return material;
        }

        public static Material CreateCrowdMaterial()
        {
            // StadiumGeometry stores palette indices as UVs. Reordering these colours also changes
            // which shirts and seats use them.
            var texture = new Texture2D(16, 1, TextureFormat.RGBA32, false)
            {
                name = "Stand palette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(new Color32[]
            {
                new(24, 87, 52, 255), new(30, 43, 62, 255), new(73, 85, 99, 255), new(224, 202, 134, 255),
                new(33, 113, 214, 255), new(240, 159, 39, 255), new(238, 239, 233, 255), new(179, 40, 52, 255),
                new(34, 53, 87, 255), new(63, 149, 141, 255), new(100, 169, 212, 255), new(49, 51, 61, 255),
                new(100, 61, 44, 255), new(177, 112, 73, 255), new(221, 164, 114, 255), new(242, 201, 165, 255)
            });
            texture.Apply(false, true);
            var shader = Resources.Load<Shader>("Supporters");
            var material = shader != null && shader.isSupported
                ? new Material(shader) : CreateStandardMaterial(Color.white, 0.08f);
            material.name = "Supporters and terraces";
            material.mainTexture = texture;
            return material;
        }

        public static Material CreateBallMaterial()
        {
            // All panels share one material. Each band samples a single palette entry.
            var palette = new Texture2D(5, 1, TextureFormat.RGBA32, false)
            {
                name = "Match ball palette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            palette.SetPixels32(new Color32[]
            {
                new(248, 251, 255, 255), new(18, 30, 55, 255), new(17, 196, 228, 255),
                new(254, 136, 48, 255), new(102, 117, 137, 255)
            });
            palette.Apply(false, true);
            var material = CreateStandardMaterial(Color.white, 0.32f);
            material.name = "FC2026 Match Ball";
            material.mainTexture = palette;
            return material;
        }

        public static Material CreateAdBoardMaterial(Color accent)
        {
            const int width = 256;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, true)
            {
                name = "FC2026 LED Boards",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var background = new Color(0.015f, 0.03f, 0.05f);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var block = (x / 32) % 3;
                    var color = background;
                    if (y > 8 && y < height - 8)
                    {
                        color = block == 0 ? accent : block == 1 ? new Color(0.92f, 0.95f, 1f) : new Color(0.1f, 0.16f, 0.24f);
                        if (x % 32 < 4 || x % 32 > 27)
                            color = background;
                    }
                    texture.SetPixel(x, y, color);
                }
            }

            texture.Apply(true, false);

            var material = CreateStandardMaterial(Color.white, 0.45f);
            material.name = "FC2026 LED Boards";
            material.mainTexture = texture;
            material.mainTextureScale = new Vector2(12f, 1f);
            EnableEmission(material, accent * 0.45f);
            return material;
        }

        public static Material CreateMetalMaterial()
        {
            return CreateStandardMaterial(new Color(0.23f, 0.25f, 0.29f), 0.55f);
        }

        public static Material CreateFloodlightMaterial()
        {
            var material = CreateStandardMaterial(new Color(0.95f, 0.97f, 1f), 0.25f);
            EnableEmission(material, new Color(0.86f, 0.93f, 1f) * 1.4f);
            return material;
        }

        public static void CreateFloodlightTowers(Transform parent, Material metal, Material glow)
        {
            for (var i = 0; i < 4; i++)
            {
                var x = i % 2 == 0 ? -43f : 43f;
                var z = i < 2 ? -67f : 67f;

                var tower = new GameObject($"Floodlight Tower {i + 1}");
                tower.transform.SetParent(parent);
                tower.transform.position = new Vector3(x, 0f, z);

                var mast = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mast.name = "Mast";
                mast.transform.SetParent(tower.transform);
                mast.transform.localPosition = new Vector3(0f, 13f, 0f);
                mast.transform.localScale = new Vector3(0.5f, 26f, 0.5f);
                mast.GetComponent<Renderer>().material = metal;
                Object.Destroy(mast.GetComponent<Collider>());

                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = "Light Panel";
                panel.transform.SetParent(tower.transform);
                panel.transform.localPosition = new Vector3(0f, 26.5f, 0f);
                panel.transform.localScale = new Vector3(6f, 2.2f, 0.7f);
                panel.transform.LookAt(new Vector3(0f, 8f, 0f));
                panel.GetComponent<Renderer>().material = glow;
                Object.Destroy(panel.GetComponent<Collider>());
            }
        }

        private static Material CreateStandardMaterial(Color color, float smoothness)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            // The built-in Standard shader and URP Lit expose smoothness under different names.
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static void EnableEmission(Material material, Color color)
        {
            if (!material.HasProperty("_EmissionColor"))
                return;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
    }
}
