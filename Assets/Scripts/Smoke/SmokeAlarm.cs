using UnityEngine;

/// <summary>
/// The kitchen smoke alarm. It sounds and flashes a red lamp while any pan in the list smokes (Pan.IsSmoking: a burned
/// ingredient is stuck to it and it gets heat, or got heat a few seconds ago), and stops when the pan stops smoking,
/// for example when the stove is turned off, the pan is lifted, or the burned ingredient is taken out.
/// Every time it starts it writes one incident in
/// KitchenIncidentLog (unless it started again within the retrigger window, see AlarmState).
///
/// The sound is made in code (ProceduralBeep). The lamp is a mesh whose emission is switched, not a Light, which
/// is cheaper on Quest 2. Put this on a wall object with an AudioSource and a small lamp mesh.
/// </summary>
public class SmokeAlarm : MonoBehaviour
{
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] Pan[] m_Pans = new Pan[0];
    [SerializeField] AudioSource m_Source;

    [Tooltip("Mesh of the lamp. Its material needs emission enabled. Optional.")]
    [SerializeField] Renderer m_Lamp;

    [SerializeField, ColorUsage(false, true)] Color m_LampColor = new Color(1f, 0.05f, 0.02f);
    [SerializeField] float m_LampIntensity = 4f;

    [Tooltip("Seconds for one on-off flash of the lamp.")]
    [SerializeField] float m_BlinkPeriod = 0.4f;

    [Tooltip("A new alarm within this many seconds of the last one does not count as a new incident.")]
    [SerializeField] float m_RetriggerWindow = 2f;

    [SerializeField, Range(0f, 1f)] float m_Volume = 0.6f;

    AlarmState m_State;
    AudioClip m_Clip;
    MaterialPropertyBlock m_Block;

    /// <summary>True while the alarm is on.</summary>
    public bool IsAlarming => m_State != null && m_State.IsActive;

    /// <summary>True while the lamp is lit (it flashes while the alarm is on).</summary>
    public bool IsLampLit { get; private set; }

    /// <summary>True for the lit half of each flash.</summary>
    public static bool LampOn(float time, float period)
    {
        if (period <= 0f) return true;
        return Mathf.Repeat(time, period) < period * 0.5f;
    }

    /// <summary>
    /// Sets the pans, the audio source and the lamp from code (editor builder and tests).
    /// Outside Play Mode it only stores the references.
    /// </summary>
    public void Configure(Pan[] pans, AudioSource source, Renderer lamp)
    {
        m_Pans = pans ?? new Pan[0];
        m_Source = source;
        m_Lamp = lamp;
        if (Application.isPlaying) Setup();
    }

    void Awake() => Setup();

    void Setup()
    {
        if (m_State == null) m_State = new AlarmState(m_RetriggerWindow);
        if (m_Clip == null) m_Clip = ProceduralBeep.Create();

        if (m_Source != null)
        {
            m_Source.clip = m_Clip;
            m_Source.loop = true;
            m_Source.playOnAwake = false;
            m_Source.volume = m_Volume;
            m_Source.spatialBlend = 1f;   // the alarm sits on the wall, so it is heard from there
        }

        // URP switches the _EMISSION keyword off in the material asset when its own emission is black, and then the
        // emission color set below would show nothing. Switch it on for this lamp's own material copy.
        if (m_Lamp != null) m_Lamp.material.EnableKeyword("_EMISSION");

        SetLamp(false);
    }

    void OnEnable()
    {
        if (m_State != null && m_State.IsActive && m_Source != null) m_Source.Play();
    }

    void OnDisable()
    {
        if (m_Source != null) m_Source.Stop();
        SetLamp(false);
    }

    void Update()
    {
        // A script recompile during Play Mode wipes fields that are not saved in the scene, such as the alarm state.
        // Build them again, otherwise Update would throw on every frame.
        if (m_State == null) Setup();

        var burned = FindBurned();
        var change = m_State.Update(burned != null, Time.time);

        if (change.Started && m_Source != null) m_Source.Play();
        if (change.Stopped && m_Source != null) m_Source.Stop();

        if (change.Started && change.NewIncident)
        {
            KitchenIncidentLog.Record(new SmokeIncident(Time.time, burned.Kind));
            Debug.Log($"[SmokeAlarm] Alarm #{KitchenIncidentLog.SmokeAlarmCount}: {burned.Kind} burned.");
        }

        bool lit = m_State.IsActive && LampOn(Time.time, m_BlinkPeriod);
        if (lit != IsLampLit) SetLamp(lit);
    }

    // A burned ingredient that is making smoke in any of the pans, or null.
    Cookable FindBurned()
    {
        for (int i = 0; i < m_Pans.Length; i++)
        {
            var pan = m_Pans[i];
            if (pan == null) continue;

            var burned = pan.SmokingItem;
            if (burned != null) return burned;
        }
        return null;
    }

    void SetLamp(bool lit)
    {
        IsLampLit = lit;
        if (m_Lamp == null) return;

        if (m_Block == null) m_Block = new MaterialPropertyBlock();
        m_Lamp.GetPropertyBlock(m_Block);
        m_Block.SetColor(EmissionColorId, lit ? m_LampColor * m_LampIntensity : Color.black);
        m_Lamp.SetPropertyBlock(m_Block);
    }
}
