#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class KitchenRoundTests
{
    class Hand : XRBaseInteractor { }
    class Actor : MealPresentation
    {
        public Action<string> done;
        public bool accepted = true, synchronous;
        public int starts, cancels;
        public override bool TryPlay(PlateResult result, Action<string> callback)
        {
            starts++;
            done = callback;
            if (synchronous) done("Dinner!");
            return accepted;
        }
        public override void Cancel() { cancels++; done?.Invoke("Late"); }
    }

    PanTestRig rig;
    KitchenRound round;
    Actor actor;
    ServingStationView view;
    int served;
    PlateResult outcome;
    bool tutorialBefore, wakeBefore;

    void Set(string field, object value) =>
        typeof(KitchenRound).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(round, value);

    bool Visible => view.Retry.gameObject.activeInHierarchy;
    Text Subtitle => view.transform.Find("Rezultat/Emma subtitle").GetComponent<Text>();
    void Ring() => view.Bell.selectEntered.Invoke(null);

    [SetUp]
    public void Setup()
    {
        tutorialBefore = TutorialSession.StartInTutorial;
        wakeBefore = TutorialSession.WakeUpOnEntry;
        TutorialSession.WakeUpOnEntry = TutorialSession.StartInTutorial = false;
        served = 0;
        rig = new PanTestRig(Vector3.right * 5);
        var go = rig.Track(new GameObject("Test round"));
        round = go.AddComponent<KitchenRound>();
        // NUnit may yield a frame between SetUp and the test configuring the session.
        round.enabled = false;
        actor = go.AddComponent<Actor>();
        Set("presentation", actor);
        Set("plate", rig.Track(new GameObject("Plate")).AddComponent<ServingPlate>());
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Kitchen/ServingStation.prefab");
        Set("stationPrefab", prefab.GetComponent<ServingStationView>());
        round.OnMealServed += result => { served++; outcome = result; };
    }

    [TearDown]
    public void Cleanup()
    {
        TutorialSession.StartInTutorial = tutorialBefore;
        TutorialSession.WakeUpOnEntry = wakeBefore;
        rig.Dispose();
    }

    IEnumerator Begin()
    {
        round.enabled = true;
        yield return null;
        view = round.GetComponentInChildren<ServingStationView>();
        Assert.IsTrue(round.IsRunning);
        Assert.IsFalse(Visible);
    }

    [UnityTest]
    public IEnumerator RingTwiceThenCompleteOnce()
    {
        yield return Begin();
        Ring();
        Ring();
        Assert.AreEqual(1, served);
        Assert.AreEqual(1, actor.starts);
        Assert.IsFalse(outcome.TimedOut);
        Assert.IsFalse(Visible);
        Assert.AreEqual(0, round.SecondsLeft);
        actor.done("Great!");
        actor.done("Duplicate");
        Assert.IsTrue(Visible);
        Assert.IsTrue(view.MainMenu.IsInteractable());
        Assert.AreEqual("Great!", Subtitle.text);
        StringAssert.Contains("10:00", view.transform.Find("Rezultat/Motive").GetComponent<Text>().text);
    }

    [UnityTest]
    public IEnumerator ClosedTutorialSkipsActor()
    {
        TutorialSession.StartInTutorial = true;
        yield return Begin();
        TutorialSession.StartInTutorial = false;
        Ring();
        Assert.AreEqual(0, actor.starts);
        Assert.AreEqual(1, served);
        Assert.IsTrue(Visible);
        Assert.IsFalse(Subtitle.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator MissingActorAtDeadline()
    {
        Set("presentation", null);
        yield return Begin();
        Set("deadline", Time.timeAsDouble);
        Ring();
        yield return null;
        Assert.AreEqual(1, served);
        Assert.IsTrue(outcome.TimedOut);
        Assert.IsTrue(Visible);
    }

    [UnityTest]
    public IEnumerator RefusalIsImmediate()
    {
        yield return Begin();
        actor.accepted = false;
        Ring();
        Assert.IsTrue(Visible);
        Assert.IsFalse(Subtitle.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator SynchronousCompletion()
    {
        yield return Begin();
        actor.synchronous = true;
        Ring();
        Assert.IsTrue(Visible);
        Assert.AreEqual("Dinner!", Subtitle.text);
    }

    [UnityTest]
    public IEnumerator StalledReactionIsCancelled()
    {
        yield return Begin();
        double start = Time.realtimeSinceStartupAsDouble;
        Ring();
        while (!Visible && Time.realtimeSinceStartupAsDouble < start + 10) yield return null;
        Assert.IsTrue(Visible);
        Assert.GreaterOrEqual(Time.realtimeSinceStartupAsDouble - start, 8);
        Assert.AreEqual(1, actor.cancels);
        Assert.IsFalse(Subtitle.gameObject.activeSelf);
    }

    [UnityTest]
    public IEnumerator ExpiryStopsHeatAndReleasesHeldFood()
    {
        var burner = rig.AddBurner(KnobPosition.High);
        var food = rig.AddSteakAt(Vector3.up * 0.55f);
        var manager = rig.Track(new GameObject("Manager")).AddComponent<XRInteractionManager>();
        var hand = rig.Track(new GameObject("Hand")).AddComponent<Hand>();
        hand.interactionManager = manager;
        var grab = food.gameObject.AddComponent<XRGrabInteractable>();
        grab.interactionManager = manager;
        yield return Begin();
        yield return new WaitForFixedUpdate();
        manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
        Assert.IsTrue(grab.isSelected);
        Assert.Greater(rig.Pan.CurrentHeat, 0);
        Set("deadline", Time.timeAsDouble);
        yield return null;
        yield return new WaitForFixedUpdate();
        Assert.IsTrue(outcome.TimedOut);
        Assert.AreEqual(0, outcome.IngredientCount);
        Assert.IsFalse(grab.isSelected);
        Assert.IsFalse(grab.enabled);
        Assert.IsTrue(food.GetComponent<Rigidbody>().isKinematic);
        Assert.IsFalse(burner.IsOn);
        Assert.AreEqual(0, rig.Pan.CurrentHeat);
        actor.enabled = false;
        yield return null;
        Assert.IsTrue(Visible);
    }
}
#endif
