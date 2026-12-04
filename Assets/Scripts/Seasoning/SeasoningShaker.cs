using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Spout of a salt or pepper shaker. Put it on a child at the top of the shaker, with its +Z pointing out of the
/// cap (the editor builder rotates it that way), together with the ParticleSystem that makes the grains.
///
/// While the shaker is held and turned upside down past <see cref="PourAngle"/>, grains fall out. Shaking it makes
/// more fall. Grains die when they hit something. A grain that hits food (anything with a Cookable) leaves a speck
/// on it through <see cref="SeasoningSpecks"/>. This is only visual: the cook state and the score are not touched.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem))]
public class SeasoningShaker : MonoBehaviour
{
    [Header("Pouring")]
    [Tooltip("Degrees from upright after which grains start to fall. 90 = lying on its side, 180 = upside down.")]
    [SerializeField, Range(90f, 180f)] float m_PourAngle = 110f;

    [Tooltip("Grains per second when held upside down and still.")]
    [SerializeField, Min(0f)] float m_PourRate = 25f;

    [Tooltip("Extra grains per second when shaken hard.")]
    [SerializeField, Min(0f)] float m_ShakeRate = 120f;

    [Tooltip("Acceleration of the spout (m/s²) that counts as a hard shake.")]
    [SerializeField, Min(0.1f)] float m_FullShakeAcceleration = 25f;

    [Tooltip("Only pour while a hand holds the shaker, so one left upside down on the counter stays quiet.")]
    [SerializeField] bool m_OnlyWhenHeld = true;

    [Header("Specks on food")]
    [Tooltip("Material of the specks left on food.")]
    [SerializeField] Material m_SpeckMaterial;

    [Tooltip("Width (m) of one speck.")]
    [SerializeField, Min(0.0005f)] float m_SpeckSize = 0.003f;

    [Tooltip("Chance that a grain hitting food leaves a speck. Lower = fewer specks for the same amount poured.")]
    [SerializeField, Range(0f, 1f)] float m_SpeckChance = 0.5f;

    ParticleSystem m_Particles;
    XRBaseInteractable m_Interactable;
    Transform m_Body;
    readonly List<ParticleCollisionEvent> m_Events = new List<ParticleCollisionEvent>();

    Vector3 m_LastPosition;
    Vector3 m_LastVelocity;
    bool m_HasLast;

    public float PourAngle => m_PourAngle;

    /// <summary>Grains per second emitted right now.</summary>
    public float CurrentRate { get; private set; }

    /// <summary>Acceleration of the spout (m/s²) measured this frame. Used for the rattle sound.</summary>
    public float Acceleration { get; private set; }

    /// <summary>Acceleration that counts as a hard shake.</summary>
    public float FullShakeAcceleration => m_FullShakeAcceleration;

    /// <summary>True while a hand holds the shaker.</summary>
    public bool IsHeld => m_Interactable != null && m_Interactable.isSelected;

    void Awake()
    {
        m_Particles = GetComponent<ParticleSystem>();
        m_Interactable = GetComponentInParent<XRBaseInteractable>();
        m_Body = m_Interactable != null ? m_Interactable.transform : (transform.parent != null ? transform.parent : transform);
        SetRate(0f);
    }

    void OnDisable()
    {
        m_HasLast = false;
        CurrentRate = 0f;
    }

    /// <summary>Sets up the spout from code (tests).</summary>
    public void Configure(Material speckMaterial, bool onlyWhenHeld, float speckChance = 0.5f)
    {
        m_SpeckMaterial = speckMaterial;
        m_OnlyWhenHeld = onlyWhenHeld;
        m_SpeckChance = Mathf.Clamp01(speckChance);
    }

    void Update()
    {
        float acceleration = MeasureAcceleration(Time.deltaTime);
        Acceleration = acceleration;
        bool allowed = !m_OnlyWhenHeld || IsHeld;
        float tilt = Vector3.Angle(m_Body.up, Vector3.up);

        SetRate(allowed ? RateFor(tilt, acceleration, m_PourAngle, m_PourRate, m_ShakeRate, m_FullShakeAcceleration) : 0f);
    }

    /// <summary>
    /// The pouring rule alone, so it can be tested. Below the pour angle nothing falls. Past it the rate ramps up
    /// over the next 30 degrees to the full pour rate, and shaking adds up to the full shake rate on top.
    /// </summary>
    public static float RateFor(float tiltDegrees, float acceleration, float pourAngle, float pourRate, float shakeRate, float fullShakeAcceleration)
    {
        if (tiltDegrees < pourAngle) return 0f;
        float tilted = Mathf.Clamp01((tiltDegrees - pourAngle) / 30f);
        float shake = fullShakeAcceleration > 0f ? Mathf.Clamp01(acceleration / fullShakeAcceleration) : 0f;
        return Mathf.Max(0.3f, tilted) * pourRate + shake * shakeRate;
    }

    float MeasureAcceleration(float dt)
    {
        var position = transform.position;
        if (dt <= 0f) return 0f;

        if (!m_HasLast)
        {
            m_HasLast = true;
            m_LastPosition = position;
            m_LastVelocity = Vector3.zero;
            return 0f;
        }

        var velocity = (position - m_LastPosition) / dt;
        float acceleration = (velocity - m_LastVelocity).magnitude / dt;
        m_LastPosition = position;
        m_LastVelocity = velocity;
        return acceleration;
    }

    void SetRate(float rate)
    {
        CurrentRate = rate;
        if (m_Particles == null) return;
        var emission = m_Particles.emission;
        emission.rateOverTime = rate;
    }

    // Called by the particle system for every collider its grains hit (collision messages are on).
    void OnParticleCollision(GameObject other)
    {
        if (other == null) return;
        var food = other.GetComponentInParent<Cookable>();
        if (food == null) return;

        int count = m_Particles.GetCollisionEvents(other, m_Events);
        if (count == 0) return;

        var specks = SeasoningSpecks.For(food);
        for (int i = 0; i < count; i++)
        {
            if (Random.value > m_SpeckChance) continue;
            if (!specks.Add(m_SpeckMaterial, m_SpeckSize, m_Events[i].intersection, m_Events[i].normal)) break;
        }
    }

    /// <summary>
    /// Sets up a particle system as falling grains: world space, gravity, emitted from a narrow cone along +Z,
    /// dying on the first hit and reporting hits to scripts. Used by the editor builder and by tests.
    /// </summary>
    public static void SetUpParticles(ParticleSystem particles, Color color, Material material, float grainSize = 0.0025f)
    {
        bool wasPlaying = particles.isPlaying;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = particles.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = 2f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(grainSize * 0.7f, grainSize * 1.3f);
        main.startColor = color;
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 10f;
        shape.radius = 0.006f;
        shape.radiusThickness = 1f;

        var collision = particles.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.enableDynamicColliders = true;
        collision.lifetimeLoss = 1f;
        collision.bounce = 0f;
        collision.dampen = 1f;
        collision.radiusScale = 1f;
        collision.sendCollisionMessages = true;

        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.minParticleSize = 0.0015f; // keeps tiny grains visible from standing height
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        if (wasPlaying || Application.isPlaying) particles.Play();
    }
}
