using UnityEngine;

namespace FC2026.Gameplay
{
    // The torso unwraps once, with the chest at u=.25 and the back at u=.75.
    internal static class MatchShirt
    {
        private const int Width = 256;
        private const int Height = 128;
        private static readonly Color DarkInk = new Color32(12, 21, 36, 255);
        private static readonly Color LightInk = new Color32(252, 253, 249, 255);

        // Five-bit rows, top first. The angled corners keep the numerals distinct at distance.
        private static readonly byte[,] Digits =
        {
            { 14,17,17,17,17,17,14 }, { 4,12, 4, 4, 4, 4,14 },
            { 30, 1, 1,14,16,16,31 }, { 30, 1, 1,14, 1, 1,30 },
            { 17,17,17,31, 1, 1, 1 }, { 31,16,16,30, 1, 1,30 },
            { 14,16,16,30,17,17,14 }, { 31, 1, 2, 4, 8, 8, 8 },
            { 14,17,17,14,17,17,14 }, { 14,17,17,15, 1, 1,14 }
        };

        public static Texture2D Create(Color primary, Color trim, int number, bool keeper)
        {
            var ink = primary.grayscale > 0.53f ? DarkInk : LightInk;
            if (Mathf.Abs(trim.grayscale - primary.grayscale) < 0.15f)
                trim = Color.Lerp(trim, ink, 0.55f);
            var pixels = new Color32[Width * Height];
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                {
                    var offset = Mathf.Abs(x % 128 - 64);
                    var seam = 64 - offset;
                    var color = primary;
                    if (seam < 8 + y / 28 || y < 4)
                        color = trim;
                    else if (seam < 13 + y / 28)
                        color = Color.Lerp(primary, trim, 0.45f);
                    else if (x < 128)
                    {
                        // A chevron for keepers and a tonal pinstripe for outfield shirts.
                        if (keeper ? (y - offset / 2 + 128) % 16 < 6 : offset % 12 < 2)
                            color = Color.Lerp(primary, trim, keeper ? 0.28f : 0.14f);
                    }

                    var collar = x < 128 ? Mathf.Max(0, 13 - offset / 2) : 0;
                    if (y >= Height - 5 - collar)
                        color = trim;
                    if (y >= Height - 2 - collar)
                        color = ink;
                    var fabric = ((x + y) & 1) == 0 ? 0.975f : 1f;
                    pixels[y * Width + x] = new Color(color.r * fabric, color.g * fabric, color.b * fabric, 1f);
                }

            // A small two-colour shield sits over the left chest.
            for (var row = 0; row < 14; row++)
            {
                var half = Mathf.Min(6, row + 1);
                for (var dx = -half; dx <= half; dx++)
                    pixels[(84 + row) * Width + 45 + dx] =
                        Mathf.Abs(dx) == half || row == 13 ? ink : dx < 0 ? trim : primary;
            }

            if (number > 0)
            {
                PrintNumber(pixels, number, 192, 73, 5, 7, ink);
                PrintNumber(pixels, number, 64, 63, 2, 3, ink);
            }
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true)
            {
                name = "Match shirt " + number,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static void PrintNumber(Color32[] pixels, int number, int x, int y, int sx, int sy, Color32 ink)
        {
            // The glyphs have a one-column gap between digits. Leave the trailing gap out when centring the number.
            var count = number >= 10 ? 2 : 1;
            var left = x - (count * 6 - 1) * sx / 2;
            var bottom = y - 7 * sy / 2;
            for (var i = 0; i < count; i++)
            {
                var digit = i == count - 1 ? number % 10 : number / 10;
                for (var row = 0; row < 7; row++)
                    for (var column = 0; column < 5; column++)
                    {
                        if ((Digits[digit, row] & (16 >> column)) == 0)
                            continue;
                        for (var dy = 0; dy < sy; dy++)
                            for (var dx = 0; dx < sx; dx++)
                                pixels[(bottom + (6 - row) * sy + dy) * Width + left + (6 * i + column) * sx + dx] = ink;
                    }
            }
        }
    }
}
