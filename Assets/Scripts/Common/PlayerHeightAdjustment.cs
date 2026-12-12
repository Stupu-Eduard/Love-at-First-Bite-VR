using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Adjusts the height of the headset and both hands relative to the kitchen floor.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(XROrigin))]
public class PlayerHeightAdjustment : MonoBehaviour
{
    const string PreferenceKey = "VRComfort.HeightSteps";
    const int MaxSteps = 12;
    const float StepMetres = 0.05f;

    Transform m_HeightOffset;
    InputAction m_Raise;
    InputAction m_Lower;
    int m_Steps;

    void Awake()
    {
        // XROrigin owns the tracked floor offset and may reset it when tracking is recentered.
        // Keep the player's adjustment on its own parent in both Floor and Device tracking modes.
        var trackedOffset = GetComponent<XROrigin>().CameraFloorOffsetObject.transform;
        m_HeightOffset = new GameObject("Player Height Offset").transform;
        m_HeightOffset.SetParent(trackedOffset.parent, false);
        trackedOffset.SetParent(m_HeightOffset, false);
        m_Steps = Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey, 0), -MaxSteps, MaxSteps);
        m_HeightOffset.localPosition = Vector3.up * (m_Steps * StepMetres);

        m_Raise = new InputAction("Raise height", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}");
        m_Lower = new InputAction("Lower height", InputActionType.Button, "<XRController>{LeftHand}/{PrimaryButton}");
        m_Raise.AddBinding("<Keyboard>/pageUp");
        m_Lower.AddBinding("<Keyboard>/pageDown");
        m_Raise.performed += OnRaise;
        m_Lower.performed += OnLower;
    }

    void OnEnable()
    {
        m_Raise.Enable();
        m_Lower.Enable();
    }

    void OnDisable()
    {
        m_Raise.Disable();
        m_Lower.Disable();
    }

    void OnDestroy()
    {
        m_Raise.Dispose();
        m_Lower.Dispose();
    }

    void OnRaise(InputAction.CallbackContext _) => Adjust(1);
    void OnLower(InputAction.CallbackContext _) => Adjust(-1);

    void Adjust(int delta)
    {
        int steps = Mathf.Clamp(m_Steps + delta, -MaxSteps, MaxSteps);
        if (steps == m_Steps) return;

        m_Steps = steps;
        m_HeightOffset.localPosition = Vector3.up * (steps * StepMetres);
        PlayerPrefs.SetInt(PreferenceKey, steps);
    }
}
