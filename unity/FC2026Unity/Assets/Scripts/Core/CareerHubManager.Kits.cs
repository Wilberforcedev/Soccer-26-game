using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private const int GoalkeeperSlot = 3;
        private GUIStyle kitNumberStyle;

        private void DrawKitRoom(Rect panel)
        {
            var club = CareerLeagueSystem.GetManagedClub(save);
            var slots = CareerKitSystem.SlotNames;
            var palettes = CareerKitSystem.PresetNames;
            int active = CareerKitSystem.GetActiveMatchSlot(club.Id);
            float top = DrawHeader(panel, "KIT ROOM", $"{club.Name}  •  Match kit  {slots[active]}",
                true, () => showKitRoom = false);
            if (!showKitRoom)
                return;

            var view = new KitRoomLayout(panel, top, slots.Length, palettes.Length);
            for (int i = 0; i < slots.Length; i++)
            {
                var tab = view.Tab(i);
                string label = i == GoalkeeperSlot && tab.width < 112f ? "GK" : slots[i];
                if (!PageTab(tab, label, selectedKitSlot == i))
                    continue;

                // The selected tab drives the preview. Only outfield tabs may change the shirt used for
                // the next match.
                selectedKitSlot = i;
                if (i != GoalkeeperSlot && active != i)
                    CareerKitSystem.SetActiveMatchSlot(club.Id, i);
            }

            bool keeper = selectedKitSlot == GoalkeeperSlot;
            // Preset zero passes this colour through unchanged. Compare the keeper fallback here with
            // the match renderer if the two shirts disagree.
            var primary = ToColor(keeper ? club.GoalkeeperColor : club.PrimaryColor);
            var secondary = ToColor(club.SecondaryColor);
            int selected = CareerKitSystem.GetPreset(club.Id, selectedKitSlot);
            GUI.Box(view.Preview, GUIContent.none, heroCardStyle);
            string slot = slots[selectedKitSlot];
            FittedLabel(view.SlotName, view.SlotName.width < 120f ? slot : slot + " KIT", cardTitleStyle);
            FittedLabel(view.PaletteName, PaletteLabel(palettes[selected], view.PaletteName), cardValueStyle);
            var shirt = CareerKitSystem.PreviewPrimary(selected, primary);
            var trim = CareerKitSystem.PreviewSecondary(selected, secondary);
            DrawKitShirt(view.Shirt, shirt, trim, keeper ? "1" : "9");
            DrawKitColour(view.Colour(0), shirt, "Primary");
            DrawKitColour(view.Colour(1), trim, "Secondary");

            for (int i = 0; i < palettes.Length; i++)
            {
                var card = view.Palette(i);
                GUI.Box(card.Card, GUIContent.none, i == selected ? heroCardStyle : cardStyle);
                DrawColourSample(card.Primary, CareerKitSystem.PreviewPrimary(i, primary));
                DrawColourSample(card.Secondary, CareerKitSystem.PreviewSecondary(i, secondary));
                FittedLabel(card.Label, PaletteLabel(palettes[i], card.Label), tableHeaderStyle);
                if (i == selected)
                    HubTheme.Divider(card.Marker, HubTheme.AccentTextColor);

                if (GUI.Button(card.Card, GUIContent.none, hitboxStyle) && i != selected)
                {
                    CareerKitSystem.SetPreset(club.Id, selectedKitSlot, i);
                    notice = slot + " kit saved.";
                }
            }
        }

        private static string PaletteLabel(string name, Rect rect) =>
            rect.width < 102f ? name.Replace(' ', '\n') : name;

        private void DrawKitColour(Rect row, Color colour, string label)
        {
            float size = Mathf.Min(32f, Mathf.Min(row.height - 2f, row.width * .23f));
            DrawColourSample(new Rect(row.x, row.center.y - size * .5f, size, size), colour);
            float textX = row.x + size + 5f;
            FittedLabel(new Rect(textX, row.y, row.xMax - textX, row.height), label, cardCaptionStyle);
        }

        private static void DrawColourSample(Rect rect, Color colour)
        {
            var previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, HubTheme.RoundedShape(6));
            GUI.color = previous;
        }

        private void DrawKitShirt(Rect area, Color primary, Color secondary, string number)
        {
            Rect Part(float x, float y, float width, float height) =>
                new Rect(area.x + x * area.width, area.y + y * area.height,
                    width * area.width, height * area.height);

            var previous = GUI.color;
            GUI.color = primary;
            GUI.DrawTexture(Part(.22f, .08f, .56f, .86f), HubTheme.RoundedShape(10));
            GUI.DrawTexture(Part(.03f, .08f, .24f, .32f), HubTheme.RoundedShape(10));
            GUI.DrawTexture(Part(.73f, .08f, .24f, .32f), HubTheme.RoundedShape(10));
            GUI.color = secondary;
            GUI.DrawTexture(Part(.37f, .06f, .26f, .10f), HubTheme.RoundedShape(8));
            GUI.DrawTexture(Part(.03f, .36f, .19f, .04f), Texture2D.whiteTexture);
            GUI.DrawTexture(Part(.78f, .36f, .19f, .04f), Texture2D.whiteTexture);
            GUI.DrawTexture(Part(.22f, .78f, .56f, .05f), Texture2D.whiteTexture);
            kitNumberStyle ??= HubTheme.Label(64, Color.white, TextAnchor.MiddleCenter, true);
            FittedLabel(Part(.22f, .23f, .56f, .46f), number, kitNumberStyle);
            GUI.color = previous;
        }
    }
}
