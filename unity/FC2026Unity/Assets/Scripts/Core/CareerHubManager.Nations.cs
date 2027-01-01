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
            // The bracket is available between rounds. A null preview means the current tie cannot be
            // played yet, or the campaign has ended.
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
            // Store the request before AddComponent. MatchManager3D can read it from Awake as soon as
            // the component is attached.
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
            nationalNotice = recorded ? "Result saved. Club fixture unchanged."
                : "Match abandoned. You can play again.";
        }

        private void BackFromNations()
        {
            if (nationalPage == NationalPage.Overview)
            {
                CloseNationsCup();
                return;
            }

            nationalPage = NationalPage.Overview;
            nationalPool = nationalDraft = nationalOptions = null;
            nationalNotice = null;
            nationalError = false;
        }

        private void DrawNationsCup(Rect panel)
        {
            var page = nationalPage;
            string title = page switch
            {
                NationalPage.CallUps => "CALL-UPS",
                NationalPage.Bracket => "TOURNAMENT DRAW",
                NationalPage.ConfirmSimulation => "SIMULATE MATCH?",
                _ => "NATIONS CUP"
            };
            var country = nationalDraw[0][0].Home;
            var cup = save.nations;
            string caption = panel.width < 400f
                ? $"{country.Id.ToUpperInvariant()}  •  S{save.season} W{save.matchweek}  •  TITLES {cup.titles}"
                : $"{country.Name}  •  SEASON {save.season}  •  WEEK {save.matchweek}  •  TITLES {cup.titles}";
            float top = DrawHeader(panel, title, caption, true, BackFromNations);
            if (nationalDraw == null || page != nationalPage)
                return;

            if (page == NationalPage.CallUps)
                DrawCallUps(new NationsLayout(panel, top, 3));
            else if (page == NationalPage.Bracket)
                DrawNationalBracket(new NationsLayout(panel, top, Cup.Rounds));
            else
            {
                bool finished = Cup.Eliminated(cup) || cup.results.Length == Cup.Rounds;
                bool canPlay = nationalPreview != null && page == NationalPage.Overview;
                int actions = finished ? 1 : canPlay ? 4 : 2;
                DrawNationalOverview(new NationsLayout(panel, top, actions), finished);
            }
        }

        private void NationalMessage(NationsLayout view, string hint)
        {
            FittedLabel(view.Status, nationalNotice ?? hint, nationalError ? highlightStyle : noticeStyle);
        }

        private void DrawNationalOverview(NationsLayout view, bool finished)
        {
            var cup = save.nations;
            int focus = finished ? cup.results.Length - 1 : cup.results.Length;
            var featured = nationalDraw[focus][0];
            var hero = view.Hero;
            GUI.Box(hero, GUIContent.none, heroCardStyle);
            if (nationalPreview != null)
            {
                DrawNation(Section(hero, .02f, .41f), nationalPreview.Home, false);
                DrawNation(Section(hero, .57f, .41f), nationalPreview.Away, true);
                FittedLabel(Section(hero, .43f, .14f), "VS", matchVsStyle);
            }
            else
            {
                string headline = finished ? (Cup.Eliminated(cup) ? "ELIMINATED" : "NATIONS CUP CHAMPIONS")
                    : $"{Cup.Name(focus + 1)}  •  OPENS WEEK {Cup.Opens(focus + 1)}";
                string detail = finished
                    ? $"{featured.Home.Name}   {featured.Result.Score}   {featured.Away.Name}"
                    : "Next opponent   •   " + (featured.Away?.Name ?? "To be decided");
                FittedLabel(HubLayout.Cell(hero, 0, 1, 2, 0f), headline, matchVsStyle);
                FittedLabel(HubLayout.Cell(hero, 1, 1, 2, 0f), detail, matchTeamStyle);
            }

            for (int i = 0; i < Cup.Rounds; i++)
            {
                var row = view.Stage(i);
                var result = i < cup.results.Length ? cup.results[i] : null;
                var tie = nationalDraw[i][0];
                bool missed = finished && result == null;
                string opponent = missed ? "—" : tie.Away?.Name ?? "To be decided";
                string status = result != null ? (result.Won ? "W  " : "L  ") + result.Score
                    : missed ? "OUT" : i == focus && nationalPreview != null ? "READY" : "UPCOMING";

                GUI.Box(row, GUIContent.none, i == focus ? heroCardStyle : cardStyle);
                string stage = $"W{result?.week ?? Cup.Opens(i + 1)}  •  {Cup.Name(i + 1)}";
                if (view.Stacked)
                    FittedLabel(Section(row, .02f, .56f), stage + "\n" + opponent, tileLabelStyle);
                else
                {
                    FittedLabel(Section(row, .02f, .34f), stage, tileLabelStyle);
                    FittedLabel(Section(row, .37f, .31f), opponent, smallStyle);
                }
                FittedLabel(Section(row, view.Stacked ? .59f : .69f, view.Stacked ? .39f : .29f), status, statValueStyle);
            }

            if (nationalPage == NationalPage.ConfirmSimulation)
            {
                DrawNationalConfirmation(view);
                return;
            }

            var champion = nationalDraw[Cup.Rounds - 1][0].Winner;
            NationalMessage(view, champion != null ? "Champions   •   " + champion.Name :
                finished ? "Follow the remaining ties in the draw." :
                view.Stacked ? "Finish before the club season ends." :
                "Finish this season. Club fitness is unaffected.");
            if (FittedButton(view.Action(0), "VIEW DRAW", buttonStyle))
                nationalPage = NationalPage.Bracket;
            if (finished)
                return;
            if (FittedButton(view.Action(1), "CALL-UPS", buttonStyle))
                OpenCallUps();
            if (nationalPreview == null)
                return;
            if (FittedButton(view.Action(2), "SIMULATE", buttonStyle))
            {
                nationalNotice = null;
                nationalError = false;
                nationalPage = NationalPage.ConfirmSimulation;
            }
            if (FittedButton(view.Action(3), "KICK OFF", primaryButtonStyle))
                KickOffNational();
        }

        private void DrawNationalConfirmation(NationsLayout view)
        {
            NationalMessage(view, "Simulate this match and save the result?");
            if (FittedButton(view.Cancel, "CANCEL", buttonStyle))
            {
                BackFromNations();
                return;
            }
            if (!FittedButton(view.Confirm, nationalError ? "RETRY" : "CONFIRM", primaryButtonStyle))
                return;

            // A failed save keeps the prepared tie for retry. Rebuild the overview only after the
            // national result is persisted.
            var score = nationalPreview.Simulate();
            if (nationalPreview.SaveResult(save, score.HomeGoals, score.AwayGoals, true, CareerSaveSystem.Save))
            {
                OpenNationsCup();
                nationalNotice = "Simulation saved. Club fixture unchanged.";
            }
            else
            {
                nationalError = true;
                nationalNotice = "Save failed. Retry or cancel.";
            }
        }

        private static Rect Section(Rect row, float start, float width) =>
            new(row.x + row.width * start, row.y, row.width * width, row.height);

        private void DrawNation(Rect area, WorldClub team, bool right)
        {
            float size = Mathf.Min(area.height * .74f, area.width * .26f);
            var crest = new Rect(right ? area.xMax - size : area.x, area.center.y - size / 2f, size, size);
            int font = Mathf.Clamp(Mathf.FloorToInt(size * .3f), 7, 16);
            HubTheme.Crest(crest, ToColor32(team.PrimaryColor), ToColor32(team.SecondaryColor),
                team.ShortName, font);
            var text = new Rect(right ? area.x : crest.xMax + 4f, area.y, area.width - size - 4f, area.height);
            FittedLabel(HubLayout.Cell(text, 0, 1, 2, 0f), team.Name, matchTeamStyle);
            string rating = $"OVR {team.Strength}";
            if (text.width >= 90f)
                rating += "  •  4-3-3";
            FittedLabel(HubLayout.Cell(text, 1, 1, 2, 0f), rating, noticeStyle);
        }

        private void DrawNationalBracket(NationsLayout view)
        {
            var ties = nationalDraw[bracketRound];
            string previous = bracketRound == 1 ? "QF" : "SF";
            for (int i = 0; i < ties.Length; i++)
            {
                var tie = ties[i];
                var row = view.Tie(i, ties.Length);
                bool ours = tie.Home?.Id == Cup.CountryId(save);
                GUI.Box(row, GUIContent.none, ours ? heroCardStyle : cardStyle);
                FittedLabel(Section(row, .02f, .32f), tie.Home?.Name ?? $"Winner of {previous} {i * 2 + 1}",
                    tie.Winner != null && tie.Winner == tie.Home ? matchVsStyle : matchTeamStyle);
                FittedLabel(Section(row, .35f, .3f), tie.Result?.Score ?? "VS", noticeStyle);
                FittedLabel(Section(row, .66f, .32f), tie.Away?.Name ?? $"Winner of {previous} {i * 2 + 2}",
                    tie.Winner != null && tie.Winner == tie.Away ? matchVsStyle : matchTeamStyle);
            }
            int round = bracketRound + 1;
            FittedLabel(view.Status, $"{Cup.Name(round)}  •  WEEK {Cup.Opens(round)}", noticeStyle);
            for (int i = 0; i < Cup.Rounds; i++)
            {
                var tab = view.Action(i);
                string label = tab.width >= 124f ? Cup.Name(i + 1) : i == 0 ? "QUARTERS" : i == 1 ? "SEMIS" : "FINAL";
                if (PageTab(tab, label, i == bracketRound))
                    bracketRound = i;
            }
        }
    }
}
