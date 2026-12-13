using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Contextual hints in normal play: when the player makes no progress on the recipe for <see cref="StuckSeconds"/>
/// (20 s by default), the next step of the tutorial recipe is shown in the tutorial panel, with the halo on the
/// object it is about. The hint goes away as soon as that step (or any later one) is done, or with the Skip button.
///
/// Progress uses the tutorial steps and their checks (<see cref="TutorialManager.CheckTrigger"/>). It only moves
/// forward. Doing a later step first (for example putting the steak in the pan without butter) jumps past the
/// skipped ones, so optional steps do not nag. "Turn the burners off" only counts once the steak is cooked,
/// because the burners are off at the start too.
///
/// It stays quiet while the guided tutorial runs and after the round ends. No scene setup: it adds itself to the
/// TutorialManager of every loaded scene.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TutorialManager))]
public class HintSystem : MonoBehaviour
{
    [Tooltip("Seconds without progress before a hint appears.")]
    [SerializeField, Min(1f)] float m_StuckSeconds = 20f;

    [Tooltip("Seconds between progress checks. The checks search the scene, so not every frame.")]
    [SerializeField, Min(0.1f)] float m_CheckInterval = 0.5f;

    [Tooltip("Seconds a hint closed with Skip stays away before it can come back for the same step.")]
    [SerializeField, Min(0f)] float m_DismissSeconds = 20f;

    [SerializeField] string m_Prefix = "Sfat: ";

    TutorialManager m_Tutorial;
    KitchenRound m_Round;
    int m_Progress;
    float m_LastProgressTime;
    float m_NextCheck;
    bool m_Ended;
    int m_ShownStep = -1;

    public float StuckSeconds => m_StuckSeconds;

    /// <summary>Index of the next recipe step the player has to do.</summary>
    public int Progress => m_Progress;

    void Awake() => m_Tutorial = GetComponent<TutorialManager>();

    void Start()
    {
        m_LastProgressTime = Time.time;
        m_Round = FindFirstObjectByType<KitchenRound>();
        if (m_Round != null) m_Round.OnMealServed += OnRoundEnded;
    }

    void OnDestroy()
    {
        if (m_Round != null) m_Round.OnMealServed -= OnRoundEnded;
    }

    void OnRoundEnded(PlateResult result)
    {
        m_Ended = true;
        if (m_Tutorial != null) m_Tutorial.HideHint();
    }

    void Update()
    {
        if (m_Ended || m_Tutorial == null) return;

        var steps = m_Tutorial.Steps;
        if (steps == null || steps.Count == 0) return;

        // The guided tutorial shows its own steps; the stuck clock starts when it is over.
        if (m_Tutorial.IsRunning)
        {
            m_LastProgressTime = Time.time;
            return;
        }

        // Skip closed the hint: wait before showing it again.
        if (m_ShownStep >= 0 && !m_Tutorial.IsHintVisible)
        {
            m_ShownStep = -1;
            m_LastProgressTime = Time.time - m_StuckSeconds + m_DismissSeconds;
        }

        if (Time.time >= m_NextCheck)
        {
            m_NextCheck = Time.time + m_CheckInterval;
            int reached = Reached(steps);
            if (reached > m_Progress)
            {
                m_Progress = reached;
                m_LastProgressTime = Time.time;
                Hide();
            }
        }

        if (m_Progress >= steps.Count || m_ShownStep == m_Progress) return;
        if (Time.time - m_LastProgressTime < m_StuckSeconds) return;

        var step = steps[m_Progress];
        m_Tutorial.ShowHint(m_Prefix + step.Text, step.Target, step.Trigger == TutorialManager.Trigger.SteakCooked);
        m_ShownStep = m_Progress;
    }

    // Index after the latest step that is done, never lower than the current progress.
    int Reached(System.Collections.Generic.IReadOnlyList<TutorialManager.Step> steps)
    {
        for (int i = steps.Count - 1; i >= m_Progress; i--)
        {
            var trigger = steps[i].Trigger;
            if (trigger == TutorialManager.Trigger.BurnersOff && !CookedReached(steps, i)) continue;
            if (m_Tutorial.CheckTrigger(trigger)) return i + 1;
        }
        return m_Progress;
    }

    // True when the cooking step that comes before "burners off" is already behind the player.
    bool CookedReached(System.Collections.Generic.IReadOnlyList<TutorialManager.Step> steps, int burnersOffIndex)
    {
        for (int i = burnersOffIndex - 1; i >= 0; i--)
        {
            if (steps[i].Trigger == TutorialManager.Trigger.SteakCooked) return m_Progress > i;
        }
        return true;
    }

    void Hide()
    {
        if (m_ShownStep < 0) return;
        m_ShownStep = -1;
        m_Tutorial.HideHint();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOnSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded; // stays safe with Domain Reload disabled
        SceneManager.sceneLoaded += OnSceneLoaded;
        InstallAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InstallAll();

    static void InstallAll()
    {
        foreach (var tutorial in FindObjectsByType<TutorialManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tutorial.GetComponent<HintSystem>() == null) tutorial.gameObject.AddComponent<HintSystem>();
        }
    }
}
