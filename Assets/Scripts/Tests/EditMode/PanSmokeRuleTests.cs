using NUnit.Framework;

public class PanSmokeRuleTests
{
    const float Linger = 3f;

    [Test]
    public void NothingBurned_NoSmoke_EvenWithHeat()
    {
        Assert.IsFalse(Pan.HasSmoke(0, 1f, 0f, Linger));
    }

    [Test]
    public void BurnedAndHeated_Smokes()
    {
        Assert.IsTrue(Pan.HasSmoke(1, 0.5f, float.PositiveInfinity, Linger));
        Assert.IsTrue(Pan.HasSmoke(2, 1f, 0f, Linger));
    }

    [Test]
    public void BurnedWithoutHeat_KeepsSmokingDuringTheLinger()
    {
        Assert.IsTrue(Pan.HasSmoke(1, 0f, 0.1f, Linger));
        Assert.IsTrue(Pan.HasSmoke(1, 0f, 2.99f, Linger));
    }

    [Test]
    public void BurnedWithoutHeat_StopsWhenTheLingerIsOver()
    {
        Assert.IsFalse(Pan.HasSmoke(1, 0f, 3f, Linger));
        Assert.IsFalse(Pan.HasSmoke(1, 0f, 10f, Linger));
    }

    [Test]
    public void BurnedInAPanThatWasNeverHeated_DoesNotSmoke()
    {
        Assert.IsFalse(Pan.HasSmoke(1, 0f, float.PositiveInfinity, Linger));
    }

    [Test]
    public void ZeroLinger_StopsAtOnceWhenTheHeatStops()
    {
        Assert.IsTrue(Pan.HasSmoke(1, 1f, 0f, 0f));
        Assert.IsFalse(Pan.HasSmoke(1, 0f, 0f, 0f));
    }

    [Test]
    public void TakingTheBurnedItemOut_StopsTheSmokeEvenWhileHot()
    {
        Assert.IsFalse(Pan.HasSmoke(0, 1f, 0f, Linger));
    }
}
