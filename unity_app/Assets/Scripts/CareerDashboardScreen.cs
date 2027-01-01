using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FC2026.RuntimeUI;

namespace FC2026
{
    public sealed class CareerDashboardScreen : MonoBehaviour
    {
        [SerializeField] private FC2026UITheme theme;
        [SerializeField] private FootballWorldDatabase database;
        [SerializeField] private SeasonCalendarManager calendar;
        [SerializeField] private CareerManager career;
        [SerializeField] private PlayerProgressionManager progression;
        [SerializeField] private TransferMarketManager transferMarket;
        [SerializeField] private TransferWindowManager transferWindow;
        [SerializeField] private string managedClubId;
        [SerializeField] private Canvas canvas;

        private TMP_Text standingsText;
        private TMP_Text detailsText;
        private TMP_Text statusText;
        private TMP_Text seasonTitle;

        private void Start()
        {
            database ??= FindFirstObjectByType<FootballWorldCatalogLoader>()?.Database;
            calendar ??= FindFirstObjectByType<SeasonCalendarManager>();
            career ??= FindFirstObjectByType<CareerManager>();
            progression ??= FindFirstObjectByType<PlayerProgressionManager>();
            transferMarket ??= FindFirstObjectByType<TransferMarketManager>();
            transferWindow ??= FindFirstObjectByType<TransferWindowManager>();
            if (transferWindow == null)
                transferWindow = gameObject.AddComponent<TransferWindowManager>();
            transferWindow.Configure(calendar);
            if (transferMarket == null)
                transferMarket = gameObject.AddComponent<TransferMarketManager>();
            transferMarket.Configure(database, career, managedClubId, transferWindow);
            if (calendar != null)
                calendar.CalendarChanged += Refresh;
            if (career != null)
                career.CareerChanged += Refresh;
            if (transferWindow != null)
                transferWindow.WindowStateChanged += Refresh;
            BuildScreen();
            Refresh();
        }

        private void OnDestroy()
        {
            if (calendar != null)
                calendar.CalendarChanged -= Refresh;
            if (career != null)
                career.CareerChanged -= Refresh;
            if (transferWindow != null)
                transferWindow.WindowStateChanged -= Refresh;
        }

        public void BuildScreen()
        {
            theme = LoadTheme(theme);
            if (canvas == null)
                canvas = CreateCanvas("Career Dashboard Canvas");
            foreach (Transform child in canvas.transform)
                Destroy(child.gameObject);
            var shell = Panel(canvas.transform, "CareerDashboard", theme.overlay, Vector2.zero, Vector2.one);
            seasonTitle = Label(shell.transform, "CAREER DASHBOARD", 38, theme.heading, TextAlignmentOptions.TopLeft);
            Anchor(seasonTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(theme.pagePadding, -32), new Vector2(800, 60));
            var subtitle = Label(shell.transform, "SEASON 01  /  MANAGER HUB", 13, theme.muted, TextAlignmentOptions.TopLeft);
            Anchor(subtitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(theme.pagePadding, -90), new Vector2(500, 24));

            var tablePanel = Panel(shell.transform, "LeagueTable", theme.panelSoft, new Vector2(0, 0), new Vector2(.62f, 1));
            Anchor(tablePanel.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(.62f, 1), new Vector2(theme.pagePadding, 104), new Vector2(-12, -132));
            var tableHeading = Label(tablePanel.transform, "LEAGUE TABLE", 15, theme.focus, TextAlignmentOptions.TopLeft);
            Anchor(tableHeading.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -44), new Vector2(-22, 0));
            standingsText = Label(tablePanel.transform, "Loading standings...", 16, theme.body, TextAlignmentOptions.TopLeft);
            Anchor(standingsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(22, 22), new Vector2(-22, -56));

            var side = Panel(shell.transform, "CareerSidePanel", theme.panel, new Vector2(.64f, 0), new Vector2(1, 1));
            Anchor(side.GetComponent<RectTransform>(), new Vector2(.64f, 0), new Vector2(1, 1), new Vector2(8, 104), new Vector2(-theme.pagePadding, -132));
            detailsText = Label(side.transform, "CLUB OBJECTIVES", 16, theme.body, TextAlignmentOptions.TopLeft);
            Anchor(detailsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(24, 24), new Vector2(-24, -24));
            var train = CreateButton(theme, side.transform, "OPEN PLAYER PROGRESSION", theme.focus, () => statusText.text = "PLAYER PROGRESSION READY  /  SELECT A PLAYER TRAINING PLAN");
            Anchor(train.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 24), new Vector2(-24, 70));
            var market = CreateButton(theme, side.transform, "SCOUT TRANSFER MARKET", theme.focus, ShowTransferShortlist);
            Anchor(market.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 104), new Vector2(-24, 156));

            var footer = Panel(shell.transform, "DashboardFooter", theme.panel, new Vector2(0, 0), new Vector2(1, 0));
            Anchor(footer.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(theme.pagePadding, 22), new Vector2(-theme.pagePadding, 84));
            statusText = Label(footer.transform, "LIVE CAREER DATA", 13, theme.muted, TextAlignmentOptions.Left);
            Anchor(statusText.rectTransform, new Vector2(0, 0), new Vector2(.72f, 1), new Vector2(18, 0), new Vector2(0, 0));
            var refresh = CreateButton(theme, footer.transform, "REFRESH DASHBOARD", theme.focus, Refresh);
            Anchor(refresh.GetComponent<RectTransform>(), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-190, 0), new Vector2(-10, 42));
        }

        public void Refresh()
        {
            if (standingsText == null)
                return;
            // The same warning covers a missing catalog. If the calendar is assigned,
            // check that the world loader supplied a database when this screen started.
            if (calendar == null || database == null)
            {
                standingsText.text = "NO SEASON CALENDAR ASSIGNED";
                return;
            }
            var table = calendar.Standings;
            if (string.IsNullOrEmpty(managedClubId) && table.Count > 0)
                managedClubId = table[0].clubId;
            transferMarket?.Configure(database, career, managedClubId, transferWindow);
            seasonTitle.text = $"CAREER DASHBOARD  /  SEASON {calendar.Season:00}";
            standingsText.text = "POS   CLUB                          P   GD   PTS\n" + string.Join("\n", table.Select((entry, index) => $"{index + 1,2}    {database.FindClub(entry.clubId)?.displayName ?? entry.clubId,-28} {entry.played,2}  {entry.GoalDifference,3}  {entry.points,3}"));
            var managed = table.FirstOrDefault(item => item.clubId == managedClubId);
            var fixture = calendar.NextFixture;
            var home = fixture == null ? "No fixture" : database.FindClub(fixture.homeClubId)?.shortName ?? fixture.homeClubId;
            var away = fixture == null ? "complete" : database.FindClub(fixture.awayClubId)?.shortName ?? fixture.awayClubId;
            var budget = career?.TransferBudget ?? database.FindClub(managedClubId)?.startingBudget ?? 0;
            var rank = managed == null ? table.Count : table.ToList().FindIndex(item => item.clubId == managedClubId) + 1;
            detailsText.text =
                $"CLUB OBJECTIVES\n\n" +
                $"{transferWindow?.StatusLabel ?? "TRANSFER WINDOW UNCONFIGURED"}  /  MATCHWEEK {transferWindow?.CurrentMatchweek ?? 1}\n\n" +
                $"{database.FindClub(managedClubId)?.displayName ?? "SELECT CLUB"}\n\n" +
                $"FINISH TOP 2        {Progress(rank, 2)}\nWIN 3 MATCHES       {Progress(managed?.wins ?? 0, 3)}\nPOSITIVE GOAL DIFF  {Progress(managed?.GoalDifference ?? 0, 1)}\n\n" +
                $"NEXT FIXTURE\n{home}  vs  {away}\nMATCHWEEK  {fixture?.matchweek ?? 0}\n\n" +
                $"TRANSFER BUDGET\n€{budget / 1000000f:0.0}M\n\n" +
                $"SQUAD CONTRACTS\nWEEKLY PAYROLL  €{(career?.WeeklyPayroll ?? 0):N0}\nEXPIRED DEALS   {career?.ExpiredContracts ?? 0}\nACTIVE DEALS    {career?.Contracts.Count ?? 0}\n\n" +
                $"PLAYER DEVELOPMENT\n{(progression == null ? "Assign PlayerProgressionManager" : $"{progression.Records.Count} progression records active")}";
            statusText.text = $"LIVE  /  MATCHWEEK {fixture?.matchweek ?? calendar.Fixtures.Count}  /  {table.Count} CLUBS  /  {transferWindow?.StatusLabel ?? "WINDOW UNCONFIGURED"}";
        }

        private void ShowTransferShortlist()
        {
            if (transferMarket == null)
            {
                statusText.text = "TRANSFER MARKET UNAVAILABLE";
                return;
            }
            var available = transferMarket.Scout();
            var targets = available.Take(5).ToList();
            statusText.text = transferMarket.IsTransferWindowOpen
                ? $"SCOUTING  /  {available.Count} AVAILABLE PLAYERS"
                : "TRANSFER WINDOW CLOSED  /  NEGOTIATIONS UNAVAILABLE";
            var shortlist = targets.Count == 0 ? "No available players in the scouting database." :
                string.Join("\n", targets.Select(player => $"{player.displayName}  {player.position}  OVR {player.overall}  €{transferMarket.SuggestedAskingPrice(player):N0}"));
            detailsText.text += "\n\nSCOUTING SHORTLIST\n" + shortlist;
        }

        private static string Progress(int value, int target) => target == 1 ? (value > 0 ? "COMPLETE" : "IN PROGRESS") : $"{Mathf.Clamp(value, 0, target)}/{target}";
    }
}
