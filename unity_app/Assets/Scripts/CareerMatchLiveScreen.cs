using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FC2026.RuntimeUI;

namespace FC2026
{
    public sealed class CareerMatchLiveScreen : MonoBehaviour
    {
        [SerializeField] private FC2026UITheme theme;
        [SerializeField] private CareerMatchSimulationEngine engine;
        [SerializeField] private Canvas canvas;

        private TMP_Text title;
        private TMP_Text score;
        private TMP_Text clock;
        private TMP_Text status;
        private TMP_Text commentary;
        private TMP_Text form;
        private Button pauseButton;
        private Button startButton;
        private GameObject resultPanel;
        private TMP_Text resultText;

        private void Start()
        {
            engine ??= FindFirstObjectByType<CareerMatchSimulationEngine>();
            if (engine != null)
            {
                engine.EventAdded += AddCommentary;
                engine.StateChanged += Refresh;
                engine.MatchCompleted += HandleComplete;
            }
            BuildScreen();
            Refresh();
        }

        private void OnDestroy()
        {
            if (engine == null)
                return;
            engine.EventAdded -= AddCommentary;
            engine.StateChanged -= Refresh;
            engine.MatchCompleted -= HandleComplete;
        }

        private void Update() => RefreshScoreboard();

        public void BuildScreen()
        {
            theme = LoadTheme(theme);
            if (canvas == null)
                canvas = CreateCanvas("Career Match Canvas");
            foreach (Transform child in canvas.transform)
                Destroy(child.gameObject);
            var shell = Panel(canvas.transform, "CareerLiveMatch", theme.overlay, Vector2.zero, Vector2.one);
            title = Label(shell.transform, "CAREER MODE  /  LIVE MATCH", 27, theme.heading, TextAlignmentOptions.TopLeft);
            Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(theme.pagePadding, -32), new Vector2(600, 48));
            status = Label(shell.transform, "READY FOR NEXT FIXTURE", 12, theme.focus, TextAlignmentOptions.TopLeft);
            Anchor(status.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(theme.pagePadding, -78), new Vector2(500, 28));

            var scoreboard = Panel(shell.transform, "Scoreboard", theme.panel, new Vector2(0, 1), new Vector2(1, 1));
            Anchor(scoreboard.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(theme.pagePadding, -192), new Vector2(-theme.pagePadding, -108));
            score = Label(scoreboard.transform, "HOME  0  –  0  AWAY", 34, theme.heading, TextAlignmentOptions.Center);
            Anchor(score.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            clock = Label(scoreboard.transform, "00:00", 15, theme.focus, TextAlignmentOptions.TopRight);
            Anchor(clock.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -28), new Vector2(-20, 0));

            BuildCommentary(shell);
            BuildReportPanel(shell);
            BuildControls(shell);
        }

        private void BuildCommentary(GameObject shell)
        {
            var commentaryPanel = Panel(shell.transform, "CommentaryPanel", theme.panelSoft, new Vector2(0, 0), new Vector2(.68f, 1));
            Anchor(commentaryPanel.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(.68f, 1), new Vector2(theme.pagePadding, 92), new Vector2(-12, -214));
            var heading = Label(commentaryPanel.transform, "MATCH COMMENTARY", 14, theme.focus, TextAlignmentOptions.TopLeft);
            Anchor(heading.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -42), new Vector2(-22, 0));
            commentary = Label(commentaryPanel.transform, "No match events yet.", 15, theme.body, TextAlignmentOptions.TopLeft);
            Anchor(commentary.rectTransform, Vector2.zero, Vector2.one, new Vector2(22, 22), new Vector2(-22, -56));

            var details = Panel(shell.transform, "MatchDetails", theme.panel, new Vector2(.7f, 0), new Vector2(1, 1));
            Anchor(details.GetComponent<RectTransform>(), new Vector2(.7f, 0), new Vector2(1, 1), new Vector2(8, 92), new Vector2(-theme.pagePadding, -214));
            form = Label(details.transform, "MATCH DETAILS\n\nStart the next fixture to see the teams, stadium, rating balance, and live event feed.", 15, theme.body, TextAlignmentOptions.TopLeft);
            Anchor(form.rectTransform, Vector2.zero, Vector2.one, new Vector2(22, 22), new Vector2(-22, -22));
        }

        private void BuildReportPanel(GameObject shell)
        {
            resultPanel = Panel(shell.transform, "FullTimeResultPanel", theme.panel, new Vector2(.18f, .24f), new Vector2(.82f, .76f));
            resultPanel.SetActive(false);
            var resultAccent = Panel(resultPanel.transform, "ResultAccent", theme.focus, new Vector2(0, 0), new Vector2(0, 1));
            resultAccent.GetComponent<RectTransform>().sizeDelta = new Vector2(5, 0);
            var resultHeading = Label(resultPanel.transform, "FULL-TIME REPORT", 22, theme.focus, TextAlignmentOptions.TopLeft);
            Anchor(resultHeading.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -28), new Vector2(-26, -64));
            resultText = Label(resultPanel.transform, "MATCH RESULT", 17, theme.body, TextAlignmentOptions.TopLeft);
            Anchor(resultText.rectTransform, Vector2.zero, Vector2.one, new Vector2(26, 66), new Vector2(-26, -92));
            var closeReport = CreateButton(theme, resultPanel.transform, "CONTINUE", theme.focus, () => resultPanel.SetActive(false));
            Anchor(closeReport.GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-166, 18), new Vector2(-18, 60));
        }

        private void BuildControls(GameObject shell)
        {
            var controls = Panel(shell.transform, "Controls", theme.panel, new Vector2(0, 0), new Vector2(1, 0));
            Anchor(controls.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(theme.pagePadding, 20), new Vector2(-theme.pagePadding, 78));
            startButton = CreateButton(theme, controls.transform, "START NEXT FIXTURE", theme.focus, StartNextFixture);
            Anchor(startButton.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, 0), new Vector2(210, 42));
            pauseButton = CreateButton(theme, controls.transform, "PAUSE", theme.warning, TogglePause);
            Anchor(pauseButton.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(224, 0), new Vector2(120, 42));
            var speed = CreateButton(theme, controls.transform, "4X SPEED", theme.success, () => engine?.SetSimulationSpeed(4f));
            Anchor(speed.GetComponent<RectTransform>(), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(358, 0), new Vector2(120, 42));
            var skip = CreateButton(theme, controls.transform, "SKIP TO FULL TIME", theme.panelSoft, () => engine?.SkipToFullTime());
            Anchor(skip.GetComponent<RectTransform>(), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-190, 0), new Vector2(-10, 42));
        }

        private void StartNextFixture()
        {
            if (resultPanel != null)
                resultPanel.SetActive(false);
            if (engine != null && engine.StartNextMatch())
            {
                // StartNextMatch publishes kickoff before it returns. This reset clears
                // that line from the screen while the engine still retains the event.
                commentary.text = string.Empty;
                Refresh();
            }
        }
        private void TogglePause() => engine?.TogglePause();
        private void AddCommentary(CareerMatchEvent matchEvent)
        {
            if (commentary != null)
                commentary.text = $"{matchEvent.message}\n" + commentary.text;
            Refresh();
        }
        private void HandleComplete(SeasonFixture completed)
        {
            status.text = "FULL-TIME  /  RESULT RECORDED IN CAREER MODE";
            BuildFullTimeReport();
            Refresh();
        }

        private void BuildFullTimeReport()
        {
            if (engine == null || resultText == null)
                return;
            var home = engine.HomeClub;
            var away = engine.AwayClub;
            // The report reads the engine's capped history. In a busy game early goals
            // can fall out of this list while still counting toward the score.
            var events = engine.Events;
            var goals = events.Where(item => item.type == CareerMatchEventType.Goal).ToList();
            var shots = events.Count(item => item.type == CareerMatchEventType.Shot);
            var cards = events.Count(item => item.type == CareerMatchEventType.YellowCard);
            var scorers = goals.Count == 0 ? "No goals scored" :
                string.Join("\n", goals.Select(item => $"{item.minute}'  {item.playerName}  ({(item.homeTeam ? home?.shortName : away?.shortName)})"));
            var verdict = engine.HomeScore == engine.AwayScore ? "DRAW" :
                engine.HomeScore > engine.AwayScore ? $"{home?.shortName} WIN" : $"{away?.shortName} WIN";
            resultText.text = $"{home?.displayName}  {engine.HomeScore}  -  {engine.AwayScore}  {away?.displayName}\n" +
                $"{verdict}\n\nMATCH FACTS\nGOALS  {goals.Count}\nSHOTS RECORDED  {shots}\nYELLOW CARDS  {cards}\n\nGOALSCORERS\n{scorers}";
            resultPanel.SetActive(true);
        }

        private void Refresh()
        {
            if (engine == null || engine.Fixture == null)
            {
                status.text = "READY FOR NEXT FIXTURE";
                return;
            }
            var home = engine.HomeClub;
            var away = engine.AwayClub;
            status.text = engine.IsComplete ? "FULL-TIME  /  RESULT RECORDED" : engine.IsRunning ? "LIVE  /  CAREER MATCH" : "PAUSED  /  CAREER MATCH";
            score.text = $"{home?.shortName ?? "HOME"}  {engine.HomeScore}  –  {engine.AwayScore}  {away?.shortName ?? "AWAY"}";
            form.text = $"MATCH DETAILS\n\n{home?.displayName}\nvs\n{away?.displayName}\n\nSTADIUM  {home?.stadiumName}\nMATCHWEEK  {engine.Fixture.matchweek}\n\nSIMULATION  {(engine.SimulationSpeed):0.##}X";
            startButton.interactable = engine.IsComplete || engine.Fixture == null;
            pauseButton.interactable = !engine.IsComplete && engine.Fixture != null;
            RefreshScoreboard();
        }

        private void RefreshScoreboard() { if (engine != null && clock != null) clock.text = $"{engine.CurrentMinute:00}:00"; }
    }
}
