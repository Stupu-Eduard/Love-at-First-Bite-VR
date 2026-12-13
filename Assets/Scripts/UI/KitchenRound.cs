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
    [SerializeField] BedsideWakeUp wakeUp;

    ServingStationView view;
    double deadline, nextPlateRead;
    bool running, ended, restarting, startedInTutorial;
    int lastSecond = -1;
    public event Action<PlateResult> OnMealServed;

    /// <summary>True while the 10-minute timer runs (after the wake-up invitation, before the meal is served).</summary>
    public bool IsRunning => running && !ended;

    /// <summary>Seconds left until the deadline while running, 0 otherwise. Read-only; used by RoundMusic.</summary>
    public float SecondsLeft => (running && !ended) ? Mathf.Max(0f, (float)(deadline - Time.timeAsDouble)) : 0f;

    void Start()
    {
        KitchenIncidentLog.Reset();
        startedInTutorial = TutorialSession.StartInTutorial;
        view = Instantiate(stationPrefab, transform, false);
        view.Bell.selectEntered.AddListener(Ring);
        view.Retry.onClick.AddListener(Restart);
        if (TutorialSession.WakeUpOnEntry)
        {
            TutorialSession.WakeUpOnEntry = false;
            view.ShowWaitingForInvitation();
            wakeUp.Phone.InvitationDelivered += BeginRound;
            StartCoroutine(wakeUp.Play());
        }
        else BeginRound(Time.timeAsDouble);
    }

    void BeginRound(double startedAt)
    {
        if (running) return;
        deadline = startedAt + Duration;
        running = true;
        Update();
    }

    void Update()
    {
        if (!running || ended) return;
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
        if (!running || ended) return;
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
        TutorialSession.WakeUpOnEntry = false;
        SceneManager.LoadScene(gameObject.scene.buildIndex);
    }

    void OnDestroy()
    {
        if (wakeUp?.Phone != null) wakeUp.Phone.InvitationDelivered -= BeginRound;
        if (view == null) return;
        view.Bell.selectEntered.RemoveListener(Ring);
        view.Retry.onClick.RemoveListener(Restart);
    }
}
