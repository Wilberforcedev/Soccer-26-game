using System;
using System.Linq;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    /// <summary>
    /// Local, offline-first career persistence for Android and Editor builds.
    /// Store the managed league, career progress and recent match reports.
    /// The world database regenerates clubs, base squads and fixtures.
    /// </summary>
    public static class CareerSaveSystem
    {
        public const int CurrentSchemaVersion = CareerSchema.Version;
        private const string SaveKey = "fc2026.career.save.v1";
        private const string BackupSaveKey = SaveKey + ".backup";

        private static readonly string[] LegacyClubIds =
        {
            "kampala_city", "villa", "express", "bright_stars"
        };

        public static bool Save(CareerSaveData data)
        {
            if (data == null)
                return false;

            // Normalization edits the supplied object. To trace a field that changes on save, compare
            // it here and at the IsValid check before inspecting PlayerPrefs.
            Normalize(data);
            if (!IsValid(data))
                return false;

            string currentSave = null, currentBackup = null;
            bool writing = false;
            try
            {
                var json = JsonUtility.ToJson(data);
                if (PlayerPrefs.HasKey(SaveKey))
                    currentSave = PlayerPrefs.GetString(SaveKey);
                if (PlayerPrefs.HasKey(BackupSaveKey))
                    currentBackup = PlayerPrefs.GetString(BackupSaveKey);

                writing = true;
                if (!string.IsNullOrWhiteSpace(currentSave))
                    PlayerPrefs.SetString(BackupSaveKey, currentSave);

                PlayerPrefs.SetString(SaveKey, json);
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception exception)
            {
                // SetString updates the process cache before Save flushes it. A retry
                // must reload the original fixture, even if the flush itself failed.
                if (writing)
                {
                    RestorePreference(SaveKey, currentSave);
                    RestorePreference(BackupSaveKey, currentBackup);
                }
                Debug.LogWarning($"FC 2026 career save failed: {exception.Message}");
                return false;
            }
        }

        private static void RestorePreference(string key, string previous)
        {
            try
            {
                if (previous == null)
                    PlayerPrefs.DeleteKey(key);
                else
                    PlayerPrefs.SetString(key, previous);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"FC 2026 failed to restore {key}: {exception.Message}");
            }
        }

        // Apply only to a freshly loaded copy. A rejected fixture or failed
        // write leaves the hub, both tables and pending cup tie untouched.
        internal static bool TrySimulate(CareerClubSimulation preview, out CareerSaveData updated)
        {
            updated = null;
            if (preview == null)
                return false;
            var candidate = Load();
            var report = preview.Simulate(candidate);
            if (report == null || !report.TryApply(candidate) || !Save(candidate))
                return false;
            updated = candidate;
            return true;
        }

        public static CareerSaveData Load()
        {
            // A newer schema and an unreadable save both return null. Only the unreadable save should
            // trigger recovery from the previous copy.
            var data = ReadSave(SaveKey, out var needsPersist, out var hasFutureSchema);
            if (hasFutureSchema)
            {
                Debug.LogWarning("FC 2026: career save was created by a newer game version.");
                return null;
            }

            if (data != null)
            {
                if (needsPersist && !Save(data))
                    Debug.LogWarning("FC 2026: career save migration could not be persisted.");
                return data;
            }

            data = ReadSave(BackupSaveKey, out _, out hasFutureSchema);
            if (hasFutureSchema)
            {
                Debug.LogWarning("FC 2026: career backup was created by a newer game version.");
                return null;
            }
            if (data == null)
                return null;

            // Remove the invalid primary first so saving the recovered copy preserves the good backup.
            Debug.LogWarning("FC 2026: primary career save was invalid; restoring the previous save.");
            PlayerPrefs.DeleteKey(SaveKey);
            if (!Save(data))
                Debug.LogWarning("FC 2026: recovered career save could not be restored.");
            return data;
        }

        private static CareerSaveData ReadSave(string key, out bool needsPersist, out bool hasFutureSchema)
        {
            needsPersist = false;
            hasFutureSchema = false;
            if (!PlayerPrefs.HasKey(key))
                return null;

            try
            {
                var json = PlayerPrefs.GetString(key, string.Empty);
                if (string.IsNullOrWhiteSpace(json))
                    return null;

                var data = JsonUtility.FromJson<CareerSaveData>(json);
                if (data == null)
                    return null;
                if (data.schemaVersion > CurrentSchemaVersion)
                {
                    hasFutureSchema = true;
                    return null;
                }

                // Validate current division membership before normalization can initialize standings.
                // Rebuilding missing rows could change which clubs play each other.
                if (data.schemaVersion == CurrentSchemaVersion && data.twoDivisions &&
                    !CareerDivisions.Valid(data))
                    return null;

                needsPersist = data.schemaVersion != CurrentSchemaVersion;
                if (data.schemaVersion < CurrentSchemaVersion)
                    Migrate(data);
                else
                    Normalize(data);

                return IsValid(data) ? data : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"FC 2026 career save \"{key}\" could not be loaded: {exception.Message}");
                return null;
            }
        }

        public static void Delete()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.DeleteKey(BackupSaveKey);
            PlayerPrefs.Save();
            CareerTransferSystem.Invalidate();
        }

        private static void Migrate(CareerSaveData data)
        {
            // Each upgrade step tests the original version. A save that skips several releases needs
            // every applicable step in this pass.
            var previousVersion = data.schemaVersion;
            data.schemaVersion = CurrentSchemaVersion;
            data.worldSeed = data.worldSeed == 0 ? WorldDatabase.DefaultWorldSeed : data.worldSeed;

            if (previousVersion < 14)
            {
                data.twoDivisions = false;
                data.otherStandings = Array.Empty<CareerClubStanding>();
            }

            if (previousVersion < 13)
                data.nations = new NationalCampaign();

            if (previousVersion < 12)
                data.ageBaselineSeason = Math.Max(1, data.season);

            if (previousVersion < 11)
            {
                data.trainingGroundLevel = 0;
                data.academyUpgradeSeasons = Array.Empty<int>();
            }

            // Earlier saves have no event logs to reconstruct. Start the report
            // archive empty and retain the existing record and standings.
            if (previousVersion < 9)
                data.matchReports = Array.Empty<CareerMatchReport>();

            // v1-v3 used four hardcoded Ugandan club ids. Map the managed club
            // into the generated Uganda top division by its legacy order, keep
            // the player's career record and start the new table fresh.
            if (previousVersion < 4)
            {
                var legacyIndex = Array.IndexOf(LegacyClubIds, data.managedClubId);
                data.leagueId = WorldDatabase.DefaultLeagueId;
                data.matchweek = 1;
                data.standings = Array.Empty<CareerClubStanding>();

                Normalize(data);

                var clubs = WorldDatabase.GetLeagueClubs(data.leagueId);
                if (clubs.Length > 0)
                    data.managedClubId = clubs[legacyIndex >= 0 && legacyIndex < clubs.Length ? legacyIndex : 0].Id;

                // Rebuild contracts against the remapped club.
                Normalize(data);
                return;
            }

            Normalize(data);
        }

        private static void Normalize(CareerSaveData data)
        {
            data.schemaVersion = CurrentSchemaVersion;
            data.worldSeed = data.worldSeed == 0 ? WorldDatabase.DefaultWorldSeed : data.worldSeed;
            data.season = Math.Max(1, data.season);
            data.transferBudget = Math.Max(0, data.transferBudget);
            data.otherStandings ??= Array.Empty<CareerClubStanding>();
            data.academyUpgradeSeasons ??= Array.Empty<int>();
            data.played = Math.Max(0, data.played);
            data.wins = Math.Max(0, data.wins);
            data.draws = Math.Max(0, data.draws);
            data.losses = Math.Max(0, data.losses);
            data.formationId = CareerFormationSystem.NormalizeFormation(data.formationId);
            data.tacticalStyle = CareerFormationSystem.NormalizeTacticalStyle(data.tacticalStyle);
            CareerLeagueSystem.EnsureStandings(data);
            CareerDivisions.NormalizeHistory(data);
            CareerCupSystem.Normalize(data);
            // Resolve registrations before rebuilding training records. Development validation expects
            // one record for each current squad member.
            CareerTransferSystem.Normalize(data);
            CareerDevelopmentSystem.Normalize(data);
            CareerMatchReport.Normalize(data);
        }

        private static bool StandingIsValid(CareerClubStanding standing)
        {
            return standing != null
                && standing.played >= 0
                && standing.wins >= 0
                && standing.draws >= 0
                && standing.losses >= 0
                && standing.goalsFor >= 0
                && standing.goalsAgainst >= 0
                && standing.wins + standing.draws + standing.losses == standing.played;
        }

        private static bool IsValid(CareerSaveData data)
        {
            if (data == null
                || data.schemaVersion != CurrentSchemaVersion
                || data.season < 1
                || data.ageBaselineSeason < 1 || data.ageBaselineSeason > data.season
                || data.matchweek < 1
                || data.matchweek > WorldDatabase.MatchweeksPerSeason
                || data.transferBudget < 0
                || data.played < 0
                || data.wins < 0
                || data.draws < 0
                || data.losses < 0
                || data.wins + data.draws + data.losses > data.played
                || string.IsNullOrEmpty(data.managedClubId)
                || !CareerFormationSystem.IsValidFormation(data.formationId)
                || !CareerFormationSystem.IsValidTacticalStyle(data.tacticalStyle)
                || data.standings == null
                || data.standings.Length != WorldDatabase.ClubsPerLeague
                || !CareerLeagueSystem.IsClubInLeague(data, data.managedClubId)
                || !CareerDivisions.Valid(data)
                || (!data.twoDivisions && !data.standings.All(StandingIsValid))
                || !CareerFacilitySystem.DataIsValid(data)
                || !CupDataIsValid(data)
                || !CareerTransferSystem.DataIsValid(data)
                || !CareerDevelopmentSystem.DataIsValid(data)
                || !CareerNationsCup.Valid(data))
            {
                return false;
            }

            return data.standings
                .Select(item => item.clubId)
                .Distinct(StringComparer.Ordinal)
                .Count() == data.standings.Length;
        }

        private static bool CupDataIsValid(CareerSaveData data)
        {
            if (data.cupRound < 0
                || data.cupRound > CareerCupSystem.Rounds
                || data.honours == null
                || data.honours.Length > CareerCupSystem.MaxHonours
                || data.cupOpponentIds == null
                || data.cupUserGoals == null
                || data.cupOpponentGoals == null
                || data.cupUserPenalties == null
                || data.cupOpponentPenalties == null
                || data.cupOpponentIds.Length != CareerCupSystem.Rounds
                || data.cupUserGoals.Length != CareerCupSystem.Rounds
                || data.cupOpponentGoals.Length != CareerCupSystem.Rounds
                || data.cupUserPenalties.Length != CareerCupSystem.Rounds
                || data.cupOpponentPenalties.Length != CareerCupSystem.Rounds)
            {
                return false;
            }

            for (var i = 0; i < CareerCupSystem.Rounds; i++)
            {
                if (data.cupUserGoals[i] < 0
                    || data.cupOpponentGoals[i] < 0
                    || data.cupUserPenalties[i] < 0
                    || data.cupOpponentPenalties[i] < 0)
                {
                    return false;
                }

                var opponentId = data.cupOpponentIds[i];
                if (string.IsNullOrEmpty(opponentId))
                    continue;
                if (!CareerLeagueSystem.IsClubInLeague(data, opponentId))
                    return false;
            }

            if (!string.IsNullOrEmpty(data.cupChampionId) &&
                !CareerLeagueSystem.IsClubInLeague(data, data.cupChampionId))
            {
                return false;
            }

            return true;
        }
    }
}
