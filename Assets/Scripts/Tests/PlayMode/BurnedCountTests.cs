using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class BurnedCountTests
{
    PanTestRig m_Rig;

    [SetUp]
    public void SetUp() => m_Rig = new PanTestRig(Vector3.zero);

    [TearDown]
    public void TearDown() => m_Rig.Dispose();

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    [UnityTest]
    public IEnumerator BurnedSteak_InThePan_IsCounted()
    {
        var steak = m_Rig.AddBurnedSteak();
        yield return Steps(3);

        Assert.IsTrue(m_Rig.Pan.IsStuck(steak));
        Assert.AreEqual(1, m_Rig.Pan.BurnedCount);
        Assert.AreSame(steak, m_Rig.Pan.FirstBurned);
    }

    [UnityTest]
    public IEnumerator RawSteak_InThePan_IsNotCounted()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(3);

        Assert.IsTrue(m_Rig.Pan.IsStuck(steak));
        Assert.AreEqual(0, m_Rig.Pan.BurnedCount);
        Assert.IsNull(m_Rig.Pan.FirstBurned);
    }

    [UnityTest]
    public IEnumerator SteakThatBurnsWhileStuck_IsCountedFromThatMoment()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(3);
        Assert.AreEqual(0, m_Rig.Pan.BurnedCount);

        steak.AddHeat(1f, 10f);

        Assert.AreEqual(1, m_Rig.Pan.BurnedCount);
    }

    [UnityTest]
    public IEnumerator TwoBurnedSteaks_AreBothCounted()
    {
        m_Rig.AddBurnedSteak();
        m_Rig.AddBurnedSteakAway(m_Rig.Pan.transform.position + new Vector3(0.1f, 0.07f, 0f));
        yield return Steps(3);

        Assert.AreEqual(2, m_Rig.Pan.BurnedCount);
    }

    [UnityTest]
    public IEnumerator BurnedSteak_OutsideThePan_IsNotCounted()
    {
        m_Rig.AddBurnedSteakAway(new Vector3(2f, 0.07f, 0f));
        yield return Steps(3);

        Assert.AreEqual(0, m_Rig.Pan.BurnedCount);
    }

    [UnityTest]
    public IEnumerator AfterDetach_TheBurnedSteakIsNotCounted()
    {
        var steak = m_Rig.AddBurnedSteak();
        yield return Steps(3);
        Assert.AreEqual(1, m_Rig.Pan.BurnedCount);

        m_Rig.Pan.Detach(steak);

        Assert.AreEqual(0, m_Rig.Pan.BurnedCount);
    }

    [UnityTest]
    public IEnumerator DestroyedSteak_IsNotCounted()
    {
        var steak = m_Rig.AddBurnedSteak();
        yield return Steps(3);
        Assert.AreEqual(1, m_Rig.Pan.BurnedCount);

        Object.Destroy(steak.gameObject);
        yield return null;

        Assert.AreEqual(0, m_Rig.Pan.BurnedCount);
    }
}
