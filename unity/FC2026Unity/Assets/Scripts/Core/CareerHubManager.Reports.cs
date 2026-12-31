using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    public sealed partial class CareerHubManager
    {
        private const int ReportsPerPage = 3;
        private readonly MatchReviewView reportView = new();
        private bool showReports;
        private int reportIndex;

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
            reportView.SetMatch(WorldDatabase.GetClub(report.managedClubId),
                WorldDatabase.GetClub(report.opponentClubId), report.ReadGoals(), portraitCache);
        }

        private void DrawMatchReports()
        {
            var reports = save.matchReports;
            var safe = Screen.safeArea;
            safe.y = Screen.height - safe.yMax;
            var report = reports.Length == 0 ? null : reports[reportIndex];
            var layout = new MatchReviewLayout(safe, report?.goals.Length ?? 0);
            int font = reportView.PrepareStyles(layout);
            GUI.Box(layout.Panel, GUIContent.none, panelStyle);
            var head = layout.Header;
            reportView.Label(new Rect(head.x, head.y, head.width * .42f, head.height),
                report?.simulated == true ? "SIMULATED" : "MATCH REPORTS", font * 1.3f, HubTheme.TextColor, TextAnchor.MiddleLeft);

            if (report == null)
            {
                reportView.Label(new Rect(head.x, head.yMax, head.width, layout.Action(4).y - head.yMax),
                    "Play or simulate a club match to see its goals and stats here.",
                    font, HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter, true);
            }
            else
            {
                string competition = report.cupRound == 0 ? "LEAGUE" : "CUP " + CareerCupSystem.ShortRoundName(report.cupRound);
                string venue = report.userIsHome ? "HOME" : "AWAY";
                reportView.Label(new Rect(head.x + head.width * .42f, head.y, head.width * .58f, head.height),
                    $"S{report.season}   •   WEEK {report.matchweek}   •   {competition}   •   {venue}",
                    font, HubTheme.AccentTextColor, TextAnchor.MiddleRight);
                var penalties = report.userPenalties == report.opponentPenalties ? null
                    : $"PENS  {report.userPenalties} – {report.opponentPenalties}";
                reportView.DrawBody(layout, report.possession, report.userShots, report.opponentShots,
                    report.userOnTarget, report.opponentOnTarget, report.userTackles, report.opponentTackles, penalties);
                DrawReportPicker(layout, reports, font);
            }

            var back = showTournamentHub ? "BACK TO COMPETITIONS" : "BACK TO CAREER";
            if (GUI.Button(layout.Action(4), back, reportView.Secondary))
                showReports = false;
        }

        private void DrawReportPicker(MatchReviewLayout layout, CareerMatchReport[] reports, int font)
        {
            int page = reportIndex / ReportsPerPage;
            int start = page * ReportsPerPage;
            for (int i = 0; i < ReportsPerPage && start + i < reports.Length; i++)
            {
                int index = start + i;
                var row = layout.Action(i);
                bool selected = index == reportIndex;
                var report = reports[index];
                var opponent = WorldDatabase.GetClub(report.opponentClubId);
                int margin = report.userGoals - report.opponentGoals;
                if (margin == 0)
                    margin = report.userPenalties - report.opponentPenalties;
                string result = margin > 0 ? "W" : margin < 0 ? "L" : "D";
                var color = margin > 0 ? HubTheme.PositiveColor
                    : margin < 0 ? HubTheme.DangerTextColor : HubTheme.GoldTextColor;
                GUI.Box(row, GUIContent.none, selected ? selectedRowStyle : rowStyle);
                float badge = row.width * .15f;
                float score = row.width * .24f;
                float width = row.width - badge - score;
                reportView.Label(new Rect(row.x, row.y, badge, row.height), result, font * 1.12f, color);
                reportView.Label(new Rect(row.x + badge, row.y, width, row.height * .54f),
                    opponent.Name, font, HubTheme.TextColor, TextAnchor.MiddleLeft);
                string tag = report.cupRound == 0 ? "LGE" : "CUP " + CareerCupSystem.ShortRoundName(report.cupRound);
                if (report.simulated)
                    tag += "  SIM";
                reportView.Label(new Rect(row.x + badge, row.y + row.height * .52f, width, row.height * .44f),
                    $"S{report.season}   W{report.matchweek}   {tag}", Mathf.Max(10, font - 2),
                    selected ? HubTheme.AccentTextColor : HubTheme.SecondaryTextColor, TextAnchor.MiddleLeft);
                reportView.Label(new Rect(row.xMax - score, row.y, score, row.height),
                    $"{report.userGoals} – {report.opponentGoals}", font, HubTheme.TextColor);
                if (GUI.Button(row, GUIContent.none, hitboxStyle) && !selected)
                    SelectReport(index);
            }

            int pages = (reports.Length + ReportsPerPage - 1) / ReportsPerPage;
            var pager = layout.Action(3);
            if (pages == 1)
            {
                reportView.Label(pager, "YOUR TEAM ON THE LEFT", font - 1, HubTheme.SecondaryTextColor);
                return;
            }
            float w = pager.width * .37f;
            if (page > 0 && GUI.Button(new Rect(pager.x, pager.y, w, pager.height), "NEWER", reportView.Secondary))
                SelectReport(start - ReportsPerPage);
            reportView.Label(new Rect(pager.x + w, pager.y, pager.width - 2f * w, pager.height),
                $"{page + 1}/{pages}", font, HubTheme.TextColor);
            if (page + 1 < pages &&
                GUI.Button(new Rect(pager.xMax - w, pager.y, w, pager.height), "OLDER", reportView.Secondary))
                SelectReport(start + ReportsPerPage);
        }
    }
}
