using UnityEngine;

/// <summary>
/// Gas burner sounds: igniter ticks and a "whoomp" when it lights, a soft flame roar while it is on (louder on High),
/// and a puff when it goes out. The sound comes from the burner's BurnerZone (the ring on the hob) when there is one.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Burner))]
public class BurnerAudio : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float m_LowVolume = 0.12f;
    [SerializeField, Range(0f, 1f)] float m_HighVolume = 0.22f;
    [SerializeField, Range(0f, 1f)] float m_IgnitionVolume = 0.6f;

    [Tooltip("Seconds for the flame roar to change from one level to the next.")]
    [SerializeField, Min(0.01f)] float m_FadeSeconds = 0.35f;

    // The roar starts under the ignition "whoomp", this many seconds after the knob turns.
    const float RoarDelay = 0.3f;

    Burner m_Burner;
    AudioSource m_Roar;
    KnobPosition m_Last;
    float m_RoarVolume;
    float m_RoarFrom;

    void Awake() => m_Burner = GetComponent<Burner>();

    void Start()
    {
        m_Roar = Sfx.CreateLoop(transform, SoundPosition(), "GasRoar", SfxLibrary.Gas, 0.3f);
    }

    void OnEnable()
    {
        m_Last = m_Burner.Position;
        m_Burner.OnPositionChanged += OnPositionChanged;
    }

    void OnDisable()
    {
        m_Burner.OnPositionChanged -= OnPositionChanged;
        if (m_Roar != null) m_Roar.Stop();
        m_RoarVolume = 0f;
    }

    void OnPositionChanged(KnobPosition position)
    {
        if (m_Last == KnobPosition.Off && position != KnobPosition.Off)
        {
            Sfx.PlayAt(SfxLibrary.Ignition, SoundPosition(), m_IgnitionVolume, Random.Range(0.95f, 1.05f));
            m_RoarFrom = Time.time + RoarDelay;
        }
        else if (m_Last != KnobPosition.Off && position == KnobPosition.Off)
        {
            Sfx.PlayAt(SfxLibrary.GasOff, SoundPosition(), m_IgnitionVolume * 0.6f);
        }
        m_Last = position;
    }

    void Update()
    {
        float target = Time.time < m_RoarFrom ? 0f
                     : m_Burner.Position == KnobPosition.High ? m_HighVolume
                     : m_Burner.Position == KnobPosition.Low ? m_LowVolume
                     : 0f;

        m_RoarVolume = Mathf.MoveTowards(m_RoarVolume, target, Mathf.Max(m_HighVolume, 0.01f) * Time.deltaTime / m_FadeSeconds);
        Sfx.SetLoop(m_Roar, m_RoarVolume, 0.95f + 0.1f * m_Burner.Heat);
    }

    Vector3 SoundPosition()
    {
        var zones = BurnerZone.Active;
        for (int i = 0; i < zones.Count; i++)
        {
            if (zones[i] != null && zones[i].Burner == m_Burner) return zones[i].transform.position;
        }
        return transform.position;
    }
}
