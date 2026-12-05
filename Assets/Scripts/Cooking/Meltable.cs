using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Butter (or anything else) that melts in a hot pan and turns into liquid.
///
/// Put in a pan (center of mass inside the Pan's Contents volume, not held, nearly still), the block sticks to the
/// pan with a FixedJoint, so it moves with the pan and does not bounce out. Grabbing it frees it again.
/// While the pan gets heat, the block gathers heat-seconds (pan heat multiplied by seconds, as Cookable does), so Low
/// heat melts twice as slowly as High. As it melts:
///  - the solid block gets smaller: lower faster than narrower, the way butter slumps. It only ever shrinks, so its
///    collider never pushes against the pan (growing colliders were what made the old butter jump out);
///  - the melted part is poured into the pan's <see cref="PanLiquid"/>, which spreads, stays level, runs to the low
///    side when the pan tilts and pours out over the rim.
/// When nothing solid is left, the block is hidden and cannot be grabbed or collide; only the liquid remains. The
/// object stays (IsMelted = true, the tutorial reads it) until its pan has no liquid left, then it is destroyed.
///
/// Layout: the root has the Rigidbody (and the XRGrabInteractable). The origin of the root is the BOTTOM of the
/// item. The visual child (mesh + collider) is centered above it, as in Butter.prefab. Only the visual is scaled.
/// Colors go through a MaterialPropertyBlock, so no material instances are created.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class Meltable : MonoBehaviour
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    /// <summary>Liquid fat (m³) at which the pan counts as full of fat for the sizzle sound. 2e-5 m³ = 20 ml.</summary>
    const float FullFatVolume = 2e-5f;

    [Tooltip("Child with the mesh and the collider. It is centered above the root origin.")]
    [SerializeField] Transform m_Visual;

    [Header("Melting")]
    [Tooltip("Heat-seconds needed to melt fully. High heat (1) melts in this many seconds, Low heat (0.5) in twice as many.")]
    [SerializeField, Min(0.01f)] float m_MeltHeatSeconds = 8f;

    [Tooltip("Liquid made per volume of solid. Butter is about 80% fat; the water in it boils off.")]
    [SerializeField, Range(0.1f, 1f)] float m_LiquidYield = 0.8f;

    [Tooltip("The block sticks to the pan only when it moves slower than this (m/s) relative to the pan.")]
    [SerializeField] float m_MaxStickSpeed = 0.35f;

    [Header("Look")]
    [SerializeField] Color m_SolidColor = new Color(1f, 0.92f, 0.55f);
    [SerializeField] Color m_SoftColor = new Color(0.98f, 0.84f, 0.42f);
    [SerializeField, Range(0f, 1f)] float m_SolidSmoothness = 0.25f;
    [SerializeField, Range(0f, 1f)] float m_SoftSmoothness = 0.85f;

    [Header("Liquid")]
    [Tooltip("Color and opacity of the melted butter in the pan.")]
    [SerializeField] Color m_LiquidColor = new Color(0.98f, 0.8f, 0.3f, 0.8f);

    [Tooltip("Material with the LoveAtFirstBite/PanLiquid shader, for the liquid in the pan.")]
    [SerializeField] Material m_LiquidMaterial;

    [Tooltip("Particle material for the drops that pour out of a tilted pan.")]
    [SerializeField] Material m_DripMaterial;

    Rigidbody m_Body;
    XRBaseInteractable m_Interactable;
    Renderer m_Renderer;
    MaterialPropertyBlock m_Block;
    Vector3 m_BaseScale;
    Vector3 m_BasePosition;
    float m_SolidVolume;
    bool m_Initialized;

    float m_HeatSeconds;
    FixedJoint m_Joint;
    Pan m_StuckTo;
    UnityEngine.Events.UnityAction<SelectEnterEventArgs> m_OnGrab;

    static readonly List<Meltable> s_Active = new List<Meltable>();

    /// <summary>Raised once, when nothing solid is left.</summary>
    public event Action OnMelted;

    /// <summary>0 = solid, 1 = fully melted.</summary>
    public float Progress => Mathf.Clamp01(m_HeatSeconds / m_MeltHeatSeconds);

    /// <summary>True once nothing solid is left (the liquid is in the pan).</summary>
    public bool IsMelted { get; private set; }

    /// <summary>True while the solid block is stuck to a pan.</summary>
    public bool IsStuck => m_Joint != null;

    /// <summary>Volume (m³) of the solid block before melting.</summary>
    public float SolidVolume => m_SolidVolume;

    /// <summary>The pan the item is inside (or melted into). Null when none.</summary>
    public Pan CurrentPan { get; private set; }

    /// <summary>All enabled meltables in the scene.</summary>
    public static IReadOnlyList<Meltable> Active => s_Active;

    void OnEnable()
    {
        if (!s_Active.Contains(this)) s_Active.Add(this);
    }

    void OnDisable()
    {
        s_Active.Remove(this);
        Unstick();
    }

    /// <summary>
    /// How much fat this solid item puts in its pan, 0..1: solid butter 0.4, rising to 1 while it melts. Once melted
    /// it is 0, because the fat is then counted as the pan's liquid (see <see cref="FatIn"/>). Used by the sizzle sound.
    /// </summary>
    public float FatAmount => IsMelted ? 0f : 0.4f + 0.6f * Progress;

    /// <summary>Total fat in the given pan, clamped to 0..1: solid or melting butter plus the liquid fat in it.</summary>
    public static float FatIn(Pan pan)
    {
        if (pan == null) return 0f;
        float fat = 0f;
        for (int i = 0; i < s_Active.Count; i++)
        {
            var item = s_Active[i];
            if (item != null && item.CurrentPan == pan) fat += item.FatAmount;
        }
        var liquid = PanLiquid.In(pan);
        if (liquid != null) fat += liquid.Volume / FullFatVolume;
        return Mathf.Clamp01(fat);
    }

    void Awake() => Initialize();

    /// <summary>Sets up the item from code (editor builders and tests).</summary>
    public void Configure(Transform visual, float meltHeatSeconds, Material liquidMaterial = null, Material dripMaterial = null)
    {
        m_Visual = visual;
        m_MeltHeatSeconds = Mathf.Max(0.01f, meltHeatSeconds);
        m_LiquidMaterial = liquidMaterial;
        m_DripMaterial = dripMaterial;
        m_Initialized = false;
        Initialize();
    }

    void Initialize()
    {
        if (m_Initialized) return;
        m_Initialized = true;

        m_Body = GetComponent<Rigidbody>();
        m_Interactable = GetComponent<XRBaseInteractable>();
        if (m_Visual == null && transform.childCount > 0) m_Visual = transform.GetChild(0);
        if (m_Visual == null) m_Visual = transform;

        m_BaseScale = m_Visual.localScale;
        m_BasePosition = m_Visual.localPosition;
        m_Renderer = m_Visual.GetComponentInChildren<Renderer>();
        m_Block ??= new MaterialPropertyBlock();
        m_SolidVolume = MeasureVolume();
        ApplyMelting(Progress);
    }

    // Volume of the visual mesh box in world units (a 6 x 2.5 x 4 cm block is 6e-5 m³ = 60 ml).
    float MeasureVolume()
    {
        var filter = m_Visual.GetComponent<MeshFilter>();
        var size = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds.size : Vector3.one;
        var world = Vector3.Scale(size, m_Visual.lossyScale);
        return Mathf.Abs(world.x * world.y * world.z);
    }

    void FixedUpdate()
    {
        if (IsMelted)
        {
            // The block is only a record now. Remove it once the butter it became has left the pan.
            var liquid = PanLiquid.In(CurrentPan);
            if (CurrentPan == null || liquid == null || liquid.Volume <= 1e-8f) Destroy(gameObject);
            return;
        }

        if (m_Joint == null && m_StuckTo != null) Unstick(); // joint broken or removed
        bool held = m_Interactable != null && m_Interactable.isSelected;
        if (held && m_StuckTo != null) Unstick();

        CurrentPan = m_StuckTo != null ? m_StuckTo : FindPan();
        if (CurrentPan == null) return;

        if (m_StuckTo == null && !held) TryStick(CurrentPan);

        float heat = CurrentPan.CurrentHeat;
        if (heat > 0f) AddHeat(heat, Time.fixedDeltaTime);
    }

    /// <summary>Adds heat * dt heat-seconds. Zero or negative values and an already melted item are ignored.</summary>
    public void AddHeat(float heat, float dt)
    {
        Initialize();
        float amount = heat * dt;
        if (IsMelted || amount <= 0f) return;

        float before = Progress;
        m_HeatSeconds += amount;
        float after = Progress;

        ApplyMelting(after);
        PourMelted(after - before);
        if (after >= 1f) FinishMelting();
    }

    // The part that melted this step goes into the pan as liquid, starting where the block sits.
    void PourMelted(float fraction)
    {
        if (fraction <= 0f || CurrentPan == null) return;
        var liquid = PanLiquid.For(CurrentPan, m_LiquidMaterial, m_DripMaterial);
        liquid.Add(m_SolidVolume * fraction * m_LiquidYield, m_LiquidColor, m_Body.worldCenterOfMass);
    }

    Pan FindPan()
    {
        var center = m_Body.worldCenterOfMass;
        var pans = Pan.Active;
        for (int i = 0; i < pans.Count; i++)
        {
            var pan = pans[i];
            if (pan != null && pan.ContainsPoint(center)) return pan;
        }
        return null;
    }

    bool TryStick(Pan pan)
    {
        if (m_Body.isKinematic) return false;
        var panBody = pan.GetComponent<Rigidbody>();
        if (panBody == null) return false;

        var center = m_Body.worldCenterOfMass;
        var relative = m_Body.linearVelocity - panBody.GetPointVelocity(center);
        if (relative.magnitude > m_MaxStickSpeed) return false;

        m_Joint = gameObject.AddComponent<FixedJoint>();
        m_Joint.connectedBody = panBody;
        m_StuckTo = pan;

        if (m_Interactable != null)
        {
            m_OnGrab = _ => Unstick();
            m_Interactable.selectEntered.AddListener(m_OnGrab);
        }
        m_Body.WakeUp();
        return true;
    }

    void Unstick()
    {
        if (m_Joint != null) Destroy(m_Joint);
        m_Joint = null;
        m_StuckTo = null;
        if (m_Interactable != null && m_OnGrab != null) m_Interactable.selectEntered.RemoveListener(m_OnGrab);
        m_OnGrab = null;
    }

    // Shrinks the solid block. With f the solid fraction left, the height goes as f^0.6 and the width as f^0.2, so
    // the volume follows f, the block slumps (gets low faster than narrow) and no size ever grows.
    void ApplyMelting(float progress)
    {
        float left = Mathf.Clamp01(1f - progress);
        float height = Mathf.Pow(left, 0.6f);
        float width = Mathf.Pow(left, 0.2f);

        if (m_Visual != transform)
        {
            m_Visual.localScale = new Vector3(m_BaseScale.x * width, m_BaseScale.y * height, m_BaseScale.z * width);
            m_Visual.localPosition = new Vector3(m_BasePosition.x, m_BasePosition.y * height, m_BasePosition.z);
        }

        if (m_Renderer == null) return;
        float soft = progress * progress * (3f - 2f * progress);
        m_Renderer.GetPropertyBlock(m_Block);
        m_Block.SetColor(BaseColorId, Color.Lerp(m_SolidColor, m_SoftColor, soft));
        m_Block.SetFloat(SmoothnessId, Mathf.Lerp(m_SolidSmoothness, m_SoftSmoothness, soft));
        m_Renderer.SetPropertyBlock(m_Block);
    }

    void FinishMelting()
    {
        IsMelted = true;
        var pan = CurrentPan;
        Unstick();

        // Nothing solid is left: it cannot be seen, grabbed or hit any more. Disabling the interactable also drops it
        // from the hand.
        if (m_Interactable != null) m_Interactable.enabled = false;
        foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
        m_Body.isKinematic = true;
        m_Body.detectCollisions = false;
        m_Body.interpolation = RigidbodyInterpolation.None;
        if (pan != null) transform.SetParent(pan.transform, true);

        OnMelted?.Invoke();
    }

    [ContextMenu("Debug: Melt 25%")]
    void DebugMelt() => AddHeat(m_MeltHeatSeconds * 0.25f, 1f);
}
