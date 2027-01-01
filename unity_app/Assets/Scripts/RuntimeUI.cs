using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FC2026
{
    internal static class RuntimeUI
    {
        internal static FC2026UITheme LoadTheme(FC2026UITheme assigned)
        {
            if (assigned != null)
                return assigned;
            // A missing Resources asset silently creates a theme with default colours.
            // Check the asset name if a scene loses its palette at runtime.
            var bundled = Resources.Load<FC2026UITheme>("FC2026UITheme");
            return bundled != null ? bundled : ScriptableObject.CreateInstance<FC2026UITheme>();
        }

        internal static Canvas CreateCanvas(string name, bool portrait = false)
        {
            var root = new GameObject(name);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = portrait ? new Vector2(1080, 1920) : new Vector2(1920, 1080);
            root.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        internal static GameObject Panel(Transform parent, string name, Color color, Vector2 min, Vector2 max)
        {
            var panel = new GameObject(name, typeof(RectTransform));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = min;
            rect.anchorMax = max;
            panel.AddComponent<Image>().color = color;
            return panel;
        }

        internal static TMP_Text Label(Transform parent, string text, float size, Color color, TextAlignmentOptions alignment)
        {
            var obj = new GameObject("Label");
            obj.transform.SetParent(parent, false);
            var label = obj.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            return label;
        }

        internal static Button CreateButton(FC2026UITheme theme, Transform parent, string text, Color accent,
            UnityAction action, float size = 12f, float blend = .22f)
        {
            var color = Color.Lerp(theme.panelSoft, accent, blend);
            var panel = Panel(parent, text, color, Vector2.zero, Vector2.one);
            var button = MakeClickable(panel, action);
            var caption = Label(panel.transform, text, size, theme.heading, TextAlignmentOptions.Center);
            Anchor(caption.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return button;
        }

        internal static Button MakeClickable(GameObject panel, UnityAction action)
        {
            var button = panel.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Image>();
            button.onClick.AddListener(action);
            return button;
        }

        internal static void ConfigureCardGrid(GameObject content, Vector2 cellSize, float gap)
        {
            var layout = content.AddComponent<GridLayoutGroup>();
            layout.cellSize = cellSize;
            layout.spacing = new Vector2(gap, gap);
            layout.padding = new RectOffset(18, 18, 18, 18);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
        }

        internal static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        internal static string FormatMoney(int amount) =>
            amount >= 1_000_000 ? $"€{amount / 1_000_000f:0.0}M" : $"€{amount / 1_000f:0}K";

        internal static string SigningError(SigningResult result) => result switch
        {
            SigningResult.AlreadyInSquad => "PLAYER ALREADY IN YOUR SQUAD",
            SigningResult.InsufficientFunds => "TRANSFER BUDGET TOO LOW",
            _ => "SQUAD NOT READY"
        };
    }
}
