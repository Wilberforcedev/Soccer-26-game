using System.Collections.Generic;
using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    // Owned by the persistent hub object so rematches reuse existing thumbnails.
    [DisallowMultipleComponent]
    public sealed class PlayerPortraitCache : MonoBehaviour
    {
        public static PlayerPortraitCache For(GameObject owner)
        {
            return owner.TryGetComponent<PlayerPortraitCache>(out var cache)
                ? cache : owner.AddComponent<PlayerPortraitCache>();
        }

        // At most 25 portraits x 5 skin tones. Keep the source atlas on the GPU.
        private readonly Dictionary<(int face, int tone), RenderTexture> portraits = new();
        private Texture2D portraitAtlas;
        private Material portraitMaterial;
        private bool portraitsLoaded;

        public void Draw(Rect bounds, int variant, int skinTone)
        {
            if (Event.current.type != EventType.Repaint || bounds.width < 12f || bounds.height < 12f)
                return;
            if (!portraitsLoaded)
            {
                portraitsLoaded = true;
                portraitAtlas = Resources.Load<Texture2D>("PlayerFaces/SquadFaces");
                var shader = Resources.Load<Shader>("CareerPortrait");
                if (shader != null && shader.isSupported)
                    portraitMaterial = new Material(shader);
            }
            if (portraitAtlas == null)
                return;

            int face = Mathf.Clamp(variant, 0, 24);
            int tone = Mathf.Clamp(skinTone, 0, 4);
            var uv = ProceduralHumanoidRig.PortraitUV(face);
            // A missing portrait shader still gives us the original face, but without the skin tone
            // adjustment.
            if (portraitMaterial == null)
            {
                GUI.DrawTextureWithTexCoords(bounds, portraitAtlas, uv);
                return;
            }

            var key = (face, tone);
            // A device can lose the GPU texture while the cache still holds its C# object. Redraw the
            // thumbnail on the next repaint in that case.
            if (!portraits.TryGetValue(key, out var thumbnail) || !thumbnail.IsCreated())
            {
                if (thumbnail == null)
                {
                    thumbnail = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32)
                    {
                        name = $"Career portrait {face}-{tone}",
                        wrapMode = TextureWrapMode.Clamp
                    };
                    portraits[key] = thumbnail;
                }
                ProceduralHumanoidRig.SetPortraitColors(portraitMaterial, face, tone);
                portraitMaterial.SetVector("_Region", new Vector4(uv.x, uv.y, uv.width, uv.height));
                var previous = RenderTexture.active;
                try
                { Graphics.Blit(portraitAtlas, thumbnail, portraitMaterial); }
                finally { RenderTexture.active = previous; }
            }
            GUI.DrawTexture(bounds, thumbnail);
        }

        private void OnDestroy()
        {
            foreach (var thumbnail in portraits.Values)
            {
                thumbnail.Release();
                Destroy(thumbnail);
            }
            if (portraitMaterial != null)
                Destroy(portraitMaterial);
        }
    }
}
