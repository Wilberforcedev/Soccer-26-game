using System;

namespace FC2026.Core
{
    public static class CareerSchema
    {
        // A version change also needs a migration path in CareerSaveSystem. Older builds reject
        // saves with a higher version before attempting recovery.
        public const int Version = 14;
    }

    public enum CareerFixtureKind
    {
        League,
        Cup
    }

    /// <summary>
    /// The single fixture shown on the hub dashboard. A cup tie follows the
    /// league fixture of the same week, so it is surfaced only once the league
    /// result has been applied.
    /// </summary>
    public sealed class CareerNextFixture
    {
        public CareerFixtureKind Kind;
        public string OpponentClubId = string.Empty;
        public bool UserIsHome;
        // For league fixtures this is the matchweek. For cup ties it is the one-based knockout
        // round.
        public int Round;

        public bool IsValid => !string.IsNullOrEmpty(OpponentClubId);
    }

    [Serializable]
    public sealed class CareerClubStanding
    {
        public string clubId = string.Empty;
        public int played;
        public int wins;
        public int draws;
        public int losses;
        public int goalsFor;
        public int goalsAgainst;

        public int GoalDifference => goalsFor - goalsAgainst;
        public int Points => wins * 3 + draws;

        public void Reset()
        {
            played = wins = draws = losses = goalsFor = goalsAgainst = 0;
        }
    }

    /// <summary>
    /// One transfer or academy registration. Only the most recent move per player is kept, so
    /// squads can be rebuilt by applying these moves to the generated world.
    /// An empty club id means the player is a free agent.
    /// </summary>
    [Serializable]
    public sealed class CareerPlayerMove
    {
        public string playerId = string.Empty;
        public string clubId = string.Empty;
        public int season;
        public int fee;
    }

    [Serializable]
    public sealed class CareerContract
    {
        public string playerId = string.Empty;
        public int expirySeason;
    }

    /// <summary>
    /// Data-only career snapshot. Keep this independent from Unity so the world
    /// and league rules can be compiled and tested outside the editor.
    /// </summary>
    [Serializable]
    public sealed class CareerSaveData
    {
        public int schemaVersion = CareerSchema.Version;
        public int worldSeed = FC2026.World.WorldDatabase.DefaultWorldSeed;
        public string leagueId = string.Empty;
        public string managedClubId = string.Empty;
        public CareerClubStanding[] standings = Array.Empty<CareerClubStanding>();
        // In two-division careers the order of each table is the fixture slot order.
        public bool twoDivisions;
        public CareerClubStanding[] otherStandings = Array.Empty<CareerClubStanding>();
        // Only the most recent pair of final tables is kept.
        public CareerClubStanding[] lastDivision1 = Array.Empty<CareerClubStanding>();
        public CareerClubStanding[] lastDivision2 = Array.Empty<CareerClubStanding>();
        public int season = 1;
        public int matchweek = 1;
        // Older careers start ageing at the season in which they were upgraded.
        public int ageBaselineSeason = 1;
        // One guaranteed starter for the next league or cup fixture.
        public string nextStarterId = string.Empty;
        public string formationId = "4-3-3";
        public string tacticalStyle = "Balanced";
        public int transferBudget = 15000000;
        public int trainingGroundLevel;
        // One activation season per academy level, in purchase order.
        public int[] academyUpgradeSeasons = Array.Empty<int>();
        public int played;
        public int wins;
        public int draws;
        public int losses;

        // Played fixtures, newest first. The archive spans season changes.
        public CareerMatchReport[] matchReports = Array.Empty<CareerMatchReport>();

        // Optional international competition, independent of the club calendar.
        public NationalCampaign nations = new();

        // National cup. Round 1 is the round of 16; 0 means the user is out or
        // the run is finished. Opponent ids double as the "round played" marker.
        public int cupRound = 1;
        public bool cupPending;
        public string[] cupOpponentIds = new string[4];
        public int[] cupUserGoals = new int[4];
        public int[] cupOpponentGoals = new int[4];
        public int[] cupUserPenalties = new int[4];
        public int[] cupOpponentPenalties = new int[4];
        public string cupChampionId = string.Empty;

        // Transfers and contracts. Moves are stored newest-last and compacted
        // to one entry per player; contracts only cover the managed squad.
        public CareerPlayerMove[] playerMoves = Array.Empty<CareerPlayerMove>();
        public CareerContract[] contracts = Array.Empty<CareerContract>();
        public CareerPlayerDevelopment[] playerDevelopment = Array.Empty<CareerPlayerDevelopment>();

        public string[] honours = Array.Empty<string>();
        public string lastSeasonSummary = string.Empty;

        // Recap of the most recent AI transfer window, shown on the hub.
        public string lastTransferSummary = string.Empty;
    }
}
