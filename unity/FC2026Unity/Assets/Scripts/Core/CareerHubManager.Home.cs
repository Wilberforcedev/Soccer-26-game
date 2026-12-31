using System;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private const string DonationUrl = "https://t.me/willinh023";
        private static readonly GUIContent Donate = new GUIContent("DONATE", "Contact @willinh023 on Telegram");

        private void DrawHomeScreen(Rect panel)
        {
            var club = save == null ? null : CareerLeagueSystem.GetManagedClub(save);
            var next = club == null ? null : CareerLeagueSystem.GetNextFixture(save);
            var view = new HomeLayout(panel, next != null && next.IsValid);
            string season = save == null ? "NEW CAREER" : $"SEASON {save.season}  •  WEEK {save.matchweek}";
            string subtitle = view.ShowCards || club == null ? "YOUR CLUB. YOUR STORY." : $"{club.Name}  •  {season}";
            FittedLabel(view.Title, "SOCCER 27", titleStyle);
            FittedLabel(view.Subtitle, subtitle, tileCaptionStyle);
            HubTheme.Divider(view.Divider, new Color32(0x1B, 0x4D, 0x70, 0xFF));

            if (view.ShowCards)
            {
                var league = club == null ? null : CareerLeagueSystem.GetManagedLeague(save);
                var country = league == null ? null : WorldDatabase.GetCountry(league.CountryId);
                int font = HubTheme.ResponsiveFontSize(62f, 10, 14);
                if (save != null)
                    HubTheme.Chip(view.Budget, CareerTransferSystem.FormatMoney(save.transferBudget),
                        HubTheme.GoldTextColor, font);
                HubTheme.Chip(view.Season, season, HubTheme.AccentTextColor, font);
                DrawHomeClubCard(view.Club, club, league, country);
                if (view.Fixture.height > 0f)
                    DrawNextFixtureCard(view.Fixture, next);
            }

            bool Tile(Rect bounds, string glyph, string text, GUIStyle compactStyle, bool play = false) =>
                view.ShowCards
                    ? DrawMenuTile(bounds, glyph, text, play)
                    : FittedButton(bounds, text, compactStyle);

            if (Tile(view.Play, "P", "PLAY MATCH", primaryButtonStyle, true))
                OpenMatchPreview();

            string career = view.Career.width < 290f ? "CAREER" : "CAREER  •  BUILD YOUR CLUB";
            if (Tile(view.Career, "C", career, accentButtonStyle))
            {
                showHomeScreen = false;
                showClubBrowser = save == null;
            }
            if (Tile(view.Shortcut(0), "S", "SQUAD", buttonStyle))
                OpenCareerPage(() => showSquadManagement = true, "squad management");
            if (Tile(view.Shortcut(1), "T", "TOURNAMENTS", buttonStyle))
                OpenCareerPage(() => showTournamentHub = true, "tournaments");
            if (Tile(view.Shortcut(2), "K", "KIT ROOM", buttonStyle))
            {
                selectedKitSlot = 0;
                OpenCareerPage(() => showKitRoom = true, "the kit room");
            }
            if (Tile(view.Shortcut(3), "M", "PLAYER MARKET", buttonStyle))
                OpenCareerPage(OpenTransfers, "the player market");

            if (FittedButton(view.Shortcut(4), "SETTINGS", buttonStyle))
            {
                showHomeScreen = false;
                showSettingsScreen = true;
                settingsPage = 0;
            }
            if (GUI.Button(view.Shortcut(5), Donate, accentButtonStyle))
                Application.OpenURL(DonationUrl);
        }

        private void DrawHomeClubCard(Rect card, WorldClub club, WorldLeague league, WorldCountry country)
        {
            GUI.Box(card, GUIContent.none, heroCardStyle);
            var pad = 16f;
            var crestSize = Mathf.Clamp(card.width * 0.22f, 52f, 84f);
            var crestRect = new Rect(card.x + pad, card.y + pad, crestSize, crestSize);
            var crestFont = HubTheme.ResponsiveFontSize(58f, 11, 18);
            if (club != null)
            {
                HubTheme.Crest(crestRect, ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor),
                    club.ShortName, crestFont);
            }
            else
            {
                HubTheme.Crest(crestRect, new Color32(0x1D, 0x5A, 0x84, 0xFF),
                    new Color32(0x4F, 0xDB, 0xFF, 0xFF), "?", crestFont);
            }

            var textX = crestRect.xMax + 12f;
            var textWidth = Mathf.Max(20f, card.xMax - pad - textX);
            var name = club != null ? club.Name : "START A CAREER";
            FittedLabel(new Rect(textX, card.y + pad, textWidth, 32f), name, cardValueStyle);
            var subtitle = club == null
                ? $"Choose a club in any of {WorldDatabase.GetCountries().Count} countries"
                : $"{league?.Name ?? string.Empty}  •  {country?.Name ?? club.CountryId}";
            FittedLabel(new Rect(textX, card.y + pad + 32f, textWidth, 22f), subtitle, cardCaptionStyle);

            var statsY = card.y + pad + crestSize + 12f;
            HubTheme.Divider(new Rect(card.x + pad, statsY, card.width - pad * 2f, 1f),
                new Color32(0x2A, 0x6C, 0x94, 0xFF));
            statsY += 10f;

            var squad = club == null ? Array.Empty<WorldPlayer>() : CareerTransferSystem.GetSquad(save, club.Id);
            var rating = SquadRating(squad);
            FittedLabel(new Rect(card.x + pad, statsY, card.width * 0.45f, 18f), "SQUAD RATING", cardTitleStyle);
            FittedLabel(new Rect(card.x + pad, statsY + 18f, card.width * 0.45f, 52f),
                rating.ToString(), ovrStyle);

            var record = save == null
                ? $"SQUAD {squad.Length}/{CareerTransferSystem.MaxSquadSize}"
                : $"W {save.wins}   D {save.draws}   L {save.losses}";
            FittedLabel(new Rect(card.x + pad + card.width * 0.45f, statsY, card.width * 0.55f - pad * 2f, 18f),
                "CAREER RECORD", cardTitleStyle);
            FittedLabel(new Rect(card.x + pad + card.width * 0.45f, statsY + 18f,
                card.width * 0.55f - pad * 2f, 26f), record, tileLabelStyle);
            var detail = save == null
                ? "Browse the world to begin."
                : $"Budget {CareerTransferSystem.FormatMoney(save.transferBudget)}";
            FittedLabel(new Rect(card.x + pad + card.width * 0.45f, statsY + 44f,
                card.width * 0.55f - pad * 2f, 22f), detail, cardCaptionStyle);
        }

        private void DrawNextFixtureCard(Rect card, CareerNextFixture next)
        {
            GUI.Box(card, GUIContent.none, cardStyle);
            var pad = 12f;
            var opponent = WorldDatabase.GetClub(next.OpponentClubId);
            var competition = next.Kind == CareerFixtureKind.Cup
                ? CareerCupSystem.CompetitionName(save)
                : CareerLeagueSystem.GetManagedLeague(save)?.Name ?? "League";
            FittedLabel(new Rect(card.x + pad, card.y + pad, card.width - pad * 2f, 20f),
                "NEXT MATCH", cardTitleStyle);

            var crestSize = Mathf.Clamp(card.height * 0.34f, 26f, 42f);
            var crestRect = new Rect(card.x + pad, card.y + pad + 24f, crestSize, crestSize);
            if (opponent != null)
            {
                HubTheme.Crest(crestRect, ToColor32(opponent.PrimaryColor), ToColor32(opponent.SecondaryColor),
                    opponent.ShortName, HubTheme.ResponsiveFontSize(70f, 8, 13));
            }

            var textX = crestRect.xMax + 10f;
            var textWidth = Mathf.Max(20f, card.xMax - pad - textX);
            FittedLabel(new Rect(textX, card.y + pad + 24f, textWidth, 24f),
                $"{(next.UserIsHome ? "vs" : "at")} {opponent?.Name ?? "TBC"}", tileLabelStyle);
            FittedLabel(new Rect(textX, card.y + pad + 48f, textWidth, 18f),
                $"{competition}  •  WEEK {Mathf.Clamp(save.matchweek, 1, WorldDatabase.MatchweeksPerSeason)}",
                cardCaptionStyle);

            var buttonHeight = Mathf.Clamp(card.height * 0.24f, 40f, 46f);
            var playLabel = next.Kind == CareerFixtureKind.Cup ? "PLAY CUP TIE" : "PLAY NEXT MATCH";
            if (FittedButton(new Rect(card.x + pad, card.yMax - buttonHeight - pad,
                card.width - pad * 2f, buttonHeight), playLabel, primaryButtonStyle))
                OpenMatchPreview();
        }
    }
}
