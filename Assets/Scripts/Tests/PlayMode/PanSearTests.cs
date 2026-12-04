using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// The pan feeds heat to the food it holds, and Cookable keeps it per side: the side down on the pan cooks,
/// and after the food is flipped the other side starts. The rig's cook profile: 1 = AlmostDone, 2 = Cooked, 3 = Burned.
/// </summary>
public class PanSearTests
{
    PanTestRig m_Rig;
    Burner m_Burner;

    [SetUp]
    public void SetUp()
    {
        m_Rig = new PanTestRig(Vector3.zero);
        m_Burner = m_Rig.AddBurner(KnobPosition.High);
    }

    [TearDown]
    public void TearDown() => m_Rig.Dispose();

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    [UnityTest]
    public IEnumerator TheSideOnThePan_IsTheOneThatCooks()
    {
        var steak = m_Rig.AddSteak();

        yield return Steps(15);

        Assert.Greater(steak.HeatDownSeconds, 0.1f);
        Assert.AreEqual(0f, steak.HeatUpSeconds);
    }

    [UnityTest]
    public IEnumerator AfterFlippingTheSteak_TheOtherSideStartsAndTheFirstKeepsItsHeat()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(15);
        float firstSide = steak.HeatDownSeconds;
        Assert.Greater(firstSide, 0.1f);

        // Take it off the pan and put it back the other way up, as the player does with a hand.
        steak.transform.rotation = Quaternion.Euler(180f, 0f, 0f);
        m_Rig.Pan.Detach(steak);
        yield return Steps(15);

        Assert.Greater(steak.HeatUpSeconds, 0.1f, "The new side on the pan should cook.");
        Assert.AreEqual(firstSide, steak.HeatDownSeconds, 0.05f, "The side that is now up should not cook any more.");
    }

    [UnityTest]
    public IEnumerator OneSideBurned_WhileTheOtherIsRaw_TheFoodIsBurned()
    {
        var steak = m_Rig.AddSteak();
        steak.AddHeat(1f, 10f);   // burns the down side at once (the rig burns at 3)

        yield return Steps(4);

        Assert.AreEqual(CookState.Burned, steak.State);
        Assert.AreEqual(0f, steak.HeatUpSeconds);
        Assert.AreEqual(1, m_Rig.Pan.BurnedCount);
    }

    [UnityTest]
    public IEnumerator TheStoveOff_NoSideCooks()
    {
        m_Burner.SetPosition(KnobPosition.Off);
        var steak = m_Rig.AddSteak();

        yield return Steps(15);

        Assert.AreEqual(0f, steak.HeatDownSeconds);
        Assert.AreEqual(0f, steak.HeatUpSeconds);
    }
}
