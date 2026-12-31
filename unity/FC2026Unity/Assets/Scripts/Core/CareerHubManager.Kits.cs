using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawKitRoom(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var club = CareerLeagueSystem.GetManagedClub(save);
            var headerY = DrawHeader(panel, "KIT ROOM",
                club.Name + "  •  preview and save club palettes", true, () => showKitRoom = false);
            var gap = 8f;
            var slotW = (width - gap * 3f) / 4f;
            var tabHeight = Mathf.Clamp(panel.height * 0.062f, 30f, 40f);
            for (var i = 0; i < CareerKitSystem.SlotNames.Length; i++)
            {
                if (GUI.Button(new Rect(x + i * (slotW + gap), headerY, slotW, tabHeight),
                    CareerKitSystem.SlotNames[i], HubTheme.Tab(
                        HubTheme.ResponsiveFontSize(50f, 11, 17), selectedKitSlot == i)))
                {
                    selectedKitSlot = i;
                    if (i < 3)
                        CareerKitSystem.SetActiveMatchSlot(club.Id, i);
                }
            }

            var footerY = panel.yMax - 56f;
            var presetHeight = Mathf.Clamp(panel.height * 0.11f, 50f, 74f);
            var presetsY = footerY - presetHeight - 10f;
            var previewY = headerY + tabHeight + 10f;
            var previewHeight = Mathf.Max(90f, presetsY - previewY - 26f);
            var preview = new Rect(x, previewY, width, previewHeight);
            GUI.Box(preview, GUIContent.none, heroCardStyle);

            var presetIndex = CareerKitSystem.GetPreset(club.Id, selectedKitSlot);
            var primary = CareerKitSystem.PreviewPrimary(presetIndex, ToColor(club.PrimaryColor));
            var secondary = CareerKitSystem.PreviewSecondary(presetIndex, ToColor(club.SecondaryColor));
            DrawKitShirt(preview, primary, secondary);

            var infoX = preview.x + preview.width * 0.58f;
            var infoWidth = preview.width * 0.40f;
            GUI.Label(new Rect(infoX, preview.y + 12f, infoWidth, 30f),
                CareerKitSystem.PresetNames[presetIndex], cardValueStyle);
            GUI.Label(new Rect(infoX, preview.y + 44f,
                infoWidth, 20f), CareerKitSystem.SlotNames[selectedKitSlot] + " KIT", cardTitleStyle);

            var swatchY = preview.y + Mathf.Max(72f, preview.height * 0.52f);
            var swatchSize = Mathf.Clamp(preview.height * 0.2f, 22f, 34f);
            var swatchGap = Mathf.Clamp(swatchSize * 1.8f, 44f, 64f);
            GUI.Label(new Rect(infoX, swatchY - 20f, infoWidth, 18f), "PRIMARY", cardCaptionStyle);
            GUI.color = primary;
            GUI.DrawTexture(new Rect(infoX, swatchY, swatchSize, swatchSize), HubTheme.RoundedShape(8));
            GUI.Label(new Rect(infoX + swatchSize + swatchGap, swatchY - 20f,
                infoWidth - swatchSize - swatchGap, 18f), "SECONDARY", cardCaptionStyle);
            GUI.color = secondary;
            GUI.DrawTexture(new Rect(infoX + swatchSize + swatchGap, swatchY, swatchSize, swatchSize),
                HubTheme.RoundedShape(8));
            GUI.color = Color.white;

            var activeKit = CareerKitSystem.GetActiveMatchSlot(club.Id);
            GUI.Label(new Rect(x, preview.yMax + 4f, width, 18f),
                $"MATCH KIT: {CareerKitSystem.SlotNames[activeKit]}  •  KEEPERS USE THEIR OWN PALETTE", cardCaptionStyle);

            var totalGap = 6f;
            var swatchWidth = (width - totalGap * (CareerKitSystem.PresetNames.Length - 1)) /
                              CareerKitSystem.PresetNames.Length;
            for (var i = 0; i < CareerKitSystem.PresetNames.Length; i++)
            {
                var rect = new Rect(x + i * (swatchWidth + totalGap), presetsY, swatchWidth, presetHeight);
                var selected = presetIndex == i;
                GUI.Box(rect, GUIContent.none, selected ? heroCardStyle : cardStyle);
                var primaryPreview = CareerKitSystem.PreviewPrimary(i, ToColor(club.PrimaryColor));
                var secondaryPreview = CareerKitSystem.PreviewSecondary(i, ToColor(club.SecondaryColor));
                var blockWidth = (rect.width - 16f) * 0.5f;
                var blockHeight = Mathf.Clamp(rect.height * 0.44f, 14f, 26f);
                GUI.color = primaryPreview;
                GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 7f, blockWidth - 3f, blockHeight),
                    HubTheme.RoundedShape(6));
                GUI.color = secondaryPreview;
                GUI.DrawTexture(new Rect(rect.x + 6f + blockWidth + 2f, rect.y + 7f,
                    blockWidth - 3f, blockHeight), HubTheme.RoundedShape(6));
                GUI.color = Color.white;
                GUI.Label(new Rect(rect.x + 4f, rect.y + blockHeight + 10f, rect.width - 8f, rect.height - blockHeight - 12f),
                    CareerKitSystem.PresetNames[i], tileCaptionStyle);
                if (GUI.Button(rect, GUIContent.none, hitboxStyle))
                {
                    CareerKitSystem.SetPreset(club.Id, selectedKitSlot, i);
                    notice = CareerKitSystem.SlotNames[selectedKitSlot] + " kit saved.";
                }
            }

            if (GUI.Button(new Rect(x, footerY, width, 44f), "BACK TO CAREER", buttonStyle))
                showKitRoom = false;
        }

        private void DrawKitShirt(Rect preview, Color primary, Color secondary)
        {
            var shirtHeight = Mathf.Clamp(preview.height * 0.72f, 70f, 170f);
            var shirtWidth = shirtHeight * 0.86f;
            var cx = preview.x + preview.width * 0.30f;
            var cy = preview.y + (preview.height - shirtHeight) * 0.5f;
            var body = new Rect(cx - shirtWidth * 0.32f, cy + shirtHeight * 0.14f,
                shirtWidth * 0.64f, shirtHeight * 0.86f);
            var previous = GUI.color;
            GUI.color = primary;
            GUI.DrawTexture(body, HubTheme.RoundedShape(12));
            GUI.DrawTexture(new Rect(body.x - shirtWidth * 0.24f, body.y,
                shirtWidth * 0.26f, shirtHeight * 0.34f), HubTheme.RoundedShape(10));
            GUI.DrawTexture(new Rect(body.xMax - shirtWidth * 0.02f, body.y,
                shirtWidth * 0.26f, shirtHeight * 0.34f), HubTheme.RoundedShape(10));
            GUI.color = secondary;
            GUI.DrawTexture(new Rect(body.x + body.width * 0.34f, body.y - 2f, body.width * 0.32f, 14f),
                HubTheme.RoundedShape(6));
            GUI.DrawTexture(new Rect(body.x, body.y + body.height * 0.62f, body.width, 6f),
                HubTheme.SolidTexture(Color.white));
            GUI.color = Color.white;
            GUI.Label(new Rect(body.x, body.y + body.height * 0.2f, body.width, body.height * 0.4f), "9",
                HubTheme.Label(HubTheme.ResponsiveFontSize(26f, 24, 46), secondary,
                    TextAnchor.MiddleCenter, true));
            GUI.color = previous;
        }
    }
}
