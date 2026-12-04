using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Butter (or anything else) that melts in a hot pan.
///
/// While the center of mass is inside the Contents volume of a Pan that gets heat, the item gathers heat-seconds
/// (pan heat multiplied by seconds, the same unit as Cookable). Low heat therefore melts twice as slowly as High.
/// While it melts, the visual child gets flatter and wider and turns glossy and more golden.
///
/// When fully melted the item stops being an object: it can no longer be grabbed, its colliders turn off, and it
/// becomes a thin round puddle stuck to the base of the pan (it follows the pan). At the end of its lifetime the
/// puddle shrinks away and the object is destroyed.
///
/// Layout: the root has the Rigidbody (and the XRGrabInteractable). The origin of the root is the BOTTOM of the
/// item. The visual child (mesh + collider) is centered above it, as in Butter.prefab. Only the visual is scaled.
/// Colors go through a MaterialPropertyBlock, so no material instances are created.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class Meltable : MonoBehaviour
{
    const int MaxRayHits = 16;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    static Mesh s_DiskMesh;

    [Tooltip("Child with the mesh and the collider. It is centered above the root origin.")]
    [SerializeField] Transform m_Visual;

    [Header("Melting")]
    [Tooltip("Heat-seconds needed to melt fully. High heat (1) melts in this many seconds, Low heat (0.5) in twice as many.")]
    [SerializeField, Min(0.01f)] float m_MeltHeatSeconds = 8f;

    [Tooltip("Width and depth of the visual when fully melted, relative to the solid item.")]
    [SerializeField, Min(1f)] float m_SpreadWhenMelted = 1.5f;

    [Tooltip("Height of the visual when fully melted, relative to the solid item.")]
    [SerializeField, Range(0.05f, 1f)] float m_HeightWhenMelted = 0.25f;

    [Header("Look")]
    [SerializeField] Color m_SolidColor = new Color(1f, 0.92f, 0.55f);
    [SerializeField] Color m_MeltedColor = new Color(0.95f, 0.75f, 0.25f);
    [SerializeField, Range(0f, 1f)] float m_SolidSmoothness = 0.25f;
    [SerializeField, Range(0f, 1f)] float m_MeltedSmoothness = 0.9f;

    [Header("Puddle")]
    [Tooltip("Diameter (m) the puddle spreads to on the pan base.")]
    [SerializeField, Min(0.01f)] float m_PuddleDiameter = 0.12f;

    [Tooltip("Thickness (m) of the puddle.")]
    [SerializeField, Min(0.0005f)] float m_PuddleThickness = 0.003f;

    [Tooltip("Seconds the puddle stays in the pan before it is gone. It spreads during the first 20% and shrinks away during the last 30%.")]
    [SerializeField, Min(0.01f)] float m_PuddleLifetime = 15f;

    Rigidbody m_Body;
    Renderer m_Renderer;
    MaterialPropertyBlock m_Block;
    Vector3 m_BaseScale;
    Vector3 m_BasePosition;
    bool m_Initialized;
    readonly RaycastHit[] m_RayHits = new RaycastHit[MaxRayHits];

    float m_HeatSeconds;
    float m_PuddleAge;
    float m_PuddleStartDiameter;

    /// <summary>Raised once, when the item is fully melted and turns into a puddle.</summary>
    public event Action OnMelted;

    /// <summary>0 = solid, 1 = fully melted.</summary>
    public float Progress => Mathf.Clamp01(m_HeatSeconds / m_MeltHeatSeconds);

    /// <summary>True once the item has turned into a puddle.</summary>
    public bool IsMelted { get; private set; }

    /// <summary>The pan the item is inside (or the pan the puddle is stuck to). Null when none.</summary>
    public Pan CurrentPan { get; private set; }

    static readonly List<Meltable> s_Active = new List<Meltable>();

    /// <summary>All enabled meltables in the scene.</summary>
    public static IReadOnlyList<Meltable> Active => s_Active;

    void OnEnable()
    {
        if (!s_Active.Contains(this)) s_Active.Add(this);
    }

    void OnDisable() => s_Active.Remove(this);

    /// <summary>
    /// How much fat this item puts in its pan, 0..1: solid butter 0.4, rising to 1 while it melts, then the puddle
    /// fades back to 0 as it shrinks away. Used by the pan sizzle sound.
    /// </summary>
    public float FatAmount
    {
        get
        {
            if (!IsMelted) return 0.4f + 0.6f * Progress;
            float t = m_PuddleAge / m_PuddleLifetime;
            return Mathf.Clamp01((1f - t) / 0.3f);
        }
    }

    /// <summary>Total fat (butter, solid or melted) in the given pan, clamped to 0..1.</summary>
    public static float FatIn(Pan pan)
    {
        if (pan == null) return 0f;
        float fat = 0f;
        for (int i = 0; i < s_Active.Count; i++)
        {
            var item = s_Active[i];
            if (item != null && item.CurrentPan == pan) fat += item.FatAmount;
        }
        return Mathf.Clamp01(fat);
    }

    void Awake() => Initialize();

    /// <summary>Sets up the item from code (editor builders and tests).</summary>
    public void Configure(Transform visual, float meltHeatSeconds, float puddleLifetime)
    {
        m_Visual = visual;
        m_MeltHeatSeconds = Mathf.Max(0.01f, meltHeatSeconds);
        m_PuddleLifetime = Mathf.Max(0.01f, puddleLifetime);
        m_Initialized = false;
        Initialize();
    }

    void Initialize()
    {
        if (m_Initialized) return;
        m_Initialized = true;

        m_Body = GetComponent<Rigidbody>();
        if (m_Visual == null && transform.childCount > 0) m_Visual = transform.GetChild(0);
        if (m_Visual == null) m_Visual = transform;

        m_BaseScale = m_Visual.localScale;
        m_BasePosition = m_Visual.localPosition;
        m_Renderer = m_Visual.GetComponentInChildren<Renderer>();
        m_Block ??= new MaterialPropertyBlock();
        ApplyMelting(Progress);
    }

    void FixedUpdate()
    {
        if (IsMelted)
        {
            UpdatePuddle(Time.fixedDeltaTime);
            return;
        }

        CurrentPan = FindPan();
        float heat = CurrentPan != null ? CurrentPan.CurrentHeat : 0f;
        if (heat <= 0f) return;

        AddHeat(heat, Time.fixedDeltaTime);
    }

    /// <summary>Adds heat * dt heat-seconds. Zero or negative values and an already melted item are ignored.</summary>
    public void AddHeat(float heat, float dt)
    {
        Initialize();
        float amount = heat * dt;
        if (IsMelted || amount <= 0f) return;

        m_HeatSeconds += amount;
        ApplyMelting(Progress);
        if (Progress >= 1f) BecomePuddle();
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

    // Flattens and widens the visual. The bottom stays on the root origin, so the item stays on the pan.
    void ApplyMelting(float progress)
    {
        float eased = progress * progress * (3f - 2f * progress);
        float spread = Mathf.Lerp(1f, m_SpreadWhenMelted, eased);
        float height = Mathf.Lerp(1f, m_HeightWhenMelted, eased);

        if (m_Visual != transform)
        {
            m_Visual.localScale = new Vector3(m_BaseScale.x * spread, m_BaseScale.y * height, m_BaseScale.z * spread);
            m_Visual.localPosition = new Vector3(m_BasePosition.x, m_BasePosition.y * height, m_BasePosition.z);
        }

        ApplyLook(eased);
    }

    void ApplyLook(float melted)
    {
        if (m_Renderer == null) return;
        m_Renderer.GetPropertyBlock(m_Block);
        m_Block.SetColor(BaseColorId, Color.Lerp(m_SolidColor, m_MeltedColor, melted));
        m_Block.SetFloat(SmoothnessId, Mathf.Lerp(m_SolidSmoothness, m_MeltedSmoothness, melted));
        m_Renderer.SetPropertyBlock(m_Block);
    }

    void BecomePuddle()
    {
        IsMelted = true;

        // A puddle cannot be picked up. Disabling the interactable also drops it from the hand.
        var interactable = GetComponent<XRBaseInteractable>();
        if (interactable != null) interactable.enabled = false;

        var pan = CurrentPan != null ? CurrentPan : FindPan();
        CurrentPan = pan;

        // Rest point on the pan base, found before the colliders are turned off.
        Vector3 rest = transform.position;
        Vector3 up = pan != null ? pan.transform.up : Vector3.up;
        if (pan != null) TryFindPanSurface(pan, up, ref rest);

        foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
        m_Body.isKinematic = true;
        m_Body.detectCollisions = false;
        m_Body.interpolation = RigidbodyInterpolation.None;

        var forward = Vector3.ProjectOnPlane(transform.forward, up);
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(transform.up, up);
        var rotation = forward.sqrMagnitude < 1e-4f ? Quaternion.identity : Quaternion.LookRotation(forward.normalized, up);
        transform.SetPositionAndRotation(rest, rotation);
        if (pan != null) transform.SetParent(pan.transform, true);

        // Swap the box for a flat disk with the same footprint.
        if (m_Visual != transform)
        {
            var filter = m_Visual.GetComponent<MeshFilter>();
            var disk = DiskMesh();
            if (filter != null && disk != null) filter.sharedMesh = disk;
            m_Visual.localRotation = Quaternion.identity;
        }

        m_PuddleStartDiameter = Mathf.Max(m_BaseScale.x, m_BaseScale.z) * m_SpreadWhenMelted;
        m_PuddleAge = 0f;
        ApplyPuddle(0f);
        ApplyLook(1f);

        OnMelted?.Invoke();
    }

    // Highest point of the pan's own colliders under the item, along the pan's down direction.
    bool TryFindPanSurface(Pan pan, Vector3 up, ref Vector3 rest)
    {
        var panBody = pan.GetComponent<Rigidbody>();
        var origin = m_Body.worldCenterOfMass + up * 0.1f;
        int count = Physics.RaycastNonAlloc(origin, -up, m_RayHits, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var hit = m_RayHits[i];
            if (hit.rigidbody != panBody || hit.distance >= best) continue;
            best = hit.distance;
            rest = hit.point;
        }
        return best < float.MaxValue;
    }

    void UpdatePuddle(float dt)
    {
        m_PuddleAge += dt;
        float t = m_PuddleAge / m_PuddleLifetime;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        ApplyPuddle(t);
    }

    // t: 0..1 over the puddle lifetime. Spreads in the first 20%, shrinks away in the last 30%.
    void ApplyPuddle(float t)
    {
        if (m_Visual == transform) return;

        float spreadT = Mathf.Clamp01(t / 0.2f);
        spreadT = spreadT * spreadT * (3f - 2f * spreadT);
        float diameter = Mathf.Lerp(m_PuddleStartDiameter, m_PuddleDiameter, spreadT);

        float fade = Mathf.Clamp01((1f - t) / 0.3f);
        diameter *= fade;
        float thickness = m_PuddleThickness * fade;

        // The built-in cylinder is 2 units tall and 1 unit wide.
        m_Visual.localScale = new Vector3(diameter, thickness * 0.5f, diameter);
        m_Visual.localPosition = new Vector3(0f, thickness * 0.5f, 0f);
    }

    static Mesh DiskMesh()
    {
        if (s_DiskMesh != null) return s_DiskMesh;
        var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        s_DiskMesh = temp.GetComponent<MeshFilter>().sharedMesh; // built-in mesh, outlives the temp object
        temp.SetActive(false); // its collider must not touch anything before Destroy runs
        Destroy(temp);
        return s_DiskMesh;
    }

    [ContextMenu("Debug: Melt 25%")]
    void DebugMelt() => AddHeat(m_MeltHeatSeconds * 0.25f, 1f);
}
