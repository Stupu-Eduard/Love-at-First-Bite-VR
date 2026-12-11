using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Shows a <see cref="CookIndicatorBar"/> above every ingredient stuck to a <see cref="Pan"/>, turned to face the camera.
/// A bar appears when the ingredient sticks to the pan and goes away when it leaves (grabbed, scooped, destroyed).
/// Bars that would cover each other on screen are stacked upwards.
///
/// <see cref="InstallAll"/> runs at scene load and adds one display to scenes that have a pan, so no scene or prefab
/// has to change. A display placed by hand is kept and no second one is added.
/// </summary>
[DisallowMultipleComponent]
public class CookIndicatorDisplay : MonoBehaviour
{
    [Tooltip("Space between the top of the ingredient and the bottom of its bar (m).")]
    [SerializeField, Min(0f)] float m_HeightAboveItem = 0.045f;

    [Tooltip("Draw the two thin strips (side on top, side on the pan) under the main bar.")]
    [SerializeField] bool m_ShowFaces = true;

    [Tooltip("Space kept between two stacked bars (m).")]
    [SerializeField, Min(0f)] float m_StackSpacing = 0.006f;

    static readonly List<CookIndicatorDisplay> s_Active = new List<CookIndicatorDisplay>();

    readonly Dictionary<Cookable, CookIndicatorBar> m_Bars = new Dictionary<Cookable, CookIndicatorBar>();
    readonly Stack<CookIndicatorBar> m_Pool = new Stack<CookIndicatorBar>();
    readonly List<Cookable> m_Items = new List<Cookable>();
    readonly List<Cookable> m_PanItems = new List<Cookable>();
    readonly HashSet<Cookable> m_Seen = new HashSet<Cookable>();
    readonly List<Cookable> m_Gone = new List<Cookable>();
    readonly List<Vector2> m_Placed = new List<Vector2>();
    readonly List<Renderer> m_Renderers = new List<Renderer>();

    Material m_Material;
    Transform m_Camera;

    /// <summary>Enabled displays. Used by the installer and tests.</summary>
    public static IReadOnlyList<CookIndicatorDisplay> Active => s_Active;

    /// <summary>Number of bars shown right now.</summary>
    public int BarCount => m_Bars.Count;

    /// <summary>The bar of the ingredient, or null when it has none.</summary>
    public CookIndicatorBar BarFor(Cookable cookable) =>
        cookable != null && m_Bars.TryGetValue(cookable, out var bar) ? bar : null;

    // ---- Install ----

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallOnSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded; // stays safe with Domain Reload disabled
        SceneManager.sceneLoaded += OnSceneLoaded;
        InstallAll();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InstallAll();

    /// <summary>Adds a display when a pan exists and there is no display yet. Returns the display, or null.</summary>
    public static CookIndicatorDisplay InstallAll()
    {
        var existing = Object.FindFirstObjectByType<CookIndicatorDisplay>(FindObjectsInactive.Include);
        if (existing != null) return existing;
        if (Object.FindFirstObjectByType<Pan>(FindObjectsInactive.Include) == null) return null;
        return new GameObject("CookIndicators").AddComponent<CookIndicatorDisplay>();
    }

    // ---- Life ----

    void OnEnable()
    {
        if (!s_Active.Contains(this)) s_Active.Add(this);
    }

    void OnDisable()
    {
        s_Active.Remove(this);
        foreach (var pair in m_Bars) Release(pair.Value);
        m_Bars.Clear();
    }

    void OnDestroy()
    {
        if (m_Material != null) Destroy(m_Material);
    }

    Material SharedMaterial
    {
        get
        {
            if (m_Material != null) return m_Material;
            // Both are unlit, use vertex colors, skip depth writes and are in "Always Included Shaders", so they
            // exist in the Quest build. URP draws them through its default unlit pass.
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("UI/Default");
            m_Material = new Material(shader) { name = "CookIndicator (runtime)" };
            return m_Material;
        }
    }

    void LateUpdate()
    {
        CollectItems();
        SyncBars();
        if (m_Bars.Count == 0) return;

        var camera = CameraTransform();
        Vector3 camPos = camera != null ? camera.position : Vector3.zero;
        Vector3 right = camera != null ? camera.right : Vector3.right;
        right.y = 0f;
        if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
        right.Normalize();

        float time = Time.time;
        float barHeight = CookIndicatorBar.TotalHeight(m_ShowFaces);
        m_Placed.Clear();

        // Same order every frame (the order the pans report their items), so stacked bars do not swap places.
        foreach (var cookable in m_Items)
        {
            var bar = m_Bars[cookable];
            bar.ShowFaces = m_ShowFaces;
            bool drawn = bar.Refresh(time);
            bar.gameObject.SetActive(drawn);
            if (!drawn) continue;

            var anchor = AnchorAbove(cookable);
            float across = Vector3.Dot(anchor, right);
            float height = Unstack(across, anchor.y, barHeight);
            var position = new Vector3(anchor.x, height, anchor.z);

            var t = bar.transform;
            t.position = position;
            var toBar = position - camPos;
            t.rotation = camera != null && toBar.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(toBar, Vector3.up)
                : Quaternion.identity;
        }
    }

    // Every ingredient stuck to an enabled pan, each once.
    void CollectItems()
    {
        m_Items.Clear();
        m_Seen.Clear();
        var pans = Pan.Active;
        for (int p = 0; p < pans.Count; p++)
        {
            var pan = pans[p];
            if (pan == null) continue;
            pan.GetStuckItems(m_PanItems);
            foreach (var item in m_PanItems)
                if (m_Seen.Add(item)) m_Items.Add(item);
        }
    }

    void SyncBars()
    {
        m_Gone.Clear();
        foreach (var pair in m_Bars)
            if (pair.Key == null || !m_Seen.Contains(pair.Key)) m_Gone.Add(pair.Key);
        foreach (var key in m_Gone)
        {
            Release(m_Bars[key]);
            m_Bars.Remove(key);
        }

        foreach (var item in m_Items)
        {
            if (m_Bars.ContainsKey(item)) continue;
            var bar = m_Pool.Count > 0 ? m_Pool.Pop() : CookIndicatorBar.Create(transform, SharedMaterial);
            bar.Bind(item);
            m_Bars.Add(item, bar);
        }
    }

    void Release(CookIndicatorBar bar)
    {
        if (bar == null) return;
        bar.Bind(null);
        bar.gameObject.SetActive(false);
        m_Pool.Push(bar);
    }

    // Middle of the bar: above the top of the ingredient's renderers, centered on them.
    Vector3 AnchorAbove(Cookable cookable)
    {
        cookable.GetComponentsInChildren(m_Renderers);
        bool any = false;
        var bounds = new Bounds(cookable.transform.position, Vector3.zero);
        foreach (var r in m_Renderers)
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }

        float barHalf = CookIndicatorBar.TotalHeight(m_ShowFaces) * 0.5f;
        return new Vector3(bounds.center.x, bounds.max.y + m_HeightAboveItem + barHalf, bounds.center.z);
    }

    // Raises the bar until it does not cover a bar placed earlier this frame (compared in camera-right and height).
    float Unstack(float across, float height, float barHeight)
    {
        float minAcross = CookIndicatorBar.Width + 2f * CookIndicatorBar.Border + m_StackSpacing;
        float minUp = barHeight + m_StackSpacing;

        for (int guard = 0; guard < 16; guard++)
        {
            bool moved = false;
            foreach (var placed in m_Placed)
            {
                if (Mathf.Abs(placed.x - across) < minAcross && Mathf.Abs(placed.y - height) < minUp)
                {
                    height = placed.y + minUp;
                    moved = true;
                }
            }
            if (!moved) break;
        }

        m_Placed.Add(new Vector2(across, height));
        return height;
    }

    Transform CameraTransform()
    {
        if ((m_Camera == null || !m_Camera.gameObject.activeInHierarchy) && Camera.main != null)
            m_Camera = Camera.main.transform;
        return m_Camera;
    }
}
