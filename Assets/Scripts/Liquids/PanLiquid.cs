using UnityEngine;

/// <summary>
/// Liquid in a pan (melted butter now, oil later). Added to the pan at runtime the first time something pours into
/// it, so the Pan prefab does not change.
///
/// The liquid is a volume (m³) with one color, mixed by volume when different liquids are added. Its surface always
/// stays level with the world: tilt the pan and the liquid runs to the low side, tilt it past the rim and the extra
/// pours out as drops (the volume goes down). Upside down, everything pours out.
///
/// It is drawn with a cylinder that fills the inside of the pan and the LoveAtFirstBite/PanLiquid shader, which cuts
/// the cylinder at the surface plane. While the pan holds any liquid, a thin glossy film also covers the part of
/// the floor the liquid has reached, so a little butter still looks like a coated pan.
///
/// The inside of the pan comes from the Pan's Contents box; the floor is found by a ray down onto the pan's own
/// colliders (where the food rests). Purely visual: cooking and the score do not read it.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Pan))]
public class PanLiquid : MonoBehaviour
{
    const int Segments = 32;
    const int MaxRayHits = 16;

    static readonly int PlanePointId = Shader.PropertyToID("_PlanePoint");
    static readonly int PlaneNormalId = Shader.PropertyToID("_PlaneNormal");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int FilmId = Shader.PropertyToID("_Film");
    static readonly int SpreadCenterId = Shader.PropertyToID("_SpreadCenter");
    static readonly int SpreadRadiusId = Shader.PropertyToID("_SpreadRadius");

    [Tooltip("Gap (m) between the pan floor and the liquid, so the two surfaces do not flicker.")]
    [SerializeField] float m_FloorOffset = 0.0008f;

    [Tooltip("Depth (m) of the pan from the floor to the rim. Liquid above it pours out.")]
    [SerializeField] float m_RimHeight = 0.025f;

    [Tooltip("Space (m) kept between the liquid and the pan wall.")]
    [SerializeField] float m_WallGap = 0.003f;

    [Tooltip("How fast (m/s) a fresh liquid spreads over the floor from where it was poured, while the pan is level.")]
    [SerializeField] float m_SpreadSpeed = 0.03f;

    [Tooltip("Tilt (degrees) above which the liquid runs over the whole floor at once.")]
    [SerializeField] float m_RunTilt = 4f;

    [Tooltip("Spilled volume (m³) per drop. 1e-6 m³ = 1 ml.")]
    [SerializeField] float m_VolumePerDrop = 4e-7f;

    Pan m_Pan;
    LiquidVolume m_Shape;
    Transform m_Frame;          // origin at the floor center, axes of the pan
    MeshRenderer m_Renderer;
    MaterialPropertyBlock m_Block;
    ParticleSystem m_Drips;
    bool m_Built;

    float m_Volume;
    Color m_Color = Color.clear;
    Vector2 m_SpreadCenter;     // in the frame, x and z
    float m_SpreadRadius;
    float m_DropDebt;

    /// <summary>Liquid in the pan, in m³ (1e-6 m³ = 1 ml).</summary>
    public float Volume => m_Volume;

    /// <summary>Volume-weighted color of the liquid.</summary>
    public Color Color => m_Color;

    /// <summary>Liquid poured out over the rim since the start, in m³.</summary>
    public float Spilled { get; private set; }

    /// <summary>World height of the liquid surface. Only meaningful while there is liquid.</summary>
    public float SurfaceHeight { get; private set; }

    public Pan Pan => m_Pan != null ? m_Pan : m_Pan = GetComponent<Pan>();

    /// <summary>The liquid of a pan, added if it is missing. The materials are only used the first time.</summary>
    public static PanLiquid For(Pan pan, Material liquidMaterial, Material dripMaterial)
    {
        if (pan == null) return null;
        var liquid = pan.GetComponent<PanLiquid>();
        if (liquid == null) liquid = pan.gameObject.AddComponent<PanLiquid>();
        liquid.Build(liquidMaterial, dripMaterial);
        return liquid;
    }

    /// <summary>The liquid of a pan, or null when nothing was ever poured into it.</summary>
    public static PanLiquid In(Pan pan) => pan != null ? pan.GetComponent<PanLiquid>() : null;

    /// <summary>
    /// Pours liquid into the pan at a world point (where it starts to spread from). Returns the volume that stayed
    /// in the pan; the rest overflows at once.
    /// </summary>
    public float Add(float volume, Color color, Vector3 worldPoint)
    {
        if (volume <= 0f || m_Shape == null) return 0f;

        if (m_Volume <= 0f)
        {
            var local = m_Frame.InverseTransformPoint(worldPoint);
            var center = new Vector2(local.x, local.z);
            m_SpreadCenter = Vector2.ClampMagnitude(center, m_Shape.Radius);
            m_SpreadRadius = 0.01f;
            m_Color = color;
        }
        else
        {
            m_Color = Color.Lerp(m_Color, color, volume / (m_Volume + volume));
        }

        m_Volume += volume;
        float kept = volume;
        float capacity = m_Shape.Capacity(UpInFrame());
        if (m_Volume > capacity)
        {
            float extra = m_Volume - capacity;
            kept -= extra;
            Spill(extra);
        }
        return Mathf.Max(0f, kept);
    }

    void Build(Material liquidMaterial, Material dripMaterial)
    {
        if (m_Built) return;
        m_Built = true;

        var contents = Pan.ContentsVolume;
        var panTransform = transform;
        Vector3 centerLocal;
        float radius;
        if (contents != null)
        {
            var contentsCenter = panTransform.InverseTransformPoint(contents.transform.TransformPoint(contents.center));
            var half = Vector3.Scale(contents.size * 0.5f, Abs(contents.transform.lossyScale));
            half = Vector3.Scale(half, Inverse(Abs(panTransform.lossyScale)));
            radius = Mathf.Min(half.x, half.z) - m_WallGap;
            centerLocal = new Vector3(contentsCenter.x, contentsCenter.y - half.y, contentsCenter.z);
        }
        else
        {
            radius = 0.09f;
            centerLocal = Vector3.zero;
        }

        float floorY = FindFloor(panTransform.TransformPoint(centerLocal + Vector3.up * 0.05f), centerLocal.y);
        centerLocal.y = floorY + m_FloorOffset;

        var frame = new GameObject("Liquid");
        frame.transform.SetParent(panTransform, false);
        frame.transform.localPosition = centerLocal;
        m_Frame = frame.transform;

        float scale = Mathf.Abs(panTransform.lossyScale.x);
        m_Shape = new LiquidVolume(radius * scale, m_RimHeight);

        frame.AddComponent<MeshFilter>().sharedMesh = BuildCylinder(radius, m_RimHeight / Mathf.Max(scale, 1e-4f));
        m_Renderer = frame.AddComponent<MeshRenderer>();
        m_Renderer.sharedMaterial = liquidMaterial;
        m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
        m_Renderer.enabled = false;
        m_Block = new MaterialPropertyBlock();

        m_Drips = BuildDrips(frame.transform, dripMaterial);
    }

    // Top of the pan's own colliders under the pan center (where the food rests). Falls back to the Contents bottom.
    float FindFloor(Vector3 worldStart, float fallbackLocalY)
    {
        var hits = new RaycastHit[MaxRayHits];
        int count = Physics.RaycastNonAlloc(worldStart, -transform.up, hits, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        var body = Pan.GetComponent<Rigidbody>();
        float best = float.MaxValue;
        float floor = fallbackLocalY;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].rigidbody != body || hits[i].distance >= best) continue;
            best = hits[i].distance;
            floor = transform.InverseTransformPoint(hits[i].point).y;
        }
        return floor;
    }

    void LateUpdate()
    {
        if (m_Shape == null) return;

        var up = UpInFrame();

        // Too much liquid for this tilt: the extra runs over the rim.
        float capacity = m_Shape.Capacity(up);
        if (m_Volume > capacity) Spill(m_Volume - capacity);

        bool has = m_Volume > 1e-8f;
        m_Renderer.enabled = has;
        if (!has) return;

        float tilt = Vector3.Angle(up, Vector3.up);
        m_SpreadRadius = tilt > m_RunTilt
            ? m_Shape.Radius * 2f
            : Mathf.Min(m_Shape.Radius * 2f, m_SpreadRadius + m_SpreadSpeed * Time.deltaTime);

        float level = m_Shape.LevelFor(up, m_Volume);
        var origin = m_Frame.position;
        SurfaceHeight = origin.y + level;

        var spreadWorld = m_Frame.TransformPoint(new Vector3(m_SpreadCenter.x, 0f, m_SpreadCenter.y));
        m_Renderer.GetPropertyBlock(m_Block);
        m_Block.SetVector(PlanePointId, origin + Vector3.up * level);
        m_Block.SetVector(PlaneNormalId, Vector3.up);
        m_Block.SetColor(BaseColorId, m_Color);
        m_Block.SetFloat(FilmId, 1f);
        m_Block.SetVector(SpreadCenterId, spreadWorld);
        m_Block.SetFloat(SpreadRadiusId, m_SpreadRadius);
        m_Renderer.SetPropertyBlock(m_Block);
    }

    // World up written in the frame of the cylinder.
    Vector3 UpInFrame() => m_Frame != null ? m_Frame.InverseTransformDirection(Vector3.up) : Vector3.up;

    void Spill(float amount)
    {
        amount = Mathf.Min(amount, m_Volume);
        if (amount <= 0f) return;

        m_Volume -= amount;
        Spilled += amount;
        if (m_Volume < 1e-8f) m_Volume = 0f;

        if (m_Drips == null || m_VolumePerDrop <= 0f) return;
        m_DropDebt += amount / m_VolumePerDrop;
        int drops = Mathf.Min(40, Mathf.FloorToInt(m_DropDebt));
        if (drops <= 0) return;
        m_DropDebt -= drops;

        var up = UpInFrame();
        var lip = m_Frame.TransformPoint(m_Shape.LowestRimPoint(up));
        var outward = Vector3.ProjectOnPlane(lip - m_Frame.position, Vector3.up).normalized;
        var emit = new ParticleSystem.EmitParams
        {
            position = lip,
            applyShapeToPosition = true,
            velocity = outward * 0.15f + Vector3.down * 0.05f,
            startColor = m_Color,
        };
        m_Drips.Emit(emit, drops);
    }

    static ParticleSystem BuildDrips(Transform parent, Material material)
    {
        var go = new GameObject("Drips");
        go.transform.SetParent(parent, false);
        var drips = go.AddComponent<ParticleSystem>();
        drips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = drips.main;
        main.loop = true; // emission is off, drops come from Emit(); looping keeps them simulated
        main.playOnAwake = false;
        main.startLifetime = 2f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.006f);
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;

        var emission = drips.emission;
        emission.enabled = false;

        var shape = drips.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.006f;

        var collision = drips.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.Medium;
        collision.lifetimeLoss = 1f;
        collision.bounce = 0f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        drips.Play();
        return drips;
    }

    // Closed cylinder, floor at y = 0. uv.x = 1 marks the floor cap (the shader draws the film on it).
    static Mesh BuildCylinder(float radius, float height)
    {
        var vertices = new System.Collections.Generic.List<Vector3>();
        var normals = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var triangles = new System.Collections.Generic.List<int>();

        void Cap(float y, Vector3 normal, float flag, bool flip)
        {
            int center = vertices.Count;
            vertices.Add(new Vector3(0f, y, 0f)); normals.Add(normal); uvs.Add(new Vector2(flag, 0f));
            for (int i = 0; i <= Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                normals.Add(normal);
                uvs.Add(new Vector2(flag, 0f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int a = center + 1 + i, b = center + 2 + i;
                if (flip) { triangles.Add(center); triangles.Add(a); triangles.Add(b); }
                else { triangles.Add(center); triangles.Add(b); triangles.Add(a); }
            }
        }

        Cap(0f, Vector3.down, 1f, true);
        Cap(height, Vector3.up, 0f, false);

        int side = vertices.Count;
        for (int i = 0; i <= Segments; i++)
        {
            float a = i / (float)Segments * Mathf.PI * 2f;
            var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            vertices.Add(n * radius); normals.Add(n); uvs.Add(Vector2.zero);
            vertices.Add(n * radius + Vector3.up * height); normals.Add(n); uvs.Add(Vector2.zero);
        }
        for (int i = 0; i < Segments; i++)
        {
            int b0 = side + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
            triangles.Add(b0); triangles.Add(t0); triangles.Add(b1);
            triangles.Add(b1); triangles.Add(t0); triangles.Add(t1);
        }

        var mesh = new Mesh { name = "PanLiquid" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        // The shader moves nothing, but keep the bounds generous so the renderer is never culled while tilting.
        var bounds = mesh.bounds;
        bounds.Expand(0.05f);
        mesh.bounds = bounds;
        return mesh;
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    static Vector3 Inverse(Vector3 v) => new Vector3(v.x != 0f ? 1f / v.x : 0f, v.y != 0f ? 1f / v.y : 0f, v.z != 0f ? 1f / v.z : 0f);

    void OnDestroy()
    {
        var filter = m_Frame != null ? m_Frame.GetComponent<MeshFilter>() : null;
        if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
    }
}
