using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawDashboard(Rect panel)
        {
            var x = panel.x + 24f;
            var width = panel.width - 48f;

            var club = CareerLeagueSystem.GetManagedClub(save);
            var league = CareerLeagueSystem.GetManagedLeague(save);
            if (club == null || league == null)
            {
                notice = "This save points at a club that no longer exists.";
                showClubBrowser = true;
                return;
            }

            var country = WorldDatabase.GetCountry(league.CountryId);
            var ranked = CareerLeagueSystem.GetRankedStandings(save);
            var position = 0;
            for (var i = 0; i < ranked.Length; i++)
            {
                if (ranked[i].clubId == save.managedClubId)
                {
                    position = i + 1;
                    break;
                }
            }
            var next = CareerLeagueSystem.GetNextFixture(save);
            var opponent = next.IsValid ? WorldDatabase.GetClub(next.OpponentClubId) : null;
            var competition = next.Kind == CareerFixtureKind.Cup
                ? $"{CareerCupSystem.CompetitionName(save)} {CareerCupSystem.ShortRoundName(next.Round)}"
                : "League";
            if (panel.height < 460f || width < 470f)
            {
                DrawCompactDashboard(panel, x, width, club, league, country, position, ranked.Length, next, opponent, competition);
                return;
            }

            var headerY = DrawHeader(panel,
                club.Name.ToUpperInvariant(),
                $"{league.Name}  •  {country?.Name ?? club.CountryId}  •  SEASON {save.season}  •  WEEK {save.matchweek}/{WorldDatabase.MatchweeksPerSeason}  •  POSITION {position}/{ranked.Length}",
                true, () => showHomeScreen = true, 352f, dashboardCaptionStyle);

            var chipFont = HubTheme.ResponsiveFontSize(62f, 10, 15);
            var chipWidth = Mathf.Clamp(width * 0.21f, 132f, 168f);
            HubTheme.Chip(new Rect(x + width - chipWidth * 2f - 8f, panel.y + 18f, chipWidth, 30f),
                CareerTransferSystem.FormatMoney(save.transferBudget), HubTheme.GoldTextColor, chipFont);
            HubTheme.Chip(new Rect(x + width - chipWidth, panel.y + 18f, chipWidth, 30f),
                $"W {save.wins}   D {save.draws}   L {save.losses}", HubTheme.AccentTextColor, chipFont);

            var tabGap = 6f;
            var tabHeight = Mathf.Clamp(panel.height * 0.06f, 28f, 38f);
            var tabWidth = (width - tabGap * 3f) / 4f;
            if (GUI.Button(new Rect(x, headerY, tabWidth, tabHeight), "RESULTS", accentButtonStyle))
                OpenMatchReports();
            if (GUI.Button(new Rect(x + tabWidth + tabGap, headerY, tabWidth, tabHeight), "STANDINGS", buttonStyle))
                OpenLeagueTable();
            if (GUI.Button(new Rect(x + (tabWidth + tabGap) * 2f, headerY, tabWidth, tabHeight), "TRANSFERS", buttonStyle))
                OpenTransfers();
            if (GUI.Button(new Rect(x + (tabWidth + tabGap) * 3f, headerY, tabWidth, tabHeight), "SQUAD", buttonStyle))
                showSquadManagement = true;

            var y = headerY + tabHeight + 8f;
            var gap = 10f;
            var cardHeight = Mathf.Clamp(panel.height * 0.31f, 116f, 196f);
            var half = (width - gap) / 2f;
            DrawSeasonCard(new Rect(x, y, half, cardHeight), club, league, position, ranked);
            DrawNextFixtureCard(new Rect(x + half + gap, y, half, cardHeight), next);

            y += cardHeight + 10f;
            var footerHeight = 30f;
            var buttonsBottom = panel.yMax - footerHeight - 12f;
            var buttonHeight = Mathf.Max(38f, (buttonsBottom - y - 8f) / 2f);
            var cardWidth = (width - gap * 2f) / 3f;
            if (DrawMenuTile(new Rect(x, y, cardWidth, buttonHeight), "S", "SQUAD & TACTICS", null, false))
                showSquadManagement = true;
            if (DrawMenuTile(new Rect(x + cardWidth + gap, y, cardWidth, buttonHeight), "M", "PLAYER MARKET", null, false))
                OpenTransfers();
            if (DrawMenuTile(new Rect(x + (cardWidth + gap) * 2f, y, cardWidth, buttonHeight), "T", "TOURNAMENTS", null, false))
                showTournamentHub = true;
            var secondRowY = y + buttonHeight + 8f;
            if (DrawMenuTile(new Rect(x, secondRowY, cardWidth, buttonHeight), "K", "KIT ROOM", null, false))
            {
                selectedKitSlot = 0;
                showKitRoom = true;
            }
            if (DrawMenuTile(new Rect(x + cardWidth + gap, secondRowY, cardWidth, buttonHeight), "H", "MY CLUB", null, false))
                OpenFacilities();
            if (DrawMenuTile(new Rect(x + (cardWidth + gap) * 2f, secondRowY, cardWidth, buttonHeight), "W", "BROWSE WORLD", null, false))
            {
                browserCountryId = string.Empty;
                showClubBrowser = true;
            }

            if (!string.IsNullOrEmpty(save.lastTransferSummary) && panel.height >= 600f)
                GUI.Label(new Rect(x, panel.yMax - 46f, width, 18f), save.lastTransferSummary, cardCaptionStyle);
            GUI.Label(new Rect(x, panel.yMax - 28f, width, 20f), notice, noticeStyle);
        }

        private void DrawSeasonCard(Rect card, WorldClub club, WorldLeague league, int position,
            CareerClubStanding[] ranked)
        {
            var standing = position > 0 ? ranked[position - 1] : null;
            int goalDifference = standing?.GoalDifference ?? 0;
            int points = standing?.Points ?? (save.wins * 3 + save.draws);

            GUI.Box(card, GUIContent.none, cardStyle);
            var pad = 14f;
            GUI.Label(new Rect(card.x + pad, card.y + pad, card.width - pad * 2f, 20f),
                $"SEASON {save.season}", cardTitleStyle);

            var crestSize = Mathf.Clamp(card.height * 0.24f, 34f, 52f);
            var crestRect = new Rect(card.x + pad, card.y + pad + 26f, crestSize, crestSize);
            HubTheme.Crest(crestRect, ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor),
                club.ShortName, HubTheme.ResponsiveFontSize(70f, 8, 13));
            GUI.Label(new Rect(crestRect.xMax + 10f, card.y + pad + 24f,
                card.width - pad * 2f - crestSize - 10f, 24f), league?.Name ?? "League", tileLabelStyle);
            GUI.Label(new Rect(crestRect.xMax + 10f, card.y + pad + 48f,
                card.width - pad * 2f - crestSize - 10f, 20f),
                $"{Ordinal(position)} of {ranked.Length}  •  {save.formationId}", cardCaptionStyle);

            var statsY = card.y + pad + 26f + crestSize + 8f;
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
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 18f), label, cardCaptionStyle);
            GUI.Label(new Rect(rect.x, rect.y + 16f, rect.width, 26f), value, tileLabelStyle);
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

        private void DrawCompactDashboard(Rect panel, float x, float width, WorldClub club, WorldLeague league,
            WorldCountry country, int position, int teamCount, CareerNextFixture next, WorldClub opponent, string competition)
        {
            var headerY = DrawHeader(panel, club.Name.ToUpperInvariant(),
                $"{league.Name}  •  {country?.Name ?? club.CountryId}  •  {position}/{teamCount}  •  W {save.wins} D {save.draws} L {save.losses}",
                true, () => showHomeScreen = true);
            var viewport = new Rect(x, headerY, width, panel.yMax - headerY - 46f);
            var contentWidth = width - 18f;
            var gap = 8f;
            var cardWidth = (contentWidth - gap) / 2f;
            var actionHeight = 52f;
            var fixtureHeight = 74f;
            var contentHeight = fixtureHeight + 10f + 4f * (actionHeight + gap);
            dashboardScroll = GUI.BeginScrollView(viewport, dashboardScroll,
                new Rect(0f, 0f, contentWidth, contentHeight));
            var fixtureText = opponent == null ? "No fixture scheduled" :
                $"{competition}  •  {(next.UserIsHome ? "vs" : "at")} {opponent.Name}";
            var playText = next.Kind == CareerFixtureKind.Cup && next.IsValid ? "PLAY CUP TIE" : "PLAY NEXT MATCH";
            if (GUI.Button(new Rect(0f, 0f, contentWidth, fixtureHeight), $"{playText}\n{fixtureText}", primaryButtonStyle))
                OpenMatchPreview();
            var cardY = fixtureHeight + 10f;
            if (GUI.Button(new Rect(0f, cardY, cardWidth, actionHeight), "RESULTS", accentButtonStyle))
                OpenMatchReports();
            if (GUI.Button(new Rect(cardWidth + gap, cardY, cardWidth, actionHeight), "STANDINGS", buttonStyle))
                OpenLeagueTable();
            cardY += actionHeight + gap;
            if (GUI.Button(new Rect(0f, cardY, cardWidth, actionHeight), "SQUAD & TACTICS", buttonStyle))
                showSquadManagement = true;
            if (GUI.Button(new Rect(cardWidth + gap, cardY, cardWidth, actionHeight), "PLAYER MARKET", buttonStyle))
                OpenTransfers();
            cardY += actionHeight + gap;
            if (GUI.Button(new Rect(0f, cardY, cardWidth, actionHeight), "COMPETITIONS", buttonStyle))
                showTournamentHub = true;
            if (GUI.Button(new Rect(cardWidth + gap, cardY, cardWidth, actionHeight), "KIT ROOM", buttonStyle))
            {
                selectedKitSlot = 0;
                showKitRoom = true;
            }
            cardY += actionHeight + gap;
            if (GUI.Button(new Rect(0f, cardY, cardWidth, actionHeight), "MY CLUB", buttonStyle))
                OpenFacilities();
            if (GUI.Button(new Rect(cardWidth + gap, cardY, cardWidth, actionHeight), "BROWSE WORLD", buttonStyle))
            {
                browserCountryId = string.Empty;
                showClubBrowser = true;
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(x, panel.yMax - 34f, width, 22f), notice, noticeStyle);
        }
    }
}
