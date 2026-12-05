using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Keyboard testing aid for the XR Device Simulator: while you hold the oil bottle, the salt or the pepper, press
/// <see cref="FlipKey"/> (F) to turn it upside down in the hand, so it pours; press F again to turn it back upright.
///
/// It only works when no headset is running (XRSettings.isDeviceActive is false) and a keyboard is present, and it
/// is not installed at all in Android (Quest) builds, so it never changes anything with a headset on.
/// F is not used by the simulator.
///
/// How: this is an extra grab transformer that runs after the default one (which places the object in the hand). It
/// rotates the target pose around the grip point (the attach transform), so the hand keeps holding the same spot.
/// The rotation eases in over about half a second. Letting go resets it, so the next grab starts upright.
///
/// <see cref="InstallAll"/> adds it at scene load to every grabbable that has a <see cref="SeasoningShaker"/> or a
/// <see cref="LiquidPourer"/>, and to nothing else, so no prefab or scene has to change.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable))]
public class KeyboardFlip : MonoBehaviour, IXRGrabTransformer
{
    /// <summary>The key that turns the held object over and back.</summary>
    public const Key FlipKey = Key.F;

    [Tooltip("Degrees per second while turning over or back.")]
    [SerializeField, Min(1f)] float m_TurnSpeed = 360f;

    XRGrabInteractable m_Grab;
    bool m_Registered;
    bool m_Flipped;
    float m_Angle;

    /// <summary>True when the object is (or is turning) upside down.</summary>
    public bool IsFlipped => m_Flipped;

    /// <summary>Current turn in degrees: 0 upright in the hand, 180 upside down.</summary>
    public float Angle => m_Angle;

    public bool canProcess => isActiveAndEnabled;

    // ---- Install ----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOnSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded; // stays safe with Domain Reload disabled
        SceneManager.sceneLoaded += OnSceneLoaded;
        InstallAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InstallAll();

    /// <summary>Adds the flip to every grabbable shaker and oil bottle in the loaded scenes. Returns how many were added.</summary>
    public static int InstallAll()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return 0; // headset build: keyboard testing only
#else
        int added = 0;
        foreach (var shaker in Object.FindObjectsByType<SeasoningShaker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (TryInstall(shaker)) added++;
        foreach (var pourer in Object.FindObjectsByType<LiquidPourer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (TryInstall(pourer)) added++;
        return added;
#endif
    }

    static bool TryInstall(Component part)
    {
        var grab = part.GetComponentInParent<XRGrabInteractable>(true);
        if (grab == null || grab.GetComponent<KeyboardFlip>() != null) return false;
        grab.gameObject.AddComponent<KeyboardFlip>();
        return true;
    }

    // ---- Holding ----

    void Awake() => m_Grab = GetComponent<XRGrabInteractable>();

    void OnEnable()
    {
        m_Grab.selectEntered.AddListener(OnGrabbed);
        m_Grab.selectExited.AddListener(OnReleased);
    }

    void OnDisable()
    {
        m_Grab.selectEntered.RemoveListener(OnGrabbed);
        m_Grab.selectExited.RemoveListener(OnReleased);
        ResetFlip();
    }

    // Registered on the first grab, after XRI has added its default transformer (it does so just before this event),
    // so this one runs second and only adjusts the pose the default one computed.
    void OnGrabbed(SelectEnterEventArgs args)
    {
        if (m_Registered) return;
        m_Grab.AddSingleGrabTransformer(this);
        m_Registered = true;
    }

    void OnReleased(SelectExitEventArgs args)
    {
        if (!m_Grab.isSelected) ResetFlip();
    }

    void ResetFlip()
    {
        m_Flipped = false;
        m_Angle = 0f;
    }

    /// <summary>True when keyboard testing is possible: a keyboard is there and no headset is running.</summary>
    public static bool KeyboardTestingAvailable => Keyboard.current != null && !XRSettings.isDeviceActive;

    void Update()
    {
        if (!m_Grab.isSelected) return;

        if (KeyboardTestingAvailable && Keyboard.current[FlipKey].wasPressedThisFrame) Toggle();
        m_Angle = Mathf.MoveTowards(m_Angle, m_Flipped ? 180f : 0f, m_TurnSpeed * Time.deltaTime);
    }

    /// <summary>Turns the held object over, or back upright if it is over. Same as pressing F.</summary>
    public void Toggle() => m_Flipped = !m_Flipped;

    // ---- IXRGrabTransformer ----

    public void OnLink(XRGrabInteractable grabInteractable) { }
    public void OnGrab(XRGrabInteractable grabInteractable) { }
    public void OnGrabCountChanged(XRGrabInteractable grabInteractable, Pose targetPose, Vector3 localScale) { }
    public void OnUnlink(XRGrabInteractable grabInteractable) => m_Registered = false;

    public void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
    {
        if (m_Angle <= 0f) return;
        var attach = grabInteractable.attachTransform;
        var pivot = attach != null && attach != transform ? transform.InverseTransformPoint(attach.position) : Vector3.zero;
        targetPose = TurnAround(targetPose, pivot, m_Angle);
    }

    /// <summary>
    /// The pose turned by angle degrees around the object's own X axis through the given point (object space, the
    /// grip), so that point stays where it is. 180 degrees is upside down.
    /// </summary>
    public static Pose TurnAround(Pose pose, Vector3 localPivot, float angle)
    {
        var pivotWorld = pose.position + pose.rotation * localPivot;
        var rotation = pose.rotation * Quaternion.AngleAxis(angle, Vector3.right);
        return new Pose(pivotWorld - rotation * localPivot, rotation);
    }
}
