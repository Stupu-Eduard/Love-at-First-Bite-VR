using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Controller vibration helpers, and the installer that puts the haptic components on the scene objects:
///  - <see cref="GrabHaptics"/> on every grabbable (a short tick when it is picked up);
///  - <see cref="PanHaptics"/> on every pan (rumble while a hot pan is held, a kick when food lands in it).
/// The knife vibrates from <see cref="LoveAtFirstBite.Slicing.KnifeSlicer"/> when it cuts, the knob from
/// <see cref="Knob"/> at each step.
///
/// Nothing has to be set up in the scene: the installer runs after every scene load and also catches grabbables
/// that register later (fridge stock, sliced halves).
/// </summary>
public static class Haptics
{
    /// <summary>Vibrates the controller of one interactor. Hands and other non-controller interactors are ignored.</summary>
    public static void Pulse(IXRInteractor interactor, float amplitude, float duration)
    {
        if (amplitude <= 0f || duration <= 0f) return;
        if (interactor is XRBaseInputInteractor input) input.SendHapticImpulse(Mathf.Clamp01(amplitude), duration);
    }

    /// <summary>Vibrates every controller that holds <paramref name="interactable"/>.</summary>
    public static void Pulse(XRBaseInteractable interactable, float amplitude, float duration)
    {
        if (interactable == null || !interactable.isSelected) return;
        var holders = interactable.interactorsSelecting;
        for (int i = 0; i < holders.Count; i++) Pulse(holders[i], amplitude, duration);
    }

    /// <summary>Adds the haptic components to every grabbable and pan in the loaded scenes.</summary>
    public static void InstallAll()
    {
        foreach (var manager in Object.FindObjectsByType<XRInteractionManager>(FindObjectsSortMode.None))
        {
            manager.interactableRegistered -= OnInteractableRegistered;
            manager.interactableRegistered += OnInteractableRegistered;
        }

        foreach (var grab in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            TryInstall(grab);

        foreach (var pan in Object.FindObjectsByType<Pan>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (pan.GetComponent<PanHaptics>() == null) pan.gameObject.AddComponent<PanHaptics>();
        }
    }

    /// <summary>Adds <see cref="GrabHaptics"/> to one grabbable. Knobs are skipped, they have their own vibration.</summary>
    public static bool TryInstall(XRGrabInteractable grab)
    {
        if (grab == null || grab.GetComponent<GrabHaptics>() != null || grab.GetComponent<Knob>() != null) return false;
        grab.gameObject.AddComponent<GrabHaptics>();
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOnSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded; // stays safe with Domain Reload disabled
        SceneManager.sceneLoaded += OnSceneLoaded;
        InstallAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InstallAll();

    static void OnInteractableRegistered(InteractableRegisteredEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable grab) TryInstall(grab);
    }
}
