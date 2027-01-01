using System;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private static readonly string[] LeagueHeaders = { "#", "CLUB", "P", "W", "D", "L", "GD", "PTS" };

        private void DrawTournamentHub(Rect panel)
        {
            float top = DrawHeader(panel, "COMPETITIONS", "Results, fixtures and club honours",
                true, () => showTournamentHub = false);
            if (!showTournamentHub)
                return;

            var view = new CompetitionLayout(panel, top);
            competitionScroll = GUI.BeginScrollView(view.Body, competitionScroll, view.MenuContent);
            if (CompetitionRow(view.MenuItem(0), "R", "MATCH REPORTS", "Review results, goals and match stats"))
                OpenMatchReports();

            var league = CareerLeagueSystem.GetManagedLeague(save);
            if (CompetitionRow(view.MenuItem(1), "L", league?.Name ?? "LEAGUE",
                    save.twoDivisions ? "Standings for both divisions" : "League standings"))
                OpenLeagueTable();

            string round = save.cupRound > 0 ? CareerCupSystem.RoundName(save.cupRound) : "Season cup campaign";
            if (CompetitionRow(view.MenuItem(2), "C", CareerCupSystem.CompetitionName(save), round))
                showCupCampaign = true;

            var country = WorldDatabase.GetCountry(CareerNationsCup.CountryId(save));
            var national = view.MenuItem(3);
            string name = national.width < 240f ? country.Id : country.Name;
            if (CompetitionRow(national, "N", $"NATIONS CUP  •  {name.ToUpperInvariant()}", NationalStatus()))
                OpenNationsCup();

            if (CompetitionRow(view.MenuItem(4), "H", "CLUB HONOURS", TrophyCount(save.honours?.Length ?? 0)))
            {
                honoursScroll = Vector2.zero;
                showHonours = true;
            }
            GUI.EndScrollView();
        }

        private bool CompetitionRow(Rect row, string glyph, string title, string subtitle)
        {
            GUI.Box(row, GUIContent.none, cardStyle);
            float left = row.x + 6f;
            float right = row.xMax - 6f;
            if (row.width >= 320f)
            {
                float size = Mathf.Clamp(row.height * .6f, 24f, 46f);
                var icon = new Rect(row.x + 10f, row.center.y - size * .5f, size, size);
                GUI.Box(icon, GUIContent.none, iconStyle);
                FittedLabel(icon, glyph, tileGlyphStyle);
                Gear(row, "›");
                left = icon.xMax + 8f;
                right = row.xMax - 48f;
            }
            float line = Mathf.Min(26f, row.height * .5f);
            FittedLabel(new Rect(left, row.center.y - line, right - left, line), title, tileLabelStyle);
            FittedLabel(new Rect(left, row.center.y, right - left, line), subtitle, cardCaptionStyle);
            return GUI.Button(row, GUIContent.none, hitboxStyle);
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
            // Resolve the caption and the standings using the same two switches. Last season’s managed
            // division can differ after promotion.
            var league = CareerDivisions.TableLeague(save, showLastSeason, showOtherDivision);
            bool second = CareerDivisions.IsSecond(league);
            string title = showLastSeason ? $"SEASON {save.season - 1} FINAL" : $"SEASON {save.season}";
            if (save.twoDivisions)
                title += second ? "  •  DIVISION 2" : "  •  DIVISION 1";
            float top = DrawHeader(panel, title, league?.Name ?? "LEAGUE", true, () => showLeagueTable = false);
            if (!showLeagueTable)
                return;

            var ranked = CareerDivisions.Table(save, showLastSeason, showOtherDivision);
            var view = new LeagueTableLayout(new CompetitionLayout(panel, top), ranked.Length,
                save.twoDivisions, CareerDivisions.HasHistory(save));
            if (view.TabCount > 0)
                DrawStandingsTabs(view, second);

            GUI.DrawTexture(view.Header, tableHeaderTexture);
            for (int i = 0; i < LeagueHeaders.Length; i++)
            {
                // The compact rows put the form statistics on a second line with their own labels. Only
                // rank, club and points keep a column heading.
                if (view.Compact && i >= 2 && i <= 6)
                    continue;
                string label = LeagueHeaders[i];
                if (i == 1 && save.twoDivisions)
                    label = second ? "CLUB  •  Top 2 go up" : "CLUB  •  Bottom 2 go down";
                FittedLabel(view.Cell(view.Header, i), label, i == 1 ? tableHeaderNameStyle : tableHeaderStyle);
            }

            leagueTableScroll = GUI.BeginScrollView(view.Viewport, leagueTableScroll, view.Content);
            for (int i = 0; i < ranked.Length; i++)
            {
                var row = view.Row(i);
                if (row.yMax < leagueTableScroll.y || row.y > leagueTableScroll.y + view.Viewport.height)
                    continue;

                bool managed = ranked[i].clubId == save.managedClubId;
                GUI.DrawTexture(row, managed ? tableHighlightTexture : i % 2 == 1 ? tableAltRowTexture : tableRowTexture);
                bool moving = second ? i < CareerDivisions.Places : i >= ranked.Length - CareerDivisions.Places;
                if (save.twoDivisions && moving)
                    HubTheme.Divider(new Rect(row.x, row.y + 1f, 4f, row.height - 2f),
                        second ? HubTheme.PositiveColor : HubTheme.DangerTextColor);
                DrawLeagueStanding(view, row, ranked[i], i + 1, managed);
            }
            GUI.EndScrollView();
        }

        private void DrawStandingsTabs(LeagueTableLayout view, bool second)
        {
            bool narrow = view.Tab(0).width < 110f;
            bool firstTab = PageTab(view.Tab(0), narrow ? "D1" : "DIVISION 1", !second);
            bool secondTab = PageTab(view.Tab(1), narrow ? "D2" : "DIVISION 2", second);
            if ((firstTab && second) || (secondTab && !second))
            {
                showOtherDivision = !showOtherDivision;
                leagueTableScroll = Vector2.zero;
            }
            if (view.TabCount == 2)
                return;

            bool current = PageTab(view.Tab(2), narrow ? "NOW" : "THIS SEASON", !showLastSeason);
            bool previous = PageTab(view.Tab(3), narrow ? "LAST" : "LAST SEASON", showLastSeason);
            if ((current && showLastSeason) || (previous && !showLastSeason))
            {
                showLastSeason = !showLastSeason;
                leagueTableScroll = Vector2.zero;
            }
        }

        private void DrawLeagueStanding(LeagueTableLayout view, Rect row, CareerClubStanding club, int rank, bool managed)
        {
            var style = managed ? highlightStyle : smallStyle;
            void Stat(int column, int value)
            {
                string text = column == 6 ? value.ToString("+0;-0;0") : value.ToString();
                if (view.Compact)
                    text = LeagueHeaders[column] + " " + text;
                FittedLabel(view.Cell(row, column), text, style);
            }

            FittedLabel(view.Cell(row, 0), rank.ToString(), style);
            FittedLabel(view.Cell(row, 1), CareerLeagueSystem.GetClubName(club.clubId),
                managed ? tableHeaderNameStyle : tableNameStyle);
            Stat(2, club.played);
            Stat(3, club.wins);
            Stat(4, club.draws);
            Stat(5, club.losses);
            Stat(6, club.GoalDifference);
            FittedLabel(view.Cell(row, 7), club.Points.ToString(), style);
        }

        private void DrawCupCampaign(Rect panel)
        {
            int played = CareerCupSystem.PlayedRounds(save);
            string status = save.cupChampionId == save.managedClubId
                ? "CHAMPIONS"
                : save.cupRound > 0
                    ? $"{CareerCupSystem.RoundName(save.cupRound)}  •  WEEK {CareerCupSystem.WeekForRound(save.cupRound)}"
                    : played > 0 ? "CUP RUN COMPLETE" : "NOT QUALIFIED THIS SEASON";
            float top = DrawHeader(panel, CareerCupSystem.CompetitionName(save).ToUpperInvariant(), status, true,
                () => showCupCampaign = false);
            if (!showCupCampaign)
                return;

            var view = new CompetitionLayout(panel, top);
            var tie = CareerCupSystem.GetUserTie(save);
            for (int i = 0; i < CareerCupSystem.Rounds; i++)
            {
                int round = i + 1;
                var row = view.Round(i);
                // The UI counts rounds from one, but the result arrays start at zero. Only completed
                // rounds have an opponent and score stored at i.
                var item = new CupRoundLayout(row, round <= played);
                string label = item.ShortName ? CareerCupSystem.ShortRoundName(round) : CareerCupSystem.RoundName(round);
                GUI.Box(row, GUIContent.none, round <= played ? heroCardStyle : cardStyle);
                FittedLabel(item.Round, label, cardTitleStyle);
                string detail;
                if (round <= played)
                {
                    detail = CareerLeagueSystem.GetClubName(save.cupOpponentIds[i]);
                    FittedLabel(item.Score, CupScore(i), statValueStyle);
                }
                else if (tie != null && tie.Round == round)
                {
                    var opponent = WorldDatabase.GetClub(tie.OpponentFor(save.managedClubId));
                    detail = opponent == null ? "Fixture pending" : "vs " + opponent.Name;
                }
                else
                    detail = save.cupRound == 0 && played > 0 ? "Eliminated before this round" : "Not played yet";

                FittedLabel(item.Opponent, detail, tileLabelStyle);
            }
        }

        private string CupScore(int index)
        {
            if (index >= (save.cupUserGoals?.Length ?? 0) || index >= (save.cupOpponentGoals?.Length ?? 0))
                return "No score";
            string score = $"{save.cupUserGoals[index]} – {save.cupOpponentGoals[index]}";
            if (index < (save.cupUserPenalties?.Length ?? 0) && index < (save.cupOpponentPenalties?.Length ?? 0) &&
                (save.cupUserPenalties[index] > 0 || save.cupOpponentPenalties[index] > 0))
                score += $"  PEN {save.cupUserPenalties[index]} – {save.cupOpponentPenalties[index]}";
            return score;
        }

        private static string TrophyCount(int count) => count == 1 ? "1 TROPHY" : $"{count} TROPHIES";

        private void DrawHonours(Rect panel)
        {
            var honours = save.honours ?? Array.Empty<string>();
            float top = DrawHeader(panel, "CLUB HONOURS", TrophyCount(honours.Length), true, () => showHonours = false);
            if (!showHonours)
                return;

            var view = new CompetitionLayout(panel, top);
            if (honours.Length == 0)
            {
                GUI.Box(view.Body, GUIContent.none, cardStyle);
                FittedLabel(view.Body, "No trophies yet.\nWin a league or cup to add one.", noticeStyle);
                return;
            }

            var content = view.Honours(honours.Length);
            honoursScroll = GUI.BeginScrollView(view.Body, honoursScroll, content);
            for (int i = 0; i < honours.Length; i++)
            {
                var row = view.Honour(content, i);
                if (row.yMax < honoursScroll.y || row.y > honoursScroll.y + view.Body.height)
                    continue;
                GUI.Box(row, GUIContent.none, i == 0 ? heroCardStyle : cardStyle);
                FittedLabel(new Rect(row.x + 8f, row.y, row.width - 16f, row.height),
                    $"{i + 1:00}  {honours[i]}", i == 0 ? cardValueStyle : tileLabelStyle);
            }
            GUI.EndScrollView();
        }
    }
}
