using System.Collections;
using System.Linq;
using System.Reflection;
using FC2026.Core;
using FC2026.Gameplay;
using FC2026.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class NationalMatchTests
{
    private const string SaveKey = "fc2026.career.save.v1";
    private const string BackupKey = SaveKey + ".backup";
    private string originalSave, originalBackup;
    private CareerHubManager bootstrap;
    private GameObject root;

    [SetUp]
    public void PreserveCareer()
    {
        originalSave = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
        originalBackup = PlayerPrefs.HasKey(BackupKey) ? PlayerPrefs.GetString(BackupKey) : null;
        // Give the test a fresh hub without replacing the scene's startup hub or its loaded save.
        bootstrap = Object.FindFirstObjectByType<CareerHubManager>();
        if (bootstrap != null && bootstrap.enabled)
            bootstrap.enabled = false;
        else
            bootstrap = null;
    }

    [UnityTearDown]
    public IEnumerator RestoreCareer()
    {
        if (root != null)
            Object.Destroy(root);
        Restore(SaveKey, originalSave);
        Restore(BackupKey, originalBackup);
        PlayerPrefs.Save();
        CareerTransferSystem.Invalidate();
        yield return null;
        if (bootstrap != null)
            bootstrap.enabled = true;
    }

    private static void Restore(string key, string value)
    {
        if (value == null)
            PlayerPrefs.DeleteKey(key);
        else
            PlayerPrefs.SetString(key, value);
    }

    [UnityTest]
    public IEnumerator SimulateLeagueWeekThenPlayItsPendingCupTieIn3D()
    {
        var save = new CareerSaveData { leagueId = "uga-d2", managedClubId = "uga-d2-04", twoDivisions = true };
        CareerLeagueSystem.EnsureStandings(save);
        for (int i = 1; i < CareerCupSystem.WeekForRound(1); i++)
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 1, 0));
        Assert.IsTrue(CareerSaveSystem.Save(save));
        root = new GameObject("Simulated fixture test hub");
        var hub = root.AddComponent<CareerHubManager>();
        hub.SendMessage("OpenMatchPreview", SendMessageOptions.RequireReceiver);
        hub.SendMessage("BeginClubSimulation", SendMessageOptions.RequireReceiver);
        Assert.IsEmpty(CareerSaveSystem.Load().matchReports);
        hub.SendMessage("ConfirmClubSimulation", SendMessageOptions.RequireReceiver);
        yield return null;
        Assert.IsNull(root.GetComponent<MatchManager3D>());
        var reports = typeof(CareerHubManager).GetField("showReports", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(reports);
        Assert.IsTrue((bool)reports.GetValue(hub));
        var loaded = CareerSaveSystem.Load();
        Assert.IsTrue(loaded.matchReports.Single().simulated);
        Assert.IsTrue(loaded.cupPending);
        Assert.AreEqual(8, loaded.matchweek);
        string opponent = CareerLeagueSystem.GetNextFixture(loaded).OpponentClubId;

        reports.SetValue(hub, false);
        hub.SendMessage("StartQuickMatch", SendMessageOptions.RequireReceiver);
        var match = root.GetComponent<MatchManager3D>();
        Assert.IsNotNull(match);
        var players = root.GetComponentsInChildren<FootballPlayerController>();
        CheckLineup(players, -1, CareerLineup.Select(CareerTransferSystem.GetSquad(loaded, opponent), loaded.formationId));
        // The simulated league match already cost 5% stamina. Recovery waits until after this cup tie.
        Assert.That(players.First(p => p.TeamId == 1).Stamina01, Is.EqualTo(.95f).Within(.0001f));
        yield return FinishAtKickoff(match);
        loaded = CareerSaveSystem.Load();
        Assert.AreEqual(9, loaded.matchweek);
        Assert.IsFalse(loaded.cupPending);
        Assert.AreEqual(8, loaded.played);
        CollectionAssert.AreEqual(new[] { false, true }, loaded.matchReports.Select(r => r.simulated));
        CollectionAssert.AreEqual(new[] { 1, 0 }, loaded.matchReports.Select(r => r.cupRound));
    }

    [UnityTest]
    public IEnumerator PromotedClubFacesItsNewDivisionOpponentAndKeepsTheResult()
    {
        const string club = "uga-d2-00";
        var save = new CareerSaveData { twoDivisions = true, leagueId = "uga-d2", managedClubId = club };
        Assert.IsTrue(CareerSaveSystem.Save(save));
        int games = WorldDatabase.MatchweeksPerSeason + CareerCupSystem.Rounds;
        for (int i = 0; i < games; i++)
            Assert.IsTrue(CareerLeagueSystem.CompleteNextFixture(save, 2, 0));
        Assert.AreEqual(2, save.season);
        Assert.AreEqual(1, save.matchweek);
        Assert.AreEqual("uga-top", save.leagueId);
        Assert.IsTrue(CareerSaveSystem.Save(save));

        // Opening fixtures pair opposite ends of the new table. The original
        // world schedule has no top-division fixture for this promoted club.
        int slot = System.Array.FindIndex(save.standings, row => row.clubId == club);
        Assert.GreaterOrEqual(slot, 0);
        string opponent = save.standings[save.standings.Length - 1 - slot].clubId;
        Assert.AreEqual(opponent, CareerLeagueSystem.GetNextFixture(save).OpponentClubId);

        root = new GameObject("Promotion test hub");
        var hub = root.AddComponent<CareerHubManager>();
        hub.SendMessage("StartQuickMatch", SendMessageOptions.RequireReceiver);
        var match = root.GetComponent<MatchManager3D>();
        Assert.IsNotNull(match);
        var players = root.GetComponentsInChildren<FootballPlayerController>();
        CheckLineup(players, 1, CareerLineup.Select(CareerTransferSystem.GetSquad(save, club), save.formationId));
        CheckLineup(players, -1, CareerLineup.Select(CareerTransferSystem.GetSquad(save, opponent), save.formationId));

        yield return FinishAtKickoff(match);
        Assert.IsTrue(hub.enabled);
        var loaded = CareerSaveSystem.Load();
        Assert.IsNotNull(loaded);
        Assert.AreEqual(club, loaded.managedClubId);
        Assert.AreEqual("uga-top", loaded.leagueId);
        Assert.AreEqual(2, loaded.matchweek);
        var report = loaded.matchReports.Single();
        Assert.AreEqual(club, report.managedClubId);
        Assert.AreEqual(opponent, report.opponentClubId);
        Assert.AreEqual(2, report.season);
        Assert.AreEqual(1, report.matchweek);
    }

    private static IEnumerator FinishAtKickoff(MatchManager3D match)
    {
        float deadline = Time.realtimeSinceStartup + 15f;
        while (!match.Live && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue(match.Live);
        match.SendMessage("FinishMatch", SendMessageOptions.RequireReceiver);
        match.SendMessage("CompleteCareerMatch", true, SendMessageOptions.RequireReceiver);
        yield return null; // The match component and stadium are destroyed at the end of the frame.
    }

    [UnityTest]
    public IEnumerator NationsCupReturnsToTheUpdatedDrawAndPreservesTheNextClubFixture()
    {
        var save = new CareerSaveData { leagueId = "uga-top", managedClubId = "uga-00", formationId = "3-5-2" };
        CareerDevelopmentSystem.Normalize(save);
        // Nominate the same reserve keeper for country and club. His club fatigue
        // must be ignored on international duty and restored for the league.
        var keeper = CareerTransferSystem.GetSquad(save, save.managedClubId)
            .Last(p => p.Position == PlayerPosition.Goalkeeper);
        save.nextStarterId = keeper.Id;
        CareerFitnessSystem.AddLoad(save, CareerDevelopmentSystem.Find(save, keeper.Id), 15);
        var pool = CareerNationalSelection.Pool(save, "uga");
        save.nations.starters = CareerNationalSelection.Lineup(pool).Select(p => p.Id).ToArray();
        save.nations.starters[0] = keeper.Id;
        Assert.IsTrue(CareerSaveSystem.Save(save));
        var preview = CareerNationalMatch.Prepare(save);
        Assert.IsNotNull(preview);

        root = new GameObject("Nations Cup test hub");
        var hub = root.AddComponent<CareerHubManager>();
        hub.OpenNationsCup();
        hub.KickOffNational();
        var match = root.GetComponent<MatchManager3D>();
        Assert.IsNotNull(match);
        Assert.IsFalse(hub.enabled);
        var players = root.GetComponentsInChildren<FootballPlayerController>();
        Assert.AreEqual(22, players.Length);
        CheckLineup(players, 1, preview.HomeXI);
        CheckLineup(players, -1, preview.AwayXI);
        var nationalKeeper = players.Single(p => p.TeamId == 1 && p.IsGoalkeeper);
        Assert.AreEqual(keeper.Name, nationalKeeper.name);
        Assert.AreEqual(1f, nationalKeeper.Stamina01);

        // End the fixture at 0–0 after kickoff, without waiting through both halves.
        yield return FinishAtKickoff(match);
        Assert.IsTrue(hub.enabled);
        Assert.IsEmpty(root.GetComponents<MatchManager3D>());
        var loaded = CareerSaveSystem.Load();
        Assert.IsNotNull(loaded);
        var result = loaded.nations.results.Single();
        Assert.IsFalse(result.simulated);
        Assert.AreEqual(preview.Away.CountryId, result.opponentId);
        Assert.AreEqual(preview.Penalties.UserScore, result.pensFor);
        Assert.AreEqual(preview.Penalties.OpponentScore, result.pensAgainst);
        Assert.AreEqual(1, loaded.matchweek);
        Assert.AreEqual(0, loaded.played);
        Assert.IsEmpty(loaded.matchReports);
        Assert.AreEqual(keeper.Id, loaded.nextStarterId);

        // Read the hub's draw directly. Rebuilding it from the save would hide a stale bracket on screen.
        var field = typeof(CareerHubManager).GetField("nationalDraw", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        var draw = (NationalTie[][])field.GetValue(hub);
        Assert.IsNotNull(draw, "The hub should return to the Nations Cup");
        Assert.AreEqual(result.Score, draw[0][0].Result.Score);
        hub.SendMessage("CloseNationsCup", SendMessageOptions.RequireReceiver);
        hub.SendMessage("StartQuickMatch", SendMessageOptions.RequireReceiver);
        Assert.IsNotNull(root.GetComponent<MatchManager3D>());
        var squad = CareerTransferSystem.GetSquad(loaded, loaded.managedClubId);
        players = root.GetComponentsInChildren<FootballPlayerController>();
        CheckLineup(players, 1, CareerLineup.Select(squad, loaded.formationId, loaded.nextStarterId));
        var clubKeeper = players.Single(p => p.TeamId == 1 && p.IsGoalkeeper);
        Assert.AreEqual(keeper.Name, clubKeeper.name);
        Assert.That(clubKeeper.Stamina01, Is.EqualTo(.85f).Within(.0001f));
    }

    private static void CheckLineup(FootballPlayerController[] players, int side, WorldPlayer[] expected)
    {
        var actual = players.Where(p => p.TeamId == side).OrderBy(p => p.ShirtNumber);
        CollectionAssert.AreEqual(expected.OrderBy(p => p.ShirtNumber).Select(p => (p.ShirtNumber, p.Name)),
            actual.Select(p => (p.ShirtNumber, p.name)));
    }
}
