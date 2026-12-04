using UnityEngine;

/// <summary>
/// A click from the stove knob every time it moves to another position (Off, Low, High), together with the haptic
/// pulse the knob already sends. Higher positions click a little higher.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Knob))]
public class KnobAudio : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float m_Volume = 0.5f;

    Knob m_Knob;
    Burner m_Burner;

    void Awake() => m_Knob = GetComponent<Knob>();

    void OnEnable()
    {
        m_Burner = m_Knob.Burner;
        if (m_Burner != null) m_Burner.OnPositionChanged += OnPositionChanged;
    }

    void OnDisable()
    {
        if (m_Burner != null) m_Burner.OnPositionChanged -= OnPositionChanged;
        m_Burner = null;
    }

    void OnPositionChanged(KnobPosition position)
    {
        float pitch = position == KnobPosition.High ? 1.06f : position == KnobPosition.Low ? 1f : 0.94f;
        Sfx.PlayAt(SfxLibrary.KnobClick, transform.position, m_Volume, pitch, 0.25f);
    }
}
