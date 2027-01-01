using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private int settingsPage;

        private static readonly (string Title, string Instructions)[] Controls =
        {
            ("TOUCH  •  ATTACK",
                "Steer with the stick. Hold Sprint to run.\n" +
                "Tap Pass or hold it for a lob.\n" +
                "Hold Shoot, then release to fire."),
            ("TOUCH  •  DEFENCE",
                "Tap Switch to change player.\n" +
                "Hold Jockey to face your opponent.\n" +
                "Tap Tackle or hold Press for help."),
            ("KEYBOARD  •  ATTACK",
                "Move with WASD or the arrow keys.\n" +
                "Tap E to pass or hold it to lob.\n" +
                "Hold Space, then release to shoot."),
            ("KEYBOARD  •  DEFENCE",
                "Press Tab to switch or X to tackle.\n" +
                "Hold Left Alt to jockey or C to press.\n" +
                "Hold Shift to sprint."),
            ("MATCH DISPLAY",
                "Phones use landscape during matches.\n" +
                "Tap the radar or press M to hide it.\n" +
                "Tap Map or press M to show it again.")
        };

        private void DrawSettingsScreen(Rect panel)
        {
            float top = DrawHeader(panel, "SETTINGS", null, true, CloseSettings);
            var view = new SettingsLayout(panel, top, Controls.Length);
            // Rotation can fit more instructions on each page. Clamp the old page number before
            // calculating the first visible topic.
            settingsPage = Mathf.Min(settingsPage, view.PageCount - 1);
            int first = settingsPage * view.CardsPerPage;
            for (int i = 0; i < view.CardsPerPage && first + i < Controls.Length; i++)
            {
                var entry = Controls[first + i];
                var card = view.Card(i);
                GUI.Box(card, GUIContent.none, cardStyle);
                float titleHeight = Mathf.Clamp(card.height * .28f, 22f, 32f);
                FittedLabel(new Rect(card.x + 10f, card.y + 2f, card.width - 20f, titleHeight),
                    entry.Title, tileLabelStyle);
                FittedLabel(new Rect(card.x + 10f, card.y + titleHeight + 2f,
                    card.width - 20f, card.height - titleHeight - 6f), entry.Instructions, bodyStyle);
            }

            if (view.PageCount > 1)
            {
                if (GUI.Button(view.Previous, "‹", backStyle))
                    settingsPage = (settingsPage + view.PageCount - 1) % view.PageCount;
                if (GUI.Button(view.Next, "›", backStyle))
                    settingsPage = (settingsPage + 1) % view.PageCount;
                FittedLabel(view.Page, $"{settingsPage + 1} / {view.PageCount}", noticeStyle);
            }
        }

        private void CloseSettings()
        {
            showSettingsScreen = false;
            showHomeScreen = true;
        }
    }
}
