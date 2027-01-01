using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FC2026
{
    public enum CareerMatchEventType { Kickoff, Shot, Goal, YellowCard, HalfTime, FullTime }

    [Serializable]
    public sealed class CareerMatchEvent
    {
        public int minute;
        public CareerMatchEventType type;
        public bool homeTeam;
        public string playerName;
        public string message;
    }

    public sealed class CareerMatchSimulationEngine : MonoBehaviour
    {
        private const int HalfTime = 45;
        private const int FullTime = HalfTime * 2;

        [SerializeField] private FootballWorldDatabase database;
        [SerializeField] private SeasonCalendarManager calendar;
        [SerializeField] private float gameMinutesPerSecond = 1f;
        [SerializeField] private int maxEvents = 80;

        private readonly List<CareerMatchEvent> events = new();
        private System.Random random;
        private float minuteAccumulator;
        private SeasonFixture fixture;
        private bool isRunning;
        private int homeScore;
        private int awayScore;

        public SeasonFixture Fixture => fixture;
        public IReadOnlyList<CareerMatchEvent> Events => events;
        public WorldClubDefinition HomeClub => database?.FindClub(fixture?.homeClubId);
        public WorldClubDefinition AwayClub => database?.FindClub(fixture?.awayClubId);
        public int CurrentMinute { get; private set; }
        public int HomeScore => homeScore;
        public int AwayScore => awayScore;
        public bool IsRunning => isRunning;
        public bool IsComplete { get; private set; }
        public float SimulationSpeed { get; private set; } = 1f;
        public event Action<CareerMatchEvent> EventAdded;
        public event Action StateChanged;
        public event Action<SeasonFixture> MatchCompleted;

        private void Awake()
        {
            database ??= FindFirstObjectByType<FootballWorldCatalogLoader>()?.Database;
            calendar ??= FindFirstObjectByType<SeasonCalendarManager>();
        }

        public void Configure(FootballWorldDatabase worldDatabase, SeasonCalendarManager seasonCalendar)
        {
            database = worldDatabase;
            calendar = seasonCalendar;
        }

        private void Update()
        {
            if (!isRunning || IsComplete)
                return;
            minuteAccumulator += Time.deltaTime * gameMinutesPerSecond * SimulationSpeed;
            // A long frame can cover several minutes at high speed. Simulate each one
            // so the fixture consumes the same random draws as SkipToFullTime.
            while (minuteAccumulator >= 1f && CurrentMinute < FullTime)
            {
                minuteAccumulator -= 1f;
                SimulateMinute(++CurrentMinute);
            }
            if (CurrentMinute >= FullTime)
                FinishMatch();
        }

        public bool StartNextMatch()
        {
            if (calendar == null || database == null)
                return false;
            return StartFixture(calendar.NextFixture);
        }

        public bool StartFixture(SeasonFixture target)
        {
            if (target == null || database?.FindClub(target.homeClubId) == null || database.FindClub(target.awayClubId) == null)
                return false;
            fixture = target;
            random = new System.Random(FootballWorldDatabase.StableHash(target.fixtureId, 23));
            events.Clear();
            CurrentMinute = 0;
            homeScore = 0;
            awayScore = 0;
            minuteAccumulator = 0f;
            SimulationSpeed = 1f;
            IsComplete = false;
            isRunning = true;
            AddEvent(0, CareerMatchEventType.Kickoff, $"Kick-off at {HomeClub.stadiumName}.");
            StateChanged?.Invoke();
            return true;
        }

        public void TogglePause()
        {
            if (fixture == null || IsComplete)
                return;
            isRunning = !isRunning;
            StateChanged?.Invoke();
        }

        public void SetSimulationSpeed(float speed)
        {
            SimulationSpeed = Mathf.Clamp(speed, .25f, 8f);
            StateChanged?.Invoke();
        }

        public void SkipToFullTime()
        {
            if (fixture == null || IsComplete)
                return;
            while (CurrentMinute < FullTime)
                SimulateMinute(++CurrentMinute);
            FinishMatch();
        }

        private void SimulateMinute(int minute)
        {
            var homeRating = TeamRating(fixture.homeClubId);
            var awayRating = TeamRating(fixture.awayClubId);
            var totalRating = Mathf.Max(1f, homeRating + awayRating);
            float homeShare = homeRating / totalRating;
            float homeChance = .012f + homeShare * .018f;
            float awayChance = .012f + (awayRating / totalRating) * .018f;

            // Each branch consumes its own random draw. Their order determines the fixture replay.
            if (random.NextDouble() < homeChance)
                ScoreGoal(true, minute);
            else if (random.NextDouble() < awayChance)
                ScoreGoal(false, minute);
            else if (random.NextDouble() < .12)
                AddEvent(minute, CareerMatchEventType.Shot, $"{minute}' A shot is saved by the goalkeeper.",
                    random.NextDouble() < homeShare);
            else if (random.NextDouble() < .035)
                AddEvent(minute, CareerMatchEventType.YellowCard, $"{minute}' The referee shows a yellow card.",
                    random.NextDouble() < .5);

            if (minute == HalfTime)
                AddEvent(minute, CareerMatchEventType.HalfTime, "Half-time. The managers make their tactical adjustments.");
        }

        private void ScoreGoal(bool homeTeam, int minute)
        {
            if (homeTeam)
                homeScore++;
            else
                awayScore++;
            var scorer = Scorer(homeTeam);
            var club = homeTeam ? HomeClub : AwayClub;
            AddEvent(minute, CareerMatchEventType.Goal,
                $"{minute}' GOAL! {scorer} finds the net for {club.displayName}.", homeTeam, scorer);
        }

        private void FinishMatch()
        {
            isRunning = false;
            IsComplete = true;
            CurrentMinute = FullTime;
            AddEvent(FullTime, CareerMatchEventType.FullTime,
                $"Full-time. {HomeClub.displayName} {homeScore}–{awayScore} {AwayClub.displayName}.");
            // The calendar records the result first. MatchCompleted listeners can
            // already see the next fixture when they process this one.
            calendar?.RecordResult(fixture.fixtureId, homeScore, awayScore);
            MatchCompleted?.Invoke(fixture);
            StateChanged?.Invoke();
        }

        private void AddEvent(int minute, CareerMatchEventType type, string message, bool homeTeam = false, string scorer = null)
        {
            var matchEvent = new CareerMatchEvent
            {
                minute = minute,
                type = type,
                message = message,
                homeTeam = homeTeam,
                playerName = scorer
            };
            if (events.Count >= maxEvents)
                events.RemoveAt(0);
            events.Add(matchEvent);
            EventAdded?.Invoke(matchEvent);
        }

        private int TeamRating(string clubId)
        {
            var players = database.PlayersForClub(clubId);
            return players.Count == 0 ? 75 : Mathf.RoundToInt((float)players.Average(item => item.overall));
        }

        private string Scorer(bool homeTeam)
        {
            var clubId = homeTeam ? fixture.homeClubId : fixture.awayClubId;
            var players = database.PlayersForClub(clubId).Where(item => item.position is "ST" or "LW" or "RW" or "CAM").ToList();
            return players.Count == 0 ? (homeTeam ? HomeClub.shortName : AwayClub.shortName) : players[random.Next(players.Count)].displayName;
        }
    }
}
