using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawClubBrowser(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var country = WorldDatabase.GetCountry(browserCountryId);
            var league = careerStart == CareerStart.Division2
                ? WorldDatabase.GetSecondLeagueForCountry(country?.Id)
                : WorldDatabase.GetLeagueForCountry(country?.Id);
            var y = DrawHeader(panel, "BROWSE WORLD",
                league == null ? "Choose a confederation and country" : league.Name,
                true, () =>
                {
                    if (save == null)
                    {
                        showClubBrowser = false;
                        showHomeScreen = true;
                    }
                    else
                    {
                        showClubBrowser = false;
                        notice = "Returned to your career.";
                    }
                });
            var footerHeight = Mathf.Clamp(panel.height * 0.09f, 44f, 60f);
            var footerY = panel.y + panel.height - footerHeight - 14f;

            if (league == null)
            {
                DrawCountryPicker(panel, x, width, ref y, footerY, footerHeight);
                return;
            }
            var gap = 8f;
            var tabHeight = Mathf.Clamp(panel.height * 0.08f, 34f, 46f);
            var tabWidth = (width - 2f * gap) / 3f;
            var font = HubTheme.ResponsiveFontSize(62f, 10, 15);
            for (int i = 0; i < 3; i++)
            {
                var option = (CareerStart)i;
                var label = i == 0 ? "SINGLE LEAGUE" : "START IN D" + i;
                if (GUI.Button(new Rect(x + i * (tabWidth + gap), y, tabWidth, tabHeight), label,
                        HubTheme.Tab(font, careerStart == option)))
                {
                    careerStart = option;
                    clubScroll = Vector2.zero;
                    return;
                }
            }
            y += tabHeight + gap;

            var clubs = WorldDatabase.GetLeagueClubs(league.Id);
            var columns = 2;
            var buttonWidth = (width - 22f - gap) / columns;
            var buttonHeight = Mathf.Clamp(panel.height * 0.085f, 42f, 62f);
            var contentHeight = Mathf.Ceil(clubs.Length / (float)columns) * (buttonHeight + gap);
            var viewHeight = footerY - y - 8f;
            clubScroll = GUI.BeginScrollView(new Rect(x, y, width, viewHeight), clubScroll,
                new Rect(0f, 0f, width - 22f, contentHeight));
            for (var i = 0; i < clubs.Length; i++)
            {
                var column = i % columns;
                var row = i / columns;
                var rect = new Rect(column * (buttonWidth + gap), row * (buttonHeight + gap),
                    buttonWidth, buttonHeight);
                var label = $"{clubs[i].Name}   ·   STR {clubs[i].Strength}";
                if (GUI.Button(rect, label, buttonStyle))
                {
                    if (save == null)
                        StartCareer(clubs[i].Id);
                    else
                    {
                        pendingClubId = clubs[i].Id;
                        confirmNewCareer = true;
                    }
                }
            }
            GUI.EndScrollView();

            if (GUI.Button(new Rect(x, footerY, footerHeight * 2.4f, footerHeight), "BACK", buttonStyle))
            {
                browserCountryId = string.Empty;
                notice = "Choose another country.";
            }
            GUI.Label(new Rect(x + footerHeight * 2.6f, footerY, width - footerHeight * 2.6f, footerHeight),
                careerStart == CareerStart.Single ? "One league of 16 clubs. No promotion or relegation."
                    : "Two divisions of 16 clubs. Two go up and two go down.", noticeStyle);
        }

        private void DrawCountryPicker(Rect panel, float x, float width, ref float y,
            float footerY, float footerHeight)
        {
            var tabGap = 6f;
            var tabWidth = (width - tabGap * (Confederations.Length - 1)) / Confederations.Length;
            var tabHeight = Mathf.Clamp(panel.height * 0.065f, 32f, 46f);
            var tabFont = HubTheme.ResponsiveFontSize(58f, 11, 16);
            for (var i = 0; i < Confederations.Length; i++)
            {
                var confederation = Confederations[i];
                if (GUI.Button(new Rect(x + i * (tabWidth + tabGap), y, tabWidth, tabHeight), confederation,
                    HubTheme.Tab(tabFont, browserConfederation == confederation)))
                {
                    browserConfederation = confederation;
                    countryScroll = Vector2.zero;
                }
            }
            y += tabHeight + 10f;

            var countries = WorldDatabase.GetCountries()
                .Where(item => item.Confederation == browserConfederation)
                .ToArray();
            var gap = 8f;
            var columns = 4;
            var buttonWidth = (width - 22f - gap * (columns - 1)) / columns;
            var buttonHeight = Mathf.Clamp(panel.height * 0.06f, 32f, 44f);
            var contentHeight = Mathf.Ceil(countries.Length / (float)columns) * (buttonHeight + gap);
            var viewHeight = footerY - y - 8f;
            var countryStyle = HubTheme.SecondaryButton(HubTheme.ResponsiveFontSize(70f, 9, 13));
            countryStyle.wordWrap = false;
            countryStyle.clipping = TextClipping.Clip;
            countryScroll = GUI.BeginScrollView(new Rect(x, y, width, viewHeight), countryScroll,
                new Rect(0f, 0f, width - 22f, contentHeight));
            for (var i = 0; i < countries.Length; i++)
            {
                var column = i % columns;
                var row = i / columns;
                var rect = new Rect(column * (buttonWidth + gap), row * (buttonHeight + gap),
                    buttonWidth, buttonHeight);
                if (GUI.Button(rect, countries[i].Name, countryStyle))
                {
                    browserCountryId = countries[i].Id;
                    careerStart = CareerStart.Single;
                    clubScroll = Vector2.zero;
                    notice = "Choose a club from " + countries[i].Name + ".";
                }
            }
            GUI.EndScrollView();

            GUI.Label(new Rect(x, footerY, save != null ? width * 0.5f : width * 0.5f, footerHeight),
                $"{WorldDatabase.GetCountries().Count} countries  •  1 or 2 divisions", smallStyle);
            if (save == null && GUI.Button(new Rect(x + width * 0.5f, footerY, width * 0.5f, footerHeight),
                "BACK TO SOCCER 27", buttonStyle))
            {
                showClubBrowser = false;
                showHomeScreen = true;
            }
            if (save != null && GUI.Button(new Rect(x + width * 0.5f, footerY, width * 0.5f, footerHeight),
                "CANCEL & RESUME CAREER", buttonStyle))
            {
                showClubBrowser = false;
                notice = "Returned to your career.";
            }
        }

        private void DrawNewCareerConfirmation(Rect panel)
        {
            var club = WorldDatabase.GetClub(pendingClubId);
            if (club == null)
            {
                confirmNewCareer = false;
                return;
            }

            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var y = DrawHeader(panel, "START NEW CAREER?", null, true, () =>
            {
                confirmNewCareer = false;
                pendingClubId = string.Empty;
            });

            var league = WorldDatabase.GetLeague(club.LeagueId);
            var format = careerStart == CareerStart.Single ? "Single league" : "Two divisions";
            var leagueLabel = $"{league?.Name ?? club.LeagueId}  •  {format}";

            var cardHeight = Mathf.Clamp(panel.height * 0.46f, 170f, 280f);
            var card = new Rect(x, y + 8f, width, cardHeight);
            GUI.Box(card, GUIContent.none, heroCardStyle);
            var pad = 18f;
            var crestSize = Mathf.Clamp(card.height * 0.34f, 46f, 78f);
            HubTheme.Crest(new Rect(card.x + pad, card.y + pad, crestSize, crestSize),
                ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor), club.ShortName,
                HubTheme.ResponsiveFontSize(70f, 10, 16));
            var textX = card.x + pad + crestSize + 14f;
            GUI.Label(new Rect(textX, card.y + pad + 4f, card.xMax - pad - textX, 32f),
                club.Name, cardValueStyle);
            GUI.Label(new Rect(textX, card.y + pad + 36f, card.xMax - pad - textX, 20f),
                leagueLabel, cardCaptionStyle);
            HubTheme.Divider(new Rect(card.x + pad, card.y + pad + crestSize + 18f,
                card.width - pad * 2f, 1f), HubTheme.TableHeaderColor);
            GUI.Label(new Rect(card.x + pad, card.y + pad + crestSize + 30f,
                card.width - pad * 2f, card.yMax - pad - (card.y + pad + crestSize + 30f)),
                "This replaces your current career save.", bodyStyle);

            var height = Mathf.Clamp(panel.height * 0.1f, 48f, 66f);
            var gap = 10f;
            var footerY = panel.yMax - height - 16f;
            var half = (width - gap) / 2f;
            if (GUI.Button(new Rect(x, footerY, half, height), "REPLACE CAREER", dangerButtonStyle))
            {
                confirmNewCareer = false;
                StartCareer(club.Id);
            }
            if (GUI.Button(new Rect(x + half + gap, footerY, half, height), "CANCEL", buttonStyle))
            {
                confirmNewCareer = false;
                pendingClubId = string.Empty;
            }
        }

        private void StartCareer(string clubId)
        {
            var club = WorldDatabase.GetClub(clubId);
            if (club == null)
            {
                notice = "That club could not be loaded.";
                return;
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

            if (!CareerSaveSystem.Save(newCareer))
            {
                notice = "Could not save the new career. Please try again.";
                return;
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
        }
    }
}
