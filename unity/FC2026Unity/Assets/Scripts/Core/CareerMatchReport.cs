using System;
using System.Collections.Generic;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    /// <summary>
    /// A completed fixture in match-screen order. Even when the managed club
    /// plays away, its goals, possession and shootout kicks are on the left.
    /// </summary>
    [Serializable]
    public sealed class CareerMatchReport
    {
        public const int MaxReports = WorldDatabase.MatchweeksPerSeason + CareerCupSystem.Rounds;

        public int season, matchweek, cupRound;
        public string managedClubId, opponentClubId;
        public bool userIsHome;
        // Missing on older saves, whose club results were all played in 3D.
        public bool simulated;
        public int userGoals, opponentGoals, userPenalties, opponentPenalties;
        public int possession, userShots, opponentShots, userOnTarget, opponentOnTarget;
        public int userTackles, opponentTackles;
        public SavedGoal[] goals = Array.Empty<SavedGoal>();

        internal string ResultLetter
        {
            get
            {
                // A shootout decides the result without changing the score shown in Match Reports.
                int margin = userGoals - opponentGoals;
                if (margin == 0)
                    margin = userPenalties - opponentPenalties;
                return margin > 0 ? "W" : margin < 0 ? "L" : "D";
            }
        }

        // Unity serializes fields. Snapshot the player's match-day appearance
        // and shirt so transfers and future squad selections cannot change it.
        [Serializable]
        public struct SavedPlayer
        {
            public int teamId, number, faceVariant, skinTone;
            public string name;

            internal SavedPlayer(GoalPlayer player)
            {
                teamId = player.TeamId;
                number = player.Number;
                faceVariant = player.FaceVariant;
                skinTone = player.SkinTone;
                name = player.Name ?? string.Empty;
            }

            internal GoalPlayer Read() => teamId == 0 ? default :
                new GoalPlayer(teamId, number, name, faceVariant, skinTone);

            internal bool Valid => teamId == 0 || ((teamId == 1 || teamId == -1) &&
                number >= 1 && number <= 99 && !string.IsNullOrWhiteSpace(name));
        }

        [Serializable]
        public struct SavedGoal
        {
            public int teamId, minute;
            public string detail;
            public SavedPlayer scorer, assist;
        }

        public static CareerMatchReport Capture(CareerSaveData save, CareerNextFixture fixture,
            IReadOnlyList<MatchGoal> goals, int possession, int userShots, int opponentShots,
            int userOnTarget, int opponentOnTarget, int userTackles, int opponentTackles)
        {
            if (save == null || fixture == null || !fixture.IsValid || goals == null)
                return null;

            var report = new CareerMatchReport
            {
                season = save.season,
                matchweek = save.matchweek,
                cupRound = fixture.Kind == CareerFixtureKind.Cup ? fixture.Round : 0,
                managedClubId = save.managedClubId,
                opponentClubId = fixture.OpponentClubId,
                userIsHome = fixture.UserIsHome,
                possession = possession,
                userShots = userShots,
                opponentShots = opponentShots,
                userOnTarget = userOnTarget,
                opponentOnTarget = opponentOnTarget,
                userTackles = userTackles,
                opponentTackles = opponentTackles,
                goals = new SavedGoal[goals.Count]
            };
            for (int i = 0; i < goals.Count; i++)
            {
                var goal = goals[i];
                if (goal == null || (goal.TeamId != 1 && goal.TeamId != -1))
                    return null;
                if (goal.TeamId == 1)
                    report.userGoals++;
                else
                    report.opponentGoals++;
                if (goal.HomeScore != report.userGoals || goal.AwayScore != report.opponentGoals)
                    return null;
                report.goals[i] = new SavedGoal
                {
                    teamId = goal.TeamId,
                    minute = goal.Minute,
                    detail = goal.Detail,
                    scorer = new SavedPlayer(goal.Scorer),
                    assist = new SavedPlayer(goal.Assist)
                };
            }

            // A cup final can roll the season immediately. Capture the decision
            // while the original draw and season seed are still available.
            var penalties = report.Shootout(save);
            report.userPenalties = penalties.UserScore;
            report.opponentPenalties = penalties.OpponentScore;
            return report;
        }

        private CareerShootout Shootout(CareerSaveData save) => cupRound > 0 && userGoals == opponentGoals
            ? CareerCupSystem.SimulateShootout(save, CareerCupSystem.GetUserTie(save), cupRound)
            : default;

        public IReadOnlyList<MatchGoal> ReadGoals()
        {
            var result = new MatchGoal[goals.Length];
            int user = 0, opponent = 0;
            // The running score is reconstructed in event order. Team 1 is the managed club at either
            // venue, and shootout kicks are stored separately.
            for (int i = 0; i < goals.Length; i++)
            {
                var goal = goals[i];
                if (goal.teamId == 1)
                    user++;
                else
                    opponent++;
                result[i] = new MatchGoal(goal.teamId, goal.minute, user, opponent,
                    goal.scorer.Read(), goal.assist.Read(), goal.detail);
            }
            return result;
        }

        public bool TryApply(CareerSaveData save)
        {
            // After a league match, the week can stay the same for a cup tie.
            if (save == null || save.season != season || save.matchweek != matchweek ||
                save.cupPending != (cupRound > 0) || !IsValid(save))
                return false;

            var next = CareerLeagueSystem.GetNextFixture(save);
            if (next.OpponentClubId != opponentClubId || next.UserIsHome != userIsHome ||
                (next.Kind == CareerFixtureKind.Cup ? next.Round : 0) != cupRound)
                return false;

            // Compute penalties while the original tie is still pending. Completing the fixture can
            // advance the round or start a new season.
            var penalties = Shootout(save);
            if (penalties.UserScore != userPenalties || penalties.OpponentScore != opponentPenalties ||
                !CareerLeagueSystem.CompleteNextFixture(save, userGoals, opponentGoals))
                return false;

            var previous = save.matchReports ?? Array.Empty<CareerMatchReport>();
            var history = new CareerMatchReport[Math.Min(previous.Length + 1, MaxReports)];
            history[0] = this;
            Array.Copy(previous, 0, history, 1, history.Length - 1);
            save.matchReports = history;
            return true;
        }

        // Damaged optional reports must never make the league table unloadable.
        public static void Normalize(CareerSaveData save)
        {
            if (save == null)
                return;
            // A league result and a cup result can share the same week. The round separates those two
            // reports while filtering duplicate saves.
            var seen = new HashSet<(int season, int week, int round)>();
            save.matchReports = (save.matchReports ?? Array.Empty<CareerMatchReport>())
                .Where(r => r != null && r.IsValid(save) &&
                            seen.Add((r.season, r.matchweek, r.cupRound)))
                .OrderByDescending(r => r.season)
                .ThenByDescending(r => r.matchweek)
                .ThenByDescending(r => r.cupRound)
                .Take(MaxReports).ToArray();
        }

        private bool OpponentIsValid(CareerSaveData save)
        {
            // Either club could have moved divisions since an archived match.
            if (save.twoDivisions && season < save.season)
                return WorldDatabase.GetClub(opponentClubId)?.CountryId ==
                       CareerLeagueSystem.GetManagedLeague(save)?.CountryId;
            return CareerLeagueSystem.IsClubInLeague(save, opponentClubId);
        }

        private bool IsValid(CareerSaveData save)
        {
            if (season < 1 || season > save.season || matchweek < 1 || matchweek > WorldDatabase.MatchweeksPerSeason ||
                managedClubId != save.managedClubId || opponentClubId == managedClubId ||
                !OpponentIsValid(save) ||
                (cupRound != 0 && CareerCupSystem.WeekForRound(cupRound) != matchweek) ||
                possession < 0 || possession > 100 || userTackles < 0 || opponentTackles < 0 ||
                userOnTarget < 0 || userOnTarget > userShots || opponentOnTarget < 0 || opponentOnTarget > opponentShots ||
                goals == null || userPenalties < 0 || opponentPenalties < 0)
                return false;

            bool shootout = cupRound > 0 && userGoals == opponentGoals;
            if (shootout ? userPenalties == opponentPenalties : userPenalties != 0 || opponentPenalties != 0)
                return false;

            int user = 0, minute = 1;
            foreach (var goal in goals)
            {
                if (goal.minute < minute || goal.minute > 90 || (goal.teamId != 1 && goal.teamId != -1) ||
                    !goal.scorer.Valid || !goal.assist.Valid ||
                    (goal.assist.teamId != 0 && (goal.scorer.teamId != goal.teamId ||
                        goal.assist.teamId != goal.teamId || goal.assist.number == goal.scorer.number)))
                    return false;
                if (goal.teamId == 1)
                    user++;
                minute = goal.minute;
            }
            return userGoals == user && opponentGoals == goals.Length - user;
        }
    }
}
