using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private WorldCountry[] browserCountries;
        private bool careerStartFailed;

        private void DrawClubBrowser(Rect panel)
        {
            string country = browserCountryId;
            var league = careerStart == CareerStart.Division2
                ? WorldDatabase.GetSecondLeagueForCountry(browserCountryId)
                : WorldDatabase.GetLeagueForCountry(browserCountryId);
            float top = DrawHeader(panel, "BROWSE WORLD", league?.Name ?? "Choose a confederation and country",
                true, BackFromClubBrowser);
            // The header can change the country during this event. The league above still belongs to
            // the previous selection until the next draw.
            if (showHomeScreen || country != browserCountryId)
                return;

            var layout = new ClubBrowserLayout(panel, top, league == null);
            if (league == null)
                DrawCountryPicker(layout);
            else
                DrawClubPicker(layout, league);
        }

        private void BackFromClubBrowser()
        {
            careerStartFailed = false;
            if (!string.IsNullOrEmpty(browserCountryId))
            {
                browserCountryId = string.Empty;
                return;
            }

            showClubBrowser = false;
            if (save == null)
                showHomeScreen = true;
            else
                notice = "Returned to your career.";
        }

        private void DrawCountryPicker(ClubBrowserLayout layout)
        {
            for (int i = 0; i < Confederations.Length; i++)
            {
                string confederation = Confederations[i];
                if (PageTab(layout.Tab(i), confederation, browserConfederation == confederation))
                {
                    browserConfederation = confederation;
                    browserCountries = null;
                    countryScroll = Vector2.zero;
                }
            }

            var countries = WorldDatabase.GetCountries();
            browserCountries ??= countries.Where(country => country.Confederation == browserConfederation).ToArray();
            countryScroll = GUI.BeginScrollView(layout.Viewport, countryScroll, layout.Content(browserCountries.Length));
            for (int i = 0; i < browserCountries.Length; i++)
            {
                var country = browserCountries[i];
                if (FittedButton(layout.Item(i), country.Name, buttonStyle))
                {
                    browserCountryId = country.Id;
                    careerStart = CareerStart.Single;
                    clubScroll = Vector2.zero;
                    notice = "Choose a club from " + country.Name + ".";
                }
            }
            GUI.EndScrollView();

            FittedLabel(layout.Hint, $"{countries.Count} countries  •  1 or 2 divisions", noticeStyle);
        }

        private void DrawClubPicker(ClubBrowserLayout layout, WorldLeague league)
        {
            for (int i = 0; i < 3; i++)
            {
                var option = (CareerStart)i;
                var tab = layout.Tab(i);
                string label = i == 0 ? "SINGLE LEAGUE" : "START IN D" + i;
                if (tab.width < 120f)
                    label = i == 0 ? "SINGLE\nLEAGUE" : "START\nIN D" + i;
                if (PageTab(tab, label, careerStart == option))
                {
                    careerStart = option;
                    clubScroll = Vector2.zero;
                    careerStartFailed = false;
                    return;
                }
            }

            var clubs = WorldDatabase.GetLeagueClubs(league.Id);
            clubScroll = GUI.BeginScrollView(layout.Viewport, clubScroll, layout.Content(clubs.Length));
            for (int i = 0; i < clubs.Length; i++)
            {
                var rect = layout.Item(i);
                var club = clubs[i];
                string separator = rect.width < 300f ? "\n" : "   ·   ";
                if (!FittedButton(rect, $"{club.Name}{separator}STR {club.Strength}", buttonStyle))
                    continue;

                // A first career can start immediately. With a save present, hold only the club ID until
                // the player confirms replacement.
                if (save == null)
                    careerStartFailed = !StartCareer(club.Id);
                else
                {
                    pendingClubId = club.Id;
                    confirmNewCareer = true;
                }
            }
            GUI.EndScrollView();

            string format = careerStart == CareerStart.Single
                ? $"{clubs.Length} clubs in one league"
                : $"{clubs.Length} clubs per division  •  2 up, 2 down";
            FittedLabel(layout.Hint, careerStartFailed ? "Save failed. Please try again." : format, noticeStyle);
        }

        private void CancelNewCareer()
        {
            confirmNewCareer = false;
            pendingClubId = string.Empty;
            careerStartFailed = false;
        }

        private void DrawNewCareerConfirmation(Rect panel)
        {
            var club = WorldDatabase.GetClub(pendingClubId);
            if (club == null)
            {
                CancelNewCareer();
                return;
            }

            float top = DrawHeader(panel, "START NEW CAREER?", null, true, CancelNewCareer);
            if (!confirmNewCareer)
                return;

            var layout = new ClubConfirmationLayout(panel, top);
            GUI.Box(layout.Card, GUIContent.none, heroCardStyle);
            HubTheme.Crest(layout.Crest, ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor),
                club.ShortName, HubTheme.ResponsiveFontSize(70f, 10, 16));
            FittedLabel(layout.Club, club.Name, cardValueStyle);

            string league = WorldDatabase.GetLeague(club.LeagueId)?.Name ?? club.LeagueId;
            string format = careerStart == CareerStart.Single ? "Single league" : "Two divisions";
            if (layout.League.width < 310f)
            {
                league = WorldDatabase.GetCountry(club.CountryId)?.Name ?? club.CountryId;
                if (careerStart != CareerStart.Single)
                    format = careerStart == CareerStart.Division1 ? "Start in D1" : "Start in D2";
            }
            FittedLabel(layout.League, $"{league}  •  {format}", cardCaptionStyle);
            HubTheme.Divider(layout.Divider, HubTheme.TableHeaderColor);
            FittedLabel(layout.Warning, careerStartFailed ? "Save failed. Retrying replaces your career."
                : "This replaces your current career save.", bodyStyle);

            if (FittedButton(layout.Replace, "REPLACE CAREER", dangerButtonStyle))
                careerStartFailed = !StartCareer(club.Id);
            if (FittedButton(layout.Cancel, "CANCEL", buttonStyle))
                CancelNewCareer();
        }

        private bool StartCareer(string clubId)
        {
            var club = WorldDatabase.GetClub(clubId);
            if (club == null)
            {
                notice = "That club could not be loaded.";
                return false;
            }

            var newCareer = new CareerSaveData
            {
                worldSeed = WorldDatabase.DefaultWorldSeed,
                leagueId = club.LeagueId,
                twoDivisions = careerStart != CareerStart.Single,
                managedClubId = club.Id,
                season = 1,
                matchweek = 1,
                transferBudget = InitialBudget,
                formationId = CareerFormationSystem.FormationIds[0],
                tacticalStyle = CareerFormationSystem.TacticalStyles[0]
            };

            // Keep the live career and the pending selection intact on failure so the player can
            // cancel or retry without losing the old squad.
            if (!CareerSaveSystem.Save(newCareer))
            {
                notice = "Could not save the new career. Please try again.";
                return false;
            }

            save = newCareer;
            pendingClubId = string.Empty;
            browserCountryId = string.Empty;
            careerStart = CareerStart.Single;
            trainingFocusPlayerId = string.Empty;
            showHomeScreen = false;
            showClubBrowser = false;
            showSettingsScreen = false;
            confirmNewCareer = false;
            showTransfers = false;
            ResetTransferBrowser();
            notice = "Career started: " + club.Name + ".";
            return true;
        }
    }
}
