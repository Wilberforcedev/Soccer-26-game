using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FC2026
{
    public enum TrainingFocus { Balanced, Pace, Shooting, Passing, Dribbling, Defending, Physicality }

    [Serializable]
    public sealed class PlayerProgressionRecord
    {
        public string playerId;
        [Range(0, 100)] public int form = 50;
        [Range(0, 100)] public int morale = 65;
        [Range(1, 99)] public int potential = 88;
        public float trainingXp;
        public int trainingSessions;
        [Range(0, 100)] public int fatigue;
        public int recoverySessions;
        public int matchesPlayed;
        public int matchesStarted;
        public int matchesWon;
        public int matchesDrawn;
    }

    public sealed class PlayerProgressionManager : MonoBehaviour
    {
        [SerializeField] private List<PlayerProgressionRecord> records = new();
        [SerializeField] private float xpPerAttributePoint = 50f;

        public IReadOnlyList<PlayerProgressionRecord> Records => records;
        public event Action<PlayerData, PlayerProgressionRecord, TrainingFocus> PlayerProgressed;
        public event Action ProgressionChanged;

        public PlayerProgressionRecord GetOrCreate(PlayerData player, int potential = 88)
        {
            if (player == null)
                return null;
            // The first lookup sets the potential for this ID. Even a form or morale
            // query can create the record before a caller supplies a custom ceiling.
            var record = records.FirstOrDefault(item => item.playerId == player.id);
            if (record != null)
                return record;
            record = new PlayerProgressionRecord { playerId = player.id, potential = Mathf.Clamp(potential, player.overall, 99) };
            records.Add(record);
            return record;
        }

        public int FormFor(PlayerData player) => GetOrCreate(player)?.form ?? 50;
        public int MoraleFor(PlayerData player) => GetOrCreate(player)?.morale ?? 65;

        public bool TrainPlayer(PlayerData player, TrainingFocus focus, int intensity = 2)
        {
            var record = GetOrCreate(player);
            if (record == null || player.overall >= record.potential || record.fatigue >= 85)
                return false;
            intensity = Mathf.Clamp(intensity, 1, 3);
            var xpGain = intensity * 10f + record.morale * .05f;
            record.trainingXp += xpGain;
            record.trainingSessions++;
            record.fatigue = Mathf.Clamp(record.fatigue + intensity * 10, 0, 100);
            record.form = Mathf.Clamp(record.form + intensity, 0, 100);
            record.morale = Mathf.Clamp(record.morale + (intensity == 3 ? -1 : 1), 0, 100);
            ApplyEarnedPoints(player, record, focus);
            PlayerProgressed?.Invoke(player, record, focus);
            ProgressionChanged?.Invoke();
            return true;
        }

        public void TrainSquad(IEnumerable<PlayerData> players, TrainingFocus focus, int intensity = 2)
        {
            foreach (var player in players ?? Enumerable.Empty<PlayerData>())
                TrainPlayer(player, focus, intensity);
        }

        public void ApplyMatchResult(PlayerData player, bool started, bool won)
        {
            ApplyMatchdayResult(player, started, won, false);
        }

        public void ApplyMatchdayResult(PlayerData player, bool started, bool won, bool drawn)
        {
            var record = GetOrCreate(player);
            if (record == null)
                return;
            record.matchesPlayed++;
            if (started)
                record.matchesStarted++;
            if (won)
            {
                record.matchesWon++;
                record.form = Mathf.Clamp(record.form + 5, 0, 100);
                record.morale = Mathf.Clamp(record.morale + 6, 0, 100);
            }
            else if (drawn)
            {
                record.matchesDrawn++;
                record.form = Mathf.Clamp(record.form + 1, 0, 100);
                record.morale = Mathf.Clamp(record.morale + 2, 0, 100);
            }
            else
            {
                record.form = Mathf.Clamp(record.form - 2, 0, 100);
                record.morale = Mathf.Clamp(record.morale - 3, 0, 100);
            }

            if (started)
            {
                record.fatigue = Mathf.Clamp(record.fatigue + 15, 0, 100);
                record.trainingXp += 8f;
                ApplyEarnedPoints(player, record, TrainingFocus.Balanced);
            }
            ProgressionChanged?.Invoke();
        }

        private void ApplyEarnedPoints(PlayerData player, PlayerProgressionRecord record, TrainingFocus focus)
        {
            // Match appearances and training share one XP balance. Whichever one
            // crosses the threshold sets the focus for the upgrade.
            while (record.trainingXp >= xpPerAttributePoint && player.overall < record.potential)
            {
                record.trainingXp -= xpPerAttributePoint;
                IncreaseAttribute(player, focus);
                player.overall = Mathf.Clamp(player.overall + 1, 1, record.potential);
            }
        }

        public bool RecoverPlayer(PlayerData player)
        {
            var record = GetOrCreate(player);
            if (record == null || record.fatigue == 0)
                return false;
            record.fatigue = Mathf.Max(0, record.fatigue - 35);
            record.morale = Mathf.Clamp(record.morale + 2, 0, 100);
            record.recoverySessions++;
            ProgressionChanged?.Invoke();
            return true;
        }

        public void AdvanceWeek()
        {
            foreach (var record in records)
            {
                record.fatigue = Mathf.Max(0, record.fatigue - 40);
                record.form = Mathf.RoundToInt(Mathf.MoveTowards(record.form, 50, 4));
                record.morale = Mathf.RoundToInt(Mathf.MoveTowards(record.morale, 65, 3));
            }
            ProgressionChanged?.Invoke();
        }

        private static void IncreaseAttribute(PlayerData player, TrainingFocus focus)
        {
            static int Improve(int rating) => Mathf.Clamp(rating + 1, 1, 99);

            switch (focus)
            {
                case TrainingFocus.Pace:
                    player.pace = Improve(player.pace);
                    break;
                case TrainingFocus.Shooting:
                    player.shooting = Improve(player.shooting);
                    break;
                case TrainingFocus.Passing:
                    player.passing = Improve(player.passing);
                    break;
                case TrainingFocus.Dribbling:
                    player.dribbling = Improve(player.dribbling);
                    break;
                case TrainingFocus.Defending:
                    player.defending = Improve(player.defending);
                    break;
                case TrainingFocus.Physicality:
                    player.physicality = Improve(player.physicality);
                    break;
                default:
                    player.passing = Improve(player.passing);
                    player.dribbling = Improve(player.dribbling);
                    break;
            }
        }
    }
}
