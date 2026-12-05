using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// A bottle that pours its liquid (oil). Put it on the spout child, at the tip, together with the ParticleSystem
/// that draws the stream (the editor builder sets both up).
///
/// The liquid inside is a volume in a closed cylinder (the bottle body, see <see cref="m_Frame"/>). Its surface stays
/// level with the world in any orientation, and it is drawn on the liquid mesh inside the glass with the PanLiquid
/// shader, so you see it slosh to the low side and go down as you pour.
///
/// Liquid comes out only while the spout tip is below the liquid surface, like a real bottle: a full bottle pours
/// just past horizontal, an almost empty one has to be turned further. The flow grows with how far the tip is below
/// the surface (as the square root of that depth), up to <see cref="m_MaxFlow"/>.
/// The stream is a particle per small volume. A particle landing inside a pan adds its volume to that pan's
/// <see cref="PanLiquid"/>; a particle landing anywhere else is spilled and lost.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem))]
public class LiquidPourer : MonoBehaviour
{
    static readonly int PlanePointId = Shader.PropertyToID("_PlanePoint");
    static readonly int PlaneNormalId = Shader.PropertyToID("_PlaneNormal");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int FilmId = Shader.PropertyToID("_Film");
    static readonly int SpreadCenterId = Shader.PropertyToID("_SpreadCenter");
    static readonly int SpreadRadiusId = Shader.PropertyToID("_SpreadRadius");

    [Header("Bottle")]
    [Tooltip("Bottom center of the liquid inside the bottle; its +Y runs up the bottle axis. Unscaled.")]
    [SerializeField] Transform m_Frame;

    [Tooltip("Radius (m) of the liquid body inside the bottle.")]
    [SerializeField, Min(0.001f)] float m_BodyRadius = 0.029f;

    [Tooltip("Height (m) of the liquid body inside the bottle.")]
    [SerializeField, Min(0.001f)] float m_BodyHeight = 0.16f;

    [Tooltip("How full the bottle starts, 0..1.")]
    [SerializeField, Range(0f, 1f)] float m_StartFill = 0.9f;

    [Tooltip("Mesh of the liquid inside the glass. Drawn with the PanLiquid shader so its level follows the volume.")]
    [SerializeField] Renderer m_LiquidRenderer;

    [Header("Liquid")]
    [Tooltip("Color and opacity of the liquid, in the bottle, in the stream and in the pan.")]
    [SerializeField] Color m_Color = new Color(0.86f, 0.68f, 0.16f, 0.5f);

    [Tooltip("Material with the LoveAtFirstBite/PanLiquid shader, for the liquid in the pan.")]
    [SerializeField] Material m_PanLiquidMaterial;

    [Tooltip("Particle material for the drops that pour out of a tilted pan.")]
    [SerializeField] Material m_DripMaterial;

    [Header("Pouring")]
    [Tooltip("Most liquid per second (m³/s). 3e-5 m³/s = 30 ml/s.")]
    [SerializeField, Min(0f)] float m_MaxFlow = 3e-5f;

    [Tooltip("Flow (m³/s) for every square root meter the spout is below the surface.")]
    [SerializeField, Min(0f)] float m_FlowPerSqrtDepth = 1.2e-4f;

    [Tooltip("Liquid carried by one particle of the stream (m³). 2.5e-7 m³ = 0.25 ml.")]
    [SerializeField, Min(1e-9f)] float m_VolumePerParticle = 2.5e-7f;

    [Tooltip("Speed (m/s) the stream leaves the spout with.")]
    [SerializeField, Min(0f)] float m_StreamSpeed = 0.35f;

    [Tooltip("Only pour while a hand holds the bottle, so one knocked over does not empty itself on the counter.")]
    [SerializeField] bool m_OnlyWhenHeld = true;

    LiquidVolume m_Shape;
    ParticleSystem m_Stream;
    XRBaseInteractable m_Interactable;
    MaterialPropertyBlock m_Block;
    readonly List<ParticleCollisionEvent> m_Events = new List<ParticleCollisionEvent>();

    float m_Volume;
    float m_ParticleDebt;
    bool m_Initialized;

    /// <summary>Liquid left in the bottle (m³).</summary>
    public float Volume => m_Volume;

    /// <summary>Most liquid the bottle holds (m³).</summary>
    public float Capacity => Shape.MaxVolume;

    /// <summary>Liquid per second leaving the spout right now (m³/s).</summary>
    public float CurrentFlow { get; private set; }

    /// <summary>Liquid that has landed in a pan since the start (m³).</summary>
    public float DeliveredToPans { get; private set; }

    public float MaxFlow => m_MaxFlow;

    LiquidVolume Shape => m_Shape ??= new LiquidVolume(m_BodyRadius, m_BodyHeight);

    void Awake() => Initialize();

    /// <summary>Sets up the bottle from code (tests).</summary>
    public void Configure(Transform frame, float bodyRadius, float bodyHeight, float startFill, Color color, bool onlyWhenHeld)
    {
        m_Frame = frame;
        m_BodyRadius = Mathf.Max(0.001f, bodyRadius);
        m_BodyHeight = Mathf.Max(0.001f, bodyHeight);
        m_StartFill = Mathf.Clamp01(startFill);
        m_Color = color;
        m_OnlyWhenHeld = onlyWhenHeld;
        m_Shape = null;
        m_Initialized = false;
        Initialize();
    }

    void Initialize()
    {
        if (m_Initialized) return;
        m_Initialized = true;

        m_Stream = GetComponent<ParticleSystem>();
        m_Interactable = GetComponentInParent<XRBaseInteractable>();
        if (m_Frame == null) m_Frame = transform.parent != null ? transform.parent : transform;
        m_Block ??= new MaterialPropertyBlock();
        m_Volume = Shape.MaxVolume * m_StartFill;
    }

    /// <summary>Fills the bottle up again.</summary>
    [ContextMenu("Refill")]
    public void Refill() => m_Volume = Shape.MaxVolume * m_StartFill;

    void Update()
    {
        var up = m_Frame.InverseTransformDirection(Vector3.up);
        float level = Shape.ClosedLevelFor(up, m_Volume);

        CurrentFlow = 0f;
        bool allowed = !m_OnlyWhenHeld || (m_Interactable != null && m_Interactable.isSelected);
        if (allowed && m_Volume > 0f)
        {
            float spout = Vector3.Dot(m_Frame.InverseTransformPoint(transform.position), up);
            CurrentFlow = FlowFor(level - spout, m_FlowPerSqrtDepth, m_MaxFlow);
        }

        if (CurrentFlow > 0f)
        {
            float poured = Mathf.Min(CurrentFlow * Time.deltaTime, m_Volume);
            m_Volume -= poured;
            EmitStream(poured);
            level = Shape.ClosedLevelFor(up, m_Volume);
        }

        DrawLiquid(level);
    }

    /// <summary>
    /// The flow rule alone, so it can be tested: nothing while the spout is above the surface (depth &lt;= 0),
    /// then flowPerSqrtDepth * sqrt(depth), never more than maxFlow.
    /// </summary>
    public static float FlowFor(float depthBelowSurface, float flowPerSqrtDepth, float maxFlow)
    {
        if (depthBelowSurface <= 0f) return 0f;
        return Mathf.Min(maxFlow, flowPerSqrtDepth * Mathf.Sqrt(depthBelowSurface));
    }

    void EmitStream(float volume)
    {
        m_ParticleDebt += volume / m_VolumePerParticle;
        int count = Mathf.FloorToInt(m_ParticleDebt);
        if (count <= 0) return;
        m_ParticleDebt -= count;

        // Out along the bottle axis.
        var emit = new ParticleSystem.EmitParams
        {
            position = transform.position,
            applyShapeToPosition = true,
            velocity = m_Frame.up * m_StreamSpeed,
            startColor = new Color(m_Color.r, m_Color.g, m_Color.b, Mathf.Max(0.6f, m_Color.a)),
        };
        m_Stream.Emit(emit, count);
    }

    void DrawLiquid(float level)
    {
        if (m_LiquidRenderer == null) return;
        bool has = m_Volume > 1e-9f;
        m_LiquidRenderer.enabled = has;
        if (!has) return;

        m_LiquidRenderer.GetPropertyBlock(m_Block);
        m_Block.SetVector(PlanePointId, m_Frame.position + Vector3.up * level);
        m_Block.SetVector(PlaneNormalId, Vector3.up);
        m_Block.SetColor(BaseColorId, m_Color);
        m_Block.SetFloat(FilmId, 0f);
        m_Block.SetVector(SpreadCenterId, m_Frame.position);
        m_Block.SetFloat(SpreadRadiusId, 10f);
        m_LiquidRenderer.SetPropertyBlock(m_Block);
    }

    // Called by the particle system for every collider the stream hits (collision messages are on).
    void OnParticleCollision(GameObject other)
    {
        int count = m_Stream.GetCollisionEvents(other, m_Events);
        var pans = Pan.Active;
        for (int i = 0; i < count; i++)
        {
            var point = m_Events[i].intersection;
            for (int p = 0; p < pans.Count; p++)
            {
                var pan = pans[p];
                if (pan == null || !pan.ContainsPoint(point)) continue;
                var liquid = PanLiquid.For(pan, m_PanLiquidMaterial, m_DripMaterial);
                DeliveredToPans += liquid.Add(m_VolumePerParticle, m_Color, point);
                break;
            }
        }
    }

    /// <summary>
    /// Sets up a particle system as a liquid stream: world space, gravity, stretched along its motion so the drops
    /// read as a stream, dying on the first hit and reporting hits to scripts. Used by the editor builder and tests.
    /// </summary>
    public static void SetUpStream(ParticleSystem stream, Material material)
    {
        stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = stream.main;
        main.duration = 1f;
        main.loop = true; // emission is off, the drops come from Emit(); looping keeps them simulated
        main.playOnAwake = true;
        main.startLifetime = 2f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.007f);
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;

        var emission = stream.emission;
        emission.enabled = false;

        var shape = stream.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.002f;

        var collision = stream.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.enableDynamicColliders = true;
        collision.lifetimeLoss = 1f;
        collision.bounce = 0f;
        collision.dampen = 1f;
        collision.sendCollisionMessages = true;

        var renderer = stream.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1f;
            renderer.velocityScale = 0.04f;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        if (Application.isPlaying) stream.Play();
    }
}
