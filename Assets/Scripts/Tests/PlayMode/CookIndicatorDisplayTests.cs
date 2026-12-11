using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class CookIndicatorDisplayTests
{
    PanTestRig m_Rig;
    CookIndicatorDisplay m_Display;

    [SetUp]
    public void SetUp()
    {
        m_Rig = new PanTestRig(Vector3.zero);
        // Made directly, not through InstallAll, so a display from the previous test that is still being destroyed is not reused.
        m_Display = m_Rig.Track(new GameObject("TestCookIndicators")).AddComponent<CookIndicatorDisplay>();
    }

    [TearDown]
    public void TearDown() => m_Rig.Dispose();

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
        yield return null; // let LateUpdate run
    }

    [Test]
    public void InstallAll_ReusesTheDisplayThatIsThere()
    {
        Assert.AreSame(m_Display, CookIndicatorDisplay.InstallAll());
    }

    [UnityTest]
    public IEnumerator StuckIngredient_GetsABarAboveIt()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(3);

        Assert.IsTrue(m_Rig.Pan.IsStuck(steak));
        var bar = m_Display.BarFor(steak);
        Assert.IsNotNull(bar);
        Assert.IsTrue(bar.gameObject.activeSelf);
        Assert.Greater(bar.transform.position.y, steak.transform.position.y);
    }

    [UnityTest]
    public IEnumerator EachIngredient_GetsItsOwnBar_AndBarsDoNotOverlap()
    {
        var a = m_Rig.AddSteak();
        var b = m_Rig.AddSteakAt(m_Rig.Pan.transform.position + PanTestRig.InsideOffset + new Vector3(0.02f, 0f, 0f));
        yield return Steps(3);

        Assert.AreEqual(2, m_Display.BarCount);
        var barA = m_Display.BarFor(a);
        var barB = m_Display.BarFor(b);
        Assert.AreNotSame(barA, barB);

        // The test scene has no camera, so "across" is world X. Close bars must be side by side or stacked.
        float dx = Mathf.Abs(barA.transform.position.x - barB.transform.position.x);
        float dy = Mathf.Abs(barA.transform.position.y - barB.transform.position.y);
        Assert.IsTrue(dx >= CookIndicatorBar.Width || dy >= CookIndicatorBar.TotalHeight(true),
            $"bars overlap (dx {dx}, dy {dy})");
    }

    [UnityTest]
    public IEnumerator IngredientOutsideThePan_HasNoBar()
    {
        var steak = m_Rig.AddSteakAt(new Vector3(2f, 0.07f, 0f));
        yield return Steps(3);

        Assert.IsNull(m_Display.BarFor(steak));
        Assert.AreEqual(0, m_Display.BarCount);
    }

    [UnityTest]
    public IEnumerator Detached_IngredientLosesItsBar()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(3);
        Assert.IsNotNull(m_Display.BarFor(steak));

        m_Rig.Pan.Detach(steak);
        // Moved through the body: a transform change reaches the physics only at the next sync, and the pan would stick it again.
        steak.GetComponent<Rigidbody>().position = new Vector3(2f, 0.07f, 0f);
        yield return Steps(2);

        Assert.IsNull(m_Display.BarFor(steak));
    }

    [UnityTest]
    public IEnumerator DestroyedIngredient_LosesItsBar()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(3);
        Assert.AreEqual(1, m_Display.BarCount);

        Object.Destroy(steak.gameObject);
        yield return Steps(1);

        Assert.AreEqual(0, m_Display.BarCount);
    }

    [UnityTest]
    public IEnumerator Marker_MovesWithHeat_AndBurnedIsReported()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(3);
        var bar = m_Display.BarFor(steak);
        Assert.AreEqual(0f, bar.MarkerPosition, 1e-4f);

        steak.AddHeat(1f, 2f); // cooked (rig profile: 1 / 2 / 3)
        yield return null;
        float cooked = bar.MarkerPosition;
        Assert.Greater(cooked, 0f);

        steak.AddHeat(1f, 5f);
        yield return null;
        Assert.Greater(bar.MarkerPosition, cooked);
        Assert.AreEqual(CookCue.Burned, bar.Cue);
    }

    [UnityTest]
    public IEnumerator PanSideCooked_AsksToFlip()
    {
        var steak = m_Rig.AddSteak();
        yield return Steps(3);

        steak.AddHeat(1f, 2f); // all heat on the side facing down
        yield return null;

        Assert.IsTrue((m_Display.BarFor(steak).Cue & CookCue.Flip) != 0);
    }
}
