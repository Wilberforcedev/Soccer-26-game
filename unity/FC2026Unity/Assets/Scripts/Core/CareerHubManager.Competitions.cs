using System;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawTournamentHub(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var headerY = DrawHeader(panel, "COMPETITIONS", "Your career competitions and club record",
                true, () => showTournamentHub = false);
            var gap = 8f;
            var footerY = panel.yMax - 58f;
            var viewHeight = Mathf.Max(40f, footerY - headerY - 6f);
            var rowHeight = Mathf.Clamp(panel.height * 0.115f, 52f, 82f);
            competitionScroll = GUI.BeginScrollView(new Rect(x, headerY, width, viewHeight), competitionScroll,
                new Rect(0f, 0f, width - 18f, 5f * (rowHeight + gap)));
            DrawCompetitionRow(new Rect(0f, 0f, width - 18f, rowHeight), "R",
                "MATCH REPORTS", "Review results, goals and match stats", OpenMatchReports);
            DrawCompetitionRow(new Rect(0f, rowHeight + gap, width - 18f, rowHeight), "L",
                CareerLeagueSystem.GetManagedLeague(save)?.Name ?? "LEAGUE",
                save.twoDivisions ? "View both divisions and the promotion race" : "View the league standings",
                OpenLeagueTable);
            DrawCompetitionRow(new Rect(0f, (rowHeight + gap) * 2f, width - 18f, rowHeight), "C",
                CareerCupSystem.CompetitionName(save),
                save.cupRound > 0 ? CareerCupSystem.RoundName(save.cupRound) : "Season cup campaign",
                () => showCupCampaign = true);
            var country = WorldDatabase.GetCountry(CareerNationsCup.CountryId(save));
            DrawCompetitionRow(new Rect(0f, (rowHeight + gap) * 3f, width - 18f, rowHeight), "N",
                $"NATIONS CUP   •   {country.Name.ToUpperInvariant()}",
                NationalStatus(), OpenNationsCup);
            DrawCompetitionRow(new Rect(0f, (rowHeight + gap) * 4f, width - 18f, rowHeight), "H",
                $"CLUB HONOURS  •  {(save.honours == null ? 0 : save.honours.Length)} TROPHIES",
                "Review titles won in this save",
                () =>
                {
                    honoursScroll = Vector2.zero;
                    showHonours = true;
                });
            GUI.EndScrollView();
            if (GUI.Button(new Rect(x, footerY, width, 44f), "BACK TO CAREER", buttonStyle))
                showTournamentHub = false;
        }

        private void DrawCompetitionRow(Rect rect, string glyph, string title, string subtitle, Action open)
        {
            GUI.Box(rect, GUIContent.none, cardStyle);
            var iconSize = Mathf.Clamp(rect.height * 0.62f, 26f, 48f);
            var iconRect = new Rect(rect.x + 10f, rect.y + (rect.height - iconSize) * 0.5f, iconSize, iconSize);
            GUI.Box(iconRect, GUIContent.none, iconStyle);
            GUI.Label(iconRect, glyph, tileGlyphStyle);
            GUI.Label(new Rect(iconRect.xMax + 12f, rect.y + rect.height * 0.18f,
                rect.width - iconSize - 90f, 24f), title, tileLabelStyle);
            GUI.Label(new Rect(iconRect.xMax + 12f, rect.y + rect.height * 0.18f + 24f,
                rect.width - iconSize - 90f, 20f), subtitle, cardCaptionStyle);
            Gear(rect, "›");
            if (GUI.Button(rect, GUIContent.none, hitboxStyle))
                open();
        }

        private void OpenLeagueTable()
        {
            showOtherDivision = false;
            showLastSeason = false;
            leagueTableScroll = Vector2.zero;
            showLeagueTable = true;
        }

        private void DrawLeagueTable(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var league = CareerDivisions.TableLeague(save, showLastSeason, showOtherDivision);
            var second = CareerDivisions.IsSecond(league);
            var title = showLastSeason ? $"SEASON {save.season - 1} FINAL" : $"SEASON {save.season}";
            var caption = league?.Name ?? "LEAGUE";
            if (save.twoDivisions)
            {
                title += second ? "  •  DIVISION 2" : "  •  DIVISION 1";
                if (showLastSeason)
                    caption += second ? "  •  Top two promoted" : "  •  Bottom two relegated";
                else
                    caption += second ? "  •  Top two earn promotion" : "  •  Bottom two face relegation";
            }
            var y = DrawHeader(panel, title, caption, true, () => showLeagueTable = false);

            var buttonHeight = Mathf.Clamp(panel.height * 0.09f, 40f, 58f);
            var footerY = panel.yMax - buttonHeight - 12f;
            var card = new Rect(x, y + 4f, width, footerY - y - 18f);
            GUI.Box(card, GUIContent.none, cardStyle);

            var ranked = CareerDivisions.Table(save, showLastSeason, showOtherDivision);
            var inset = Mathf.Clamp(width * 0.014f, 8f, 14f);
            // Fit all rows inside the card instead of scrolling a half-visible last row.
            var rowHeight = Mathf.Clamp((card.height - inset * 2f - 10f) / (ranked.Length + 1f), 18f, 29f);
            var tableX = card.x + inset;
            var tableWidth = card.width - inset * 2f;
            var innerWidth = tableWidth - 20f;
            var columns = new[] { 0f, 0.07f, 0.48f, 0.57f, 0.66f, 0.75f, 0.84f, 0.92f, 1f };
            var headers = new[] { "#", "CLUB", "P", "W", "D", "L", "GD", "PTS" };
            var headerY = card.y + inset;
            GUI.DrawTexture(new Rect(tableX, headerY, innerWidth, rowHeight + 4f), tableHeaderTexture);
            for (var i = 0; i < headers.Length; i++)
            {
                var left = innerWidth * columns[i];
                var right = innerWidth * columns[i + 1];
                GUI.Label(new Rect(tableX + left, headerY, right - left, rowHeight + 4f), headers[i],
                    i == 1 ? tableHeaderNameStyle : tableHeaderStyle);
            }

            var viewY = headerY + rowHeight + 6f;
            var viewHeight = Mathf.Max(30f, card.yMax - inset - viewY);
            var contentHeight = ranked.Length * rowHeight;

            leagueTableScroll = GUI.BeginScrollView(new Rect(tableX, viewY, tableWidth, viewHeight),
                leagueTableScroll, new Rect(0f, 0f, innerWidth, contentHeight));
            for (var i = 0; i < ranked.Length; i++)
            {
                var standing = ranked[i];
                var isManaged = standing.clubId == save.managedClubId;
                GUI.DrawTexture(new Rect(0f, i * rowHeight, innerWidth, rowHeight),
                    isManaged ? tableHighlightTexture : i % 2 == 1 ? tableAltRowTexture : tableRowTexture);
                if (save.twoDivisions && (second ? i < CareerDivisions.Places : i >= ranked.Length - CareerDivisions.Places))
                    HubTheme.Divider(new Rect(0f, i * rowHeight + 1f, 4f, rowHeight - 2f),
                        second ? HubTheme.PositiveColor : HubTheme.DangerTextColor);
                var rowStyle = isManaged ? highlightStyle : smallStyle;
                var values = new[]
                {
                    (i + 1).ToString(),
                    (isManaged ? "> " : string.Empty) + CareerLeagueSystem.GetClubName(standing.clubId),
                    standing.played.ToString(), standing.wins.ToString(),
                    standing.draws.ToString(), standing.losses.ToString(),
                    standing.GoalDifference.ToString("+0;-0;0"), standing.Points.ToString()
                };
                for (var column = 0; column < values.Length; column++)
                {
                    var left = innerWidth * columns[column];
                    if (column == 0 && save.twoDivisions)
                        left += 6f;
                    var right = innerWidth * columns[column + 1];
                    GUI.Label(new Rect(left, i * rowHeight, right - left, rowHeight), values[column],
                        column == 1 ? tableNameStyle : rowStyle);
                }
            }
            GUI.EndScrollView();

            if (!save.twoDivisions)
            {
                if (GUI.Button(new Rect(x, footerY, width, buttonHeight), "BACK TO CAREER", buttonStyle))
                    showLeagueTable = false;
                return;
            }

            bool history = CareerDivisions.HasHistory(save);
            float gap = 8f;
            float size = history ? (width - 2f * gap) / 3f : (width - gap) / 2f;
            int font = HubTheme.ResponsiveFontSize(62f, 10, 15);
            if (GUI.Button(new Rect(x, footerY, size, buttonHeight), "BACK", HubTheme.Tab(font, false)))
                showLeagueTable = false;
            if (history && GUI.Button(new Rect(x + size + gap, footerY, size, buttonHeight),
                    showLastSeason ? "THIS SEASON" : "LAST SEASON", HubTheme.Tab(font, false)))
            {
                showLastSeason = !showLastSeason;
                leagueTableScroll = Vector2.zero;
            }
            if (GUI.Button(new Rect(x + width - size, footerY, size, buttonHeight),
                    second ? "VIEW DIVISION 1" : "VIEW DIVISION 2", HubTheme.Tab(font, true)))
            {
                showOtherDivision = !showOtherDivision;
                leagueTableScroll = Vector2.zero;
            }
        }

        private void DrawCupCampaign(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var played = CareerCupSystem.PlayedRounds(save);
            var tie = CareerCupSystem.GetUserTie(save);
            var status = save.cupChampionId == save.managedClubId
                ? "CHAMPIONS"
                : save.cupRound > 0
                    ? $"NEXT: {CareerCupSystem.RoundName(save.cupRound)}  •  MATCHWEEK {CareerCupSystem.WeekForRound(save.cupRound)}"
                    : played > 0 ? "CUP RUN COMPLETE" : "NOT QUALIFIED FOR THIS SEASON";
            var y = DrawHeader(panel, CareerCupSystem.CompetitionName(save).ToUpperInvariant(), status, true,
                () => showCupCampaign = false);

            var footerHeight = Mathf.Clamp(panel.height * 0.09f, 42f, 60f);
            var footerY = panel.yMax - footerHeight - 12f;
            var rowHeight = Mathf.Clamp(panel.height * 0.085f, 40f, 74f);
            var gap = 8f;
            var pad = 14f;
            for (var round = 1; round <= CareerCupSystem.Rounds; round++)
            {
                var index = round - 1;
                var rowY = y + 4f + index * (rowHeight + gap);
                if (rowY + rowHeight > footerY - 4f)
                    break;

                var opponentId = save.cupOpponentIds != null && index < save.cupOpponentIds.Length
                    ? save.cupOpponentIds[index] : string.Empty;
                var opponent = WorldDatabase.GetClub(opponentId);
                string detail;
                if (opponent != null)
                {
                    var score = index < save.cupUserGoals.Length && index < save.cupOpponentGoals.Length
                        ? $"{save.cupUserGoals[index]}  -  {save.cupOpponentGoals[index]}" : "Result unavailable";
                    var penalties = save.cupUserPenalties != null && save.cupOpponentPenalties != null &&
                                    index < save.cupUserPenalties.Length && index < save.cupOpponentPenalties.Length &&
                                    (save.cupUserPenalties[index] > 0 || save.cupOpponentPenalties[index] > 0)
                        ? $"  (PEN {save.cupUserPenalties[index]} - {save.cupOpponentPenalties[index]})" : string.Empty;
                    detail = $"{opponent.Name}   •   {score}{penalties}";
                }
                else if (tie != null && tie.Round == round)
                {
                    var nextOpponent = WorldDatabase.GetClub(tie.OpponentFor(save.managedClubId));
                    detail = nextOpponent == null ? "Fixture pending" : "vs " + nextOpponent.Name;
                }
                else if (save.cupRound == 0 && played > 0 && round > played)
                    detail = "Eliminated before this round";
                else
                    detail = "Not played yet";

                var rect = new Rect(x, rowY, width, rowHeight);
                GUI.Box(rect, GUIContent.none, round <= played ? heroCardStyle : cardStyle);
                GUI.Label(new Rect(rect.x + pad, rect.y, rect.width * 0.32f, rect.height),
                    CareerCupSystem.RoundName(round), cardTitleStyle);
                GUI.Label(new Rect(rect.x + rect.width * 0.34f, rect.y,
                    rect.width * 0.62f - pad, rect.height), detail, tileLabelStyle);
            }

            if (GUI.Button(new Rect(x, footerY, width, footerHeight), "BACK TO CAREER", buttonStyle))
                showCupCampaign = false;
        }

        private void DrawHonours(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var honours = save.honours ?? Array.Empty<string>();
            var y = DrawHeader(panel, "CLUB HONOURS",
                honours.Length == 1 ? "1 TROPHY" : $"{honours.Length} TROPHIES", true,
                () => showHonours = false);
            var footerHeight = Mathf.Clamp(panel.height * 0.09f, 42f, 60f);
            var footerY = panel.yMax - footerHeight - 12f;
            var rowHeight = Mathf.Clamp(panel.height * 0.075f, 34f, 54f);
            var innerWidth = width - 20f;
            var gap = 8f;
            var viewY = y + 4f;
            var viewHeight = Mathf.Max(40f, footerY - viewY - 6f);

            if (honours.Length == 0)
            {
                var empty = new Rect(x, viewY, width, rowHeight * 2f);
                GUI.Box(empty, GUIContent.none, cardStyle);
                GUI.Label(new Rect(empty.x + 14f, empty.y, empty.width - 28f, empty.height),
                    "No trophies recorded yet. Keep playing to build your club history.", bodyStyle);
            }
            else
            {
                honoursScroll = GUI.BeginScrollView(new Rect(x, viewY, width, viewHeight), honoursScroll,
                    new Rect(0f, 0f, innerWidth, honours.Length * (rowHeight + gap)));
                for (var i = 0; i < honours.Length; i++)
                {
                    var rect = new Rect(0f, i * (rowHeight + gap), innerWidth, rowHeight);
                    GUI.Box(rect, GUIContent.none, i == 0 ? heroCardStyle : cardStyle);
                    GUI.Label(new Rect(rect.x + 14f, rect.y, rect.width - 28f, rect.height),
                        $"{i + 1:00}   {honours[i]}", i == 0 ? cardValueStyle : tileLabelStyle);
                }
                GUI.EndScrollView();
            }

            string back = showFacilities ? "BACK TO MY CLUB" : showTournamentHub ? "BACK TO COMPETITIONS" : "BACK TO CAREER";
            if (GUI.Button(new Rect(x, footerY, width, footerHeight), back, buttonStyle))
                showHonours = false;
        }
    }
}
