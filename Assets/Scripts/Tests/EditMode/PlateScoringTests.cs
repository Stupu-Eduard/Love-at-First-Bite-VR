using System.Collections.Generic;
using NUnit.Framework;

public class PlateScoringTests
{
    static readonly ScoringRules Rules = new ScoringRules();

    static PlateResult Score(int alarms, params CookState[] states) =>
        PlateScoring.Compute(states, alarms, Rules);

    [Test]
    public void OneCookedSteak_Is100()
    {
        var result = Score(0, CookState.Cooked);
        Assert.AreEqual(100, result.Rating);
        Assert.AreEqual(1, result.IngredientCount);
    }

    [Test]
    public void OneBurnedSteak_Is0()
    {
        Assert.AreEqual(0, Score(0, CookState.Burned).Rating);
    }

    [TestCase(CookState.Raw, 20)]
    [TestCase(CookState.AlmostDone, 60)]
    [TestCase(CookState.Cooked, 100)]
    [TestCase(CookState.Burned, 0)]
    public void EachState_HasItsScore(CookState state, int expected)
    {
        Assert.AreEqual(expected, Score(0, state).Rating);
    }

    [Test]
    public void SeveralIngredients_AreAveraged()
    {
        var result = Score(0, CookState.Cooked, CookState.Raw);   // (100 + 20) / 2
        Assert.AreEqual(60, result.Rating);
        Assert.AreEqual(60f, result.BaseScore, 0.001f);
    }

    [Test]
    public void Average_IsRoundedToTheNearestInteger()
    {
        // (100 + 100 + 60) / 3 = 86.67
        Assert.AreEqual(87, Score(0, CookState.Cooked, CookState.Cooked, CookState.AlmostDone).Rating);
    }

    [Test]
    public void EmptyPlate_IsZero_EvenWithoutAlarms()
    {
        var result = Score(0);
        Assert.AreEqual(0, result.Rating);
        Assert.AreEqual(0, result.IngredientCount);
    }

    [Test]
    public void EmptyPlate_IsZero_AndReportsTheAlarms()
    {
        var result = Score(2);
        Assert.AreEqual(0, result.Rating);
        Assert.AreEqual(2, result.AlarmCount);
    }

    [Test]
    public void NullStates_AreTreatedAsAnEmptyPlate()
    {
        Assert.AreEqual(0, PlateScoring.Compute(null, 1, Rules).Rating);
    }

    [Test]
    public void EachAlarm_TakesOffThePenalty()
    {
        Assert.AreEqual(85, Score(1, CookState.Cooked).Rating);
        Assert.AreEqual(70, Score(2, CookState.Cooked).Rating);
        Assert.AreEqual(2, Score(2, CookState.Cooked).AlarmCount);
    }

    [Test]
    public void Rating_NeverGoesBelowZero()
    {
        Assert.AreEqual(0, Score(50, CookState.Cooked).Rating);
        Assert.AreEqual(0, Score(1, CookState.Burned).Rating);
    }

    [Test]
    public void NegativeAlarmCount_IsIgnored()
    {
        var result = Score(-3, CookState.Cooked);
        Assert.AreEqual(100, result.Rating);
        Assert.AreEqual(0, result.AlarmCount);
    }

    [Test]
    public void Rating_NeverGoesAbove100()
    {
        var generous = new ScoringRules { cookedScore = 250f };
        Assert.AreEqual(100, PlateScoring.Compute(new List<CookState> { CookState.Cooked }, 0, generous).Rating);
    }

    [Test]
    public void CustomRules_AreUsed()
    {
        var rules = new ScoringRules { cookedScore = 80f, alarmPenalty = 5f };
        var result = PlateScoring.Compute(new List<CookState> { CookState.Cooked }, 2, rules);
        Assert.AreEqual(70, result.Rating);
    }

    [Test]
    public void NullRules_FallBackToTheDefaults()
    {
        Assert.AreEqual(85, PlateScoring.Compute(new List<CookState> { CookState.Cooked }, 1, null).Rating);
    }
}
