using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FC2026
{
    public sealed partial class LiveMatchHud
    {
        private static readonly Vector2 Top = new(.5f, 1f);
        private static readonly Vector2 Middle = new(.5f, .5f);
        private static readonly Vector2 RightCorner = new(1f, 0f);

        private void BuildLayout()
        {
            Stretch((RectTransform)transform);
            disc = MakeDisc();
            marker = Panel(transform, "Controlled player", theme.focus, Middle, 0, 0, 20, 20);
            marker.localRotation = Quaternion.Euler(0f, 0f, 45f);
            marker.GetComponent<Image>().raycastTarget = false;

            safeFrame = Group(transform, "Safe area");
            FitToScreen();
            controls = Group(safeFrame, "Live controls").gameObject;
            BuildControls(controls.transform);
            BuildBreakPanel();
            BuildScoreboard();
        }

        private void FitToScreen()
        {
            safeArea = Screen.safeArea;
            var parent = (RectTransform)transform.parent;
            // Screen.safeArea is measured in pixels. Convert both its size and centre
            // offset to canvas units before scaling the controls.
            float pixelsPerUnit = Screen.width / Mathf.Max(parent.rect.width, 1f);
            var size = safeArea.size / pixelsPerUnit;
            float scale = Mathf.Min(1f, Mathf.Min(size.x / 1080f, size.y / 660f));
            if (scale <= 0f)
                return;

            safeFrame.anchorMin = safeFrame.anchorMax = Middle;
            safeFrame.anchoredPosition = (safeArea.center - new Vector2(Screen.width, Screen.height) * .5f) / pixelsPerUnit;
            safeFrame.sizeDelta = size / scale;
            safeFrame.localScale = Vector3.one * scale;
        }

        private void BuildScoreboard()
        {
            var board = Panel(safeFrame, "Scoreboard", theme.panel, Top, 0, -56, 630, 76);
            Panel(board, "Home stripe", theme.focus, Middle, -311, 0, 8, 76);
            Panel(board, "Away stripe", theme.danger, Middle, 311, 0, 8, 76);
            Text(board, match.Config.homeTeam.displayName, theme.heading, 23, Middle, -207, 0, 184, 50);
            Text(board, match.Config.awayTeam.displayName, theme.heading, 23, Middle, 207, 0, 184, 50);
            score = Text(board, "", theme.success, 31, Middle, -53, 0, 112, 60);
            clock = Text(board, "", theme.heading, 25, Middle, 57, 0, 104, 60);
        }

        private void BuildControls(Transform root)
        {
            var input = play.Controls;
            var stick = Circle(root, "Move", new Color(.015f, .07f, .11f, .54f), Vector2.zero, 175, 175, 260);
            var thumb = Circle(stick, "Thumb", theme.focus, Middle, 0, 0, 88);
            thumb.GetComponent<Image>().raycastTarget = false;
            stick.gameObject.AddComponent<MatchTouchPad>().BindStick(input, thumb);

            var sprint = Circle(root, "Sprint", theme.panelSoft, RightCorner, -144, 302, 146);
            Text(sprint, "SPRINT", theme.heading, 24, Middle, 0, 0, 134, 60);
            sprint.gameObject.AddComponent<MatchTouchPad>().BindSprint(input, new Color(.02f, .45f, .36f));
            ActionPad(root, "PASS", theme.focus, theme.inverse, -284, 114, 148, input.PressPass);
            ActionPad(root, "SHOOT", theme.success, theme.inverse, -102, 123, 166, input.PressShoot);
            ActionPad(root, "SWITCH", theme.panel, theme.heading, -318, 285, 138, input.PressSwitchPlayer);

            var pause = Panel(root, "Pause", theme.panel, Vector2.one, -101, -56, 164, 76);
            Text(pause, "PAUSE", theme.heading, 24, Middle, 0, 0, 155, 60);
            Bind(pause, match.TogglePause);
            var label = Panel(root, "Player name", theme.overlay, new Vector2(.5f, 0), 0, 51, 280, 64);
            playerName = Text(label, "", theme.heading, 23, Middle, 0, 0, 260, 56);
            notice = Text(root, "", theme.heading, 28, Top, 0, -145, 680, 66);
        }

        private void BuildBreakPanel()
        {
            var panel = Panel(safeFrame, "Match break", theme.panel, Middle, 0, -20, 600, 364);
            breakPanel = panel.gameObject;
            breakTitle = Text(panel, "", theme.heading, 38, Middle, 0, 105, 560, 70);
            var resume = Panel(panel, "Resume", theme.success, Middle, 0, 8, 498, 84);
            continueButton = resume.gameObject;
            continueText = Text(resume, "", theme.inverse, 26, Middle, 0, 0, 480, 70);
            Bind(resume, ContinueMatch);
            var exit = Panel(panel, "Return to club", theme.panelSoft, Middle, 0, -94, 498, 84);
            Text(exit, "RETURN TO CLUB", theme.heading, 24, Middle, 0, 0, 480, 70);
            Bind(exit, () => leave());
        }

        private void ActionPad(Transform parent, string caption, Color background, Color text,
            float x, float y, float size, UnityAction action)
        {
            var pad = Circle(parent, caption, background, RightCorner, x, y, size);
            Text(pad, caption, text, 24, Middle, 0, 0, size - 8, 60);
            Bind(pad, action);
        }

        private static void Bind(RectTransform target, UnityAction action)
        {
            var button = RuntimeUI.MakeClickable(target.gameObject, action);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        private static RectTransform Group(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            Stretch(rect);
            return rect;
        }

        private static void Stretch(RectTransform rect) =>
            RuntimeUI.Anchor(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        private static RectTransform Panel(Transform parent, string name, Color color, Vector2 anchor,
            float x, float y, float width, float height)
        {
            var panel = RuntimeUI.Panel(parent, name, color, anchor, anchor);
            var rect = (RectTransform)panel.transform;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private RectTransform Circle(Transform parent, string name, Color color, Vector2 anchor,
            float x, float y, float size)
        {
            var rect = Panel(parent, name, color, anchor, x, y, size, size);
            rect.GetComponent<Image>().sprite = disc;
            return rect;
        }

        private static TMP_Text Text(Transform parent, string caption, Color color, float size,
            Vector2 anchor, float x, float y, float width, float height)
        {
            var text = RuntimeUI.Label(parent, caption, size, color, TextAlignmentOptions.Center);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private Sprite MakeDisc()
        {
            // One shared alpha mask keeps the thumb and action pads round at any scale.
            const int size = 128;
            const float radius = size * .5f;
            discTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            discTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var offset = new Vector2(x + .5f - radius, y + .5f - radius);
                    var alpha = (byte)(255f * Mathf.Clamp01(radius - offset.magnitude));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }
            discTexture.SetPixels32(pixels);
            discTexture.Apply(false, true);
            return Sprite.Create(discTexture, new Rect(0, 0, size, size), Middle);
        }
    }
}
