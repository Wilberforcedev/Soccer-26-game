using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private readonly MatchReviewView reportView = new();
        private bool showReports;
        private int reportIndex;

        private static Color32 ResultColor(string result) => result switch
        {
            "W" => HubTheme.PositiveColor,
            "L" => HubTheme.DangerTextColor,
            _ => HubTheme.GoldTextColor
        };

        private void OpenMatchReports()
        {
            showReports = true;
            if (save.matchReports.Length > 0)
                SelectReport(0);
        }

        private void SelectReport(int index)
        {
            reportIndex = index;
            var report = save.matchReports[index];
            // The archive stores player snapshots with each goal. Rebuilding the scorers from current
            // squads would change old reports after transfers.
            reportView.SetMatch(WorldDatabase.GetClub(report.managedClubId),
                WorldDatabase.GetClub(report.opponentClubId), report.ReadGoals(), portraitCache);
        }

        private void DrawMatchReports(Rect panel)
        {
            var reports = save.matchReports;
            if (reports.Length == 0)
            {
                float top = DrawHeader(panel, "MATCH REPORTS", null, true, () => showReports = false);
                float inset = HubLayout.Inset(panel);
                var area = new Rect(panel.x + inset, top, panel.width - 2f * inset, panel.yMax - top);
                FittedLabel(area, "Play or simulate a club match\nto see its goals and stats here.", noticeStyle);
                return;
            }

            var report = reports[reportIndex];
            string competition = report.cupRound == 0 ? "LEAGUE" : "CUP " + CareerCupSystem.ShortRoundName(report.cupRound);
            string venue = report.userIsHome ? "HOME" : "AWAY";
            string tag = report.simulated ? "  •  SIM" : "";
            string caption = $"S{report.season}  •  WEEK {report.matchweek}  •  {competition}  •  {venue}{tag}";
            DrawHeader(panel, "MATCH REPORTS", caption, true, () => showReports = false);
            if (!showReports)
                return;

            var layout = MatchReviewLayout.ForReports(panel, report.goals.Length);
            int font = reportView.PrepareStyles(layout);
            string penalties = report.userPenalties == report.opponentPenalties ? null
                : $"PENS  {report.userPenalties} – {report.opponentPenalties}";
            reportView.DrawBody(layout, report.possession, report.userShots, report.opponentShots,
                report.userOnTarget, report.opponentOnTarget, report.userTackles, report.opponentTackles, penalties);
            DrawReportPicker(layout, reports, font);
        }

        private void DrawReportSummary(Rect row, CareerMatchReport report, bool selected, int font)
        {
            var opponent = WorldDatabase.GetClub(report.opponentClubId);
            string result = report.ResultLetter;
            string score = $"{report.userGoals} – {report.opponentGoals}";
            string tag = report.cupRound == 0 ? "LGE" : "CUP " + CareerCupSystem.ShortRoundName(report.cupRound);
            var captionColor = selected ? HubTheme.AccentTextColor : HubTheme.SecondaryTextColor;
            GUI.Box(row, GUIContent.none, selected ? selectedRowStyle : rowStyle);

            // A narrow picker can't fit a full cup round between the result and score.
            if (row.width < 220f)
            {
                float line = row.height / 3f;
                var text = new Rect(row.x + 4f, row.y, row.width - 8f, line);
                reportView.Label(text, $"{result}   {score}", font, ResultColor(result));
                text.y += line;
                reportView.Label(text, opponent.Name, font, HubTheme.TextColor);
                text.y += line;
                string caption = $"S{report.season} W{report.matchweek} {tag}";
                reportView.Label(text, report.simulated ? caption + " SIM" : caption, font, captionColor);
                return;
            }

            float badge = row.width * .15f;
            float scoreWidth = row.width * .24f;
            float width = row.width - badge - scoreWidth;
            reportView.Label(new Rect(row.x, row.y, badge, row.height), result, font * 1.12f, ResultColor(result));
            reportView.Label(new Rect(row.x + badge, row.y, width, row.height * .52f),
                opponent.Name, font, HubTheme.TextColor, TextAnchor.MiddleLeft);
            if (report.simulated)
                tag += "  SIM";
            reportView.Label(new Rect(row.x + badge, row.y + row.height * .52f, width, row.height * .44f),
                $"S{report.season}   W{report.matchweek}   {tag}", Mathf.Max(10, font - 2),
                captionColor, TextAnchor.MiddleLeft);
            reportView.Label(new Rect(row.xMax - scoreWidth, row.y, scoreWidth, row.height),
                score, font, HubTheme.TextColor);
        }

        private void DrawReportPicker(MatchReviewLayout layout, CareerMatchReport[] reports, int font)
        {
            // The last action row pages through matches. Derive the page from the selected report so
            // it stays visible when the screen rotates.
            int perPage = layout.ActionCount - 1;
            int page = reportIndex / perPage;
            int start = page * perPage;
            for (int i = 0; i < perPage && start + i < reports.Length; i++)
            {
                int index = start + i;
                var row = layout.Action(i);
                bool selected = index == reportIndex;
                DrawReportSummary(row, reports[index], selected, font);
                if (GUI.Button(row, GUIContent.none, hitboxStyle) && !selected)
                    SelectReport(index);
            }

            int pages = (reports.Length + perPage - 1) / perPage;
            var pager = layout.Action(perPage);
            if (pages == 1)
            {
                reportView.Label(pager, "YOUR TEAM ON THE LEFT", font - 1, HubTheme.SecondaryTextColor);
                return;
            }
            float w = pager.width * .37f;
            var newer = new Rect(pager.x, pager.y, w, pager.height);
            var older = new Rect(pager.xMax - w, pager.y, w, pager.height);
            if (page > 0 && FittedButton(newer, w < 60f ? "‹" : "NEWER", reportView.Secondary))
                SelectReport(start - perPage);
            reportView.Label(new Rect(pager.x + w, pager.y, pager.width - 2f * w, pager.height),
                $"{page + 1}/{pages}", font, HubTheme.TextColor);
            if (page + 1 < pages && FittedButton(older, w < 60f ? "›" : "OLDER", reportView.Secondary))
                SelectReport(start + perPage);
        }
    }
}
