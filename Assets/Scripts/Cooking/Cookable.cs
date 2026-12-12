using System;
using UnityEngine;

/// <summary>
/// Accumulates heat and moves through Raw, AlmostDone, Cooked, Burned using a CookingProfile.
/// Heat is measured in heat-seconds (burner heat multiplied by seconds).
/// The state only moves forward.
///
/// Heat is kept for each side of the food. The flat side that points down is the one on the pan, so it gets the heat.
/// After the player flips the food, the other side starts to cook while the first keeps what it had.
/// The state used by smoke and the alarm follows the most cooked side.
///
/// How it looks depends on the materials of the profile:
///  - If they use the CookableSear shader, ONE material is used and every side shows its own state: the side on the pan
///    browns and burns while the other stays raw. The colors of the four states are taken from the four materials of the
///    profile and sent to the renderer in a MaterialPropertyBlock.
///  - Otherwise (a plain material for each state) the material of the whole object is swapped at each state change.
/// </summary>
public class Cookable : MonoBehaviour
{
    const string RampProperty = "_CookRamp";

    static readonly int CookRampId = Shader.PropertyToID(RampProperty);
    static readonly int RawColorId = Shader.PropertyToID("_RawColor");
    static readonly int AlmostDoneColorId = Shader.PropertyToID("_AlmostDoneColor");
    static readonly int CookedColorId = Shader.PropertyToID("_CookedColor");
    static readonly int BurnedColorId = Shader.PropertyToID("_BurnedColor");
    static readonly int AlmostDoneAtId = Shader.PropertyToID("_AlmostDoneAt");
    static readonly int CookedAtId = Shader.PropertyToID("_CookedAt");
    static readonly int SearDownId = Shader.PropertyToID("_SearDown");
    static readonly int SearUpId = Shader.PropertyToID("_SearUp");
    static readonly int SearAxisId = Shader.PropertyToID("_SearAxis");

    // Skip sending a new value to the renderer when it moved by less than this (0 to 1 scale).
    const float SearSendThreshold = 0.002f;

    [SerializeField] IngredientKind m_Kind = IngredientKind.Steak;
    [SerializeField] CookingProfile m_Profile;
    [SerializeField] Renderer m_TargetRenderer;

    [Tooltip("Axis (in the mesh's own space) that separates the two sides of the food. Leave at 0,0,0 to use the thin axis of the mesh. " +
             "Set it for food that is not flat, like a whole mushroom (0,1,0: cap on one side, stem on the other).")]
    [SerializeField] Vector3 m_FlatAxisOverride = Vector3.zero;

    float m_HeatDown;
    float m_HeatUp;
    CookState m_State = CookState.Raw;
    bool m_Initialized;

    MeshFilter m_Filter;
    Mesh m_AxisMesh;
    bool m_AxisKnown;
    Vector3 m_FlatAxis = Vector3.up;

    MaterialPropertyBlock m_Block;
    bool m_StaticDirty = true;
    float m_SentSearDown = -1f;
    float m_SentSearUp = -1f;

    /// <summary>Raised once per state change, with the new state.</summary>
    public event Action<CookState> OnStateChanged;

    public IngredientKind Kind => m_Kind;
    public CookState State => m_State;

    /// <summary>A steak with one browned side still needs turning before it can be served.</summary>
    public CookState ServingState
    {
        get
        {
            if (m_Kind != IngredientKind.Steak || m_State != CookState.Cooked) return m_State;
            if (!TryGetEntry(out var entry)) return CookState.AlmostDone;
            var cue = CookIndicatorModel.CueFor(entry, m_HeatDown, m_HeatUp);
            return (cue & CookCue.Ready) != 0 ? CookState.Cooked : CookState.AlmostDone;
        }
    }

    /// <summary>Heat-seconds of the most cooked side. This is what the state is based on.</summary>
    public float HeatSeconds => Mathf.Max(m_HeatDown, m_HeatUp);

    /// <summary>Heat-seconds of the side the mesh's flat axis points away from. It is the side on the pan when the +axis side is up.</summary>
    public float HeatDownSeconds => m_HeatDown;

    /// <summary>Heat-seconds of the opposite side (the one the flat axis points to).</summary>
    public float HeatUpSeconds => m_HeatUp;

    /// <summary>How cooked the down side is, 0 (raw) to 1 (as cooked as when burned).</summary>
    public float SearDown => SearOf(m_HeatDown);

    /// <summary>How cooked the up side is, 0 (raw) to 1 (as cooked as when burned).</summary>
    public float SearUp => SearOf(m_HeatUp);

    /// <summary>The thin direction of the mesh in its own space. It separates the two sides of the food.</summary>
    public Vector3 FlatAxis => m_FlatAxis;

    /// <summary>0 = raw, 1 = cooked (and beyond). Smooth, unlike State. Used by the pan sizzle sound.</summary>
    public float CookProgress
    {
        get
        {
            if (TryGetEntry(out var entry) && entry.cookedAt > 0f) return Mathf.Clamp01(HeatSeconds / entry.cookedAt);
            return m_State >= CookState.Cooked ? 1f : m_State == CookState.AlmostDone ? 0.5f : 0f;
        }
    }

    /// <summary>0 until cooked, then grows to 1 when burned. Smooth, unlike State.</summary>
    public float BurnProgress
    {
        get
        {
            if (m_State == CookState.Burned) return 1f;
            if (!TryGetEntry(out var entry) || entry.burnedAt <= entry.cookedAt) return 0f;
            return Mathf.Clamp01((HeatSeconds - entry.cookedAt) / (entry.burnedAt - entry.cookedAt));
        }
    }

    /// <summary>
    /// The thin axis of a box with this size: the direction of its smallest dimension. Y wins ties, then Z.
    /// Flat food (a steak, a mushroom slice) is thin between its two big faces, and that is the axis that tells the faces apart.
    /// </summary>
    public static Vector3 FlatAxisOf(Vector3 size)
    {
        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        if (size.y <= size.x && size.y <= size.z) return Vector3.up;
        return size.z <= size.x ? Vector3.forward : Vector3.right;
    }

    void Awake() => Initialize();

    /// <summary>Sets up profile, kind and renderer from code (editor builders and tests).</summary>
    public void Configure(IngredientKind kind, CookingProfile profile, Renderer targetRenderer = null)
    {
        m_Kind = kind;
        m_Profile = profile;
        m_TargetRenderer = targetRenderer;
        m_Initialized = false;
        m_AxisKnown = false;
        m_StaticDirty = true;
        Initialize();
    }

    /// <summary>
    /// Copies an existing cook progress onto this instance (used when an item is split by the
    /// knife, so each half keeps the state and the sear it was cut with instead of resetting to Raw).
    /// </summary>
    public void AdoptState(CookState state, float heatDownSeconds, float heatUpSeconds)
    {
        Initialize();
        m_State = state;
        m_HeatDown = Mathf.Max(0f, heatDownSeconds);
        m_HeatUp = Mathf.Max(0f, heatUpSeconds);
        ApplyMaterial();
        PushToRenderer(true);
        OnStateChanged?.Invoke(m_State);
    }

    /// <summary>Same as the other overload, with the same heat on both sides.</summary>
    public void AdoptState(CookState state, float heatSeconds) => AdoptState(state, heatSeconds, heatSeconds);

    void Initialize()
    {
        if (m_Initialized) return;
        m_Initialized = true;

        if (m_TargetRenderer == null) m_TargetRenderer = GetComponentInChildren<Renderer>();
        m_Filter = m_TargetRenderer != null ? m_TargetRenderer.GetComponent<MeshFilter>() : null;

        ApplyMaterial();
        PushToRenderer(true);
    }

    /// <summary>
    /// Adds heat * dt heat-seconds to the side that points down. Zero or negative values are ignored.
    /// </summary>
    public void AddHeat(float heat, float dt)
    {
        Initialize();

        float amount = heat * dt;
        if (amount <= 0f) return;

        UpdateFlatAxis();
        if (IsFlippedOver) m_HeatUp += amount;
        else m_HeatDown += amount;

        PushToRenderer(false);

        if (!TryGetEntry(out var entry)) return;

        var next = entry.StateAt(HeatSeconds);
        if (next <= m_State) return;

        m_State = next;
        ApplyMaterial();
        OnStateChanged?.Invoke(m_State);
    }

    // True when the side the flat axis points to is the one facing down, so the "up" side is the one on the pan.
    bool IsFlippedOver
    {
        get
        {
            var axisOwner = m_TargetRenderer != null ? m_TargetRenderer.transform : transform;
            return Vector3.Dot(axisOwner.TransformDirection(m_FlatAxis), Vector3.up) < 0f;
        }
    }

    // The mesh can change (a cut half gets a new mesh), and then the thin axis can be another one.
    void UpdateFlatAxis()
    {
        var mesh = m_Filter != null ? m_Filter.sharedMesh : null;
        if (m_AxisKnown && mesh == m_AxisMesh) return;

        m_AxisKnown = true;
        m_AxisMesh = mesh;

        if (m_FlatAxisOverride.sqrMagnitude > 1e-6f) m_FlatAxis = m_FlatAxisOverride.normalized;
        else m_FlatAxis = mesh != null ? FlatAxisOf(mesh.bounds.size) : Vector3.up;

        m_StaticDirty = true;
    }

    /// <summary>Sets the axis that separates the two sides, or clears it (zero) to use the thin axis of the mesh.</summary>
    public void SetFlatAxisOverride(Vector3 axis)
    {
        m_FlatAxisOverride = axis;
        m_AxisKnown = false;
    }

    /// <summary>
    /// Heat-seconds of the side facing down right now (the one on the pan) and of the side facing up.
    /// Unlike HeatDownSeconds / HeatUpSeconds this follows the world, so it changes when the food is flipped.
    /// </summary>
    public void GetWorldSideHeat(out float bottomHeatSeconds, out float topHeatSeconds)
    {
        Initialize();
        UpdateFlatAxis();
        bool flipped = IsFlippedOver;
        bottomHeatSeconds = flipped ? m_HeatUp : m_HeatDown;
        topHeatSeconds = flipped ? m_HeatDown : m_HeatUp;
    }

    /// <summary>The profile entry for this ingredient kind. False when there is no profile or no entry for the kind.</summary>
    public bool TryGetProfileEntry(out CookingProfile.Entry entry) => TryGetEntry(out entry);

    float SearOf(float heatSeconds)
    {
        if (!TryGetEntry(out var entry) || entry.burnedAt <= 0f) return 0f;
        return Mathf.Clamp01(heatSeconds / entry.burnedAt);
    }

    bool TryGetEntry(out CookingProfile.Entry entry)
    {
        entry = null;
        return m_Profile != null && m_Profile.TryGetEntry(m_Kind, out entry);
    }

    // True when the profile materials use the per-side shader, so one material is enough for every state.
    static bool UsesRamp(CookingProfile.Entry entry) => entry.raw != null && entry.raw.HasProperty(RampProperty);

    void ApplyMaterial()
    {
        if (m_TargetRenderer == null || !TryGetEntry(out var entry)) return;

        // With the per-side shader every state looks different through the property block, not through the material.
        var material = UsesRamp(entry) ? entry.raw : entry.MaterialFor(m_State);
        if (material != null && m_TargetRenderer.sharedMaterial != material) m_TargetRenderer.sharedMaterial = material;
    }

    // A property block is kept by the renderer when its material is swapped, and it reaches every material of the
    // renderer (a cut piece has a second material on the cut face). So nothing is lost when the state changes.
    void PushToRenderer(bool force)
    {
        if (m_TargetRenderer == null) return;

        UpdateFlatAxis();

        float down = SearDown;
        float up = SearUp;
        bool sideChanged = force
            || Mathf.Abs(down - m_SentSearDown) >= SearSendThreshold
            || Mathf.Abs(up - m_SentSearUp) >= SearSendThreshold;
        if (!sideChanged && !m_StaticDirty) return;

        if (m_Block == null) m_Block = new MaterialPropertyBlock();
        m_TargetRenderer.GetPropertyBlock(m_Block);

        m_Block.SetFloat(SearDownId, down);
        m_Block.SetFloat(SearUpId, up);
        if (m_StaticDirty || force) WriteStatic(m_Block);

        m_TargetRenderer.SetPropertyBlock(m_Block);

        m_SentSearDown = down;
        m_SentSearUp = up;
    }

    // Values that do not change while the food cooks: the axis, the colors of the states and where they start.
    void WriteStatic(MaterialPropertyBlock block)
    {
        block.SetVector(SearAxisId, new Vector4(m_FlatAxis.x, m_FlatAxis.y, m_FlatAxis.z, 0f));

        if (TryGetEntry(out var entry) && UsesRamp(entry))
        {
            float burn = Mathf.Max(entry.burnedAt, 0.0001f);
            block.SetFloat(CookRampId, 1f);
            block.SetColor(RawColorId, ColorOf(entry.raw));
            block.SetColor(AlmostDoneColorId, ColorOf(entry.almostDone));
            block.SetColor(CookedColorId, ColorOf(entry.cooked));
            block.SetColor(BurnedColorId, ColorOf(entry.burned));
            block.SetFloat(AlmostDoneAtId, Mathf.Clamp01(entry.almostDoneAt / burn));
            block.SetFloat(CookedAtId, Mathf.Clamp01(entry.cookedAt / burn));
        }

        m_StaticDirty = false;
    }

    static Color ColorOf(Material material)
    {
        if (material == null) return Color.white;
        if (material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
        return material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
    }

    [ContextMenu("Debug: Add 10 heat-seconds")]
    void DebugAddHeat() => AddHeat(10f, 1f);
}
