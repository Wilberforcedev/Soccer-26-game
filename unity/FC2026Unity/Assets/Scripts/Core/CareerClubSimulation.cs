using System;
using System.Linq;
using FC2026.World;

namespace FC2026.Core
{
    /// <summary>
    /// An immutable snapshot of a club fixture. Only simulate after confirmation
    /// against the same fixture, selected players and match-day fitness.
    /// </summary>
    internal sealed class CareerClubSimulation
    {
        private readonly int season, week, seed;
        private readonly string club, league, formation, mentality, nominee;
        private readonly bool twoDivisions;
        private readonly CareerNextFixture fixture;
        private readonly Side user, opponent;
        internal readonly bool EndsSeason, ClosesNationsCup;

        private CareerClubSimulation(CareerSaveData save, CareerNextFixture next,
            WorldPlayer[] starters, WorldPlayer[] opposition)
        {
            season = save.season;
            week = save.matchweek;
            seed = save.worldSeed;
            club = save.managedClubId;
            league = save.leagueId;
            twoDivisions = save.twoDivisions;
            formation = save.formationId;
            mentality = save.tacticalStyle;
            nominee = save.nextStarterId ?? string.Empty;
            fixture = next;
            EndsSeason = week == WorldDatabase.MatchweeksPerSeason &&
                (save.cupPending || save.cupRound != CareerCupSystem.Rounds || CareerCupSystem.GetUserTie(save) == null);
            ClosesNationsCup = EndsSeason && CareerNationsCup.Ready(save);
            user = new Side(save, starters, 1);
            opponent = new Side(save, opposition, -1);
        }

        internal static CareerClubSimulation Prepare(CareerSaveData save)
        {
            if (save == null || save.season < 1 || save.matchweek < 1 ||
                save.matchweek > WorldDatabase.MatchweeksPerSeason ||
                !CareerDivisions.Valid(save) || !CareerLeagueSystem.IsClubInLeague(save, save.managedClubId))
                return null;
            if (save.cupPending && (save.cupRound != CareerCupSystem.RoundForWeek(save.matchweek)
                || CareerCupSystem.GetUserTie(save) == null)) return null;
            var next = CareerLeagueSystem.GetNextFixture(save);
            if (!next.IsValid || next.OpponentClubId == save.managedClubId ||
                !CareerLeagueSystem.IsClubInLeague(save, next.OpponentClubId)) return null;

            var starters = CareerLineup.Select(CareerTransferSystem.GetSquad(save, save.managedClubId),
                save.formationId, save.nextStarterId);
            var opponents = CareerLineup.Select(CareerTransferSystem.GetSquad(save, next.OpponentClubId),
                save.formationId);
            if (starters.Any(p => p == null) || opponents.Any(p => p == null)) return null;
            return new CareerClubSimulation(save, next, starters, opponents);
        }

        private bool Matches(CareerClubSimulation other) => other != null &&
            season == other.season && week == other.week && seed == other.seed && club == other.club &&
            league == other.league && twoDivisions == other.twoDivisions &&
            EndsSeason == other.EndsSeason && ClosesNationsCup == other.ClosesNationsCup &&
            fixture.Kind == other.fixture.Kind && fixture.Round == other.fixture.Round &&
            fixture.OpponentClubId == other.fixture.OpponentClubId && fixture.UserIsHome == other.fixture.UserIsHome &&
            formation == other.formation && mentality == other.mentality && nominee == other.nominee &&
            user.Players.SequenceEqual(other.user.Players) && opponent.Players.SequenceEqual(other.opponent.Players);

        internal CareerMatchReport Simulate(CareerSaveData save)
        {
            if (!Matches(Prepare(save))) return null;

            // Match identity fixes the stream. Reloading or cancelling cannot
            // reroll a fixture. Each minute uses the same draws for every tactic.
            int round = fixture.Kind == CareerFixtureKind.Cup ? fixture.Round : 0;
            uint key = unchecked((uint)(seed * 397 ^ season * 7919 ^ week * 104729 ^ round * 1000003));
            var random = new DeterministicRandom(WorldHash.Combine(club + "|" + fixture.OpponentClubId, key));
            var goals = new MatchGoalLog();
            var us = new Stats();
            var them = new Stats();
            int bias = mentality == "Attacking" ? 1 : mentality == "Defensive" ? -1 : 0;
            int venue = fixture.UserIsHome ? 1 : -1;
            int control = Math.Clamp(50 + (user.Passing - opponent.Passing) / 2 + 2 * venue + 2 * bias, 28, 72);
            int ourMinutes = 0;
            for (int minute = 0; minute < 90; minute++)
            {
                bool ours = random.Range(0, 100) < control;
                if (ours) ourMinutes++;
                var attack = ours ? user : opponent;
                var defence = ours ? opponent : user;
                var stats = ours ? us : them;
                int advantage = attack.Attack - defence.Defence + (ours ? venue : -venue) * 2;
                // Pushing forward creates extra chances and exposes the defence.
                int chance = Math.Clamp(23 + advantage / 4 + (ours ? 3 : 2) * bias, 10, 39);
                int play = random.Range(0, 100);
                int shooter = attack.Pick(random, true);
                int aim = random.Range(0, 100);
                int finish = random.Range(0, 100);
                int assist = attack.Pick(random, false, shooter);
                int delivery = random.Range(0, 100);

                if (play >= chance)
                {
                    if (play >= 66) (ours ? them : us).Tackles++;
                    continue;
                }
                stats.Shots++;
                var striker = attack.Players[shooter];
                if (aim >= Math.Clamp(36 + (striker.Shooting - defence.Defence) / 3, 19, 58)) continue;
                stats.OnTarget++;
                if (finish >= Math.Clamp(32 + (striker.Shooting - defence.Keeper) / 2, 9, 61)) continue;

                var provider = delivery < 75 ? attack.Players[assist].Identity : default;
                string detail = delivery < 18 ? "Header" : provider.Known ? "Open play" : "Solo effort";
                goals.Record(ours ? 1 : -1, minute / 45, minute, striker.Identity, provider, detail);
            }

            var report = CareerMatchReport.Capture(save, fixture, goals.Goals, (ourMinutes * 100 + 45) / 90,
                us.Shots, them.Shots, us.OnTarget, them.OnTarget, us.Tackles, them.Tackles);
            if (report != null) report.simulated = true;
            return report;
        }

        private sealed class Stats
        {
            internal int Shots, OnTarget, Tackles;
        }

        private readonly struct Starter
        {
            internal readonly string Id;
            internal readonly GoalPlayer Identity;
            internal readonly int Fitness, Overall, Shooting, Passing, Defending, Pace;

            internal Starter(WorldPlayer player, int team, int number, int fitness, PlayerPosition role)
            {
                Id = player.Id;
                Identity = new GoalPlayer(team, number, player.Name, player.FaceVariant, player.SkinTone);
                Fitness = fitness;
                int penalty = (100 - fitness) / 2 + (role == player.Position ? 0 : 6);
                Overall = player.Overall - penalty;
                Shooting = player.Shooting - penalty;
                Passing = player.Passing - penalty;
                Defending = player.Defending - penalty;
                Pace = player.Pace - penalty;
            }
        }

        private sealed class Side
        {
            internal readonly Starter[] Players;
            internal readonly int Passing, Attack, Defence, Keeper;
            private readonly int[] shots, passes;
            private readonly int totalShots, totalPasses;

            internal Side(CareerSaveData save, WorldPlayer[] lineup, int team)
            {
                var numbers = CareerLineup.MatchNumbers(lineup);
                Players = new Starter[lineup.Length];
                shots = new int[lineup.Length];
                passes = new int[lineup.Length];
                int attack = 0, defence = 0, passing = 0, forwards = 0, backs = 0;
                for (int i = 0; i < lineup.Length; i++)
                {
                    int fit = team == 1 ? CareerFitnessSystem.StaminaPercent(save, lineup[i].Id) : 100;
                    var role = CareerLineup.RoleForIndex(i, save.formationId);
                    var player = Players[i] = new Starter(lineup[i], team, numbers[i], fit, role);
                    if (i == 0) continue;
                    int threat = role == PlayerPosition.Forward ? 5 : role == PlayerPosition.Midfielder ? 2 : 1;
                    shots[i] = threat * Math.Max(1, player.Shooting);
                    passes[i] = (role == PlayerPosition.Midfielder ? 2 : 1) * Math.Max(1, player.Passing);
                    passing += player.Passing;
                    if (role == PlayerPosition.Forward)
                    {
                        attack += player.Shooting + player.Pace + player.Overall;
                        forwards++;
                    }
                    if (role == PlayerPosition.Defender)
                    {
                        defence += 2 * player.Defending + player.Overall;
                        backs++;
                    }
                }
                totalShots = shots.Sum();
                totalPasses = passes.Sum();
                Passing = passing / 10;
                Attack = attack / (3 * forwards);
                Defence = defence / (3 * backs);
                Keeper = Players[0].Overall;
            }

            // Weight chances by role and skill, excluding the keeper and
            // excluding the scorer from the assist draw.
            internal int Pick(DeterministicRandom random, bool shooting, int exclude = 0)
            {
                var weights = shooting ? shots : passes;
                int total = shooting ? totalShots : totalPasses;
                int draw = random.Range(0, total - weights[exclude]);
                for (int i = 1; i < weights.Length; i++)
                    if (i != exclude && (draw -= weights[i]) < 0) return i;
                throw new InvalidOperationException("No eligible outfield player.");
            }
        }
    }
}
