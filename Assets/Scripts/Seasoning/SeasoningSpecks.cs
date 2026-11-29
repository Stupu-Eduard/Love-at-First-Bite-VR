using UnityEngine;

/// <summary>
/// Salt and pepper specks stuck on a piece of food. Added by <see cref="SeasoningShaker"/> on the object that has
/// the Cookable, the first time a grain lands on it. Purely visual: it never touches Cookable, Pan or scoring.
///
/// Specks are tiny flat boxes without colliders, kept under a child called "Seasoning", so they move with the
/// food and are destroyed with it. When the knife cuts the food, both halves are clones that carry all the specks;
/// on Start each clone removes the specks that are no longer on its own (half) mesh.
/// </summary>
[DisallowMultipleComponent]
public class SeasoningSpecks : MonoBehaviour
{
    public const string ContainerName = "Seasoning";

    static Mesh s_SpeckMesh;

    [Tooltip("Most specks one piece of food can carry. Keeps the object count low on Quest.")]
    [SerializeField, Min(1)] int m_MaxSpecks = 60;

    [Tooltip("A speck farther than this (m) from the food's mesh bounds is removed after a cut.")]
    [SerializeField, Min(0f)] float m_PruneMargin = 0.004f;

    Transform m_Container;

    /// <summary>Number of specks on this food.</summary>
    public int Count => Container(false) != null ? m_Container.childCount : 0;

    public int MaxSpecks
    {
        get => m_MaxSpecks;
        set => m_MaxSpecks = Mathf.Max(1, value);
    }

    /// <summary>The specks component of a piece of food, added if it is missing.</summary>
    public static SeasoningSpecks For(Component food)
    {
        var specks = food.GetComponent<SeasoningSpecks>();
        return specks != null ? specks : food.gameObject.AddComponent<SeasoningSpecks>();
    }

    void Start() => PruneOutsideMesh();

    /// <summary>
    /// Puts one speck on the surface at a world point, lying flat on the given surface normal.
    /// Returns false when the food already carries the maximum number of specks.
    /// </summary>
    public bool Add(Material material, float size, Vector3 worldPoint, Vector3 worldNormal)
    {
        var container = Container(true);
        if (container.childCount >= m_MaxSpecks) return false;

        var normal = worldNormal.sqrMagnitude > 1e-6f ? worldNormal.normalized : Vector3.up;
        var rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up);
        float scale = size * Random.Range(0.7f, 1.3f);

        var speck = new GameObject("Speck");
        speck.AddComponent<MeshFilter>().sharedMesh = SpeckMesh();
        var renderer = speck.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // World pose and size first; SetParent keeps them, whatever the scale of the food.
        speck.transform.SetPositionAndRotation(worldPoint + normal * (scale * 0.1f), rotation);
        speck.transform.localScale = new Vector3(scale, scale * 0.3f, scale);
        speck.transform.SetParent(container, true);
        return true;
    }

    // After a cut the clone still has the specks of the whole piece. Keep only those on its own mesh.
    void PruneOutsideMesh()
    {
        var container = Container(false);
        if (container == null || container.childCount == 0) return;

        var filter = FoodMesh(container);
        if (filter == null) return;

        var meshTransform = filter.transform;
        var bounds = filter.sharedMesh.bounds;
        var scale = meshTransform.lossyScale;
        float largest = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        if (largest > 0f) bounds.Expand(2f * m_PruneMargin / largest);

        for (int i = container.childCount - 1; i >= 0; i--)
        {
            var speck = container.GetChild(i);
            if (!bounds.Contains(meshTransform.InverseTransformPoint(speck.position)))
                Destroy(speck.gameObject);
        }
    }

    // The food's own mesh: the first MeshFilter that is not one of the specks.
    MeshFilter FoodMesh(Transform container)
    {
        foreach (var filter in GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null || filter.transform.IsChildOf(container)) continue;
            return filter;
        }
        return null;
    }

    Transform Container(bool create)
    {
        if (m_Container != null) return m_Container;

        var existing = transform.Find(ContainerName); // a clone made by the knife already has one
        if (existing != null) return m_Container = existing;
        if (!create) return null;

        var go = new GameObject(ContainerName);
        go.transform.SetParent(transform, false);
        return m_Container = go.transform;
    }

    static Mesh SpeckMesh()
    {
        if (s_SpeckMesh != null) return s_SpeckMesh;
        var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        s_SpeckMesh = temp.GetComponent<MeshFilter>().sharedMesh; // built-in mesh, outlives the temp object
        temp.SetActive(false);
        Destroy(temp);
        return s_SpeckMesh;
    }
}
