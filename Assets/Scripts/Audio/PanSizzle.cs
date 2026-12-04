using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The sound of a pan. The player can hear how the food is doing without looking:
///  - raw, wet food in a hot pan gives a loud, bright sizzle;
///  - as it cooks the sizzle gets quieter and a dry crackle comes in;
///  - once it starts to burn the sizzle almost dies and harsh pops take over.
/// Butter (solid, melting or melted, see <see cref="Meltable.FatIn"/>) adds sizzle and spitting pops of its own,
/// so a hot pan with only butter in it sizzles too. Low heat is quieter and a little lower than High.
///
/// Dropping food into a hot pan (or putting a full pan on a lit burner) gives a short loud "tssss".
/// When the heat goes away the sound fades over about a second and a half, like a pan that is cooling down.
///
/// Two looping AudioSources (sizzle and crackle) sit in the middle of the pan, pops go through <see cref="Sfx"/>.
/// The mixing rule is in <see cref="Mix"/>, without any Unity object, so it can be tested.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Pan))]
public class PanSizzle : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float m_Volume = 0.9f;

    [Tooltip("Seconds for the sound to come up to full when the pan gets heat.")]
    [SerializeField, Min(0.01f)] float m_HeatUpSeconds = 0.5f;

    [Tooltip("Time constant (s) of the fade when the pan loses its heat.")]
    [SerializeField, Min(0.01f)] float m_CoolDownSeconds = 0.6f;

    [Tooltip("Distance (m) within which the pan is heard at full volume.")]
    [SerializeField, Min(0.05f)] float m_MinDistance = 0.35f;

    /// <summary>What the pan sounds like right now (before the volume setting).</summary>
    public struct SizzleMix
    {
        /// <summary>Volume of the wet sizzle loop, 0..1.</summary>
        public float Sizzle;
        /// <summary>Volume of the dry crackle loop, 0..1.</summary>
        public float Crackle;
        /// <summary>Pitch of the sizzle loop.</summary>
        public float Pitch;
        /// <summary>Average number of fat pops per second.</summary>
        public float PopRate;
    }

    Pan m_Pan;
    AudioSource m_SizzleSource;
    AudioSource m_CrackleSource;
    float m_Heat;
    float m_LastTargetHeat;
    float m_Burst;

    readonly List<Cookable> m_Items = new List<Cookable>();
    readonly HashSet<Cookable> m_Known = new HashSet<Cookable>();
    readonly List<Vector2> m_Progress = new List<Vector2>();

    /// <summary>The last computed mix.</summary>
    public SizzleMix Current { get; private set; }

    /// <summary>Heat as heard: follows the pan heat, but ramps up and fades out instead of jumping.</summary>
    public float HeardHeat => m_Heat;

    void Awake()
    {
        m_Pan = GetComponent<Pan>();
        var center = m_Pan.ContentsCenter;
        m_SizzleSource = Sfx.CreateLoop(transform, center, "Sizzle", SfxLibrary.Sizzle, m_MinDistance);
        m_CrackleSource = Sfx.CreateLoop(transform, center, "Crackle", SfxLibrary.Crackle, m_MinDistance);
    }

    void OnDisable()
    {
        if (m_SizzleSource != null) m_SizzleSource.Stop();
        if (m_CrackleSource != null) m_CrackleSource.Stop();
        m_Heat = 0f;
        m_LastTargetHeat = 0f;
        m_Burst = 0f;
        m_Known.Clear();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float target = m_Pan.CurrentHeat;
        m_Heat = target >= m_Heat
            ? Mathf.MoveTowards(m_Heat, target, dt / m_HeatUpSeconds)
            : Mathf.Lerp(target, m_Heat, Mathf.Exp(-dt / m_CoolDownSeconds));
        if (target <= 0f && m_Heat < 0.01f) m_Heat = 0f;

        float fat = Meltable.FatIn(m_Pan);
        GatherItems(target, out float newWetness, out float maxWetness);

        // "Tssss": food lands in a hot pan, or a pan with something in it lands on a lit burner.
        bool heatArrived = target > 0f && m_LastTargetHeat <= 0f;
        if (heatArrived) newWetness = Mathf.Max(newWetness, Mathf.Max(maxWetness, 0.6f * fat));
        m_LastTargetHeat = target;
        if (newWetness > 0f && target > 0f) Hiss(newWetness);

        var mix = Mix(m_Heat, m_Progress, fat);
        Current = mix;

        m_Burst *= Mathf.Exp(-dt / 0.8f);
        float burst = m_Burst * HeatGain(Mathf.Max(m_Heat, target));
        Sfx.SetLoop(m_SizzleSource, Mathf.Min(1f, mix.Sizzle + 0.6f * burst) * m_Volume, mix.Pitch + 0.12f * burst);
        Sfx.SetLoop(m_CrackleSource, mix.Crackle * m_Volume, 0.95f + 0.1f * m_Heat);

        if (mix.PopRate > 0f && Random.value < mix.PopRate * dt) PlayPop(Random.Range(0.25f, 0.6f));
    }

    // Reads the stuck items and their progress. newWetness: loudest sizzle among items that just arrived in a hot
    // pan. maxWetness: loudest sizzle among all items.
    void GatherItems(float targetHeat, out float newWetness, out float maxWetness)
    {
        newWetness = 0f;
        maxWetness = 0f;
        m_Pan.GetStuckItems(m_Items);
        m_Progress.Clear();

        for (int i = 0; i < m_Items.Count; i++)
        {
            var item = m_Items[i];
            var progress = new Vector2(item.CookProgress, item.BurnProgress);
            m_Progress.Add(progress);
            maxWetness = Mathf.Max(maxWetness, ItemSizzle(progress.x, progress.y));
            if (!m_Known.Contains(item) && targetHeat > 0f)
                newWetness = Mathf.Max(newWetness, ItemSizzle(progress.x, progress.y));
        }

        m_Known.Clear();
        for (int i = 0; i < m_Items.Count; i++) m_Known.Add(m_Items[i]);
    }

    void Hiss(float wetness)
    {
        m_Burst = Mathf.Max(m_Burst, wetness);
        int pops = wetness > 0.5f ? 2 : 1;
        for (int i = 0; i < pops; i++) PlayPop(0.4f + 0.4f * wetness);
    }

    void PlayPop(float volume)
    {
        var offset = Random.insideUnitCircle * 0.08f;
        var position = m_Pan.ContentsCenter + transform.right * offset.x + transform.forward * offset.y;
        Sfx.PlayAt(SfxLibrary.Pop, position, volume * m_Volume, Random.Range(0.85f, 1.2f), m_MinDistance);
    }

    // ---------------------------------------------------------------- the mixing rule

    /// <summary>
    /// What a pan sounds like.
    /// heat: pan heat as heard (0 = cold, 0.5 = Low, 1 = High).
    /// items: for each food item, x = CookProgress (0 raw .. 1 cooked) and y = BurnProgress (0 cooked .. 1 burned).
    /// fat: butter in the pan, 0..1.
    /// </summary>
    public static SizzleMix Mix(float heat, IReadOnlyList<Vector2> items, float fat)
    {
        float gain = HeatGain(heat);
        if (gain <= 0f) return new SizzleMix { Pitch = 1f };

        float sizzle = 0f, crackle = 0f, burn = 0f;
        int count = items != null ? items.Count : 0;
        for (int i = 0; i < count; i++)
        {
            float cook = Mathf.Clamp01(items[i].x);
            float burned = Mathf.Clamp01(items[i].y);
            sizzle += ItemSizzle(cook, burned);
            crackle += ItemCrackle(cook, burned);
            burn += burned;
        }

        fat = Mathf.Clamp01(fat);
        sizzle += 0.6f * fat;
        crackle += 0.1f * fat;
        float averageBurn = count > 0 ? burn / count : 0f;
        float crackleLevel = Saturate(crackle);

        return new SizzleMix
        {
            Sizzle = Saturate(sizzle) * gain,
            Crackle = crackleLevel * gain,
            Pitch = 0.9f + 0.12f * Mathf.Clamp01(heat) - 0.1f * averageBurn,
            PopRate = gain * (4f * fat + 2.5f * crackleLevel),
        };
    }

    /// <summary>Loudness for a heat: 0 when cold, about 0.58 on Low, 1 on High.</summary>
    public static float HeatGain(float heat) => heat <= 0.001f ? 0f : 0.15f + 0.85f * Mathf.Clamp01(heat);

    /// <summary>Wet sizzle of one item: 1 raw, 0.65 cooked, 0.2 burned.</summary>
    public static float ItemSizzle(float cook, float burn) => 1f - 0.35f * cook - 0.45f * burn;

    /// <summary>Dry crackle of one item: 0.08 raw, 0.3 cooked, 1 burned.</summary>
    public static float ItemCrackle(float cook, float burn) => 0.08f + 0.22f * cook + 0.7f * burn;

    // Several items get louder, but not without limit: one raw steak gives 0.8, two give 0.96.
    static float Saturate(float x) => 1f - Mathf.Exp(-1.6f * Mathf.Max(0f, x));
}
