using FC2026.Gameplay;
using UnityEngine;

namespace FC2026.Core
{
    /// <summary>Fixed north-up view, matching the broadcast camera after either side changes ends.</summary>
    public sealed class TacticalRadar
    {
        private const float Width = PitchBoundary.PitchWidth;
        private const float Length = PitchBoundary.PitchLength;
        private const float Margin = 6f;
        private const float MapWidth = Width + 2f * Margin;
        private const float MapHeight = Length + 2f * Margin;
        private Texture2D pitch;
        private bool collapsed;

        public void Toggle() => collapsed = !collapsed;

        public Rect HitArea(Rect map) => collapsed && map.width > 0f
            ? new Rect(map.x, map.y, 56f, 40f) : map;

        public void Release()
        {
            if (pitch != null)
                Object.Destroy(pitch);
        }

        // safe is in GUI coordinates. Reserve the joystick's full touch radius,
        // including the invisible area where a drag can begin.
        public static Rect Bounds(Rect safe, Rect board, float joystickRadius)
        {
            float bottom = joystickRadius > 0f
                ? safe.yMax - 30f - joystickRadius * (1f + Mathf.Sqrt(2.6f))
                : safe.yMax - 48f;
            float room = Mathf.Min(board.xMin - safe.xMin - 16f,
                (bottom - safe.yMin - 16f) * MapWidth / MapHeight);
            float width = Mathf.Min(room, Mathf.Clamp(safe.height * .23f, 72f, 132f));
            if (width < 58f)
                return Rect.zero;
            return new Rect(safe.x + 8f, safe.y + 8f, width, width * MapHeight / MapWidth);
        }

        public static Vector2 Project(Rect map, Vector3 position)
        {
            // Positive pitch Z points up the map. Subtract it because screen Y increases downwards.
            return new Vector2(
                map.center.x + Mathf.Clamp(position.x, -Width / 2f, Width / 2f) * map.width / MapWidth,
                map.center.y - Mathf.Clamp(position.z, -Length / 2f, Length / 2f) * map.height / MapHeight);
        }

        public void Draw(Rect map, BallController ball, FootballPlayerController controlled, GUIStyle label,
            FootballPlayerController passPreview)
        {
            if (map.width <= 0f || ball == null)
                return;
            if (collapsed)
            {
                if (Application.isMobilePlatform)
                    GUI.Box(HitArea(map), "MAP", label);
                else if (GUI.Button(HitArea(map), "MAP", label))
                    Toggle();
                return;
            }
            // Touch input is handled once in Update, independent of IMGUI mouse emulation.
            if (!Application.isMobilePlatform && GUI.Button(map, GUIContent.none, GUIStyle.none))
                Toggle();
            if (Event.current.type != EventType.Repaint)
                return;

            if (pitch == null)
                pitch = CreatePitch();
            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(map, pitch);
            float size = Mathf.Clamp(map.width * .055f, 4f, 7f);
            var players = FootballPlayerController.All;
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || !player.isActiveAndEnabled)
                    continue;
                bool home = player.TeamId == 1;
                Marker(Project(map, player.transform.position), size, home,
                    home ? new Color32(70, 221, 245, 255) : new Color32(255, 125, 96, 255));
            }

            var receiver = ball.IntendedReceiver;
            if (receiver != null && controlled != null && receiver.TeamId == controlled.TeamId)
                Marker(Project(map, receiver.transform.position), size + 3f, true, Color.yellow);
            else if (passPreview != null)
            {
                // The open ring leaves the teammate visible. Yellow is reserved for a pass in flight.
                var center = Project(map, passPreview.transform.position);
                float diameter = size + 10f;
                var rim = new Rect(center.x - diameter / 2f, center.y - diameter / 2f, diameter, diameter);
                GUI.color = new Color32(4, 17, 25, 255);
                GUI.DrawTexture(rim, HubTheme.RingTexture());
                GUI.color = new Color32(126, 255, 148, 255);
                GUI.DrawTexture(new Rect(rim.x + 1f, rim.y + 1f, diameter - 2f, diameter - 2f),
                    HubTheme.RingTexture());
            }
            if (controlled != null)
            {
                var active = Project(map, controlled.transform.position);
                Marker(active, size + 4f, true, Color.cyan);
                Marker(active, size, true, new Color32(6, 40, 62, 255));
            }

            var point = Project(map, ball.Position);
            Marker(point, size + 1f, true, Color.black);
            Marker(point, size - 1f, true, Color.white);
            GUI.color = previous;
        }

        private static void Marker(Vector2 center, float size, bool round, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - size / 2f, center.y - size / 2f, size, size),
                round ? HubTheme.CircleTexture() : Texture2D.whiteTexture);
        }

        // Build the markings once, in metres. The ball and players use the same scale.
        private static Texture2D CreatePitch()
        {
            const int w = (int)MapWidth * 2;
            const int h = (int)MapHeight * 2;
            var surface = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Tactical radar",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int col = 0; col < w; col++)
                {
                    float x = Mathf.Abs((col + .5f) * .5f - MapWidth / 2f);
                    float z = Mathf.Abs((row + .5f) * .5f - MapHeight / 2f);
                    float end = Length / 2f - z;
                    bool marked = (x <= Width / 2f + .5f && end >= -.5f &&
                        (Mathf.Abs(x - Width / 2f) <= .5f || Mathf.Abs(end) <= .5f || z <= .5f ||
                         Mathf.Abs(Mathf.Sqrt(x * x + z * z) - 9.15f) <= .5f ||
                         (x <= 20.66f && end <= 17f && (x >= 19.66f || end >= 16f)))) ||
                        (x <= PitchBoundary.GoalWidth / 2f && end < 0f && end >= -2f);
                    pixels[row * w + col] = marked
                        ? new Color32(174, 217, 213, 190) : new Color32(5, 24, 39, 184);
                }
            surface.SetPixels32(pixels);
            surface.Apply(false, true);
            return surface;
        }
    }
}
