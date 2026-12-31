using System;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private void DrawHomeScreen(Rect panel)
        {
            if (panel.height < 470f || panel.width < 600f)
            {
                DrawCompactHome(panel);
                return;
            }

            var x = panel.x + 20f;
            var width = panel.width - 40f;
            var club = save == null ? null : CareerLeagueSystem.GetManagedClub(save);
            var league = save == null ? null : CareerLeagueSystem.GetManagedLeague(save);
            var country = league == null ? null : WorldDatabase.GetCountry(league.CountryId);

            GUI.Label(new Rect(x, panel.y + 14f, width * 0.62f, 46f), "SOCCER 27", titleStyle);
            GUI.Label(new Rect(x, panel.y + 58f, width * 0.62f, 20f), "YOUR CLUB. YOUR STORY.", tileCaptionStyle);

            var chipFont = HubTheme.ResponsiveFontSize(62f, 10, 14);
            var moneyChipWidth = Mathf.Clamp(width * 0.17f, 120f, 150f);
            var seasonChipWidth = Mathf.Clamp(width * 0.25f, 152f, 208f);
            var chipHeight = 32f;
            var chipY = panel.y + 26f;
            if (save != null)
            {
                HubTheme.Chip(new Rect(x + width - moneyChipWidth - seasonChipWidth - 10f, chipY,
                    moneyChipWidth, chipHeight),
                    CareerTransferSystem.FormatMoney(save.transferBudget), HubTheme.GoldTextColor, chipFont);
                HubTheme.Chip(new Rect(x + width - seasonChipWidth, chipY, seasonChipWidth, chipHeight),
                    $"SEASON {save.season}  •  WEEK {save.matchweek}", HubTheme.AccentTextColor, chipFont);
            }
            else
            {
                HubTheme.Chip(new Rect(x + width - seasonChipWidth, chipY, seasonChipWidth, chipHeight),
                    "NEW CAREER", HubTheme.AccentTextColor, chipFont);
            }

            HubTheme.Divider(new Rect(x, panel.y + 92f, width, 1f), new Color32(0x1B, 0x4D, 0x70, 0xFF));

            var railWidth = Mathf.Clamp(width * 0.52f, 300f, 420f);
            var railX = x;
            var y = panel.y + 108f;
            var heroHeight = Mathf.Clamp(panel.height * 0.115f, 64f, 88f);
            if (DrawMenuTile(new Rect(railX, y, railWidth, heroHeight), "P", "PLAY MATCH", null, true, true))
                OpenMatchPreview();

            y += heroHeight + 10f;
            var careerHeight = Mathf.Clamp(panel.height * 0.095f, 52f, 72f);
            if (DrawMenuTile(new Rect(railX, y, railWidth, careerHeight), "C", "CAREER  •  BUILD YOUR CLUB", null, false))
            {
                showHomeScreen = false;
                if (save == null)
                    showClubBrowser = true;
            }

            y += careerHeight + 8f;
            var halfWidth = (railWidth - 8f) * 0.5f;
            var tileHeight = Mathf.Clamp(panel.height * 0.075f, 44f, 60f);
            if (DrawMenuTile(new Rect(railX, y, halfWidth, tileHeight), "S", "SQUAD", null, false))
                OpenCareerPage(() => showSquadManagement = true, "squad management");
            if (DrawMenuTile(new Rect(railX + halfWidth + 8f, y, halfWidth, tileHeight), "T", "TOURNAMENTS", null, false))
                OpenCareerPage(() => showTournamentHub = true, "tournaments");

            y += tileHeight + 8f;
            if (DrawMenuTile(new Rect(railX, y, halfWidth, tileHeight), "K", "KIT ROOM", null, false))
            {
                selectedKitSlot = 0;
                OpenCareerPage(() => showKitRoom = true, "the kit room");
            }
            if (DrawMenuTile(new Rect(railX + halfWidth + 8f, y, halfWidth, tileHeight), "M", "PLAYER MARKET", null, false))
                OpenCareerPage(OpenTransfers, "the player market");

            var settingsHeight = Mathf.Clamp(panel.height * 0.06f, 38f, 50f);
            var settingsY = panel.yMax - settingsHeight - 18f;
            DrawHomeActions(new Rect(railX, settingsY, railWidth, settingsHeight));

            var rightX = x + railWidth + 14f;
            var rightWidth = width - railWidth - 14f;
            var rightTop = panel.y + 108f;
            var rightBottom = panel.yMax - 18f;
            var next = save == null ? null : CareerLeagueSystem.GetNextFixture(save);
            var hasFixture = next != null && next.IsValid;
            var heroCardHeight = hasFixture
                ? (rightBottom - rightTop) * 0.60f
                : rightBottom - rightTop;
            DrawHomeClubCard(new Rect(rightX, rightTop, rightWidth, heroCardHeight), club, league, country);
            if (hasFixture)
            {
                DrawNextFixtureCard(new Rect(rightX, rightTop + heroCardHeight + 10f, rightWidth,
                    rightBottom - rightTop - heroCardHeight - 10f), next);
            }
        }

        private void DrawCompactHome(Rect panel)
        {
            var x = panel.x + 24f;
            var width = panel.width - 48f;
            var compact = panel.height < 440f;
            var brandY = panel.y + (compact ? 12f : 24f);
            var brandHeight = compact ? 40f : 54f;
            GUI.Label(new Rect(x, brandY, width, brandHeight), "SOCCER 27", titleStyle);
            GUI.Label(new Rect(x, brandY + brandHeight, width, 22f), "YOUR CLUB. YOUR STORY.", tileCaptionStyle);

            var gap = compact ? 7f : 9f;
            var y = panel.y + (compact ? 80f : 110f);
            var heroHeight = compact ? 42f : 58f;
            if (GUI.Button(new Rect(x, y, width, heroHeight), "PLAY MATCH", primaryButtonStyle))
                OpenMatchPreview();

            y += heroHeight + gap;
            if (GUI.Button(new Rect(x, y, width, heroHeight), "CAREER  •  BUILD YOUR CLUB", accentButtonStyle))
            {
                showHomeScreen = false;
                if (save == null)
                    showClubBrowser = true;
            }

            y += heroHeight + gap + 2f;
            var cardGap = 7f;
            var cardWidth = (width - cardGap) * 0.5f;
            var cardHeight = compact ? 36f : 46f;
            if (GUI.Button(new Rect(x, y, cardWidth, cardHeight), "SQUAD", buttonStyle))
                OpenCareerPage(() => showSquadManagement = true, "squad management");
            if (GUI.Button(new Rect(x + cardWidth + cardGap, y, cardWidth, cardHeight), "TOURNAMENTS", buttonStyle))
                OpenCareerPage(() => showTournamentHub = true, "tournaments");

            y += cardHeight + cardGap;
            if (GUI.Button(new Rect(x, y, cardWidth, cardHeight), "KIT ROOM", buttonStyle))
            {
                selectedKitSlot = 0;
                OpenCareerPage(() => showKitRoom = true, "the kit room");
            }
            if (GUI.Button(new Rect(x + cardWidth + cardGap, y, cardWidth, cardHeight), "PLAYER MARKET", buttonStyle))
                OpenCareerPage(OpenTransfers, "the player market");

            var settingsHeight = compact ? 32f : 40f;
            var settingsY = panel.yMax - settingsHeight - (compact ? 12f : 18f);
            DrawHomeActions(new Rect(x, settingsY, width, settingsHeight));
        }

        private const string DonationUrl = "https://t.me/willinh023";

        private void DrawHomeActions(Rect row)
        {
            var width = (row.width - 8f) * 0.5f;
            var settings = new Rect(row.x, row.y, width, row.height);
            var donate = new Rect(settings.xMax + 8f, row.y, width, row.height);
            if (GUI.Button(donate, new GUIContent("DONATE", "Contact @willinh023 on Telegram"), accentButtonStyle))
                Application.OpenURL(DonationUrl);

            if (GUI.Button(settings, "SETTINGS", buttonStyle))
            {
                showHomeScreen = false;
                showSettingsScreen = true;
            }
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
            GUI.Label(new Rect(textX, card.y + pad, textWidth, 34f), name, cardValueStyle);
            var subtitle = club == null
                ? $"Choose a club in any of {WorldDatabase.GetCountries().Count} countries"
                : $"{league?.Name ?? string.Empty}  •  {country?.Name ?? club.CountryId}";
            GUI.Label(new Rect(textX, card.y + pad + 32f, textWidth, 22f), subtitle, cardCaptionStyle);

            var statsY = card.y + pad + crestSize + 12f;
            HubTheme.Divider(new Rect(card.x + pad, statsY, card.width - pad * 2f, 1f),
                new Color32(0x2A, 0x6C, 0x94, 0xFF));
            statsY += 10f;

            var squad = club == null ? Array.Empty<WorldPlayer>() : CareerTransferSystem.GetSquad(save, club.Id);
            var rating = SquadRating(squad);
            GUI.Label(new Rect(card.x + pad, statsY, card.width * 0.45f, 20f), "SQUAD RATING", cardTitleStyle);
            GUI.Label(new Rect(card.x + pad, statsY + 18f, card.width * 0.45f, 52f),
                rating.ToString(), ovrStyle);

            var record = save == null
                ? $"SQUAD {squad.Length}/{CareerTransferSystem.MaxSquadSize}"
                : $"W {save.wins}   D {save.draws}   L {save.losses}";
            GUI.Label(new Rect(card.x + pad + card.width * 0.45f, statsY, card.width * 0.55f - pad, 20f),
                "CAREER RECORD", cardTitleStyle);
            GUI.Label(new Rect(card.x + pad + card.width * 0.45f, statsY + 18f,
                card.width * 0.55f - pad, 26f), record, tileLabelStyle);
            var detail = save == null
                ? "Browse the world to begin."
                : $"Budget {CareerTransferSystem.FormatMoney(save.transferBudget)}";
            GUI.Label(new Rect(card.x + pad + card.width * 0.45f, statsY + 44f,
                card.width * 0.55f - pad, 22f), detail, cardCaptionStyle);
        }

        private void DrawNextFixtureCard(Rect card, CareerNextFixture next)
        {
            GUI.Box(card, GUIContent.none, cardStyle);
            var pad = 12f;
            var opponent = WorldDatabase.GetClub(next.OpponentClubId);
            var competition = next.Kind == CareerFixtureKind.Cup
                ? CareerCupSystem.CompetitionName(save)
                : CareerLeagueSystem.GetManagedLeague(save)?.Name ?? "League";
            GUI.Label(new Rect(card.x + pad, card.y + pad, card.width - pad * 2f, 20f),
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
            GUI.Label(new Rect(textX, card.y + pad + 24f, textWidth, 24f),
                $"{(next.UserIsHome ? "vs" : "at")} {opponent?.Name ?? "TBC"}", tileLabelStyle);
            GUI.Label(new Rect(textX, card.y + pad + 48f, textWidth, 18f),
                $"{competition}  •  WEEK {Mathf.Clamp(save.matchweek, 1, WorldDatabase.MatchweeksPerSeason)}",
                cardCaptionStyle);

            var buttonHeight = Mathf.Clamp(card.height * 0.24f, 30f, 42f);
            var playLabel = next.Kind == CareerFixtureKind.Cup ? "PLAY CUP TIE" : "PLAY NEXT MATCH";
            if (GUI.Button(new Rect(card.x + pad, card.yMax - buttonHeight - pad,
                card.width - pad * 2f, buttonHeight), playLabel, primaryButtonStyle))
                OpenMatchPreview();
        }

        private void DrawSettingsScreen(Rect panel)
        {
            var x = panel.x + 18f;
            var width = panel.width - 36f;
            var y = DrawHeader(panel, "SETTINGS", null, true, () =>
            {
                showSettingsScreen = false;
                showHomeScreen = true;
            });

            var rowHeight = Mathf.Clamp(panel.height * 0.12f, 40f, 70f);
            var gap = 8f;
            var settings = new[]
            {
                "MATCH CONTROLS",
                "Mobile: left stick to move, right buttons to pass, shoot, tackle and sprint.",
                "Desktop: WASD or arrows to move; Shift to sprint; Space to shoot; E to pass; X to tackle.",
                "MATCH DISPLAY",
                "The match automatically uses landscape orientation on supported mobile devices."
            };
            for (var i = 0; i < settings.Length; i++)
            {
                var emphasis = i == 0 || i == 3;
                var height = emphasis ? rowHeight * 0.72f : Mathf.Max(38f, rowHeight - 10f);
                var rect = new Rect(x, y, width, height);
                GUI.Box(rect, GUIContent.none, emphasis ? heroCardStyle : cardStyle);
                GUI.Label(new Rect(rect.x + 14f, rect.y, rect.width - 28f, rect.height), settings[i],
                    emphasis ? tileLabelStyle : bodyStyle);
                y += height + gap;
            }

            var footerY = panel.yMax - 54f;
            if (GUI.Button(new Rect(x, footerY, width, 44f), "BACK TO SOCCER 27", primaryButtonStyle))
            {
                showSettingsScreen = false;
                showHomeScreen = true;
            }
        }
    }
}
