using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawScoutContent(float x, float width, float top, float height)
        {
            var barHeight = Mathf.Clamp(height * 0.1f, 28f, 40f);
            var gap = 6f;
            var backWidth = Mathf.Clamp(width * 0.22f, 70f, 120f);
            var rowHeight = Mathf.Clamp(height * 0.075f, 34f, 48f);
            var country = WorldDatabase.GetCountry(scoutCountryId);
            var league = save.twoDivisions && scoutSecondDivision
                ? WorldDatabase.GetSecondLeagueForCountry(country?.Id)
                : WorldDatabase.GetLeagueForCountry(country?.Id);
            var club = WorldDatabase.GetClub(scoutClubId);

            var crumb = club != null
                ? $"{country?.Name ?? string.Empty}  •  {club.Name}"
                : league != null
                    ? league.Name
                    : "Choose a confederation, then a country and club.";

            var compactTabs = save.twoDivisions && league != null && club == null && height < 160f;
            var crumbWidth = width - backWidth - gap;
            if (compactTabs)
                GUI.Label(new Rect(x, top, crumbWidth * 0.38f, barHeight), country.Name, smallStyle);
            else
                GUI.Label(new Rect(x, top, crumbWidth, barHeight), crumb, smallStyle);
            if (!string.IsNullOrEmpty(scoutCountryId) &&
                GUI.Button(new Rect(x + width - backWidth, top, backWidth, barHeight), "BACK", buttonStyle))
            {
                if (!string.IsNullOrEmpty(scoutClubId))
                {
                    scoutClubId = string.Empty;
                    scoutCache = null;
                    scoutCacheClubId = string.Empty;
                }
                else
                {
                    scoutCountryId = string.Empty;
                }
                scoutScroll = Vector2.zero;
                CancelTransfer();
                return;
            }

            var contentTop = top + barHeight + 6f;
            var contentHeight = Mathf.Max(40f, height - barHeight - 6f);
            if (league == null)
            {
                scoutCountryId = string.Empty;
                DrawScoutCountries(x, width, contentTop, contentHeight);
                return;
            }

            if (string.IsNullOrEmpty(scoutClubId) || club == null)
            {
                if (club == null)
                {
                    scoutClubId = string.Empty;
                    scoutCache = null;
                    scoutCacheClubId = string.Empty;
                }
                if (save.twoDivisions)
                {
                    var inset = compactTabs ? crumbWidth * 0.38f + gap : 0f;
                    var tabWidth = ((compactTabs ? crumbWidth : width) - inset - gap) * 0.5f;
                    var tabTop = compactTabs ? top : contentTop;
                    var tabFont = HubTheme.ResponsiveFontSize(64f, 10, 15);
                    for (var i = 0; i < 2; i++)
                    {
                        if (GUI.Button(new Rect(x + inset + i * (tabWidth + gap), tabTop, tabWidth, barHeight),
                            i == 0 ? "DIVISION 1" : "DIVISION 2", HubTheme.Tab(tabFont, scoutSecondDivision == (i == 1))))
                        {
                            scoutSecondDivision = i == 1;
                            scoutScroll = Vector2.zero;
                            return;
                        }
                    }
                    if (!compactTabs)
                    {
                        contentTop += barHeight + gap;
                        contentHeight -= barHeight + gap;
                    }
                }
                DrawScoutClubs(x, width, contentTop, contentHeight, league, rowHeight);
                return;
            }

            DrawScoutSquad(x, width, contentTop, contentHeight, club);
        }

        private void DrawScoutCountries(float x, float width, float top, float height)
        {
            var tabGap = 6f;
            var tabWidth = (width - tabGap * (Confederations.Length - 1)) / Confederations.Length;
            var tabHeight = Mathf.Clamp(height * 0.14f, 28f, 44f);
            var tabFont = HubTheme.ResponsiveFontSize(58f, 11, 16);
            for (var i = 0; i < Confederations.Length; i++)
            {
                var confederation = Confederations[i];
                if (GUI.Button(new Rect(x + i * (tabWidth + tabGap), top, tabWidth, tabHeight), confederation,
                    HubTheme.Tab(tabFont, scoutConfederation == confederation)))
                {
                    scoutConfederation = confederation;
                    scoutScroll = Vector2.zero;
                }
            }

            var countries = WorldDatabase.GetCountries()
                .Where(item => item.Confederation == scoutConfederation)
                .ToArray();
            var gridTop = top + tabHeight + 8f;
            var gap = 8f;
            var columns = 4;
            var buttonWidth = (width - 22f - gap * (columns - 1)) / columns;
            var buttonHeight = Mathf.Clamp(height * 0.11f, 28f, 40f);
            var contentHeight = Mathf.Ceil(countries.Length / (float)columns) * (buttonHeight + gap);
            var viewHeight = Mathf.Max(30f, height - tabHeight - 8f);
            var countryStyle = HubTheme.SecondaryButton(HubTheme.ResponsiveFontSize(70f, 9, 13));
            countryStyle.wordWrap = false;
            countryStyle.clipping = TextClipping.Clip;
            scoutScroll = GUI.BeginScrollView(new Rect(x, gridTop, width, viewHeight), scoutScroll,
                new Rect(0f, 0f, width - 22f, contentHeight));
            for (var i = 0; i < countries.Length; i++)
            {
                var column = i % columns;
                var row = i / columns;
                var rect = new Rect(column * (buttonWidth + gap), row * (buttonHeight + gap),
                    buttonWidth, buttonHeight);
                if (GUI.Button(rect, countries[i].Name, countryStyle))
                {
                    scoutCountryId = countries[i].Id;
                    scoutSecondDivision = false;
                    scoutScroll = Vector2.zero;
                    notice = "Scouting " + countries[i].Name + ": choose a club.";
                }
            }
            GUI.EndScrollView();
        }

        private void DrawScoutClubs(float x, float width, float top, float height, WorldLeague league,
            float rowHeight)
        {
            var clubs = save.twoDivisions && league.CountryId == CareerLeagueSystem.GetManagedLeague(save)?.CountryId
                ? CareerLeagueSystem.GetClubs(save, league.Id != save.leagueId)
                : WorldDatabase.GetLeagueClubs(league.Id);
            var contentHeight = clubs.Length * rowHeight + 4f;
            scoutScroll = GUI.BeginScrollView(new Rect(x, top, width, height), scoutScroll,
                new Rect(0f, 0f, width - 22f, contentHeight));
            for (var i = 0; i < clubs.Length; i++)
            {
                var club = clubs[i];
                var rect = new Rect(0f, i * rowHeight, width - 22f, rowHeight - 2f);
                var label = $"{club.Name}   ·   STR {club.Strength}   ·   {club.City}";
                if (GUI.Button(rect, label, rowStyle))
                {
                    scoutClubId = club.Id;
                    scoutCache = null;
                    scoutCacheClubId = string.Empty;
                    scoutScroll = Vector2.zero;
                    CancelTransfer();
                    notice = "Tap a player from " + club.ShortName + " to sign, then tap again to confirm.";
                }
            }
            GUI.EndScrollView();
        }

        private void DrawScoutSquad(float x, float width, float top, float height, WorldClub club)
        {
            if (scoutCache == null || scoutCacheClubId != club.Id)
            {
                scoutCache = CareerTransferSystem.GetScoutSquad(save, club.Id);
                scoutCacheClubId = club.Id;
            }

            DrawTransferGrid(new Rect(x, top, width, height), scoutCache, null, false);
        }
    }
}
