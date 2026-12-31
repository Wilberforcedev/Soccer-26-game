using FC2026.World;
using UnityEngine;
using Cup = FC2026.Core.CareerNationsCup;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private enum NationalPage { Overview, Bracket, CallUps, ConfirmSimulation }
        private NationalPage nationalPage;
        private NationalTie[][] nationalDraw;
        private CareerNationalMatch nationalPreview, nationalKickoff;
        private int bracketRound;
        private string nationalNotice;
        private bool nationalError;
        private GUIStyle nationalButton, nationalPrimary;

        private string NationalStatus()
        {
            var cup = save.nations;
            if (Cup.Eliminated(cup))
                return "Eliminated   •   View the draw";
            if (cup.results.Length == Cup.Rounds)
                return "Champions   •   View the draw";
            int round = cup.results.Length + 1;
            return Cup.Ready(save) ? $"{Cup.Name(round)}   •   Select your XI or play"
                : $"{Cup.Name(round)} opens in week {Cup.Opens(round)}";
        }

        internal void OpenNationsCup()
        {
            nationalPool = nationalDraft = nationalOptions = null;
            nationalDraw = Cup.Draw(save);
            nationalPreview = CareerNationalMatch.Prepare(save);
            nationalPage = NationalPage.Overview;
            nationalNotice = null;
            nationalError = false;
            bracketRound = Mathf.Min(save.nations.results.Length, Cup.Rounds - 1);
        }

        private void CloseNationsCup()
        {
            nationalDraw = null;
            nationalPreview = nationalKickoff = null;
            nationalPool = nationalDraft = nationalOptions = null;
        }

        internal void KickOffNational()
        {
            if (nationalPreview == null || GetComponent<MatchManager3D>() != null)
                return;
            nationalKickoff = nationalPreview;
            enabled = false;
            gameObject.AddComponent<MatchManager3D>();
        }

        // Awake consumes the request on this hub's own game object. No global
        // flag can survive a restart, abandonment or new club launch.
        internal CareerNationalMatch TakeNationalKickoff()
        {
            var match = nationalKickoff;
            nationalKickoff = null;
            return match;
        }

        internal void ReturnToNationsCup(bool recorded)
        {
            if (save == null)
                return;
            showHomeScreen = false;
            showTournamentHub = true;
            OpenNationsCup();
            nationalNotice = recorded ? "International result saved. Your club fixture is unchanged."
                : "Match abandoned. You can play this tie again.";
        }

        private void DrawNationsCup()
        {
            var panel = HubTheme.CenteredPanel(940f, 550f, 10f);
            var view = new NationsLayout(panel);
            if (nationalButton == null || nationalButton.fontSize != view.Font)
            {
                nationalButton = HubTheme.SecondaryButton(view.Font);
                nationalPrimary = HubTheme.PrimaryButton(view.Font);
            }
            GUI.Box(panel, GUIContent.none, panelStyle);
            if (GUI.Button(view.Back, "BACK", nationalButton))
            {
                if (nationalPage == NationalPage.Overview)
                    CloseNationsCup();
                else
                {
                    nationalPage = NationalPage.Overview;
                    nationalNotice = null;
                    nationalError = false;
                }
                return;
            }

            var country = nationalDraw[0][0].Home;
            string title = nationalPage == NationalPage.CallUps ? "CALL-UPS" :
                nationalPage == NationalPage.Bracket ? "TOURNAMENT DRAW" : "NATIONS CUP";
            string name = title.Length + country.Name.Length > 28 ? country.Id : country.Name;
            HubLabel(view.Title, $"{title}   •   {name.ToUpperInvariant()}", view.Font * 1.19f, HubTheme.TextColor);
            HubLabel(view.Record, $"S{save.season}   W{save.matchweek}   •   TITLES {save.nations.titles}",
                view.Font, HubTheme.GoldTextColor, TextAnchor.MiddleRight);
            if (nationalPage == NationalPage.CallUps)
                DrawCallUps(view);
            else if (nationalPage == NationalPage.Bracket)
                DrawNationalBracket(view);
            else
                DrawNationalOverview(view);
        }

        private void NationalMessage(NationsLayout view, string hint)
        {
            HubLabel(view.Status, nationalNotice ?? hint, view.Font, nationalError ? HubTheme.WarningColor :
                nationalNotice != null ? HubTheme.PositiveColor : HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter);
        }

        private void DrawNationalOverview(NationsLayout view)
        {
            var cup = save.nations;
            bool finished = Cup.Eliminated(cup) || cup.results.Length == Cup.Rounds;
            int focus = finished ? cup.results.Length - 1 : cup.results.Length;
            var featured = nationalDraw[focus][0];
            var hero = view.Hero;
            GUI.Box(hero, GUIContent.none, heroCardStyle);
            if (nationalPreview != null)
            {
                DrawNation(Section(hero, .01f, .38f), nationalPreview.Home, view.Font, false);
                DrawNation(Section(hero, .61f, .38f), nationalPreview.Away, view.Font, true);
                var centre = Section(hero, .39f, .22f);
                HubLabel(centre, "VS", view.Font * 1.6f, HubTheme.AccentTextColor, TextAnchor.MiddleCenter);
            }
            else
            {
                string headline = finished ? (Cup.Eliminated(cup) ? "ELIMINATED" : "NATIONS CUP CHAMPIONS")
                    : $"{Cup.Name(focus + 1)}   •   OPENS WEEK {Cup.Opens(focus + 1)}";
                string detail = finished
                    ? $"{featured.Home.Name}   {featured.Result.Score}   {featured.Away.Name}"
                    : "Next opponent   •   " + featured.Away.Name;
                HubLabel(new Rect(hero.x, hero.y, hero.width, hero.height * .55f), headline,
                    view.Font * 1.3f, HubTheme.GoldTextColor, TextAnchor.MiddleCenter);
                HubLabel(new Rect(hero.x, hero.y + hero.height * .52f, hero.width, hero.height * .42f),
                    detail, view.Font, HubTheme.TextColor, TextAnchor.MiddleCenter);
            }

            for (int i = 0; i < Cup.Rounds; i++)
            {
                var row = view.Stage(i);
                var result = i < cup.results.Length ? cup.results[i] : null;
                var tie = nationalDraw[i][0];
                bool missed = finished && result == null;
                GUI.Box(row, GUIContent.none, rowStyle);
                HubLabel(Section(row, .018f, .09f), $"W{result?.week ?? Cup.Opens(i + 1)}", view.Font,
                    HubTheme.SecondaryTextColor);
                HubLabel(Section(row, .11f, .26f), Cup.Name(i + 1), view.Font,
                    i == focus ? HubTheme.AccentTextColor : HubTheme.TextColor);
                HubLabel(Section(row, .38f, .31f), missed ? "—" : tie.Away?.Name ?? "To be decided",
                    view.Font, HubTheme.TextColor);
                string status = result != null ? (result.Won ? "W   " : "L   ") + result.Score
                    : missed ? "OUT" : i == focus && nationalPreview != null ? "READY" : "UPCOMING";
                HubLabel(Section(row, .69f, .29f), status, view.Font, result == null ? HubTheme.SecondaryTextColor :
                    result.Won ? HubTheme.PositiveColor : HubTheme.WarningColor, TextAnchor.MiddleRight);
            }

            if (nationalPage == NationalPage.ConfirmSimulation)
            {
                NationalMessage(view, "Simulate this match and save the result?");
                if (GUI.Button(view.Action(0, 2), "CANCEL", nationalButton))
                {
                    nationalPage = NationalPage.Overview;
                    nationalNotice = null;
                    nationalError = false;
                }
                if (GUI.Button(view.Action(1, 2), "CONFIRM SIMULATION", nationalPrimary))
                {
                    var score = nationalPreview.Simulate();
                    if (nationalPreview.SaveResult(save, score.HomeGoals, score.AwayGoals, true, CareerSaveSystem.Save))
                    {
                        OpenNationsCup();
                        nationalNotice = "Simulation saved. Your club fixture is unchanged.";
                    }
                    else
                    {
                        nationalError = true;
                        nationalNotice = "Could not save. Check storage and retry or cancel.";
                    }
                }
                return;
            }

            var champion = nationalDraw[Cup.Rounds - 1][0].Winner;
            NationalMessage(view, champion != null ? "Champions   •   " + champion.Name :
                finished ? "Follow the remaining ties in the draw." :
                "Finish before the club season ends. International matches use no club fitness.");
            int actions = finished ? 1 : nationalPreview == null ? 2 : 4;
            if (GUI.Button(view.Action(0, actions), "VIEW DRAW", nationalButton))
                nationalPage = NationalPage.Bracket;
            if (finished)
                return;
            if (GUI.Button(view.Action(1, actions), "CALL-UPS", nationalButton))
                OpenCallUps();
            if (nationalPreview == null)
                return;
            if (GUI.Button(view.Action(2, 4), "SIMULATE", nationalButton))
            {
                nationalNotice = null;
                nationalError = false;
                nationalPage = NationalPage.ConfirmSimulation;
            }
            if (GUI.Button(view.Action(3, 4), "KICK OFF", nationalPrimary))
                KickOffNational();
        }

        private static Rect Section(Rect row, float start, float width) =>
            new(row.x + row.width * start, row.y, row.width * width, row.height);

        private void DrawNation(Rect area, WorldClub team, int font, bool right)
        {
            float size = Mathf.Min(area.height * .74f, area.width * .26f);
            var crest = new Rect(right ? area.xMax - size : area.x, area.center.y - size / 2f, size, size);
            HubTheme.Crest(crest, ToColor32(team.PrimaryColor), ToColor32(team.SecondaryColor),
                team.ShortName, font);
            var position = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            var line = new Rect(right ? area.x : crest.xMax + 6f, area.y + area.height * .07f,
                area.width - size - 6f, area.height * .48f);
            HubLabel(line, team.Name, font * 1.18f, HubTheme.TextColor, position);
            line.y += line.height;
            line.height = area.height * .34f;
            HubLabel(line, $"OVR  {team.Strength}   •   4-3-3", font, HubTheme.GoldTextColor, position);
        }

        private void DrawNationalBracket(NationsLayout view)
        {
            var ties = nationalDraw[bracketRound];
            for (int i = 0; i < ties.Length; i++)
            {
                var tie = ties[i];
                var row = view.Tie(i, ties.Length);
                bool ours = tie.Home?.Id == Cup.CountryId(save);
                GUI.Box(row, GUIContent.none, ours ? heroCardStyle : cardStyle);
                string previous = bracketRound == 1 ? "QF" : "SF";
                HubLabel(Section(row, .02f, .33f), tie.Home?.Name ?? $"Winner of {previous} {i * 2 + 1}",
                    view.Font, tie.Winner == tie.Home && tie.Home != null ? HubTheme.PositiveColor : HubTheme.TextColor);
                HubLabel(Section(row, .35f, .3f), tie.Result?.Score ?? "VS", view.Font,
                    HubTheme.GoldTextColor, TextAnchor.MiddleCenter);
                HubLabel(Section(row, .65f, .33f), tie.Away?.Name ?? $"Winner of {previous} {i * 2 + 2}",
                    view.Font, tie.Winner == tie.Away && tie.Away != null ? HubTheme.PositiveColor : HubTheme.TextColor,
                    TextAnchor.MiddleRight);
            }
            int round = bracketRound + 1;
            HubLabel(view.Status, $"{Cup.Name(round)}   •   WEEK {Cup.Opens(round)}",
                view.Font, HubTheme.AccentTextColor, TextAnchor.MiddleCenter);
            for (int i = 0; i < Cup.Rounds; i++)
                if (GUI.Button(view.Action(i, 3), Cup.Name(i + 1), i == bracketRound ? nationalPrimary : nationalButton))
                    bracketRound = i;
        }
    }
}
