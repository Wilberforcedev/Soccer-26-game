using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        // Use the same warning threshold as the pre-match fitness summary.
        private const int SquadFitnessWarning = 85;
        private bool tacticsSaveFailed;
        private CareerSquadSelection squadSelection;
        private int revealStarter = -1;
        private static readonly string[] SquadHeaders = { "ROLE", "#", "NAME", "POS", "AGE", "FIT", "OVR", "PAC", "SHO", "PAS" };

        private void DrawSquadManagement(Rect panel)
        {
            var squad = CareerTransferSystem.GetSquad(save, save.managedClubId);
            var formation = CareerFormationSystem.NormalizeFormation(save.formationId);
            var mentality = CareerFormationSystem.NormalizeTacticalStyle(save.tacticalStyle);
            if (squadSelection == null || !squadSelection.Matches(squad, formation, save.nextStarterId))
            {
                bool newPick = squadSelection?.PreferredId != save.nextStarterId;
                squadSelection = new CareerSquadSelection(squad, formation, save.nextStarterId);
                // After Start Next the player can move from the bottom of the list into the XI.
                revealStarter = newPick ? squadSelection.PreferredIndex : -1;
            }

            var header = new HubHeaderLayout(panel, true, true);
            var view = new SquadLayout(panel, header.BodyTop);
            string summary = tacticsSaveFailed ? "Save failed. Try again." : $"{formation}  •  {mentality}";
            if (!tacticsSaveFailed && view.CanShowPitch && squadSelection.PreferredIndex >= 0)
            {
                var pick = squadSelection.Players[squadSelection.PreferredIndex];
                summary += $"  •  NEXT  #{pick.ShirtNumber} {pick.Name}";
            }
            DrawHeader(panel, "SQUAD & TACTICS", summary, true, CloseSquad,
                view.Rating.width + 12f, tacticsSaveFailed ? highlightStyle : cardCaptionStyle);
            if (!showSquadManagement)
                return;

            HubTheme.Chip(view.Rating, "XI OVR " + squadSelection.Overall, HubTheme.AccentTextColor,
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
                DrawSquadPitch(view.Body, formation, mentality);
            else
                DrawSquadList(view.Body);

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

        private void DrawSquadList(Rect area)
        {
            var list = new SquadListLayout(area);
            if (!list.Compact)
            {
                GUI.DrawTexture(list.Header, tableHeaderTexture);
                for (int i = 0; i < SquadHeaders.Length; i++)
                    FittedLabel(SquadListLayout.Cell(list.Header, i), SquadHeaders[i],
                        i == 2 ? tableHeaderNameStyle : tableHeaderStyle);
            }

            if (revealStarter >= 0)
            {
                squadScroll = new Vector2(0f, list.Reveal(revealStarter, squadScroll.y));
                revealStarter = -1;
            }
            var players = squadSelection.Players;
            squadScroll = GUI.BeginScrollView(list.Viewport, squadScroll, list.Content(players.Count));
            for (int i = 0; i < players.Count; i++)
            {
                var row = list.Row(i);
                var player = players[i];
                bool picked = i == squadSelection.PreferredIndex;
                GUI.DrawTexture(row, i % 2 == 1 ? tableAltRowTexture : tableRowTexture);
                if (GUI.Button(row, GUIContent.none, picked ? selectedRowStyle : rowStyle))
                    OpenSquadPlayer(player);

                if (row.yMax < squadScroll.y || row.y > squadScroll.y + list.Viewport.height)
                    continue;

                int fitness = CareerFitnessSystem.StaminaPercent(save, player.Id);
                bool starts = i < squadSelection.StarterCount;
                if (list.Compact)
                {
                    var cells = new CompactSquadRow(row);
                    DrawSquadStatus(cells.Status, starts, picked);
                    DrawCompactSquadRow(cells, player, fitness);
                }
                else
                {
                    DrawSquadStatus(SquadListLayout.Cell(row, 0), starts, picked);
                    DrawSquadStatRow(row, player, fitness);
                }
            }
            GUI.EndScrollView();
        }

        private void DrawSquadStatus(Rect area, bool starts, bool picked)
        {
            int font = HubTheme.ResponsiveFontSize(60f, 11, 14);
            if (picked)
            {
                area.height *= .5f;
                HubLabel(new Rect(area.x, area.yMax, area.width, area.height), "NEXT", font - 1,
                    HubTheme.GoldTextColor, TextAnchor.MiddleCenter);
            }
            HubLabel(area, starts ? "XI" : "SUB", font, starts ? HubTheme.AccentTextColor : HubTheme.SecondaryTextColor,
                TextAnchor.MiddleCenter);
        }

        private void DrawCompactSquadRow(CompactSquadRow cells, WorldPlayer player, int fitness)
        {
            if (cells.Portrait.width > 0f)
                DrawPortrait(cells.Portrait, player);
            string detail = $"#{player.ShirtNumber}  •  {PositionLabel(player.Position)}  •  AGE {player.Age}";
            FittedLabel(cells.Name, player.Name, tileLabelStyle);
            FittedLabel(cells.Details, detail, cardCaptionStyle);
            FittedLabel(cells.Rating, $"OVR {player.Overall}", statValueStyle);
            DrawSquadFitness(cells.Fitness, fitness, true);
        }

        private void DrawSquadFitness(Rect area, int fitness, bool compact)
        {
            var style = compact ? statValueStyle : tableHeaderStyle;
            HubLabel(area, compact ? $"FIT {fitness}%" : $"{fitness}%", style.fontSize,
                fitness < SquadFitnessWarning ? HubTheme.WarningColor : HubTheme.TextColor,
                compact ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
        }

        private void DrawSquadStatRow(Rect row, WorldPlayer player, int fitness)
        {
            Rect Cell(int column) => SquadListLayout.Cell(row, column);
            var name = Cell(2);
            float size = row.height - 6f;
            DrawPortrait(new Rect(name.x, name.y + 3f, size, size), player);
            name.xMin += size;
            FittedLabel(name, player.Name, tableNameStyle);
            FittedLabel(Cell(1), player.ShirtNumber.ToString(), tableHeaderStyle);
            FittedLabel(Cell(3), PositionLabel(player.Position), tableHeaderStyle);
            FittedLabel(Cell(4), player.Age.ToString(), tableHeaderStyle);
            DrawSquadFitness(Cell(5), fitness, false);
            FittedLabel(Cell(6), player.Overall.ToString(), tableHeaderStyle);
            FittedLabel(Cell(7), player.Pace.ToString(), tableHeaderStyle);
            FittedLabel(Cell(8), player.Shooting.ToString(), tableHeaderStyle);
            FittedLabel(Cell(9), player.Passing.ToString(), tableHeaderStyle);
        }

        private void DrawSquadPitch(Rect area, string formation, string mentality)
        {
            var view = new SquadPitchLayout(area);
            var pitch = view.Pitch;
            var subs = view.Bench;

            GUI.Box(pitch, GUIContent.none, pitchStyle);
            HubTheme.PitchLines(pitch);

            // Selection and positioning use the same slot index. Compare lineup[i] with positions[i]
            // before changing the pitch drawing coordinates.
            var lineup = squadSelection.Lineup;
            var positions = CareerFormationSystem.GetPositions(formation, mentality);
            var primary = (Color32)CareerKitSystem.GetPrimary(save.managedClubId,
                CareerKitSystem.GetActiveMatchSlot(save.managedClubId), Color.white);

            for (int i = 0; i < positions.Length && i < lineup.Length; i++)
                DrawPitchPlayer(view.Starter(i, positions[i], formation), lineup[i], primary);

            GUI.Box(subs, GUIContent.none, cardStyle);
            var pad = Mathf.Clamp(area.width * 0.012f, 8f, 12f);
            var titleHeight = Mathf.Clamp(area.height * 0.06f, 18f, 26f);
            int benchCount = squadSelection.BenchCount;
            FittedLabel(new Rect(subs.x + pad, subs.y + pad * 0.6f, subs.width - pad * 2f, titleHeight),
                $"SUBSTITUTES  •  {benchCount}", cardTitleStyle);
            HubTheme.Divider(new Rect(subs.x + pad, subs.y + pad * 0.6f + titleHeight,
                subs.width - pad * 2f, 1f), HubTheme.TableHeaderColor);

            var listTop = subs.y + pad * 0.6f + titleHeight + 6f;
            var listHeight = Mathf.Max(30f, subs.yMax - listTop - pad * 0.6f);
            var rowHeight = Mathf.Min(54f, listHeight / Mathf.Max(1, Mathf.FloorToInt(listHeight / 44f)));
            var listWidth = subs.width - pad * 1.2f;
            substitutesScroll = GUI.BeginScrollView(
                new Rect(subs.x + pad * 0.6f, listTop, listWidth, listHeight), substitutesScroll,
                new Rect(0f, 0f, listWidth - 22f, benchCount * rowHeight + 2f));
            for (var i = 0; i < benchCount; i++)
                DrawBenchRow(new Rect(0f, i * rowHeight, listWidth - 22f, rowHeight - 4f),
                    squadSelection.Players[squadSelection.StarterCount + i]);
            GUI.EndScrollView();
        }

        private void DrawPitchPlayer(Rect rect, WorldPlayer player, Color32 primary)
        {
            bool picked = squadSelection.PreferredIndex >= 0 && player == squadSelection.Players[squadSelection.PreferredIndex];
            GUI.Box(rect, GUIContent.none, picked ? heroCardStyle : pitchCardStyle);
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
            int fitness = CareerFitnessSystem.StaminaPercent(save, player.Id);
            if (fitness < SquadFitnessWarning)
            {
                frame.x = rect.x + pad;
                HubLabel(new Rect(frame.xMax, top, rect.xMax - frame.xMax - 1f, size),
                    $"{fitness}%", 9f, HubTheme.WarningColor, TextAnchor.MiddleCenter);
            }
            var previous = GUI.color;
            GUI.color = picked ? HubTheme.GoldTextColor : primary;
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
            var position = new Rect(rect.xMax - pad - 34f, rect.y, 34f, rect.height);
            int fitness = CareerFitnessSystem.StaminaPercent(save, player.Id);
            if (fitness < SquadFitnessWarning)
            {
                position.height *= .5f;
                HubLabel(new Rect(position.x, position.yMax, position.width, position.height),
                    $"{fitness}%", 10f, HubTheme.WarningColor, TextAnchor.MiddleRight);
            }
            GUI.Label(position, PositionLabel(player.Position), pitchPosStyle);
            if (GUI.Button(rect, GUIContent.none, hitboxStyle))
                OpenSquadPlayer(player);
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
