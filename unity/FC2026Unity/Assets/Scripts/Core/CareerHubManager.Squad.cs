using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private bool tacticsSaveFailed;
        private static readonly string[] SquadHeaders = { "#", "NAME", "POS", "AGE", "FIT", "OVR", "PAC", "SHO", "PAS" };
        private static readonly float[] SquadColumns = { 0f, .06f, .405f, .49f, .56f, .66f, .75f, .83f, .915f, 1f };

        private void DrawSquadManagement(Rect panel)
        {
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var formation = CareerFormationSystem.NormalizeFormation(save.formationId);
            var mentality = CareerFormationSystem.NormalizeTacticalStyle(save.tacticalStyle);
            var header = new HubHeaderLayout(panel, true, true);
            var view = new SquadLayout(panel, header.BodyTop);
            string summary = tacticsSaveFailed ? "Save failed. Try again." : $"{formation}  •  {mentality}";
            DrawHeader(panel, "SQUAD & TACTICS", summary, true, CloseSquad,
                view.Rating.width + 12f, tacticsSaveFailed ? highlightStyle : cardCaptionStyle);
            if (!showSquadManagement)
                return;

            HubTheme.Chip(view.Rating, "OVR " + SquadRating(squad), HubTheme.AccentTextColor,
                view.Rating.width < 90f ? 10 : HubTheme.ResponsiveFontSize(60f, 11, 16));
            if (view.FormationLabel.width > 0f)
            {
                FittedLabel(view.FormationLabel, "FORMATION", cardTitleStyle);
                FittedLabel(view.MentalityLabel, "MENTALITY", cardTitleStyle);
            }
            for (int i = 0; i < CareerFormationSystem.FormationIds.Length; i++)
            {
                var id = CareerFormationSystem.FormationIds[i];
                if (PageTab(view.Formation(i), id, id == formation))
                    SaveSquadTactics(id, mentality);
            }
            for (int i = 0; i < CareerFormationSystem.TacticalStyles.Length; i++)
            {
                var style = CareerFormationSystem.TacticalStyles[i];
                string label = view.SingleRow ? style.Substring(0, 3).ToUpperInvariant() : style;
                if (PageTab(view.Mentality(i), label, style == mentality))
                    SaveSquadTactics(formation, style);
            }

            // A small viewport forces the list without overwriting the preferred view. Inspect
            // CanShowPitch if the pitch toggle disappears.
            if (view.CanShowPitch && !squadListView)
                DrawSquadPitch(view.Body, squad, formation, mentality);
            else
                DrawSquadList(view.Body, squad);

            if (FittedButton(view.Footer(0), "ACADEMY", buttonStyle))
            {
                tacticsSaveFailed = false;
                OpenAcademy();
            }
            if (view.CanShowPitch && FittedButton(view.Footer(1), squadListView ? "PITCH VIEW" : "LIST VIEW", buttonStyle))
                squadListView = !squadListView;
            if (FittedButton(view.Footer(view.CanShowPitch ? 2 : 1), "STANDINGS", buttonStyle))
                OpenLeagueTable();
        }

        private void SaveSquadTactics(string formation, string style)
        {
            tacticsSaveFailed = !CareerFormationSystem.SaveTactics(save, formation, style, CareerSaveSystem.Save);
            notice = tacticsSaveFailed ? "Could not save tactics. Your previous choices remain in place."
                : $"Tactics saved. {formation}  •  {style}";
        }

        private void CloseSquad()
        {
            showSquadManagement = false;
            tacticsSaveFailed = false;
        }

        private void OpenSquadPlayer(WorldPlayer player)
        {
            CloseSquad();
            selectedPlayer = player;
            showPlayerDetails = true;
        }

        private void DrawSquadList(Rect area, WorldPlayer[] squad)
        {
            var list = new SquadListLayout(area);
            if (!list.Compact)
            {
                GUI.DrawTexture(list.Header, tableHeaderTexture);
                for (int i = 0; i < SquadHeaders.Length; i++)
                    FittedLabel(SquadCell(list.Header, i), SquadHeaders[i],
                        i == 1 ? tableHeaderNameStyle : tableHeaderStyle);
            }

            squadScroll = GUI.BeginScrollView(list.Viewport, squadScroll, list.Content(squad.Length));
            for (int i = 0; i < squad.Length; i++)
            {
                var row = list.Row(i);
                var player = squad[i];
                bool picked = save.nextStarterId == player.Id;
                GUI.DrawTexture(row, i % 2 == 1 ? tableAltRowTexture : tableRowTexture);
                if (GUI.Button(row, GUIContent.none, picked ? selectedRowStyle : rowStyle))
                    OpenSquadPlayer(player);

                if (row.yMax < squadScroll.y || row.y > squadScroll.y + list.Viewport.height)
                    continue;

                int fitness = CareerFitnessSystem.StaminaPercent(save, player.Id);
                if (list.Compact)
                    DrawCompactSquadRow(row, player, fitness, picked);
                else
                    DrawSquadStatRow(row, player, fitness);
            }
            GUI.EndScrollView();
        }

        private void DrawCompactSquadRow(Rect row, WorldPlayer player, int fitness, bool picked)
        {
            float x = row.x + 6f;
            if (row.width >= 310f)
            {
                float size = row.height - 8f;
                DrawPortrait(new Rect(x, row.y + 4f, size, size), player);
                x += size + 6f;
            }
            float half = row.height * .5f;
            float split = row.xMax - 76f;
            string detail = $"#{player.ShirtNumber}  •  {PositionLabel(player.Position)}  •  AGE {player.Age}";
            if (picked)
                detail += "  •  NEXT";
            FittedLabel(new Rect(x, row.y, split - x, half), player.Name, tileLabelStyle);
            FittedLabel(new Rect(x, row.y + half, split - x, half), detail, cardCaptionStyle);
            FittedLabel(new Rect(split, row.y, 70f, half), $"OVR {player.Overall}", statValueStyle);
            FittedLabel(new Rect(split, row.y + half, 70f, half), $"FIT {fitness}%", statValueStyle);
        }

        private static Rect SquadCell(Rect row, int column)
        {
            float x = SquadColumns[column];
            return new Rect(row.x + x * row.width, row.y,
                row.width * (SquadColumns[column + 1] - x), row.height);
        }

        private void DrawSquadStatRow(Rect row, WorldPlayer player, int fitness)
        {
            var name = SquadCell(row, 1);
            float size = row.height - 6f;
            DrawPortrait(new Rect(name.x, name.y + 3f, size, size), player);
            name.xMin += size;
            FittedLabel(name, player.Name, tableNameStyle);
            FittedLabel(SquadCell(row, 0), player.ShirtNumber.ToString(), tableHeaderStyle);
            FittedLabel(SquadCell(row, 2), PositionLabel(player.Position), tableHeaderStyle);
            FittedLabel(SquadCell(row, 3), player.Age.ToString(), tableHeaderStyle);
            FittedLabel(SquadCell(row, 4), $"{fitness}%", tableHeaderStyle);
            FittedLabel(SquadCell(row, 5), player.Overall.ToString(), tableHeaderStyle);
            FittedLabel(SquadCell(row, 6), player.Pace.ToString(), tableHeaderStyle);
            FittedLabel(SquadCell(row, 7), player.Shooting.ToString(), tableHeaderStyle);
            FittedLabel(SquadCell(row, 8), player.Passing.ToString(), tableHeaderStyle);
        }

        private void DrawSquadPitch(Rect area, WorldPlayer[] squad, string formation, string mentality)
        {
            var view = new SquadPitchLayout(area);
            var pitch = view.Pitch;
            var subs = view.Bench;

            GUI.Box(pitch, GUIContent.none, pitchStyle);
            HubTheme.PitchLines(pitch);

            // Selection and positioning use the same slot index. Compare lineup[i] with positions[i]
            // before changing the pitch drawing coordinates.
            var lineup = CareerLineup.Select(squad, formation, save.nextStarterId);
            var positions = CareerFormationSystem.GetPositions(formation, mentality);
            var primary = (Color32)CareerKitSystem.GetPrimary(save.managedClubId,
                CareerKitSystem.GetActiveMatchSlot(save.managedClubId), Color.white);

            for (int i = 0; i < positions.Length && i < lineup.Length; i++)
                DrawPitchPlayer(view.Starter(i, positions[i], formation), lineup[i], primary);

            GUI.Box(subs, GUIContent.none, cardStyle);
            var pad = Mathf.Clamp(area.width * 0.012f, 8f, 12f);
            var titleHeight = Mathf.Clamp(area.height * 0.06f, 18f, 26f);
            var bench = BenchPlayers(squad, lineup);
            FittedLabel(new Rect(subs.x + pad, subs.y + pad * 0.6f, subs.width - pad * 2f, titleHeight),
                $"SUBSTITUTES  •  {bench.Length}", cardTitleStyle);
            HubTheme.Divider(new Rect(subs.x + pad, subs.y + pad * 0.6f + titleHeight,
                subs.width - pad * 2f, 1f), HubTheme.TableHeaderColor);

            var listTop = subs.y + pad * 0.6f + titleHeight + 6f;
            var listHeight = Mathf.Max(30f, subs.yMax - listTop - pad * 0.6f);
            var rowHeight = Mathf.Clamp(listHeight * .16f, 44f, 54f);
            var listWidth = subs.width - pad * 1.2f;
            substitutesScroll = GUI.BeginScrollView(
                new Rect(subs.x + pad * 0.6f, listTop, listWidth, listHeight), substitutesScroll,
                new Rect(0f, 0f, listWidth - 22f, bench.Length * rowHeight + 2f));
            for (var i = 0; i < bench.Length; i++)
                DrawBenchRow(new Rect(0f, i * rowHeight, listWidth - 22f, rowHeight - 4f), bench[i]);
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

            FittedLabel(new Rect(rect.x + pad * 0.5f, rect.yMax - nameHeight - 1f, rect.width - pad, nameHeight),
                ShortPlayerName(player.Name), pitchNameStyle);

            if (GUI.Button(rect, GUIContent.none, hitboxStyle))
                OpenSquadPlayer(player);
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
            FittedLabel(nameBox, ShortPlayerName(player.Name), subNameStyle);
            GUI.Label(new Rect(rect.xMax - pad - 34f, rect.y, 34f, rect.height),
                PositionLabel(player.Position), pitchPosStyle);
            if (GUI.Button(rect, GUIContent.none, hitboxStyle))
                OpenSquadPlayer(player);
        }

        private static WorldPlayer[] BenchPlayers(WorldPlayer[] squad, WorldPlayer[] lineup)
        {
            if (squad == null)
                return Array.Empty<WorldPlayer>();
            // Players can be cloned when the squad is rebuilt. Exclude starters by ID so a different
            // object for the same player cannot reach the bench.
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
