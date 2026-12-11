using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One cook bar above one ingredient. Made by <see cref="CookIndicatorDisplay"/>, not placed by hand.
///
/// What it shows (all in one small mesh with vertex colors, so one draw call per bar):
///  - the main bar: four zones Raw (pink), AlmostDone (amber), Cooked (green, the target), Burned (dark red),
///    sized from the CookingProfile thresholds, with a white marker at the heat of the most cooked side;
///  - under it, two thin strips: the upper one is the side on top, the lower one is the side on the pan.
///    Each fills from the left with the color of its own state.
/// Hints: the marker pulses green when both sides are cooked (take it out), flashes red when it is close to burning,
/// and the lower strip blinks yellow when the side on the pan is cooked but the top is not (flip it).
///
/// Local space: X goes along the bar (left = raw), Y is up, the origin is the middle of the bar.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CookIndicatorBar : MonoBehaviour
{
    public const float Width = 0.09f;
    public const float MainHeight = 0.011f;
    public const float FaceHeight = 0.0045f;
    public const float Gap = 0.002f;
    public const float Border = 0.0015f;
    const float MarkerWidth = 0.003f;
    const float MarkerOverhang = 0.002f;

    static readonly Color32 BackingColor = new Color(0.06f, 0.06f, 0.06f, 0.8f);
    static readonly Color32 EmptyStripColor = new Color(0.22f, 0.22f, 0.22f, 0.9f);
    static readonly Color FlipColor = new Color(1f, 0.92f, 0.2f);
    static readonly Color DangerColor = new Color(1f, 0.15f, 0.1f);

    /// <summary>Height of the whole bar, borders included, with or without the two side strips.</summary>
    public static float TotalHeight(bool withFaces) =>
        MainHeight + 2f * Border + (withFaces ? 2f * (Gap + FaceHeight) : 0f);

    readonly List<Vector3> m_Vertices = new List<Vector3>(64);
    readonly List<Color32> m_Colors = new List<Color32>(64);
    readonly List<int> m_Triangles = new List<int>(96);

    Mesh m_Mesh;
    MeshRenderer m_Renderer;

    /// <summary>The ingredient this bar is showing.</summary>
    public Cookable Target { get; private set; }

    /// <summary>Hints computed in the last Refresh.</summary>
    public CookCue Cue { get; private set; }

    /// <summary>Marker position (0 to 1) in the last Refresh.</summary>
    public float MarkerPosition { get; private set; }

    /// <summary>True when the two side strips are drawn under the main bar.</summary>
    public bool ShowFaces { get; set; } = true;

    /// <summary>Makes a bar under the parent that draws with the material (it must use vertex colors).</summary>
    public static CookIndicatorBar Create(Transform parent, Material material)
    {
        var go = new GameObject("CookIndicatorBar");
        go.transform.SetParent(parent, false);
        var bar = go.AddComponent<CookIndicatorBar>();
        bar.m_Renderer.sharedMaterial = material;
        return bar;
    }

    void Awake()
    {
        m_Mesh = new Mesh { name = "CookIndicatorBar" };
        m_Mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = m_Mesh;

        m_Renderer = GetComponent<MeshRenderer>();
        m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        m_Renderer.receiveShadows = false;
        m_Renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        m_Renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    void OnDestroy()
    {
        if (m_Mesh != null) Destroy(m_Mesh);
    }

    public void Bind(Cookable target) => Target = target;

    /// <summary>
    /// Reads the ingredient and rebuilds the mesh. <paramref name="time"/> drives the pulses (seconds).
    /// Returns false, and draws nothing, when there is no ingredient or its profile cannot be drawn.
    /// </summary>
    public bool Refresh(float time)
    {
        m_Vertices.Clear();
        m_Colors.Clear();
        m_Triangles.Clear();

        bool drawn = Target != null && Build(time);

        m_Mesh.Clear();
        if (drawn)
        {
            m_Mesh.SetVertices(m_Vertices);
            m_Mesh.SetColors(m_Colors);
            m_Mesh.SetTriangles(m_Triangles, 0);
            m_Mesh.RecalculateBounds();
        }
        else
        {
            Cue = CookCue.None;
            MarkerPosition = 0f;
        }
        return drawn;
    }

    bool Build(float time)
    {
        if (!Target.TryGetProfileEntry(out var entry)) return false;
        if (!CookIndicatorModel.TryGetLayout(entry, out var layout)) return false;

        Target.GetWorldSideHeat(out float bottom, out float top);
        Cue = CookIndicatorModel.CueFor(entry, bottom, top);
        MarkerPosition = layout.PositionOf(Target.HeatSeconds);

        float half = Width * 0.5f;
        float totalHeight = TotalHeight(ShowFaces);
        float yTop = totalHeight * 0.5f;
        float yBottom = -yTop;

        // Flip hint: a yellow frame behind everything that blinks; it shows around the strip of the pan side.
        bool flipBlink = (Cue & CookCue.Flip) != 0 && Blink(time, 3f);

        AddRect(-half - Border, yBottom, half + Border, yTop, BackingColor);

        // Main bar with its four zones.
        float mainTop = yTop - Border;
        float mainBottom = mainTop - MainHeight;
        for (var state = CookState.Raw; state <= CookState.Burned; state++)
        {
            float x0 = Mathf.Lerp(-half, half, layout.StartOf(state));
            float x1 = Mathf.Lerp(-half, half, layout.EndOf(state));
            AddRect(x0, mainBottom, x1, mainTop, CookIndicatorModel.ColorOf(state));
        }

        if (ShowFaces)
        {
            float topStripTop = mainBottom - Gap;
            float topStripBottom = topStripTop - FaceHeight;
            float panStripTop = topStripBottom - Gap;
            float panStripBottom = panStripTop - FaceHeight;

            AddStrip(entry, layout, top, -half, half, topStripBottom, topStripTop);
            if (flipBlink) AddRect(-half - Border, panStripBottom - Border, half + Border, panStripTop + Border, FlipColor);
            AddStrip(entry, layout, bottom, -half, half, panStripBottom, panStripTop);
        }

        AddMarker(time, half, mainBottom, mainTop);
        return true;
    }

    void AddStrip(CookingProfile.Entry entry, CookBarLayout layout, float heatSeconds, float x0, float x1, float y0, float y1)
    {
        AddRect(x0, y0, x1, y1, EmptyStripColor);
        float fill = layout.PositionOf(heatSeconds);
        if (fill <= 0f) return;
        var color = CookIndicatorModel.ColorOf(entry.StateAt(heatSeconds));
        AddRect(x0, y0, Mathf.Lerp(x0, x1, fill), y1, color);
    }

    void AddMarker(float time, float half, float mainBottom, float mainTop)
    {
        Color color = Color.white;
        float width = MarkerWidth;

        if ((Cue & CookCue.Burned) != 0)
        {
            color = new Color(0.55f, 0.55f, 0.55f);
        }
        else if ((Cue & CookCue.Danger) != 0)
        {
            color = Blink(time, 5f) ? DangerColor : Color.white;
            width *= 1.5f;
        }
        else if ((Cue & CookCue.Ready) != 0)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 4f);
            color = Color.Lerp(Color.white, CookIndicatorModel.CookedColor, pulse);
            width *= 1f + 0.6f * pulse;
        }

        float x = Mathf.Lerp(-half, half, MarkerPosition);
        float w = width * 0.5f;
        // A thin dark outline keeps the marker readable on the light zones.
        AddRect(x - w - 0.0008f, mainBottom - MarkerOverhang - 0.0008f, x + w + 0.0008f, mainTop + MarkerOverhang + 0.0008f, BackingColor);
        AddRect(x - w, mainBottom - MarkerOverhang, x + w, mainTop + MarkerOverhang, color);
    }

    static bool Blink(float time, float hertz) => Mathf.Repeat(time * hertz, 1f) < 0.5f;

    // Rects are drawn in the order they are added (the material does not write depth), so later ones cover earlier ones.
    void AddRect(float x0, float y0, float x1, float y1, Color32 color)
    {
        int i = m_Vertices.Count;
        m_Vertices.Add(new Vector3(x0, y0, 0f));
        m_Vertices.Add(new Vector3(x0, y1, 0f));
        m_Vertices.Add(new Vector3(x1, y1, 0f));
        m_Vertices.Add(new Vector3(x1, y0, 0f));
        for (int k = 0; k < 4; k++) m_Colors.Add(color);

        m_Triangles.Add(i); m_Triangles.Add(i + 1); m_Triangles.Add(i + 2);
        m_Triangles.Add(i); m_Triangles.Add(i + 2); m_Triangles.Add(i + 3);
    }
}
