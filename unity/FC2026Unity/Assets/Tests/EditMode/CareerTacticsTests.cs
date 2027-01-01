using FC2026.Core;
using NUnit.Framework;

public sealed class CareerTacticsTests
{
    [TestCase("4-2-3-1", "Balanced")]
    [TestCase("4-4-2", "Attacking")]
    [TestCase("3-5-2", "Defensive")]
    public void FailedSaveRestoresThePreviousTacticsAndAllowsRetry(string formation, string style)
    {
        var save = new CareerSaveData { formationId = "4-4-2", tacticalStyle = "Balanced", nextStarterId = "reserve" };
        int attempts = 0;
        bool Persist(CareerSaveData candidate)
        {
            Assert.That(candidate.formationId, Is.EqualTo(formation));
            Assert.That(candidate.tacticalStyle, Is.EqualTo(style));
            return ++attempts == 2;
        }

        Assert.That(CareerFormationSystem.SaveTactics(save, formation, style, Persist), Is.False);
        Assert.That(save.formationId, Is.EqualTo("4-4-2"));
        Assert.That(save.tacticalStyle, Is.EqualTo("Balanced"));
        Assert.That(CareerFormationSystem.SaveTactics(save, formation, style, Persist), Is.True);
        Assert.That(save.formationId, Is.EqualTo(formation));
        Assert.That(save.tacticalStyle, Is.EqualTo(style));
        Assert.That(save.nextStarterId, Is.EqualTo("reserve"));
        // Repeating the accepted choice must succeed without a third call to Persist.
        Assert.That(CareerFormationSystem.SaveTactics(save, formation, style, Persist), Is.True);
        Assert.That(attempts, Is.EqualTo(2));
    }

    [TestCase("5-5-0", "Balanced")]
    [TestCase("4-3-3", "Unknown")]
    public void InvalidChoiceNeverReachesStorage(string formation, string style)
    {
        var save = new CareerSaveData();
        bool changed = CareerFormationSystem.SaveTactics(save, formation, style,
            _ => throw new System.Exception("Unexpected write."));
        Assert.That(changed, Is.False);
        Assert.That(save.formationId, Is.EqualTo("4-3-3"));
        Assert.That(save.tacticalStyle, Is.EqualTo("Balanced"));
    }
}
