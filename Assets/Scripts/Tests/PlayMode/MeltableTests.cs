using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// PlayMode tests for Meltable (butter) and the liquid it leaves in the pan. They use the kinematic test pan from
/// PanTestRig (floor at y 0.02) and a butter block built from a cube, laid out like Butter.prefab: root at the
/// bottom, cube centered above it. Materials are left empty; only the behavior is checked.
/// </summary>
public class MeltableTests
{
    // 0.2 heat-seconds: 10 physics steps (0.02 s) on High, 20 on Low.
    const float MeltHeatSeconds = 0.2f;
    static readonly Vector3 BlockSize = new Vector3(0.06f, 0.025f, 0.04f);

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
        block.transform.localScale = BlockSize;
        block.transform.localPosition = new Vector3(0f, BlockSize.y * 0.5f, 0f);

        var meltable = root.AddComponent<Meltable>();
        meltable.Configure(block.transform, MeltHeatSeconds);
        return meltable;
    }

    // On the floor of the test pan (base top at y 0.02), inside Contents.
    Meltable MakeButterInPan() => MakeButter(m_Rig.Pan.transform.position + new Vector3(0f, 0.021f, 0f));

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    [UnityTest]
    public IEnumerator Butter_InHotPan_ShrinksAndPoursLiquid()
    {
        m_Rig.AddBurner(KnobPosition.High);
        var butter = MakeButterInPan();
        var block = butter.transform.GetChild(0);
        var start = block.localScale;

        yield return Steps(4);

        Assert.Greater(butter.Progress, 0f);
        Assert.Less(butter.Progress, 1f);
        Assert.Less(block.localScale.y, start.y, "Melting butter gets lower.");
        Assert.LessOrEqual(block.localScale.x, start.x + 1e-6f, "The block never gets wider, so it cannot push against the pan.");
        Assert.LessOrEqual(block.localScale.z, start.z + 1e-6f);

        var liquid = PanLiquid.In(m_Rig.Pan);
        Assert.IsNotNull(liquid, "The melted part goes into the pan as liquid.");
        Assert.Greater(liquid.Volume, 0f);
    }

    [UnityTest]
    public IEnumerator Butter_InPan_SticksAndFollowsThePan()
    {
        m_Rig.AddBurner(KnobPosition.Off);
        var butter = MakeButterInPan();
        yield return Steps(3);

        Assert.IsTrue(butter.IsStuck);
        var localBefore = m_Rig.Body.transform.InverseTransformPoint(butter.transform.position);

        for (int i = 0; i < 20; i++)
        {
            m_Rig.Body.MovePosition(m_Rig.Body.position + new Vector3(0.02f, 0.01f, 0f));
            yield return new WaitForFixedUpdate();
        }
        yield return Steps(5);

        var localAfter = m_Rig.Body.transform.InverseTransformPoint(butter.transform.position);
        Assert.Less(Vector3.Distance(localBefore, localAfter), 0.02f, "Stuck butter moves with the pan instead of flying out.");
    }

    [UnityTest]
    public IEnumerator Butter_OnBurnerThatIsOff_DoesNotMelt()
    {
        m_Rig.AddBurner(KnobPosition.Off);
        var butter = MakeButterInPan();

        yield return Steps(20);

        Assert.AreEqual(0f, butter.Progress);
        Assert.IsFalse(butter.IsMelted);
        Assert.IsNull(PanLiquid.In(m_Rig.Pan));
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
    public IEnumerator Butter_FullyMelted_LeavesOnlyLiquid()
    {
        m_Rig.AddBurner(KnobPosition.High);
        var butter = MakeButterInPan();
        bool melted = false;
        butter.OnMelted += () => melted = true;

        yield return Steps(14);

        Assert.IsTrue(butter.IsMelted);
        Assert.IsTrue(melted, "OnMelted must be raised.");
        Assert.AreEqual(0f, butter.FatAmount, "Once melted, the fat is counted as the pan's liquid.");
        foreach (var collider in butter.GetComponentsInChildren<Collider>())
            Assert.IsFalse(collider.enabled, "Nothing solid is left to collide.");
        foreach (var renderer in butter.GetComponentsInChildren<Renderer>())
            Assert.IsFalse(renderer.enabled, "Nothing solid is left to see.");

        var liquid = PanLiquid.In(m_Rig.Pan);
        float expected = BlockSize.x * BlockSize.y * BlockSize.z * 0.8f;
        Assert.AreEqual(expected, liquid.Volume, expected * 0.02f, "All the butter (80% yield) ends up as liquid.");
        Assert.Greater(Meltable.FatIn(m_Rig.Pan), 0.9f, "The sizzle sound still hears the fat.");
    }

    [UnityTest]
    public IEnumerator Liquid_PanTurnedOver_PoursOut_AndTheButterGoes()
    {
        m_Rig.AddBurner(KnobPosition.High);
        var butter = MakeButterInPan();
        yield return Steps(14);
        var liquid = PanLiquid.In(m_Rig.Pan);
        Assert.Greater(liquid.Volume, 0f);

        m_Rig.Body.transform.rotation = Quaternion.Euler(180f, 0f, 0f);
        yield return null; // LateUpdate spills
        yield return Steps(3);
        yield return null;

        Assert.AreEqual(0f, liquid.Volume, "Upside down, the pan holds nothing.");
        Assert.Greater(liquid.Spilled, 0f);
        Assert.IsTrue(butter == null, "With its liquid gone, the melted butter object is removed.");
    }

    [UnityTest]
    public IEnumerator Liquid_PanTiltedPastTheRim_SpillsSome()
    {
        var liquid = PanLiquid.For(m_Rig.Pan, null, null);
        liquid.Add(1e-4f, Color.yellow, m_Rig.Pan.transform.position); // 100 ml
        yield return null;
        float level = liquid.Volume;

        m_Rig.Body.transform.rotation = Quaternion.Euler(0f, 0f, 40f);
        yield return null;
        yield return null;

        Assert.Less(liquid.Volume, level, "Tilted far, part of it runs over the rim.");
        Assert.Greater(liquid.Volume, 0f, "Some stays on the low side.");
    }
}
