using System;
using System.Collections.Generic;
using LoveAtFirstBite.Slicing;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Guided tutorial that runs on top of the real kitchen scene and walks the player through one full
/// recipe: a buttered, seasoned steak served on a plate.
///
/// Each step names one concrete action and advances on its own when the game detects that action.
/// There is no Next button; Skip ends the tutorial. The panel floats in the top-left corner of the
/// view so it never covers what the player is doing, and a halo marks the object the step is about.
///
/// It only activates when TutorialSession.StartInTutorial is true (set by the menu's Tutorial button),
/// so Play Game loads the exact same scene with the tutorial dormant.
///
/// The editor builder (Tools > Love at First Bite > Build Tutorial) fills in the steps and references.
/// </summary>
public class TutorialManager : MonoBehaviour
{
    /// <summary>The concrete action that finishes a step.</summary>
    public enum Trigger
    {
        SteakGrabbed,       // the player holds a steak
        SteakSliced,        // a steak has been cut at least once
        PanOnBurner,        // a pan is snapped onto a burner zone
        PanHeated,          // the burner under the pan is on (pan gets heat)
        ButterMelted,       // a piece of butter melted in the pan
        SteakInPan,         // a steak is stuck in the pan
        SteakSeasoned,      // a steak carries both salt and pepper specks
        SteakCooked,        // a steak reached Cooked
        BurnersOff,         // every burner is off
        CookedSteakOnPlate  // a cooked steak rests on a plate
    }

    [Serializable]
    public class Step
    {
        [TextArea] public string Text = "";
        public Trigger Trigger = Trigger.SteakGrabbed;
        [Tooltip("Scene object the halo points at. Optional.")]
        public Transform Target;
    }

    [Header("Steps (filled by the builder)")]
    [SerializeField] List<Step> m_Steps = new List<Step>();

    [Header("UI (filled by the builder)")]
    [SerializeField] Canvas m_Canvas;
    [SerializeField] TextMeshProUGUI m_StepText;
    [SerializeField] TextMeshProUGUI m_ProgressText;
    [SerializeField] GameObject m_Legend;          // the 4-colour cook-state guide
    [SerializeField] TutorialHighlighter m_Highlighter;

    [Header("Text")]
    [SerializeField, TextArea] string m_BurnedHint =
        "That steak burned! Take another piece from the fridge and put it in the pan.";
    [SerializeField, TextArea] string m_DoneText =
        "You cooked a steak with butter, salt and pepper. Enjoy!";
    [SerializeField] float m_DoneSeconds = 8f;

    [Header("Placement (offset from the head, in metres)")]
    [SerializeField] Transform m_Camera;
    [SerializeField] float m_Distance = 1.0f;
    [SerializeField] float m_Left = 0.42f;
    [SerializeField] float m_Up = 0.24f;
    [SerializeField] float m_Follow = 6f;

    int m_Index = -1;
    bool m_Active;
    bool m_Done;
    float m_DoneAt;
    bool m_ShowingBurnedHint;
    Quaternion m_SmoothedRotation = Quaternion.identity;
    bool m_HasRotation;

    Burner[] m_Burners;
    ServingPlate m_ServingPlate;
    bool m_HintVisible;

    /// <summary>The recipe steps, in order.</summary>
    public IReadOnlyList<Step> Steps => m_Steps;

    /// <summary>True while the guided tutorial runs (not in normal play, not after it ended).</summary>
    public bool IsRunning => m_Active;

    /// <summary>True while a hint from <see cref="HintSystem"/> is on screen.</summary>
    public bool IsHintVisible => m_HintVisible;

    /// <summary>Whether the action of a step has happened. Works in normal play too.</summary>
    public bool CheckTrigger(Trigger trigger)
    {
        if (m_Burners == null) m_Burners = FindObjectsByType<Burner>(FindObjectsSortMode.None);
        if (m_ServingPlate == null) m_ServingPlate = FindFirstObjectByType<ServingPlate>();
        return IsComplete(trigger);
    }

    /// <summary>
    /// Normal play only: shows one tip in the tutorial panel, with the halo on <paramref name="target"/>.
    /// Ignored while the guided tutorial runs.
    /// </summary>
    public void ShowHint(string text, Transform target, bool showLegend = false)
    {
        if (m_Active) return;
        if (Camera.main != null) m_Camera = Camera.main.transform;

        m_HintVisible = true;
        m_HasRotation = false;
        enabled = true;
        if (m_Canvas != null) m_Canvas.gameObject.SetActive(true);
        if (m_StepText != null) m_StepText.text = text;
        if (m_ProgressText != null) m_ProgressText.text = "SFAT";
        if (m_Legend != null) m_Legend.SetActive(showLegend);
        if (m_Highlighter != null) m_Highlighter.Show(target);
        PlacePanel();
    }

    /// <summary>Hides the hint shown by <see cref="ShowHint"/>.</summary>
    public void HideHint()
    {
        if (m_Active || !m_HintVisible) return;
        m_HintVisible = false;
        if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        if (m_Highlighter != null) m_Highlighter.Hide();
        enabled = false;
    }

    /// <summary>Called by the builder to wire references without the Inspector.</summary>
    public void Configure(List<Step> steps, Canvas canvas, TextMeshProUGUI stepText,
        TextMeshProUGUI progressText, GameObject legend, TutorialHighlighter highlighter, Transform cam)
    {
        m_Steps = steps;
        m_Canvas = canvas;
        m_StepText = stepText;
        m_ProgressText = progressText;
        m_Legend = legend;
        m_Highlighter = highlighter;
        m_Camera = cam;
    }

    void Start()
    {
        m_Active = TutorialSession.StartInTutorial;
        if (!m_Active)
        {
            // Normal play: keep the whole overlay out of the way.
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
            if (m_Highlighter != null) m_Highlighter.Hide();
            enabled = false;
            return;
        }

        if (Camera.main != null) m_Camera = Camera.main.transform; // the camera actually rendering
        m_ServingPlate = FindFirstObjectByType<ServingPlate>();
        m_Burners = FindObjectsByType<Burner>(FindObjectsSortMode.None);

        if (m_Canvas != null) m_Canvas.gameObject.SetActive(true);
        GoTo(0);
    }

    void Update()
    {
        if (!m_Active)
        {
            if (m_HintVisible) PlacePanel();
            return;
        }

        PlacePanel();

        if (m_Done)
        {
            if (Time.time - m_DoneAt >= m_DoneSeconds) Finish();
            return;
        }

        if (m_Index < 0 || m_Index >= m_Steps.Count) return;
        var step = m_Steps[m_Index];
        if (IsComplete(step.Trigger)) { GoTo(m_Index + 1); return; }

        // While the steak is cooking, warn when it burns instead of leaving the player stuck.
        bool burned = step.Trigger == Trigger.SteakCooked && AnySteakInPanBurned();
        if (burned != m_ShowingBurnedHint && m_StepText != null)
        {
            m_StepText.text = burned ? m_BurnedHint : step.Text;
            m_ShowingBurnedHint = burned;
        }

        // Cutting step: once a steak lies on the board the marker has done its job, so hide it and
        // keep the board clear while the player cuts.
        if (step.Trigger == Trigger.SteakSliced && m_Highlighter != null && step.Target != null)
        {
            bool onBoard = AnySteak(c => IsOnTopOf(c, step.Target));
            if (onBoard && m_Highlighter.gameObject.activeSelf) m_Highlighter.Hide();
            else if (!onBoard && !m_Highlighter.gameObject.activeSelf) m_Highlighter.Show(step.Target);
        }
    }

    // --- flow ---

    /// <summary>Hooked to the Skip button. Jumps to the next tip without waiting for the action.</summary>
    public void Skip()
    {
        if (!m_Active)
        {
            HideHint(); // in normal play the Skip button closes the hint
            return;
        }
        if (m_Done) return;
        GoTo(m_Index + 1);
    }

    /// <summary>Ends the tutorial and hides the panel.</summary>
    public void Finish()
    {
        m_Active = false;
        m_HintVisible = false;
        TutorialSession.StartInTutorial = false;
        if (m_Highlighter != null) m_Highlighter.Hide();
        if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        enabled = false;
    }

    void GoTo(int index)
    {
        m_Index = index;
        m_ShowingBurnedHint = false;

        if (m_Index >= m_Steps.Count)
        {
            m_Done = true;
            m_DoneAt = Time.time;
            if (m_StepText != null) m_StepText.text = m_DoneText;
            if (m_ProgressText != null) m_ProgressText.text = "DONE";
            if (m_Legend != null) m_Legend.SetActive(false);
            if (m_Highlighter != null) m_Highlighter.Hide();
            return;
        }

        var step = m_Steps[m_Index];
        if (m_StepText != null) m_StepText.text = step.Text;
        if (m_ProgressText != null) m_ProgressText.text = $"{m_Index + 1}/{m_Steps.Count}";
        if (m_Legend != null) m_Legend.SetActive(step.Trigger == Trigger.SteakCooked);
        if (m_Highlighter != null) m_Highlighter.Show(step.Target);
    }

    // --- completion checks ---

    bool IsComplete(Trigger trigger)
    {
        switch (trigger)
        {
            case Trigger.SteakGrabbed: return AnySteak(IsHeld);
            case Trigger.SteakSliced: return AnySteak(IsSliced);
            case Trigger.PanOnBurner: return AnyPanOnBurner();
            case Trigger.PanHeated: return AnyPan(p => p.CurrentHeat > 0f);
            case Trigger.ButterMelted: return AnyButterMelted();
            case Trigger.SteakInPan: return AnySteak(IsInPan);
            case Trigger.SteakSeasoned: return AnySteak(HasSaltAndPepper);
            case Trigger.SteakCooked: return AnySteak(c => c.ServingState == CookState.Cooked);
            case Trigger.BurnersOff: return AllBurnersOff();
            case Trigger.CookedSteakOnPlate:
                if (m_ServingPlate != null) return m_ServingPlate.Read().SteakReady;
                return AnySteak(c => c.ServingState == CookState.Cooked && IsOnPlate(c));
            default: return false;
        }
    }

    static bool AnySteak(Func<Cookable, bool> test)
    {
        foreach (var c in FindObjectsByType<Cookable>(FindObjectsSortMode.None))
            if (c != null && c.Kind == IngredientKind.Steak && test(c)) return true;
        return false;
    }

    static bool AnyPan(Func<Pan, bool> test)
    {
        var pans = Pan.Active;
        for (int i = 0; i < pans.Count; i++)
            if (pans[i] != null && test(pans[i])) return true;
        return false;
    }

    static bool IsHeld(Cookable c)
    {
        var grab = c.GetComponent<XRBaseInteractable>();
        return grab != null && grab.isSelected;
    }

    static bool IsSliced(Cookable c)
    {
        var s = c.GetComponent<Sliceable>();
        return s != null && s.cutsSoFar > 0;
    }

    static bool IsInPan(Cookable c) => AnyPan(p => p.IsStuck(c));

    static bool AnyPanOnBurner()
    {
        foreach (var snap in FindObjectsByType<PanSnap>(FindObjectsSortMode.None))
            if (snap != null && snap.SnappedZone != null) return true;
        return false;
    }

    static bool AnyButterMelted()
    {
        foreach (var m in FindObjectsByType<Meltable>(FindObjectsSortMode.None))
            if (m != null && m.IsMelted) return true;
        return false;
    }

    // Salt and pepper leave specks with different materials, so two distinct materials means both.
    static bool HasSaltAndPepper(Cookable c)
    {
        var container = c.transform.Find(SeasoningSpecks.ContainerName);
        if (container == null) return false;
        Material first = null;
        foreach (Transform speck in container)
        {
            var r = speck.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) continue;
            if (first == null) first = r.sharedMaterial;
            else if (r.sharedMaterial != first) return true;
        }
        return false;
    }

    bool AllBurnersOff()
    {
        if (m_Burners == null || m_Burners.Length == 0) return true;
        foreach (var b in m_Burners) if (b != null && b.IsOn) return false;
        return true;
    }

    static bool AnySteakInPanBurned() => AnySteak(c => c.State == CookState.Burned && IsInPan(c));

    // The steak's center sits within a plate's footprint, at most 15 cm above it.
    static bool IsOnPlate(Cookable c)
    {
        foreach (var col in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (col == null || col.isTrigger) continue;
            if (col.gameObject.name.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (IsAbove(c.transform.position, col.bounds)) return true;
        }
        return false;
    }

    // The steak's center sits within the footprint of one of the target's solid colliders.
    static bool IsOnTopOf(Cookable c, Transform target)
    {
        if (IsHeld(c)) return false;
        foreach (var col in target.GetComponentsInChildren<Collider>())
            if (col != null && !col.isTrigger && IsAbove(c.transform.position, col.bounds)) return true;
        return false;
    }

    static bool IsAbove(Vector3 p, Bounds b) =>
        p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z &&
        p.y >= b.min.y && p.y <= b.max.y + 0.15f;

    // --- panel placement ---

    // Keeps the panel in the top-left of the view. The offset follows the head with a little lag so
    // the text doesn't jitter, and the panel always faces the eye.
    void PlacePanel()
    {
        if (m_Canvas == null) return;
        if ((m_Camera == null || !m_Camera.gameObject.activeInHierarchy) && Camera.main != null)
            m_Camera = Camera.main.transform;
        if (m_Camera == null) return;

        var cam = m_Camera;
        if (!m_HasRotation) { m_SmoothedRotation = cam.rotation; m_HasRotation = true; }
        m_SmoothedRotation = Quaternion.Slerp(m_SmoothedRotation, cam.rotation, Time.deltaTime * m_Follow);

        var offset = new Vector3(-m_Left, m_Up, m_Distance);
        var ct = m_Canvas.transform;
        ct.position = cam.position + m_SmoothedRotation * offset;
        ct.rotation = Quaternion.LookRotation(ct.position - cam.position, m_SmoothedRotation * Vector3.up);
    }
}
