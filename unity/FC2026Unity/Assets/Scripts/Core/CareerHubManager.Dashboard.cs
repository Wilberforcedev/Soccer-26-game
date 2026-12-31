using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawDashboard(Rect panel)
        {
            var club = CareerLeagueSystem.GetManagedClub(save);
            var league = CareerLeagueSystem.GetManagedLeague(save);
            if (club == null || league == null)
            {
                notice = "This save points at a club that no longer exists.";
                showClubBrowser = true;
                return;
            }

            var ranked = CareerLeagueSystem.GetRankedStandings(save);
            int position = System.Array.FindIndex(ranked, team => team.clubId == save.managedClubId) + 1;
            var next = CareerLeagueSystem.GetNextFixture(save);
            var header = new HubHeaderLayout(panel, true, true);
            var view = new DashboardLayout(panel, header.BodyTop, !string.IsNullOrEmpty(save.lastTransferSummary));
            string record = $"W {save.wins}   D {save.draws}   L {save.losses}";
            string budget = CareerTransferSystem.FormatMoney(save.transferBudget);
            string title = club.Name.ToUpperInvariant();
            if (view.Compact)
            {
                string caption = $"SEASON {save.season}  •  {position}/{ranked.Length}  •  {record}  •  {budget}";
                DrawHeader(panel, title, caption, true, () => showHomeScreen = true);
                DrawCompactDashboard(view, next);
            }
            else
            {
                string country = WorldDatabase.GetCountry(league.CountryId)?.Name ?? club.CountryId;
                string caption = $"{country}  •  WEEK {save.matchweek}/{WorldDatabase.MatchweeksPerSeason}  •  POSITION {position}/{ranked.Length}";
                DrawHeader(panel, title, caption, true, () => showHomeScreen = true,
                    panel.xMax - view.Budget.x, dashboardCaptionStyle);
                int font = HubTheme.ResponsiveFontSize(62f, 10, 15);
                HubTheme.Chip(view.Budget, budget, HubTheme.GoldTextColor, font);
                HubTheme.Chip(view.Record, record, HubTheme.AccentTextColor, font);

                if (FittedButton(view.Tab(0), "RESULTS", accentButtonStyle))
                    OpenMatchReports();
                if (FittedButton(view.Tab(1), "STANDINGS", buttonStyle))
                    OpenLeagueTable();
                if (FittedButton(view.Tab(2), "TRANSFERS", buttonStyle))
                    OpenTransfers();
                if (FittedButton(view.Tab(3), "SQUAD", buttonStyle))
                    showSquadManagement = true;

                DrawSeasonCard(view.Season, club, league, position, ranked);
                DrawNextFixtureCard(view.Fixture, next);
                if (view.Transfer.height > 0f)
                    FittedLabel(view.Transfer, save.lastTransferSummary, cardCaptionStyle);
            }
            DrawClubActions(view);
            FittedLabel(view.Notice, notice, noticeStyle);
        }

        private void DrawCompactDashboard(DashboardLayout view, CareerNextFixture next)
        {
            var opponent = next.IsValid ? WorldDatabase.GetClub(next.OpponentClubId) : null;
            if (opponent == null)
                FittedLabel(view.Fixture, "No fixture scheduled", noticeStyle);
            else
            {
                bool cup = next.Kind == CareerFixtureKind.Cup;
                string play = cup ? "PLAY CUP TIE" : "PLAY NEXT MATCH";
                string round = cup ? CareerCupSystem.ShortRoundName(next.Round) : $"WEEK {next.Round}";
                string venue = next.UserIsHome ? "vs" : "at";
                if (FittedButton(view.Fixture, $"{play}\n{round}  •  {venue} {opponent.Name}", primaryButtonStyle))
                    OpenMatchPreview();
            }

            if (FittedButton(view.Action(0), "RESULTS", accentButtonStyle))
                OpenMatchReports();
            var table = view.Action(1);
            if (FittedButton(table, table.width < 120f ? "TABLE" : "STANDINGS", buttonStyle))
                OpenLeagueTable();
        }

        private void DrawClubActions(DashboardLayout view)
        {
            // In compact mode Results and Standings occupy the first two cells.
            bool Action(int index, string glyph, string title, string shortTitle)
            {
                if (!view.Compact)
                    return DrawMenuTile(view.Action(index), glyph, title);

                var cell = view.Action(index + 2);
                return FittedButton(cell, cell.width < 144f ? shortTitle : title, buttonStyle);
            }

            if (Action(0, "S", "SQUAD & TACTICS", "SQUAD"))
                showSquadManagement = true;
            if (Action(1, "M", "PLAYER MARKET", "MARKET"))
                OpenTransfers();
            if (Action(2, "T", "TOURNAMENTS", "COMPETE"))
                showTournamentHub = true;
            if (Action(3, "K", "KIT ROOM", "KITS"))
            {
                selectedKitSlot = 0;
                showKitRoom = true;
            }
            if (Action(4, "H", "MY CLUB", "MY CLUB"))
                OpenFacilities();
            if (Action(5, "W", "BROWSE WORLD", "WORLD"))
            {
                browserCountryId = string.Empty;
                showClubBrowser = true;
            }
        }

        private void DrawSeasonCard(Rect card, WorldClub club, WorldLeague league, int position,
            CareerClubStanding[] ranked)
        {
            var standing = position > 0 ? ranked[position - 1] : null;
            int goalDifference = standing?.GoalDifference ?? 0;
            int points = standing?.Points ?? (save.wins * 3 + save.draws);

            GUI.Box(card, GUIContent.none, cardStyle);
            var pad = 14f;
            FittedLabel(new Rect(card.x + pad, card.y + pad, card.width - pad * 2f, 20f),
                $"SEASON {save.season}", cardTitleStyle);

            var crestSize = Mathf.Clamp(card.height * 0.24f, 34f, 52f);
            var crestRect = new Rect(card.x + pad, card.y + pad + 26f, crestSize, crestSize);
            HubTheme.Crest(crestRect, ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor),
                club.ShortName, HubTheme.ResponsiveFontSize(70f, 8, 13));
            FittedLabel(new Rect(crestRect.xMax + 10f, card.y + pad + 24f,
                card.width - pad * 2f - crestSize - 10f, 24f), league?.Name ?? "League", tileLabelStyle);
            FittedLabel(new Rect(crestRect.xMax + 10f, card.y + pad + 48f,
                card.width - pad * 2f - crestSize - 10f, 20f),
                $"{Ordinal(position)} of {ranked.Length}  •  {save.formationId}", cardCaptionStyle);

            var statsY = card.y + pad + Mathf.Max(68f, 26f + crestSize) + 6f;
            HubTheme.Divider(new Rect(card.x + pad, statsY, card.width - pad * 2f, 1f),
                new Color32(0x2A, 0x6C, 0x94, 0xFF));
            statsY += 8f;
            var statWidth = (card.width - pad * 2f) / 3f;
            DrawCardStat(new Rect(card.x + pad, statsY, statWidth, 44f), "BUDGET",
                CareerTransferSystem.FormatMoney(save.transferBudget));
            DrawCardStat(new Rect(card.x + pad + statWidth, statsY, statWidth, 44f), "GOAL DIFF",
                goalDifference.ToString("+0;-0;0"));
            DrawCardStat(new Rect(card.x + pad + statWidth * 2f, statsY, statWidth, 44f), "POINTS",
                points.ToString());
        }

        private void DrawCardStat(Rect rect, string label, string value)
        {
            FittedLabel(new Rect(rect.x, rect.y, rect.width, 16f), label, cardCaptionStyle);
            FittedLabel(new Rect(rect.x, rect.y + 16f, rect.width, 26f), value, tileLabelStyle);
        }

        private static string Ordinal(int value)
        {
            var suffix = value % 100;
            if (suffix >= 11 && suffix <= 13)
                return value + "th";
            switch (value % 10)
            {
                case 1:
                    return value + "st";
                case 2:
                    return value + "nd";
                case 3:
                    return value + "rd";
                default:
                    return value + "th";
            }
        }
    }
}
