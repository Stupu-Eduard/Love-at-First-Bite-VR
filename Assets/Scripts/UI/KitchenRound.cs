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
    [SerializeField] MealPresentation presentation;

    enum Phase { WaitingForInvitation, Cooking, Resolving, Reacting, Results, Loading }
    Phase phase;
    ServingStationView view;
    double deadline, nextPlateRead;
    double reactionDeadline;
    bool startedInTutorial;
    PlateResult result;
    int savedSeconds;
    int lastSecond = -1;
    public event Action<PlateResult> OnMealServed;

    /// <summary>True while the 10-minute timer runs (after the wake-up invitation, before the meal is served).</summary>
    public bool IsRunning => phase == Phase.Cooking;

    /// <summary>Seconds left until the deadline while running, 0 otherwise. Read-only; used by RoundMusic.</summary>
    public float SecondsLeft => IsRunning ? Mathf.Max(0f, (float)(deadline - Time.timeAsDouble)) : 0f;

    void Start()
    {
        KitchenIncidentLog.Reset();
        startedInTutorial = TutorialSession.StartInTutorial;
        view = Instantiate(stationPrefab, transform, false);
        view.Bell.selectEntered.AddListener(Ring);
        view.Retry.onClick.AddListener(Restart);
        view.MainMenu.onClick.AddListener(ReturnToMenu);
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
        if (phase != Phase.WaitingForInvitation) return;
        deadline = startedAt + Duration;
        phase = Phase.Cooking;
        Update();
    }

    void Update()
    {
        if (phase == Phase.Reacting && (!presentation || !presentation.isActiveAndEnabled ||
            Time.realtimeSinceStartupAsDouble >= reactionDeadline))
            ShowResults(null, true);
        if (!IsRunning) return;
        double now = Time.timeAsDouble;
        if (now >= deadline) { Finish(now, false); return; }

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

    void Ring(SelectEnterEventArgs args) => Finish(Time.timeAsDouble, true);

    void Finish(double now, bool rang)
    {
        if (!IsRunning) return;
        phase = Phase.Resolving;
        reactionDeadline = Time.realtimeSinceStartupAsDouble + 8;
        bool timedOut = now >= deadline;
        savedSeconds = timedOut ? 0 : Mathf.CeilToInt((float)(deadline - now));
        // Read before releasing grabs or freezing bodies. Both affect plate detection.
        var states = new List<CookState>();
        var order = plate.Read(states);
        var score = PlateScoring.Compute(states, KitchenIncidentLog.SmokeAlarmCount, null);
        result = new PlateResult(score, order, timedOut);
        if (rang) Sfx.PlayAt(SfxLibrary.Clink, view.Bell.transform.position, 0.85f);
        view.ShowTime(savedSeconds);
        view.ShowTicket(order);
        var tutorial = FindFirstObjectByType<TutorialManager>();
        if (tutorial != null && tutorial.enabled) tutorial.Finish();
        KitchenEndLock.Apply(gameObject.scene);
        OnMealServed?.Invoke(result);

        if (startedInTutorial || !presentation || !presentation.isActiveAndEnabled)
        {
            ShowResults(null);
            return;
        }
        phase = Phase.Reacting;
        try
        {
            if (!presentation.TryPlay(result, OnReactionFinished)) ShowResults(null, true);
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
            ShowResults(null, true);
        }
    }

    void OnReactionFinished(string subtitle)
    {
        if (this && phase == Phase.Reacting) ShowResults(subtitle);
    }

    void ShowResults(string subtitle, bool cancel = false)
    {
        if (phase != Phase.Reacting && phase != Phase.Resolving) return;
        phase = Phase.Results;
        view.ShowResult(result, savedSeconds, subtitle);
        if (cancel && presentation) presentation.Cancel();
    }

    void Restart() => Navigate(false);
    void ReturnToMenu() => Navigate(true);

    void Navigate(bool menu)
    {
        if (phase != Phase.Results) return;
        string destination = menu ? "MainMenu" : gameObject.scene.name;
        if (!Application.CanStreamedLevelBeLoaded(destination))
        {
            Debug.LogError($"Scene unavailable: {destination}", this);
            return;
        }
        phase = Phase.Loading;
        view.Retry.interactable = view.MainMenu.interactable = false;
        TutorialSession.StartInTutorial = !menu && startedInTutorial;
        TutorialSession.WakeUpOnEntry = false;
        try { SceneManager.LoadScene(destination); }
        catch (Exception error)
        {
            phase = Phase.Results;
            TutorialSession.StartInTutorial = false;
            view.Retry.interactable = view.MainMenu.interactable = true;
            Debug.LogException(error, this);
        }
    }

    void OnDestroy()
    {
        bool cancel = phase == Phase.Reacting;
        phase = Phase.Loading;
        if (cancel && presentation) presentation.Cancel();
        if (wakeUp?.Phone != null) wakeUp.Phone.InvitationDelivered -= BeginRound;
        if (view == null) return;
        view.Bell.selectEntered.RemoveListener(Ring);
        view.Retry.onClick.RemoveListener(Restart);
        view.MainMenu.onClick.RemoveListener(ReturnToMenu);
    }
}
