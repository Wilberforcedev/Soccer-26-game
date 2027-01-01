using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FC2026
{
    [Serializable]
    public sealed class SeasonFixture
    {
        public string fixtureId;
        public string competitionId;
        public string leagueId;
        public int season;
        public int matchweek;
        public string homeClubId;
        public string awayClubId;
        public bool isPlayed;
        public int homeGoals;
        public int awayGoals;
    }

    [Serializable]
    public sealed class ClubSeasonStanding
    {
        public string clubId;
        public int played;
        public int wins;
        public int draws;
        public int losses;
        public int goalsFor;
        public int goalsAgainst;
        public int points;
        public int GoalDifference => goalsFor - goalsAgainst;
    }

    public sealed class SeasonCalendarManager : MonoBehaviour
    {
        [SerializeField] private FootballWorldDatabase database;
        [SerializeField] private int season = 1;
        [SerializeField] private string leagueId = "continental-premier";
        [SerializeField] private List<SeasonFixture> fixtures = new();
        [SerializeField] private List<ClubSeasonStanding> standings = new();

        public int Season => season;
        public string LeagueId => leagueId;
        public IReadOnlyList<SeasonFixture> Fixtures => fixtures;
        public IReadOnlyList<ClubSeasonStanding> Standings => standings.OrderByDescending(item => item.points).ThenByDescending(item => item.GoalDifference).ThenByDescending(item => item.goalsFor).ToList();
        public event Action CalendarChanged;

        public void Configure(FootballWorldDatabase worldDatabase) => database = worldDatabase;

        public bool GenerateSeason(string targetLeagueId, int targetSeason = 1)
        {
            if (database == null)
                database = FindFirstObjectByType<FootballWorldCatalogLoader>()?.Database;
            var clubs = database?.ClubsForLeague(targetLeagueId);
            if (clubs == null || clubs.Count < 2)
                return false;
            leagueId = targetLeagueId;
            season = targetSeason;
            fixtures = GenerateDoubleRoundRobin(clubs, targetLeagueId, targetSeason);
            standings = clubs.Select(club => new ClubSeasonStanding { clubId = club.id }).ToList();
            CalendarChanged?.Invoke();
            return true;
        }

        public IReadOnlyList<SeasonFixture> FixturesForMatchweek(int matchweek) => fixtures.Where(item => item.matchweek == matchweek).ToList();
        // This is the next unplayed game in the league. Several fixtures can share
        // one matchweek, and the managed club may be absent from this pairing.
        public SeasonFixture NextFixture => fixtures.FirstOrDefault(item => !item.isPlayed);
        public ClubSeasonStanding StandingForClub(string clubId) => standings.FirstOrDefault(item => item.clubId == clubId);

        public bool RecordResult(string fixtureId, int homeGoals, int awayGoals)
        {
            var fixture = fixtures.FirstOrDefault(item => item.fixtureId == fixtureId);
            if (fixture == null || fixture.isPlayed || homeGoals < 0 || awayGoals < 0)
                return false;
            // Check both rows before marking the fixture played. A missing standing
            // must leave the result retryable after the table is repaired.
            var home = StandingForClub(fixture.homeClubId);
            var away = StandingForClub(fixture.awayClubId);
            if (home == null || away == null)
                return false;

            fixture.isPlayed = true;
            fixture.homeGoals = homeGoals;
            fixture.awayGoals = awayGoals;
            ApplyScore(home, homeGoals, awayGoals);
            ApplyScore(away, awayGoals, homeGoals);
            CalendarChanged?.Invoke();
            return true;
        }

        private static void ApplyScore(ClubSeasonStanding club, int scored, int conceded)
        {
            club.played++;
            club.goalsFor += scored;
            club.goalsAgainst += conceded;
            if (scored > conceded)
            {
                club.wins++;
                club.points += 3;
            }
            else if (scored == conceded)
            {
                club.draws++;
                club.points++;
            }
            else
                club.losses++;
        }

        public void ClearCalendar()
        {
            fixtures.Clear();
            standings.Clear();
            CalendarChanged?.Invoke();
        }

        private static List<SeasonFixture> GenerateDoubleRoundRobin(IReadOnlyList<WorldClubDefinition> sourceClubs, string targetLeagueId, int targetSeason)
        {
            var rotation = sourceClubs.ToList();
            // A null opponent gives one club a bye in odd-sized leagues.
            if (rotation.Count % 2 != 0)
                rotation.Add(null);
            int rounds = rotation.Count - 1;
            var schedule = new List<SeasonFixture>();
            for (int week = 1; week <= rounds; week++)
            {
                for (int pair = 0; pair < rotation.Count / 2; pair++)
                {
                    var first = rotation[pair];
                    var second = rotation[rotation.Count - 1 - pair];
                    if (first == null || second == null)
                        continue;
                    bool firstAtHome = (week + pair) % 2 == 1;
                    var home = firstAtHome ? first : second;
                    var away = firstAtHome ? second : first;

                    // Keep the original week and pairing in both IDs. Only the leg suffix changes.
                    string key = $"s{targetSeason}-{targetLeagueId}-w{week}-{pair + 1}";
                    AddFixture(key + "-1", week, home, away);
                    AddFixture(key + "-2", week + rounds, away, home);
                }

                // The first club stays put. Move the last club into the second slot.
                var last = rotation[^1];
                rotation.RemoveAt(rotation.Count - 1);
                rotation.Insert(1, last);
            }

            return schedule.OrderBy(item => item.matchweek).ThenBy(item => item.fixtureId).ToList();

            void AddFixture(string id, int week, WorldClubDefinition home, WorldClubDefinition away)
            {
                schedule.Add(new SeasonFixture
                {
                    fixtureId = id,
                    competitionId = $"{targetLeagueId}-league",
                    leagueId = targetLeagueId,
                    season = targetSeason,
                    matchweek = week,
                    homeClubId = home.id,
                    awayClubId = away.id
                });
            }
        }
    }
}
