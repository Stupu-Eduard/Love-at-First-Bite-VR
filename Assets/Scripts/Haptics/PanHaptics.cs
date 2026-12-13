using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// What the hand holding a pan feels:
///  - a steady rumble while the pan is hot, stronger the hotter it is and the more it sizzles (follows
///    <see cref="PanSizzle"/>, so it fades out when the pan cools down);
///  - small random kicks with the fat pops of the sizzle;
///  - a strong kick when food lands in the hot pan.
/// Nothing is felt while the pan is not held. Added at runtime by <see cref="Haptics"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Pan))]
public class PanHaptics : MonoBehaviour
{
    [Tooltip("Seconds between rumble pulses. Each pulse lasts a bit longer, so the rumble is continuous.")]
    [SerializeField, Min(0.02f)] float m_Interval = 0.1f;

    [Tooltip("Strongest steady rumble, 0..1.")]
    [SerializeField, Range(0f, 1f)] float m_MaxRumble = 0.45f;

    [Tooltip("Kick when food lands in the hot pan.")]
    [SerializeField, Range(0f, 1f)] float m_LandAmplitude = 0.65f;

    [SerializeField, Min(0f)] float m_LandDuration = 0.15f;

    [Tooltip("Kick for each fat pop of the sizzle.")]
    [SerializeField, Range(0f, 1f)] float m_PopAmplitude = 0.35f;

    Pan m_Pan;
    PanSizzle m_Sizzle;
    XRBaseInteractable m_Grab;
    int m_LastStuck;
    float m_NextPulse;

    void Awake()
    {
        m_Pan = GetComponent<Pan>();
        m_Sizzle = GetComponent<PanSizzle>();
        m_Grab = GetComponent<XRBaseInteractable>();
    }

    void Update()
    {
        int stuck = m_Pan.StuckCount;
        bool held = m_Grab != null && m_Grab.isSelected;

        if (held && m_Pan.CurrentHeat > 0f && stuck > m_LastStuck)
            Haptics.Pulse(m_Grab, m_LandAmplitude, m_LandDuration);
        m_LastStuck = stuck;

        if (!held) return;

        float rumble = Rumble();
        if (rumble <= 0f) return;

        if (Time.time >= m_NextPulse)
        {
            m_NextPulse = Time.time + m_Interval;
            Haptics.Pulse(m_Grab, rumble, m_Interval * 1.3f);
        }

        if (m_Sizzle != null && Random.value < m_Sizzle.Current.PopRate * Time.deltaTime)
            Haptics.Pulse(m_Grab, m_PopAmplitude, 0.04f);
    }

    float Rumble()
    {
        float heat = m_Sizzle != null ? m_Sizzle.HeardHeat : m_Pan.CurrentHeat;
        if (heat <= 0.01f) return 0f;

        float amplitude = 0.06f + 0.12f * heat;
        if (m_Sizzle != null)
        {
            var mix = m_Sizzle.Current;
            amplitude += 0.2f * mix.Sizzle + 0.1f * mix.Crackle;
        }
        return Mathf.Min(amplitude, m_MaxRumble);
    }
}
