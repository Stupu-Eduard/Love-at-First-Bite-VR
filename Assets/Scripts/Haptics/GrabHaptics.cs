using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>A short vibration of the controller that picks this object up. Added at runtime by <see cref="Haptics"/>.</summary>
[DisallowMultipleComponent]
public class GrabHaptics : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float m_Amplitude = 0.3f;
    [SerializeField, Min(0f)] float m_Duration = 0.05f;

    XRBaseInteractable m_Interactable;

    void Awake() => m_Interactable = GetComponent<XRBaseInteractable>();

    void OnEnable()
    {
        if (m_Interactable != null) m_Interactable.selectEntered.AddListener(OnGrabbed);
    }

    void OnDisable()
    {
        if (m_Interactable != null) m_Interactable.selectEntered.RemoveListener(OnGrabbed);
    }

    void OnGrabbed(SelectEnterEventArgs args) => Haptics.Pulse(args.interactorObject, m_Amplitude, m_Duration);
}
