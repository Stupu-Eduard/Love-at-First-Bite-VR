using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class SmokeEmitterTests
{
    const float Linger = 0.4f;

    PanTestRig m_Rig;
    Burner m_Burner;
    SmokeEmitter m_Emitter;
    ParticleSystem m_Particles;

    [SetUp]
    public void SetUp()
    {
        m_Rig = new PanTestRig(Vector3.zero);
        m_Rig.Pan.SmokeLingerSeconds = Linger;
        m_Burner = m_Rig.AddBurner(KnobPosition.High);

        var smoke = new GameObject("Smoke");
        smoke.transform.SetParent(m_Rig.Pan.transform, false);
        m_Particles = smoke.AddComponent<ParticleSystem>();
        var main = m_Particles.main;
        main.playOnAwake = false;

        m_Emitter = smoke.AddComponent<SmokeEmitter>();
        m_Emitter.Configure(m_Rig.Pan, m_Particles);
    }

    [TearDown]
    public void TearDown() => m_Rig.Dispose();

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    // Burned steak in the pan, stove on, smoke already coming out.
    IEnumerator StartSmoking(System.Action<Cookable> steak)
    {
        var cookable = m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;
        Assert.IsTrue(m_Emitter.IsSmoking, "Precondition: the pan must be smoking.");
        steak(cookable);
    }

    [UnityTest]
    public IEnumerator EmptyHotPan_DoesNotSmoke()
    {
        yield return Steps(3);
        yield return null;

        Assert.IsFalse(m_Emitter.IsSmoking);
        Assert.IsFalse(m_Particles.emission.enabled);
    }

    [UnityTest]
    public IEnumerator RawSteak_DoesNotSmoke()
    {
        m_Rig.AddSteak();
        yield return Steps(3);
        yield return null;

        Assert.IsFalse(m_Emitter.IsSmoking);
    }

    [UnityTest]
    public IEnumerator BurnedSteak_InAHotPan_MakesSmoke()
    {
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        Assert.IsTrue(m_Emitter.IsSmoking);
        Assert.IsTrue(m_Particles.emission.enabled);
        Assert.IsTrue(m_Particles.isPlaying);
    }

    [UnityTest]
    public IEnumerator BurnedSteak_InAColdPan_DoesNotSmoke()
    {
        m_Burner.SetPosition(KnobPosition.Off);
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        Assert.IsFalse(m_Emitter.IsSmoking);
    }

    [UnityTest]
    public IEnumerator TakingTheBurnedSteakOut_StopsTheEmissionAtOnce_ButNotTheSystem()
    {
        Cookable steak = null;
        yield return StartSmoking(s => steak = s);

        m_Rig.Pan.Detach(steak);
        yield return null;

        Assert.IsFalse(m_Emitter.IsSmoking, "Even on a hot stove.");
        Assert.IsFalse(m_Particles.emission.enabled);
        Assert.IsTrue(m_Particles.isPlaying, "Existing puffs must be allowed to fade out.");
    }

    [UnityTest]
    public IEnumerator StoveTurnedOff_SmokeLingersThenStops()
    {
        yield return StartSmoking(_ => { });

        m_Burner.SetPosition(KnobPosition.Off);
        yield return Steps(2);
        yield return null;
        Assert.IsTrue(m_Emitter.IsSmoking, "The smoke should not stop the moment the knob turns.");

        yield return new WaitForSeconds(Linger + 0.4f);

        Assert.IsFalse(m_Emitter.IsSmoking);
        Assert.IsFalse(m_Particles.emission.enabled);
        Assert.IsTrue(m_Particles.isPlaying);
    }

    [UnityTest]
    public IEnumerator PanLiftedOffTheFire_SmokeLingersThenStops()
    {
        yield return StartSmoking(_ => { });

        m_Rig.Body.MovePosition(m_Rig.Body.position + Vector3.up);
        yield return Steps(2);
        yield return null;
        Assert.IsTrue(m_Emitter.IsSmoking);

        yield return new WaitForSeconds(Linger + 0.4f);

        Assert.IsFalse(m_Emitter.IsSmoking);
    }

    [UnityTest]
    public IEnumerator StoveTurnedBackOnDuringTheLinger_KeepsSmoking()
    {
        yield return StartSmoking(_ => { });

        m_Burner.SetPosition(KnobPosition.Off);
        yield return new WaitForSeconds(Linger * 0.4f);
        m_Burner.SetPosition(KnobPosition.Low);

        yield return new WaitForSeconds(Linger + 0.4f);

        Assert.IsTrue(m_Emitter.IsSmoking);
    }
}
