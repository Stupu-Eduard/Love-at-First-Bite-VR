using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// PlayMode tests for Meltable (butter). They use the kinematic test pan from PanTestRig and a butter block built
/// from a cube, laid out like Butter.prefab: root at the bottom, cube centered above it.
/// </summary>
public class MeltableTests
{
    // 0.2 heat-seconds: 10 physics steps (0.02 s) on High, 20 on Low.
    const float MeltHeatSeconds = 0.2f;
    const float PuddleLifetime = 0.2f;

    PanTestRig m_Rig;

    [SetUp]
    public void SetUp() => m_Rig = new PanTestRig(Vector3.zero);

    [TearDown]
    public void TearDown() => m_Rig.Dispose();

    Meltable MakeButter(Vector3 position)
    {
        var root = m_Rig.Track(new GameObject("TestButter"));
        root.transform.position = position;

        var body = root.AddComponent<Rigidbody>();
        body.useGravity = false;

        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.transform.SetParent(root.transform, false);
        block.transform.localScale = new Vector3(0.06f, 0.025f, 0.04f);
        block.transform.localPosition = new Vector3(0f, 0.0125f, 0f);

        var meltable = root.AddComponent<Meltable>();
        meltable.Configure(block.transform, MeltHeatSeconds, PuddleLifetime);
        return meltable;
    }

    Meltable MakeButterInPan() => MakeButter(m_Rig.Pan.transform.position + new Vector3(0f, 0.03f, 0f));

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    [UnityTest]
    public IEnumerator Butter_InHotPan_MeltsAndGetsFlatter()
    {
        m_Rig.AddBurner(KnobPosition.High);
        var butter = MakeButterInPan();
        var block = butter.transform.GetChild(0);
        float startHeight = block.localScale.y;

        yield return Steps(4);

        Assert.Greater(butter.Progress, 0f);
        Assert.Less(butter.Progress, 1f);
        Assert.Less(block.localScale.y, startHeight, "Melting butter must get flatter.");
        Assert.AreSame(m_Rig.Pan, butter.CurrentPan);
    }

    [UnityTest]
    public IEnumerator Butter_OnBurnerThatIsOff_DoesNotMelt()
    {
        m_Rig.AddBurner(KnobPosition.Off);
        var butter = MakeButterInPan();

        yield return Steps(20);

        Assert.AreEqual(0f, butter.Progress);
        Assert.IsFalse(butter.IsMelted);
    }

    [UnityTest]
    public IEnumerator Butter_OutsideThePan_DoesNotMelt()
    {
        m_Rig.AddBurner(KnobPosition.High);
        var butter = MakeButter(new Vector3(1f, 0.03f, 0f));

        yield return Steps(20);

        Assert.AreEqual(0f, butter.Progress);
        Assert.IsNull(butter.CurrentPan);
    }

    [UnityTest]
    public IEnumerator Butter_OnLowHeat_MeltsSlowerThanOnHigh()
    {
        var burner = m_Rig.AddBurner(KnobPosition.Low);
        var butter = MakeButterInPan();
        yield return Steps(6);
        float low = butter.Progress;

        Assert.Greater(low, 0f);
        Assert.IsFalse(butter.IsMelted);

        burner.SetPosition(KnobPosition.High);
        float before = butter.Progress;
        yield return Steps(6);

        Assert.Greater(butter.Progress - before, low * 1.5f, "High heat must melt about twice as fast as Low.");
    }

    [UnityTest]
    public IEnumerator Butter_FullyMelted_BecomesPuddleStuckToPan_ThenDisappears()
    {
        m_Rig.AddBurner(KnobPosition.High);
        var butter = MakeButterInPan();
        bool melted = false;
        butter.OnMelted += () => melted = true;

        yield return Steps(14);

        Assert.IsTrue(butter.IsMelted);
        Assert.IsTrue(melted, "OnMelted must be raised.");
        Assert.AreSame(m_Rig.Pan.transform, butter.transform.parent, "The puddle follows the pan.");
        Assert.IsTrue(butter.GetComponent<Rigidbody>().isKinematic);
        foreach (var collider in butter.GetComponentsInChildren<Collider>())
            Assert.IsFalse(collider.enabled, "A puddle must not collide.");

        yield return Steps(15); // past the 0.2 s puddle lifetime

        Assert.IsTrue(butter == null, "The puddle must be gone after its lifetime.");
    }
}
