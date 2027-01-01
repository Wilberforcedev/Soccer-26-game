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
        private const int MinutesPerHalf = 45;
        private const int MatchMinutes = 2 * MinutesPerHalf;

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

            // GetNextFixture can clear an invalid pending tie. Reject it first so the confirmation
            // cannot silently switch to a league match.
            if (save.cupPending && (save.cupRound != CareerCupSystem.RoundForWeek(save.matchweek)
                || CareerCupSystem.GetUserTie(save) == null))
                return null;

            var next = CareerLeagueSystem.GetNextFixture(save);
            if (!next.IsValid || next.OpponentClubId == save.managedClubId ||
                !CareerLeagueSystem.IsClubInLeague(save, next.OpponentClubId))
                return null;

            var starters = CareerLineup.Select(CareerTransferSystem.GetSquad(save, save.managedClubId),
                save.formationId, save.nextStarterId);
            var opponents = CareerLineup.Select(CareerTransferSystem.GetSquad(save, next.OpponentClubId),
                save.formationId);
            if (starters.Any(p => p == null) || opponents.Any(p => p == null))
                return null;

            return new CareerClubSimulation(save, next, starters, opponents);
        }

        private bool Matches(CareerClubSimulation other)
        {
            // Recheck the fixture and both lineups after the confirmation dialog.
            // A transfer, training session or tactic change invalidates the preview.
            if (other == null || seed != other.seed || season != other.season || week != other.week ||
                league != other.league || club != other.club || twoDivisions != other.twoDivisions)
                return false;

            if (fixture.Kind != other.fixture.Kind || fixture.Round != other.fixture.Round ||
                fixture.OpponentClubId != other.fixture.OpponentClubId || fixture.UserIsHome != other.fixture.UserIsHome ||
                EndsSeason != other.EndsSeason || ClosesNationsCup != other.ClosesNationsCup)
                return false;

            return formation == other.formation && mentality == other.mentality && nominee == other.nominee &&
                user.Players.SequenceEqual(other.user.Players) && opponent.Players.SequenceEqual(other.opponent.Players);
        }

        private DeterministicRandom MatchRandom()
        {
            // The seed depends only on the fixture, so reloading cannot reroll it.
            int round = fixture.Kind == CareerFixtureKind.Cup ? fixture.Round : 0;
            uint key = unchecked((uint)(seed * 397 ^ season * 7919 ^ week * 104729 ^ round * 1000003));
            return new DeterministicRandom(WorldHash.Combine(club + "|" + fixture.OpponentClubId, key));
        }

        internal CareerMatchReport Simulate(CareerSaveData save)
        {
            if (!Matches(Prepare(save)))
                return null;

            var random = MatchRandom();
            var goals = new MatchGoalLog();
            var us = new Stats();
            var them = new Stats();
            int bias = mentality switch
            {
                "Attacking" => 1,
                "Defensive" => -1,
                _ => 0
            };

            // The managed team stays on the left even when playing away. Venue changes the odds
            // without swapping the teams in the report.
            int venue = fixture.UserIsHome ? 1 : -1;
            int control = Math.Clamp(50 + (user.Passing - opponent.Passing) / 2 + 2 * venue + 2 * bias, 28, 72);

            // Attacking tactics create more chances but also expose our defence.
            int ourChance = ShotChance(user, opponent, venue, 3 * bias);
            int theirChance = ShotChance(opponent, user, -venue, 2 * bias);
            int ourMinutes = 0;
            for (int minute = 0; minute < MatchMinutes; minute++)
            {
                if (random.Range(0, 100) < control)
                {
                    ourMinutes++;
                    PlayMinute(minute, user, opponent, ourChance, us, them, random, goals);
                }
                else
                {
                    PlayMinute(minute, opponent, user, theirChance, them, us, random, goals);
                }
            }

            int possession = (ourMinutes * 100 + MinutesPerHalf) / MatchMinutes;
            var report = CareerMatchReport.Capture(save, fixture, goals.Goals, possession,
                us.Shots, them.Shots, us.OnTarget, them.OnTarget, us.Tackles, them.Tackles);
            if (report != null)
                report.simulated = true;
            return report;
        }

        private static int ShotChance(Side attack, Side defence, int venue, int tacticalBonus)
        {
            int advantage = attack.Attack - defence.Defence + venue * 2;
            return Math.Clamp(23 + advantage / 4 + tacticalBonus, 10, 39);
        }

        private static void PlayMinute(int minute, Side attack, Side defence, int chance,
            Stats attackingStats, Stats defendingStats, DeterministicRandom random, MatchGoalLog goals)
        {
            // Always draw in this order, even for a minute with no shot. A change
            // of tactics must not shift the random sequence for later minutes.
            int play = random.Range(0, 100);
            int shooter = attack.PickShooter(random);
            int aim = random.Range(0, 100);
            int finish = random.Range(0, 100);
            int assist = attack.PickProvider(random, shooter);
            int delivery = random.Range(0, 100);

            if (play >= chance)
            {
                if (play >= 66)
                    defendingStats.Tackles++;
                return;
            }

            attackingStats.Shots++;
            var striker = attack.Players[shooter];
            int accuracy = Math.Clamp(36 + (striker.Shooting - defence.Defence) / 3, 19, 58);
            if (aim >= accuracy)
                return;

            attackingStats.OnTarget++;
            int conversion = Math.Clamp(32 + (striker.Shooting - defence.Keeper) / 2, 9, 61);
            if (finish >= conversion)
                return;

            var provider = delivery < 75 ? attack.Players[assist].Identity : default;
            string detail = delivery < 18 ? "Header" : provider.Known ? "Open play" : "Solo effort";
            goals.Record(attack.Team, minute / MinutesPerHalf, minute, striker.Identity, provider, detail);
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
                // These deductions affect the simulation only. Compare the selected role and kickoff
                // fitness if the same player performs differently from their squad rating.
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
            internal readonly int Team;
            internal readonly Starter[] Players;
            internal readonly int Passing, Attack, Defence, Keeper;
            private readonly int[] shots, passes;
            private readonly int totalShots, totalPasses;

            internal Side(CareerSaveData save, WorldPlayer[] lineup, int team)
            {
                Team = team;
                var numbers = CareerLineup.MatchNumbers(lineup);
                Players = new Starter[lineup.Length];
                shots = new int[lineup.Length];
                passes = new int[lineup.Length];
                int attack = 0, defence = 0, passing = 0, forwards = 0, backs = 0;
                for (int i = 0; i < lineup.Length; i++)
                {
                    int fit = team == 1 ? CareerFitnessSystem.StaminaPercent(save, lineup[i].Id) : 100;
                    var role = CareerLineup.RoleForIndex(i, save.formationId);
                    var player = new Starter(lineup[i], team, numbers[i], fit, role);
                    Players[i] = player;
                    if (i == 0)
                        continue;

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

            internal int PickShooter(DeterministicRandom random) => Pick(random, shots, totalShots, 0);

            internal int PickProvider(DeterministicRandom random, int shooter) =>
                Pick(random, passes, totalPasses, shooter);

            // Slot zero is the keeper. A scorer cannot also earn the assist.
            private static int Pick(DeterministicRandom random, int[] weights, int total, int exclude)
            {
                int draw = random.Range(0, total - weights[exclude]);
                for (int i = 1; i < weights.Length; i++)
                {
                    if (i == exclude)
                        continue;
                    draw -= weights[i];
                    if (draw < 0)
                        return i;
                }
                throw new InvalidOperationException("No eligible outfield player.");
            }
        }
    }
}
