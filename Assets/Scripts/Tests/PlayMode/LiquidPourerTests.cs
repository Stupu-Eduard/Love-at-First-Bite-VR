using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// PlayMode tests for the oil bottle (LiquidPourer): when it pours, and that the stream fills the pan's liquid.
/// The bottle is built from code like OilBottle.prefab: a root with a LiquidFrame child at the bottom of the
/// liquid and a Spout child at the top. Holding is not required here (no XR rig), so the tests only turn the root.
/// </summary>
public class LiquidPourerTests
{
    const float BodyRadius = 0.03f;
    const float BodyHeight = 0.17f;

    PanTestRig m_Rig;

    [SetUp]
    public void SetUp() => m_Rig = new PanTestRig(Vector3.zero);

    [TearDown]
    public void TearDown() => m_Rig.Dispose();

    LiquidPourer MakeBottle(Vector3 position, Quaternion rotation, float fill)
    {
        var root = m_Rig.Track(new GameObject("TestBottle"));
        root.transform.SetPositionAndRotation(position, rotation);

        var frame = new GameObject("LiquidFrame");
        frame.transform.SetParent(root.transform, false);
        frame.transform.localPosition = new Vector3(0f, 0.005f, 0f);

        var spout = new GameObject("Spout");
        spout.transform.SetParent(root.transform, false);
        spout.transform.localPosition = new Vector3(0f, 0.27f, 0f);

        var stream = spout.AddComponent<ParticleSystem>();
        LiquidPourer.SetUpStream(stream, null);
        var pourer = spout.AddComponent<LiquidPourer>();
        pourer.Configure(frame.transform, BodyRadius, BodyHeight, fill, new Color(0.86f, 0.68f, 0.16f, 0.5f), onlyWhenHeld: false);
        return pourer;
    }

    [UnityTest]
    public IEnumerator Upright_DoesNotPour()
    {
        var bottle = MakeBottle(new Vector3(0f, 0.5f, 0f), Quaternion.identity, 0.9f);
        float start = bottle.Volume;

        yield return new WaitForSeconds(0.5f);

        Assert.AreEqual(0f, bottle.CurrentFlow);
        Assert.AreEqual(start, bottle.Volume);
    }

    [UnityTest]
    public IEnumerator AlmostEmpty_OnItsSide_DoesNotPour_ButUpsideDownDoes()
    {
        // A tenth full, lying down: the oil lies along the low side, below the spout in the middle.
        var bottle = MakeBottle(new Vector3(0f, 0.5f, 3f), Quaternion.Euler(0f, 0f, 90f), 0.1f);
        yield return new WaitForSeconds(0.3f);
        Assert.AreEqual(0f, bottle.CurrentFlow, "Nearly empty, it has to be turned further to pour.");

        bottle.transform.parent.rotation = Quaternion.Euler(180f, 0f, 0f);
        yield return new WaitForSeconds(0.3f);
        Assert.Greater(bottle.CurrentFlow, 0f);
    }

    [UnityTest]
    public IEnumerator UpsideDownOverThePan_FillsThePanWithOil()
    {
        // Spout 0.27 m below the upside-down root, so about 0.15 m above the pan floor.
        var bottle = MakeBottle(new Vector3(0f, 0.44f, 0f), Quaternion.Euler(180f, 0f, 0f), 0.9f);
        float start = bottle.Volume;

        yield return new WaitForSeconds(1.5f);

        Assert.Less(bottle.Volume, start, "The bottle empties as it pours.");
        Assert.LessOrEqual(bottle.CurrentFlow, bottle.MaxFlow);

        var liquid = PanLiquid.In(m_Rig.Pan);
        Assert.IsNotNull(liquid, "The stream must reach the pan.");
        Assert.Greater(liquid.Volume, 0f);
        Assert.AreEqual(bottle.DeliveredToPans, liquid.Volume + liquid.Spilled, 1e-7f, "What reaches the pan is what the pan gets.");
        Assert.LessOrEqual(liquid.Volume, start - bottle.Volume + 1e-7f, "The pan never gets more than left the bottle.");
    }
}
