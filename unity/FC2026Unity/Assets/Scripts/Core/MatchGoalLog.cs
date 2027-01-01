#nullable enable
using System;
using System.Collections.Generic;

namespace FC2026.Core
{
    // Store the identity at the time of the goal, independent of the live player objects.
    public readonly struct GoalPlayer
    {
        public readonly int TeamId, Number, FaceVariant, SkinTone;
        public readonly string Name;
        public bool Known => TeamId != 0;

        public GoalPlayer(int teamId, int number, string name, int faceVariant, int skinTone)
        {
            TeamId = teamId;
            Number = number;
            Name = name;
            FaceVariant = faceVariant;
            SkinTone = skinTone;
        }
    }

    public sealed class MatchGoal
    {
        public int TeamId { get; }
        public int Minute { get; }
        public int HomeScore { get; }
        public int AwayScore { get; }
        public GoalPlayer Scorer { get; }
        public GoalPlayer Assist { get; }
        public string Detail { get; }
        public bool OwnGoal => Scorer.Known && Scorer.TeamId != TeamId;

        internal MatchGoal(int teamId, int minute, int home, int away,
            GoalPlayer scorer, GoalPlayer assist, string detail)
        {
            TeamId = teamId;
            Minute = minute;
            HomeScore = home;
            AwayScore = away;
            Scorer = scorer;
            if (scorer.Known && !OwnGoal && assist.TeamId == teamId && assist.Number != scorer.Number)
                Assist = assist;
            Detail = OwnGoal ? "Own goal" : detail ?? string.Empty;
        }
    }

    // Only awarded goals enter this log. Shootout scores belong to the cup result.
    internal sealed class MatchGoalLog
    {
        private readonly List<MatchGoal> entries = new();
        public IReadOnlyList<MatchGoal> Goals { get; }
        public MatchGoal? Latest => entries.Count == 0 ? null : entries[entries.Count - 1];
        public int HomeScore => Latest?.HomeScore ?? 0;
        public int AwayScore => Latest?.AwayScore ?? 0;

        public MatchGoalLog() => Goals = entries.AsReadOnly();
        public void Clear() => entries.Clear();

        // The scoreboard always keeps the user's side on the left, even after changing ends.
        public static int ScoringTeam(bool southEnd, int half) => southEnd == (half == 1) ? 1 : -1;

        public MatchGoal Record(int teamId, int half, int elapsedMinute,
            GoalPlayer scorer, GoalPlayer assist, string detail)
        {
            // The clock counts completed minutes from kick-off. A goal just after the break belongs to minute 46.
            int start = half * 45;
            int minute = Math.Min(start + 45, Math.Max(start + 1, elapsedMinute + 1));
            var goal = new MatchGoal(teamId, minute, HomeScore + (teamId == 1 ? 1 : 0),
                AwayScore + (teamId == -1 ? 1 : 0), scorer, assist, detail);
            entries.Add(goal);
            return goal;
        }
    }
}
