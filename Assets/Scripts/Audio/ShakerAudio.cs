using UnityEngine;

/// <summary>
/// Salt and pepper shaker sounds: a patter of grains while they pour (louder the more fall), and a rattle when the
/// held shaker is shaken. Put it next to the <see cref="SeasoningShaker"/> on the spout.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SeasoningShaker))]
public class ShakerAudio : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float m_PourVolume = 0.35f;
    [SerializeField, Range(0f, 1f)] float m_RattleVolume = 0.45f;

    [Tooltip("Grains per second that give the full pour volume.")]
    [SerializeField, Min(1f)] float m_FullRate = 80f;

    [Tooltip("Part of the shaker's full-shake acceleration that starts a rattle.")]
    [SerializeField, Range(0.1f, 1f)] float m_RattleThreshold = 0.6f;

    const float RattleInterval = 0.09f;

    SeasoningShaker m_Shaker;
    AudioSource m_Pour;
    float m_NextRattle;
    float m_Pitch;

    void Awake()
    {
        m_Shaker = GetComponent<SeasoningShaker>();
        m_Pour = Sfx.CreateLoop(transform, transform.position, "Grains", SfxLibrary.Grains, 0.2f);
        // Salt and pepper sound a little different: the pitch comes from the shaker name ("Salt", "Pepper").
        var owner = GetComponentInParent<Rigidbody>();
        string key = owner != null ? owner.name : gameObject.name;
        int hash = 0;
        foreach (char c in key) hash = (hash * 31 + c) & 0xFFFF;
        m_Pitch = 0.9f + 0.2f * (hash % 100) / 100f;
    }

    void OnDisable()
    {
        if (m_Pour != null) m_Pour.Stop();
    }

    void Update()
    {
        Sfx.SetLoop(m_Pour, Mathf.Clamp01(m_Shaker.CurrentRate / m_FullRate) * m_PourVolume, m_Pitch);

        float threshold = m_Shaker.FullShakeAcceleration * m_RattleThreshold;
        if (!m_Shaker.IsHeld || m_Shaker.Acceleration < threshold || Time.time < m_NextRattle) return;

        float strength = Mathf.Clamp01(m_Shaker.Acceleration / (m_Shaker.FullShakeAcceleration * 2f));
        Sfx.PlayAt(SfxLibrary.Rattle, transform.position, m_RattleVolume * (0.5f + 0.5f * strength), m_Pitch * Random.Range(0.95f, 1.05f), 0.2f);
        m_NextRattle = Time.time + RattleInterval;
    }
}
