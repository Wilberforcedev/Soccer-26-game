using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawSquadManagement(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var club = CareerLeagueSystem.GetManagedClub(save);
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var formation = CareerFormationSystem.NormalizeFormation(save.formationId);
            var mentality = CareerFormationSystem.NormalizeTacticalStyle(save.tacticalStyle);

            var chipWidth = Mathf.Clamp(width * 0.17f, 92f, 132f);
            var y = DrawHeader(panel, "SQUAD & TACTICS", $"{formation}  •  {mentality}", true,
                () => showSquadManagement = false, chipWidth + 8f);
            HubTheme.Chip(new Rect(x + width - chipWidth, panel.y + 12f, chipWidth,
                    Mathf.Clamp(panel.height * 0.062f, 30f, 42f)),
                "OVR " + SquadRating(squad), HubTheme.AccentTextColor, HubTheme.ResponsiveFontSize(60f, 11, 16));

            var gap = 6f;
            var footerHeight = Mathf.Clamp(panel.height * 0.085f, 40f, 56f);
            var footerY = panel.yMax - footerHeight - 12f;
            var tabHeight = Mathf.Clamp(panel.height * 0.06f, 30f, 40f);
            var tabFont = HubTheme.ResponsiveFontSize(58f, 11, 16);
            var labelWidth = Mathf.Clamp(width * 0.18f, 90f, 132f);

            GUI.Label(new Rect(x, y, labelWidth - 4f, tabHeight), "FORMATION", cardTitleStyle);
            var formations = CareerFormationSystem.FormationIds;
            var tabLeft = x + labelWidth;
            var tabWidth = (x + width - tabLeft - gap * (formations.Length - 1)) / formations.Length;
            for (var i = 0; i < formations.Length; i++)
            {
                var id = formations[i];
                if (GUI.Button(new Rect(tabLeft + i * (tabWidth + gap), y, tabWidth, tabHeight), id,
                    HubTheme.Tab(tabFont, save.formationId == id)))
                {
                    save.formationId = id;
                    CareerSaveSystem.Save(save);
                    notice = "Formation saved: " + id;
                }
            }
            y += tabHeight + 6f;

            GUI.Label(new Rect(x, y, labelWidth - 4f, tabHeight), "MENTALITY", cardTitleStyle);
            var styles = CareerFormationSystem.TacticalStyles;
            var styleLeft = x + labelWidth;
            var styleWidth = (x + width - styleLeft - gap * (styles.Length - 1)) / styles.Length;
            for (var i = 0; i < styles.Length; i++)
            {
                var style = styles[i];
                if (GUI.Button(new Rect(styleLeft + i * (styleWidth + gap), y, styleWidth, tabHeight), style,
                    HubTheme.Tab(tabFont, save.tacticalStyle == style)))
                {
                    save.tacticalStyle = style;
                    CareerSaveSystem.Save(save);
                    notice = "Team mentality saved: " + style;
                }
            }
            y += tabHeight + 10f;

            var contentHeight = Mathf.Max(80f, footerY - y - 8f);
            var canPitch = width >= 560f && contentHeight >= 250f;
            if (canPitch && !squadListView)
                DrawSquadPitch(new Rect(x, y, width, contentHeight), squad, formation, mentality);
            else
                DrawSquadList(new Rect(x, y, width, contentHeight), squad);

            int buttons = canPitch ? 4 : 3;
            float buttonWidth = (width - gap * (buttons - 1)) / buttons;
            Rect Footer(int index) => new Rect(x + (buttonWidth + gap) * index, footerY, buttonWidth, footerHeight);
            if (GUI.Button(Footer(0), "BACK", buttonStyle))
                showSquadManagement = false;
            if (GUI.Button(Footer(1), "ACADEMY", accentButtonStyle))
                OpenAcademy();
            if (canPitch && GUI.Button(Footer(2), squadListView ? "PITCH VIEW" : "LIST VIEW", buttonStyle))
                squadListView = !squadListView;
            if (GUI.Button(Footer(buttons - 1), "TABLE", buttonStyle))
            {
                showSquadManagement = false;
                OpenLeagueTable();
            }
        }

        private void DrawSquadList(Rect area, WorldPlayer[] squad)
        {
            var rowHeight = Mathf.Clamp(area.height * 0.055f, 20f, 30f);
            var innerWidth = area.width - 22f;
            var columns = new[] { 0f, .06f, .405f, .49f, .56f, .66f, .75f, .83f, .915f, 1f };
            var headers = new[] { "#", "NAME", "POS", "AGE", "FIT", "OVR", "PAC", "SHO", "PAS" };
            GUI.DrawTexture(new Rect(area.x, area.y, innerWidth, rowHeight), tableHeaderTexture);
            for (var i = 0; i < headers.Length; i++)
            {
                GUI.Label(new Rect(area.x + innerWidth * columns[i], area.y,
                    innerWidth * (columns[i + 1] - columns[i]), rowHeight), headers[i],
                    i == 1 ? tableHeaderNameStyle : tableHeaderStyle);
            }

            var view = new Rect(area.x, area.y + rowHeight + 2f, area.width, area.height - rowHeight - 2f);
            squadScroll = GUI.BeginScrollView(view, squadScroll,
                new Rect(0f, 0f, innerWidth, squad.Length * rowHeight + 4f));
            var cell = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleLeft };
            for (var i = 0; i < squad.Length; i++)
            {
                var player = squad[i];
                GUI.DrawTexture(new Rect(0f, i * rowHeight, innerWidth, rowHeight),
                    i % 2 == 1 ? tableAltRowTexture : tableRowTexture);
                if (GUI.Button(new Rect(0f, i * rowHeight, innerWidth, rowHeight), GUIContent.none,
                    save.nextStarterId == player.Id ? selectedRowStyle : rowStyle))
                {
                    selectedPlayer = player;
                    showSquadManagement = false;
                    showPlayerDetails = true;
                }
                var values = new[]
                {
                    player.ShirtNumber.ToString(), player.Name, PositionLabel(player.Position),
                    player.Age.ToString(), $"{CareerFitnessSystem.StaminaPercent(save, player.Id)}%",
                    player.Overall.ToString(), player.Pace.ToString(), player.Shooting.ToString(),
                    player.Passing.ToString()
                };
                for (var column = 0; column < values.Length; column++)
                {
                    var label = new Rect(innerWidth * columns[column], i * rowHeight,
                        innerWidth * (columns[column + 1] - columns[column]), rowHeight);
                    if (column == 1 && label.width >= 140f)
                    {
                        float size = rowHeight - 4f;
                        DrawPortrait(new Rect(label.x, label.y + 2f, size, size), player);
                        label.xMin += size + 5f;
                    }
                    GUI.Label(label, values[column], column == 1 ? tableNameStyle : cell);
                }
            }
            GUI.EndScrollView();
        }

        private void DrawSquadPitch(Rect area, WorldPlayer[] squad, string formation, string mentality)
        {
            var subsWidth = Mathf.Clamp(area.width * 0.3f, 180f, 260f);
            var gap = 8f;
            var pitch = new Rect(area.x, area.y, area.width - subsWidth - gap, area.height);
            var subs = new Rect(pitch.xMax + gap, area.y, subsWidth, area.height);

            GUI.Box(pitch, GUIContent.none, pitchStyle);
            HubTheme.PitchLines(pitch);

            var lineup = CareerLineup.Select(squad, formation, save.nextStarterId);
            var positions = CareerFormationSystem.GetPositions(formation, mentality);
            var primary = (Color32)CareerKitSystem.GetPrimary(save.managedClubId,
                CareerKitSystem.GetActiveMatchSlot(save.managedClubId), Color.white);

            var cardWidth = Mathf.Clamp(pitch.width * 0.13f, 40f, 70f);
            var cardHeight = Mathf.Clamp(pitch.height * 0.19f, 44f, 58f);
            var edge = pitch.width * 0.045f + 2f;
            var minX = pitch.x + edge + cardWidth * 0.5f;
            var maxX = pitch.xMax - edge - cardWidth * 0.5f;
            var minY = pitch.y + edge + cardHeight * 0.5f;
            var maxY = pitch.yMax - edge - cardHeight * 0.5f;
            for (var i = 0; i < positions.Length && i < lineup.Length; i++)
            {
                var point = positions[i];
                var nx = Mathf.Clamp01((point.x + 30f) / 60f);
                var ny = Mathf.Clamp01((point.z + 50f) / 62f);
                var cx = Mathf.Lerp(minX, maxX, nx);
                var cy = Mathf.Lerp(maxY, minY, ny);
                DrawPitchPlayer(new Rect(cx - cardWidth * 0.5f, cy - cardHeight * 0.5f, cardWidth, cardHeight),
                    lineup[i], primary);
            }

            GUI.Box(subs, GUIContent.none, cardStyle);
            var pad = Mathf.Clamp(area.width * 0.012f, 8f, 12f);
            var titleHeight = Mathf.Clamp(area.height * 0.06f, 18f, 26f);
            var bench = BenchPlayers(squad, lineup);
            GUI.Label(new Rect(subs.x + pad, subs.y + pad * 0.6f, subs.width - pad * 2f, titleHeight),
                $"SUBSTITUTES  •  {bench.Length}", cardTitleStyle);
            HubTheme.Divider(new Rect(subs.x + pad, subs.y + pad * 0.6f + titleHeight,
                subs.width - pad * 2f, 1f), HubTheme.TableHeaderColor);

            var listTop = subs.y + pad * 0.6f + titleHeight + 6f;
            var listHeight = Mathf.Max(30f, subs.yMax - listTop - pad * 0.6f);
            var rowHeight = Mathf.Clamp(listHeight * 0.16f, 34f, 54f);
            var listWidth = subs.width - pad * 1.2f;
            substitutesScroll = GUI.BeginScrollView(
                new Rect(subs.x + pad * 0.6f, listTop, listWidth, listHeight), substitutesScroll,
                new Rect(0f, 0f, listWidth - 18f, bench.Length * rowHeight + 2f));
            for (var i = 0; i < bench.Length; i++)
                DrawBenchRow(new Rect(0f, i * rowHeight, listWidth - 18f, rowHeight - 4f), bench[i]);
            GUI.EndScrollView();
        }

        private void DrawPitchPlayer(Rect rect, WorldPlayer player, Color32 primary)
        {
            GUI.Box(rect, GUIContent.none, pitchCardStyle);
            var pad = Mathf.Clamp(rect.width * 0.08f, 3f, 6f);
            var badgeHeight = Mathf.Clamp(rect.height * 0.24f, 11f, 15f);
            if (player == null)
            {
                GUI.Label(new Rect(rect.x, rect.y + rect.height * 0.4f, rect.width, badgeHeight), "—",
                    pitchPosStyle);
                return;
            }

            GUI.Label(new Rect(rect.x + pad, rect.y + pad * 0.5f, rect.width * 0.42f, badgeHeight),
                player.Overall.ToString(), pitchOvrStyle);
            GUI.Label(new Rect(rect.xMax - pad - rect.width * 0.42f, rect.y + pad * 0.5f,
                rect.width * 0.42f, badgeHeight), PositionLabel(player.Position), pitchPosStyle);

            var nameHeight = Mathf.Clamp(rect.height * 0.3f, 13f, 18f);
            var top = rect.y + pad * .5f + badgeHeight;
            var size = rect.yMax - nameHeight - 1f - top;
            var frame = new Rect(rect.center.x - size * .5f, top, size, size);
            var previous = GUI.color;
            GUI.color = primary;
            GUI.DrawTexture(frame, HubTheme.RoundedShape(8));
            GUI.color = previous;
            DrawPortrait(new Rect(frame.x + 1f, top + 1f, size - 2f, size - 2f), player);

            GUI.Label(new Rect(rect.x + pad * 0.5f, rect.yMax - nameHeight - 1f, rect.width - pad, nameHeight),
                ShortPlayerName(player.Name), pitchNameStyle);

            if (GUI.Button(rect, GUIContent.none, hitboxStyle))
            {
                selectedPlayer = player;
                showSquadManagement = false;
                showPlayerDetails = true;
            }
        }

        private void DrawBenchRow(Rect rect, WorldPlayer player)
        {
            GUI.Box(rect, GUIContent.none, pitchCardStyle);
            var pad = Mathf.Clamp(rect.height * 0.16f, 4f, 8f);
            var ovrWidth = Mathf.Clamp(rect.width * 0.2f, 26f, 40f);
            GUI.Label(new Rect(rect.x + pad, rect.y, ovrWidth, rect.height), player.Overall.ToString(),
                statValueStyle);
            var nameBox = new Rect(rect.x + pad + ovrWidth + 6f, rect.y,
                rect.width - ovrWidth - pad * 2f - 40f, rect.height);
            if (nameBox.width >= 104f)
            {
                float size = Mathf.Min(26f, rect.height - 6f);
                DrawPortrait(new Rect(nameBox.x, rect.center.y - size * .5f, size, size), player);
                nameBox.xMin += size + 4f;
            }
            GUI.Label(nameBox, ShortPlayerName(player.Name), subNameStyle);
            GUI.Label(new Rect(rect.xMax - pad - 34f, rect.y, 34f, rect.height),
                PositionLabel(player.Position), pitchPosStyle);
            if (GUI.Button(rect, GUIContent.none, hitboxStyle))
            {
                selectedPlayer = player;
                showSquadManagement = false;
                showPlayerDetails = true;
            }
        }

        private static WorldPlayer[] BenchPlayers(WorldPlayer[] squad, WorldPlayer[] lineup)
        {
            if (squad == null)
                return Array.Empty<WorldPlayer>();
            var starters = new HashSet<string>();
            if (lineup != null)
            {
                foreach (var player in lineup)
                {
                    if (player != null)
                        starters.Add(player.Id);
                }
            }

            return squad.Where(player => player != null && !starters.Contains(player.Id)).ToArray();
        }

        private static string ShortPlayerName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return string.Empty;
            var space = name.LastIndexOf(' ');
            return space > 0 && space < name.Length - 1 ? name.Substring(space + 1) : name;
        }
    }
}
