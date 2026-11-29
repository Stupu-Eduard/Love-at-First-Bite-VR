using UnityEngine;

/// <summary>
/// Points at one scene object without touching its own materials: a small pulsing dot just above the
/// object's top and a small arrow above that, tip down. The size is fixed, so large or oddly shaped
/// objects (a pan with a long handle) don't get a huge marker. One instance is reused for every step.
/// </summary>
public class TutorialHighlighter : MonoBehaviour
{
    [SerializeField] Color m_Color = new Color(1f, 0.82f, 0.25f, 0.9f);
    [SerializeField] float m_PulseSpeed = 4f;
    [SerializeField] float m_PulseAmount = 0.2f;
    [SerializeField] float m_DotSize = 0.035f;     // diameter of the dot, in metres
    [SerializeField] float m_Gap = 0.03f;          // space between the object's top and the dot
    [SerializeField] float m_ArrowGap = 0.05f;     // space between the dot and the arrow
    [SerializeField] float m_ArrowBob = 0.015f;

    Transform m_Target;
    Transform m_Dot;
    Transform m_Arrow;
    Material m_Material;
    float m_ArrowBaseY;

    void Awake()
    {
        BuildVisuals();
        Hide();
    }

    /// <summary>Points the marker at a target and shows it. Null hides the highlighter.</summary>
    public void Show(Transform target)
    {
        m_Target = target;
        if (target == null) { Hide(); return; }

        gameObject.SetActive(true);
        FitTo(target);
    }

    public void Hide()
    {
        m_Target = null;
        gameObject.SetActive(false);
    }

    void BuildVisuals()
    {
        // Unlit transparent material so the marker glows regardless of scene lighting.
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        m_Material = new Material(shader);
        SetMaterialColor(m_Color);

        var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dot.name = "Dot";
        Destroy(dot.GetComponent<Collider>());
        dot.GetComponent<Renderer>().sharedMaterial = m_Material;
        dot.transform.SetParent(transform, false);
        dot.transform.localScale = Vector3.one * m_DotSize;
        m_Dot = dot.transform;

        // Arrow: a thin cylinder pointing down at the dot.
        var arrow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        arrow.name = "Arrow";
        Destroy(arrow.GetComponent<Collider>());
        arrow.GetComponent<Renderer>().sharedMaterial = m_Material;
        arrow.transform.SetParent(transform, false);
        arrow.transform.localScale = new Vector3(0.015f, 0.03f, 0.015f);
        m_Arrow = arrow.transform;
    }

    void SetMaterialColor(Color c)
    {
        if (m_Material == null) return;
        if (m_Material.HasProperty("_BaseColor")) m_Material.SetColor("_BaseColor", c);
        if (m_Material.HasProperty("_Color")) m_Material.SetColor("_Color", c);
        // URP Unlit transparency.
        m_Material.SetFloat("_Surface", 1f);
        m_Material.SetFloat("_Blend", 0f);
        m_Material.renderQueue = 3000;
    }

    void FitTo(Transform target)
    {
        var bounds = WorldBounds(target);
        // Sit above the top of the object, centred on its visible body.
        transform.position = new Vector3(bounds.center.x, bounds.max.y + m_Gap + m_DotSize * 0.5f, bounds.center.z);
        transform.rotation = Quaternion.identity;
        m_Dot.localPosition = Vector3.zero;
        m_ArrowBaseY = m_DotSize * 0.5f + m_ArrowGap;
        m_Arrow.localPosition = new Vector3(0f, m_ArrowBaseY, 0f);
    }

    // Uses the largest enabled mesh (the pan body, not its handle) so the marker sits over the object
    // itself. Smoke particles, effects and hidden parts are ignored.
    static Bounds WorldBounds(Transform target)
    {
        bool found = false;
        var b = new Bounds(target.position, Vector3.zero);
        float best = -1f;
        foreach (var r in target.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            var s = r.bounds.size;
            float volume = s.x * s.y * s.z + s.x * s.z; // footprint counts too, for flat meshes
            if (volume > best) { best = volume; b = r.bounds; found = true; }
        }
        if (!found) b = new Bounds(target.position, Vector3.zero);
        return b;
    }

    void LateUpdate()
    {
        if (m_Target == null) return;

        // Follow the target (it may be grabbed and moved).
        FitTo(m_Target);

        float t = Time.time * m_PulseSpeed;
        m_Dot.localScale = Vector3.one * m_DotSize * (1f + Mathf.Sin(t) * m_PulseAmount);
        m_Arrow.localPosition = new Vector3(0f, m_ArrowBaseY + Mathf.Sin(t) * m_ArrowBob, 0f);
    }
}
