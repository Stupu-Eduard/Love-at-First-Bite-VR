using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class KitchenRound : MonoBehaviour
{
    const double Duration = 600;
    [SerializeField] ServingPlate plate;
    [SerializeField] ServingStationView stationPrefab;

    ServingStationView view;
    double deadline, nextPlateRead;
    bool ended, restarting, startedInTutorial;
    int lastSecond = -1;
    public event Action<PlateResult> OnMealServed;

    void Start()
    {
        KitchenIncidentLog.Reset();
        startedInTutorial = TutorialSession.StartInTutorial;
        deadline = Time.timeAsDouble + Duration;
        view = Instantiate(stationPrefab, transform, false);
        view.Bell.selectEntered.AddListener(Ring);
        view.Retry.onClick.AddListener(Restart);
        Update();
    }

    void Update()
    {
        if (ended || view == null) return;
        double now = Time.timeAsDouble;
        if (now >= deadline) { Finish(true); return; }

        int seconds = Mathf.CeilToInt((float)(deadline - now));
        if (seconds != lastSecond)
        {
            view.ShowTime(seconds);
            lastSecond = seconds;
        }
        if (now < nextPlateRead) return;
        view.ShowTicket(plate.Read());
        nextPlateRead = now + 0.1;
    }

    void Ring(SelectEnterEventArgs args)
    {
        if (ended) return;
        Sfx.PlayAt(SfxLibrary.Clink, view.Bell.transform.position, 0.85f);
        Finish(Time.timeAsDouble >= deadline);
    }

    void Finish(bool timedOut)
    {
        if (ended) return;
        ended = true;
        var states = new List<CookState>();
        var order = plate.Read(states);
        int secondsLeft = timedOut ? 0 : Mathf.CeilToInt((float)(deadline - Time.timeAsDouble));
        view.ShowTime(secondsLeft);
        view.ShowTicket(order);
        var tutorial = FindFirstObjectByType<TutorialManager>();
        if (tutorial != null && tutorial.enabled) tutorial.Finish();
        var score = PlateScoring.Compute(states, KitchenIncidentLog.SmokeAlarmCount, null);
        var result = new PlateResult(score, order, timedOut);
        view.ShowResult(result, secondsLeft);
        OnMealServed?.Invoke(result);
    }

    void Restart()
    {
        if (!ended || restarting) return;
        restarting = true;
        TutorialSession.StartInTutorial = startedInTutorial;
        SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    void OnDestroy()
    {
        if (view == null) return;
        view.Bell.selectEntered.RemoveListener(Ring);
        view.Retry.onClick.RemoveListener(Restart);
    }
}
