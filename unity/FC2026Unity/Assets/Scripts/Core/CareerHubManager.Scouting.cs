using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private WorldCountry[] scoutCountries;

        private void BackFromTransfers()
        {
            if (transferTab != TransferTab.Scout || string.IsNullOrEmpty(scoutCountryId))
            {
                CloseTransfers();
                return;
            }

            // The selected IDs encode the path through Scout. Clear the club first so Back returns to
            // the same country and division.
            if (!string.IsNullOrEmpty(scoutClubId))
                scoutClubId = string.Empty;
            else
                scoutCountryId = string.Empty;
            scoutScroll = Vector2.zero;
            ResetTransferFilters();
        }

        private void DrawScoutContent(TransferLayout view, WorldCountry country, WorldClub club, TransferBudget budget)
        {
            if (country == null)
            {
                DrawScoutCountries(view);
                return;
            }
            if (club == null)
            {
                DrawScoutClubs(view, country);
                return;
            }

            // The filtered list references the previous club’s offers. A switch of club must
            // invalidate it even when the position filter is unchanged.
            if (scoutCache == null || scoutCacheClubId != club.Id)
            {
                scoutCache = CareerTransferSystem.GetScoutSquad(save, club.Id);
                scoutCacheClubId = club.Id;
                visibleTargets = null;
            }
            DrawOffers(view, scoutCache, budget);
        }

        private void DrawScoutCountries(TransferLayout view)
        {
            string region = scoutConfederation;
            if (view.CycleRegions)
            {
                if (FittedButton(view.Toolbar, region + "  •  NEXT REGION  ›", accentButtonStyle))
                {
                    int next = System.Array.IndexOf(Confederations, region) + 1;
                    region = Confederations[next % Confederations.Length];
                }
            }
            else
            {
                for (int i = 0; i < Confederations.Length; i++)
                {
                    if (PageTab(view.Confederations.Tab(i), Confederations[i], scoutConfederation == Confederations[i]))
                        region = Confederations[i];
                }
            }
            if (scoutConfederation != region)
            {
                scoutConfederation = region;
                scoutCountries = null;
                scoutScroll = Vector2.zero;
            }

            scoutCountries ??= WorldDatabase.GetCountries()
                .Where(country => country.Confederation == scoutConfederation).ToArray();
            var grid = new TransferGridLayout(view.List, scoutCountries.Length, false);
            scoutScroll = GUI.BeginScrollView(view.List, scoutScroll, grid.Content);
            for (int i = 0; i < scoutCountries.Length; i++)
            {
                if (FittedButton(grid.Item(i), scoutCountries[i].Name, buttonStyle))
                {
                    scoutCountryId = scoutCountries[i].Id;
                    scoutSecondDivision = false;
                    scoutScroll = Vector2.zero;
                }
            }
            GUI.EndScrollView();
            FittedLabel(view.Notice, "Select a country to scout its clubs.", noticeStyle);
        }

        private void DrawScoutClubs(TransferLayout view, WorldCountry country)
        {
            if (save.twoDivisions)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (PageTab(view.Option(i, 2), "DIVISION " + (i + 1), scoutSecondDivision == (i == 1)))
                    {
                        scoutSecondDivision = i == 1;
                        scoutScroll = Vector2.zero;
                    }
                }
            }

            var league = save.twoDivisions && scoutSecondDivision
                ? WorldDatabase.GetSecondLeagueForCountry(country.Id)
                : WorldDatabase.GetLeagueForCountry(country.Id);
            if (!save.twoDivisions)
                FittedLabel(view.Toolbar, league.Name, headingStyle);

            // Domestic teams may have switched divisions since the career began.
            var clubs = save.twoDivisions && country.Id == CareerLeagueSystem.GetManagedLeague(save)?.CountryId
                ? CareerLeagueSystem.GetClubs(save, league.Id != save.leagueId)
                : WorldDatabase.GetLeagueClubs(league.Id);
            var grid = new TransferGridLayout(view.List, clubs.Length, false);
            scoutScroll = GUI.BeginScrollView(view.List, scoutScroll, grid.Content);
            for (int i = 0; i < clubs.Length; i++)
            {
                var club = clubs[i];
                var rect = grid.Item(i);
                if (club.Id == save.managedClubId)
                {
                    FittedLabel(rect, club.Name + "\nYOUR CLUB", noticeStyle);
                    continue;
                }
                string line = rect.width < 290f ? $"STR {club.Strength}" : $"{club.City}  •  STR {club.Strength}";
                if (FittedButton(rect, $"{club.Name}\n{line}", buttonStyle))
                {
                    scoutClubId = club.Id;
                    ResetTransferFilters();
                }
            }
            GUI.EndScrollView();
            FittedLabel(view.Notice, "Select a club to view its players.", noticeStyle);
        }
    }
}
