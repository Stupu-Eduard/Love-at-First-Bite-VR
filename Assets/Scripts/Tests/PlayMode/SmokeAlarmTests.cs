using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class SmokeAlarmTests
{
    static readonly Vector3 Far = new Vector3(5f, 0.07f, 0f);
    const float Linger = 0.4f;

    PanTestRig m_Rig;
    Burner m_Burner;
    SmokeAlarm m_Alarm;
    readonly List<GameObject> m_Extra = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        KitchenIncidentLog.Reset();
        m_Rig = new PanTestRig(Vector3.zero);
        m_Rig.Pan.SmokeLingerSeconds = Linger;
        m_Burner = m_Rig.AddBurner(KnobPosition.High);

        // No Camera in a PlayMode test scene means no AudioListener; add one so Unity does not complain.
        var listener = new GameObject("TestListener");
        listener.AddComponent<AudioListener>();
        m_Extra.Add(listener);

        m_Alarm = MakeAlarm(m_Rig.Pan);
    }

    [TearDown]
    public void TearDown()
    {
        m_Rig.Dispose();
        foreach (var go in m_Extra) if (go != null) Object.Destroy(go);
        m_Extra.Clear();
        KitchenIncidentLog.Reset();
    }

    SmokeAlarm MakeAlarm(params Pan[] pans)
    {
        var go = new GameObject("TestSmokeAlarm");
        m_Extra.Add(go);
        var source = go.AddComponent<AudioSource>();
        var alarm = go.AddComponent<SmokeAlarm>();
        alarm.Configure(pans, source, null);
        return alarm;
    }

    static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    // Takes the steak out of the pan and puts it far away, so the pan does not stick it again.
    static void TakeAway(Pan pan, Cookable steak)
    {
        pan.Detach(steak);
        MoveTo(steak, Far);
    }

    static void MoveTo(Cookable steak, Vector3 position)
    {
        var body = steak.GetComponent<Rigidbody>();
        body.linearVelocity = Vector3.zero;
        steak.transform.position = position;
        Physics.SyncTransforms();
    }

    [UnityTest]
    public IEnumerator NoBurnedFood_NoAlarm()
    {
        m_Rig.AddSteak();
        yield return Steps(3);
        yield return null;

        Assert.IsFalse(m_Alarm.IsAlarming);
        Assert.AreEqual(0, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator BurnedSteakInThePan_StartsTheAlarm_AndRecordsOneIncident()
    {
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        Assert.IsTrue(m_Alarm.IsAlarming);
        Assert.AreEqual(1, KitchenIncidentLog.SmokeAlarmCount);
        Assert.AreEqual(IngredientKind.Steak, KitchenIncidentLog.Incidents[0].Kind);
    }

    [UnityTest]
    public IEnumerator TheAlarm_DoesNotRecordAgainWhileItKeepsSounding()
    {
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;
        yield return new WaitForSeconds(0.5f);

        Assert.IsTrue(m_Alarm.IsAlarming);
        Assert.AreEqual(1, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator TakingTheBurnedSteakOut_StopsTheAlarm_ButTheIncidentStays()
    {
        var steak = m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;
        Assert.IsTrue(m_Alarm.IsAlarming);

        TakeAway(m_Rig.Pan, steak);
        yield return Steps(2);
        yield return null;

        Assert.IsFalse(m_Alarm.IsAlarming);
        Assert.IsFalse(m_Alarm.IsLampLit);
        Assert.AreEqual(1, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator PuttingItBackWithinTheWindow_SoundsAgain_ButCountsOnce()
    {
        var steak = m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        TakeAway(m_Rig.Pan, steak);
        yield return Steps(2);
        yield return null;
        Assert.IsFalse(m_Alarm.IsAlarming);

        MoveTo(steak, m_Rig.Pan.transform.position + PanTestRig.InsideOffset);
        yield return Steps(3);
        yield return null;

        Assert.IsTrue(m_Alarm.IsAlarming);
        Assert.AreEqual(1, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator PuttingItBackAfterTheWindow_CountsAgain()
    {
        var steak = m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        TakeAway(m_Rig.Pan, steak);
        yield return Steps(2);
        yield return null;

        yield return new WaitForSeconds(2.3f);   // longer than the 2 s window

        MoveTo(steak, m_Rig.Pan.transform.position + PanTestRig.InsideOffset);
        yield return Steps(3);
        yield return null;

        Assert.IsTrue(m_Alarm.IsAlarming);
        Assert.AreEqual(2, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator TwoPans_OneAlarm_UntilTheLastBurnedItemIsGone()
    {
        var second = new PanTestRig(new Vector3(0f, 0f, 3f));
        second.Pan.SmokeLingerSeconds = Linger;
        second.AddBurner(KnobPosition.High);
        var alarm = MakeAlarm(m_Rig.Pan, second.Pan);
        m_Alarm.enabled = false;   // only the two-pan alarm is under test

        var first = m_Rig.AddBurnedSteak();
        var other = second.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        Assert.IsTrue(alarm.IsAlarming);
        Assert.AreEqual(1, KitchenIncidentLog.SmokeAlarmCount, "Two burned items are still one alarm.");

        TakeAway(m_Rig.Pan, first);
        yield return Steps(2);
        yield return null;
        Assert.IsTrue(alarm.IsAlarming, "The second pan is still smoking.");

        TakeAway(second.Pan, other);
        yield return Steps(2);
        yield return null;
        Assert.IsFalse(alarm.IsAlarming);

        second.Dispose();
    }

    [UnityTest]
    public IEnumerator BurnedSteakInAPanWithoutHeat_DoesNotStartTheAlarm()
    {
        m_Burner.SetPosition(KnobPosition.Off);
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        Assert.IsFalse(m_Alarm.IsAlarming);
        Assert.AreEqual(0, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator StoveTurnedOff_TheAlarmKeepsSoundingForAWhile_ThenStops_AndTheIncidentStays()
    {
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;
        Assert.IsTrue(m_Alarm.IsAlarming);

        m_Burner.SetPosition(KnobPosition.Off);
        yield return Steps(2);
        yield return null;
        Assert.IsTrue(m_Alarm.IsAlarming, "Hot burned food still smokes for a moment.");

        yield return new WaitForSeconds(Linger + 0.4f);

        Assert.IsFalse(m_Alarm.IsAlarming);
        Assert.IsFalse(m_Alarm.IsLampLit);
        Assert.AreEqual(1, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator PanLiftedOffTheFire_StopsTheAlarmAfterTheLinger()
    {
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;
        Assert.IsTrue(m_Alarm.IsAlarming);

        m_Rig.Body.MovePosition(m_Rig.Body.position + Vector3.up);
        yield return new WaitForSeconds(Linger + 0.5f);

        Assert.IsFalse(m_Alarm.IsAlarming);
        Assert.AreEqual(1, KitchenIncidentLog.SmokeAlarmCount);
    }

    [UnityTest]
    public IEnumerator StoveTurnedBackOnWhileTheBurnedSteakIsStillThere_SoundsAgain_AndCountsAfterTheWindow()
    {
        m_Rig.AddBurnedSteak();
        yield return Steps(3);
        yield return null;

        m_Burner.SetPosition(KnobPosition.Off);
        yield return new WaitForSeconds(Linger + 0.4f);
        Assert.IsFalse(m_Alarm.IsAlarming);

        yield return new WaitForSeconds(2f);   // longer than the 2 s retrigger window since the alarm stopped
        m_Burner.SetPosition(KnobPosition.High);
        yield return Steps(3);
        yield return null;

        Assert.IsTrue(m_Alarm.IsAlarming);
        Assert.AreEqual(2, KitchenIncidentLog.SmokeAlarmCount);
    }
}
