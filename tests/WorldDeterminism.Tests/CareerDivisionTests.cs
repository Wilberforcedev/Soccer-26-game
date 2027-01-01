using FC2026.Core;
using FC2026.World;
using League = FC2026.Core.CareerLeagueSystem;
using Cup = FC2026.Core.CareerCupSystem;

namespace WorldDeterminism.Tests;

[Collection(nameof(CareerLineupTests))]
public sealed class CareerDivisionTests
{
    private static CareerSaveData NewCareer(bool second)
    {
        var save = new CareerSaveData
        {
            twoDivisions = true,
            leagueId = second ? "uga-d2" : "uga-top",
            managedClubId = second ? "uga-d2-04" : "uga-04"
        };
        League.EnsureStandings(save);
        return save;
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void BothDivisionsFinishBeforeTheFinalAndExchangeExactlyTwoClubs(bool lower, bool winLeague)
    {
        var save = NewCareer(lower);
        var unchanged = NewCareer(lower);
        string original = save.leagueId;
        string cup = Cup.CompetitionName(save);
        string league = League.GetLeagueName(save);
        var other = save.otherStandings[0].clubId;
        Assert.False(League.ApplyResult(save, save.managedClubId, other, 2, 0));
        Assert.False(CareerDivisions.HasHistory(save));
        for (int week = 1; week <= 30; week++)
        {
            Assert.Equal(week, save.matchweek);
            Assert.True(League.CompleteNextFixture(save, winLeague ? 2 : 0, winLeague ? 0 : 2));
            if (Cup.RoundForWeek(week) > 0)
            {
                Assert.True(save.cupPending);
                Assert.False(League.CompleteMatchweek(save, 1, 0));
                // Leave the final pending so we can capture both tables before promotion and relegation.
                if (week < 30)
                    Assert.True(League.CompleteNextFixture(save, 1, 0));
            }
            Assert.All(save.standings.Concat(save.otherStandings), row => Assert.Equal(week, row.played));
        }
        Assert.Equal(1, save.season);
        Assert.Equal(original, save.leagueId);
        Assert.Equal(4, League.GetNextFixture(save).Round);
        var top = League.GetRankedStandings(save, lower).Select(row => row.clubId).ToArray();
        var bottom = League.GetRankedStandings(save, !lower).Select(row => row.clubId).ToArray();
        Assert.True(League.CompleteNextFixture(save, 3, 1));
        Assert.Equal(2, save.season);
        Assert.Equal(winLeague ? "uga-top" : "uga-d2", save.leagueId);
        Assert.Equal(unchanged.managedClubId, save.managedClubId);
        Assert.Contains(cup + " 1", save.honours);
        Assert.Equal(winLeague, save.honours.Contains(league + " 1"));
        Assert.Equal(lower && winLeague, save.lastSeasonSummary.Contains("Promoted"));
        Assert.Equal(!lower && !winLeague, save.lastSeasonSummary.Contains("Relegated"));
        Assert.Equal(top, save.lastDivision1.Select(row => row.clubId));
        Assert.Equal(bottom, save.lastDivision2.Select(row => row.clubId));
        Assert.Equal(original, CareerDivisions.TableLeague(save, true, false).Id);
        Assert.Contains(CareerDivisions.Table(save, true, false), row => row.clubId == save.managedClubId);
        Assert.DoesNotContain(CareerDivisions.Table(save, true, true), row => row.clubId == save.managedClubId);
        Assert.Equal(top.Take(14).Concat(bottom.Take(2)).Order(),
            League.GetClubs(save, !winLeague).Select(c => c.Id).Order());
        Assert.Equal(bottom.Skip(2).Concat(top.Skip(14)).Order(),
            League.GetClubs(save, winLeague).Select(c => c.Id).Order());
        Assert.Equal(League.GetClubs(save).Select(c => c.Id).Order(), Cup.BracketOrder(save).Order());
        Assert.Equal(WorldDatabase.GetLeagueClubs(original).Select(c => c.Id),
            League.GetClubs(unchanged).Select(c => c.Id));
        Assert.All(unchanged.standings, row => Assert.Equal(0, row.played));

        // Every opponent must be played once home and once away after the exchange.
        var opponents = League.GetClubs(save).Select(c => c.Id).Where(id => id != save.managedClubId).ToHashSet();
        var matches = new HashSet<(string opponent, bool home)>();
        for (int week = 1; week <= 30; week++)
        {
            var fixture = League.GetNextFixture(save);
            Assert.Equal(CareerFixtureKind.League, fixture.Kind);
            Assert.Contains(fixture.OpponentClubId, opponents);
            Assert.True(matches.Add((fixture.OpponentClubId, fixture.UserIsHome)));
            Assert.True(League.CompleteNextFixture(save, 1, 1));
            if (save.cupPending)
                Assert.True(League.CompleteNextFixture(save, 1, 0));
        }
        Assert.Equal(30, matches.Count);
        Assert.Equal(3, save.season);
        Assert.Equal(30, CareerDivisions.Table(save, true, false).Single(row =>
            row.clubId == save.managedClubId).draws);
    }

    [Fact]
    public void DamagedSecondTableCannotPartiallyAdvanceTheActiveLeague()
    {
        var save = NewCareer(false);
        save.otherStandings[2].clubId = save.standings[2].clubId;
        Assert.False(League.CompleteNextFixture(save, 1, 0));
        Assert.Equal(1, save.matchweek);
        Assert.Equal(0, save.played);
        Assert.All(save.standings, row => Assert.Equal(0, row.played));
    }

    [Fact]
    public void ACorruptSecondTableCannotConsumeAPendingCupTie()
    {
        var save = NewCareer(true);
        for (int i = 0; i < 8; i++)
            Assert.True(League.CompleteMatchweek(save, 1, 0));
        Assert.True(save.cupPending);
        save.otherStandings[0].played--;
        Assert.False(League.CompleteNextFixture(save, 2, 1));
        Assert.True(save.cupPending);
        Assert.Equal(8, save.matchweek);
        Assert.Equal(0, Cup.PlayedRounds(save));
        save.otherStandings[0].played++;
        Assert.True(League.CompleteNextFixture(save, 2, 1));
        Assert.Equal(9, save.matchweek);
    }

    [Fact]
    public void StableTieBreaksUseGoalDifferenceThenGoalsForThenOrdinalClubName()
    {
        var save = NewCareer(true);
        var rows = save.standings;
        for (int i = 0; i < 4; i++)
            rows[i].wins = 1;
        rows[0].goalsFor = 2;
        rows[1].goalsFor = 5;
        rows[1].goalsAgainst = 3;
        rows[2].goalsFor = 5;
        rows[2].goalsAgainst = 3;
        rows[3].goalsFor = 3;
        var tied = new[] { rows[1], rows[2] }.OrderBy(row => League.GetClubName(row.clubId),
            StringComparer.Ordinal);
        Assert.Equal(new[] { rows[3] }.Concat(tied).Append(rows[0]),
            League.GetRankedStandings(save).Take(4));
    }
}
