using UnityEngine;

/// <summary>
/// Smoke coming out of a pan while it smokes (Pan.IsSmoking): a burned ingredient is stuck to it and the pan gets heat,
/// or got heat a few seconds ago. It only switches the emission of a ParticleSystem on and off. When the smoke ends,
/// no new particles appear and the puffs already in the air fade away on their own (the system keeps playing).
/// The particle system should simulate in World space, so the smoke stays behind when the pan moves.
/// </summary>
public class SmokeEmitter : MonoBehaviour
{
    [SerializeField] Pan m_Pan;
    [SerializeField] ParticleSystem m_Particles;

    /// <summary>True while smoke is being made.</summary>
    public bool IsSmoking { get; private set; }

    /// <summary>Links the emitter to its pan and particles from code (editor builder and tests).</summary>
    public void Configure(Pan pan, ParticleSystem particles)
    {
        m_Pan = pan;
        m_Particles = particles;
        if (Application.isPlaying && isActiveAndEnabled) Apply(false);
    }

    void Awake()
    {
        if (m_Pan == null) m_Pan = GetComponentInParent<Pan>();
        if (m_Particles == null) m_Particles = GetComponentInChildren<ParticleSystem>();
    }

    void OnEnable() => Apply(false);

    void OnDisable() => Apply(false);

    void Update()
    {
        bool want = m_Pan != null && m_Pan.IsSmoking;
        if (want != IsSmoking) Apply(want);
    }

    void Apply(bool smoking)
    {
        IsSmoking = smoking;
        if (m_Particles == null) return;

        var emission = m_Particles.emission;
        emission.enabled = smoking;

        // Keep playing when switching off: the emission is off, but existing puffs finish their life.
        if (smoking && !m_Particles.isPlaying) m_Particles.Play();
    }
}
