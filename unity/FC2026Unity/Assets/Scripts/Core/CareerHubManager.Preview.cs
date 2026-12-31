using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private bool showMatchPreview;
        private CareerClubSimulation clubSimulation;
        private bool simulationError;

        private void OpenMatchPreview()
        {
            if (save == null)
            {
                StartQuickMatch();
                return;
            }
            showHomeScreen = false;
            showMatchPreview = true;
        }

        private void DrawMatchPreview(Rect panel)
        {
            var x = panel.x + 24f;
            var width = panel.width - 48f;
            var next = CareerLeagueSystem.GetNextFixture(save);
            var userClub = CareerLeagueSystem.GetManagedClub(save);
            var opponent = WorldDatabase.GetClub(next.OpponentClubId);
            var compact = panel.height < 440f || width < 520f;
            var headerY = DrawHeader(panel, clubSimulation == null ? "MATCH PREVIEW" : "SIMULATE MATCH?",
                null, true, CloseMatchPreview);
            if (!showMatchPreview)
                return;

            var footerY = panel.yMax - (compact ? 56f : 66f);
            var heroHeight = footerY - headerY - (compact ? 46f : 64f);
            var hero = new Rect(x, headerY, width, heroHeight);
            GUI.Box(hero, GUIContent.none, heroCardStyle);

            var shortCard = hero.height < 162f;
            var venueHeight = hero.height < 76f ? 20f : shortCard ? 30f : 44f;
            if (hero.height < 110f)
            {
                GUI.Label(new Rect(hero.x + 6f, hero.y, hero.width - 12f, hero.height - venueHeight),
                    $"{userClub?.Name}   vs   {opponent?.Name}", matchTeamStyle);
            }
            else
            {
                var sideWidth = hero.width * (width < 400f ? 0.40f : 0.36f);
                var nameHeight = shortCard ? 22f : Mathf.Clamp(hero.height * 0.2f, 36f, 56f);
                var crestSize = Mathf.Min(sideWidth - 8f, Mathf.Clamp(hero.height * 0.32f, 32f, 120f));
                crestSize = Mathf.Min(crestSize, hero.height - venueHeight - nameHeight - 30f);
                var blockHeight = crestSize + 4f + nameHeight + 18f;
                var blockTop = hero.y + (hero.height - venueHeight - blockHeight) * 0.5f;
                string tactics = width < 400f ? save.formationId : $"{save.formationId}  •  {save.tacticalStyle}";
                string strength = opponent == null ? string.Empty :
                    width < 400f ? $"STR {opponent.Strength}" : $"STRENGTH {opponent.Strength}";
                DrawPreviewTeam(hero.x, blockTop, sideWidth, crestSize, nameHeight, userClub, tactics);
                DrawPreviewTeam(hero.xMax - sideWidth, blockTop, sideWidth, crestSize, nameHeight, opponent, strength);
                var vsRect = new Rect(hero.x + sideWidth, blockTop, hero.width - sideWidth * 2f, crestSize);
                GUI.Label(vsRect, "VS", matchVsStyle);
            }

            var competition = next.Kind == CareerFixtureKind.Cup
                ? CareerCupSystem.CompetitionName(save)
                : CareerLeagueSystem.GetManagedLeague(save)?.Name;
            var stadiumClub = next.UserIsHome ? userClub : opponent;
            var stadiumName = stadiumClub == null ? string.Empty : stadiumClub.StadiumName;
            var venue = next.UserIsHome ? "HOME" : "AWAY";
            var round = next.Kind == CareerFixtureKind.Cup ? CareerCupSystem.ShortRoundName(next.Round)
                : $"WEEK {save.matchweek}";
            var venueY = hero.yMax - venueHeight;
            HubTheme.Divider(new Rect(hero.x + 16f, venueY, hero.width - 32f, 1f),
                new Color32(0x2A, 0x6C, 0x94, 0xFF));
            GUI.Label(new Rect(hero.x + 8f, venueY, hero.width - 16f, venueHeight),
                width < 520f ? $"{competition}  •  {round}  •  {venue}"
                    : $"{competition}  •  {round}  •  {venue}  •  {stadiumName}", noticeStyle);

            var chipY = hero.yMax + 8f;
            DrawPreviewActions(x, footerY, width, compact ? 44f : 50f);
            if (!showMatchPreview)
                return;
            if (clubSimulation != null || simulationError)
            {
                string prompt = clubSimulation == null ? "Check the fixture and both squads before simulating."
                    : simulationError ? "Save failed. Retry or reload the saved fixture."
                    : clubSimulation.ClosesNationsCup ? "Save and end the season? The Nations Cup will close."
                    : clubSimulation.EndsSeason ? "Save this result and start the next season?"
                    : "Save this result and advance your career?";
                GUI.Label(new Rect(x, hero.yMax, width, footerY - hero.yMax), prompt, noticeStyle);
                return;
            }

            var kitSlot = CareerKitSystem.GetActiveMatchSlot(save.managedClubId);
            var chipFont = HubTheme.ResponsiveFontSize(64f, 10, 14);
            var chipGap = 8f;
            var chipHeight = Mathf.Clamp(footerY - chipY - 8f, 24f, 34f);
            var chipWidth = (width - chipGap) * 0.5f;
            var starters = CareerLineup.Select(CareerTransferSystem.GetSquad(save, save.managedClubId),
                save.formationId, save.nextStarterId);
            int minimum = 100;
            foreach (var starter in starters)
                if (starter != null)
                    minimum = Mathf.Min(minimum, CareerFitnessSystem.StaminaPercent(save, starter.Id));
            HubTheme.Chip(new Rect(x, chipY, chipWidth, chipHeight),
                width < 420f ? $"FIT {minimum}%" : $"STARTING XI  •  LOWEST FIT {minimum}%", minimum < 85 ? HubTheme.WarningColor : HubTheme.AccentTextColor, chipFont);
            HubTheme.Chip(new Rect(x + chipWidth + chipGap, chipY, chipWidth, chipHeight),
                width < 420f ? $"KIT  {CareerKitSystem.SlotNames[kitSlot]}"
                    : $"KIT  {CareerKitSystem.SlotNames[kitSlot]} / {CareerKitSystem.PresetNames[CareerKitSystem.GetPreset(save.managedClubId, kitSlot)]}",
                HubTheme.GoldTextColor, chipFont);
        }

        private void DrawPreviewTeam(float x, float top, float width, float crestSize, float nameHeight,
            WorldClub club, string detail)
        {
            var crest = new Rect(x + (width - crestSize) * 0.5f, top, crestSize, crestSize);
            if (club != null)
                HubTheme.Crest(crest, ToColor32(club.PrimaryColor), ToColor32(club.SecondaryColor),
                    club.ShortName, HubTheme.ResponsiveFontSize(56f, 10, 18));
            var name = new Rect(x + 6f, crest.yMax + 4f, width - 12f, nameHeight);
            GUI.Label(name, club?.Name ?? "TBC", matchTeamStyle);
            GUI.Label(new Rect(name.x, name.yMax, name.width, 18f), detail, cardCaptionStyle);
        }

        private void DrawPreviewActions(float x, float y, float width, float height)
        {
            const float gap = 8f;
            bool narrow = width < 390f;
            float size = narrow ? (width - gap) / 2f : (width - 2f * gap) / 3f;
            var right = new Rect(x + width - size, y, size, height);
            if (clubSimulation != null)
            {
                // Confirm occupies the kick-off slot, away from the initial tap.
                if (GUI.Button(new Rect(x, y, width - size - gap, height),
                    simulationError ? "RELOAD" : "CANCEL", buttonStyle))
                {
                    if (simulationError)
                    {
                        ApplyLoadedCareer(CareerSaveSystem.Load(), true);
                        showHomeScreen = save == null;
                        return;
                    }
                    clubSimulation = null;
                    simulationError = false;
                    return;
                }
                if (GUI.Button(right, simulationError ? "RETRY" : "CONFIRM", primaryButtonStyle))
                    ConfirmClubSimulation();
                return;
            }

            if (!narrow && GUI.Button(new Rect(x, y, size, height), "BACK", buttonStyle))
            {
                CloseMatchPreview();
                return;
            }
            if (GUI.Button(new Rect(right.x - size - gap, y, size, height), "SIMULATE", accentButtonStyle))
            {
                BeginClubSimulation();
                return;
            }
            if (GUI.Button(right, "KICK OFF", primaryButtonStyle))
            {
                CloseMatchPreview();
                StartQuickMatch();
            }
        }

        private void CloseMatchPreview()
        {
            showMatchPreview = false;
            clubSimulation = null;
            simulationError = false;
        }

        private void BeginClubSimulation()
        {
            clubSimulation = CareerClubSimulation.Prepare(save);
            simulationError = clubSimulation == null;
        }

        private void ConfirmClubSimulation()
        {
            if (clubSimulation == null)
                return;
            if (!CareerSaveSystem.TrySimulate(clubSimulation, out var updated))
            {
                simulationError = true;
                return;
            }
            ApplyLoadedCareer(updated, true);
            showHomeScreen = false;
            OpenMatchReports();
        }
    }
}
