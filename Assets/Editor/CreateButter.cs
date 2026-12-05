#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Builds the butter: a URP/Lit material and Butter.prefab (a small grabbable block with a Meltable component),
/// plus the shared liquid materials (see <see cref="LiquidMaterials"/>) the melted butter uses in the pan.
/// The block is a built-in cube, so no model has to be imported. Running it again overwrites the assets and keeps
/// their GUIDs, so scene references and fridge slots stay valid.
/// Menu: Tools > Love at First Bite > Create Butter Prefab
/// </summary>
public static class CreateButter
{
    public const string PrefabPath = "Assets/Prefabs/Ingredients/Butter.prefab";
    const string MaterialPath = "Assets/Materials/Ingredients/Butter.mat";

    /// <summary>Size of the block in meters (a 50 g piece of butter).</summary>
    static readonly Vector3 BlockSize = new Vector3(0.06f, 0.025f, 0.04f);

    const float Mass = 0.05f;
    static readonly Color SolidColor = new Color(1f, 0.92f, 0.55f);

    [MenuItem("Tools/Love at First Bite/Create Butter Prefab")]
    public static void Create()
    {
        var prefab = Build();
        if (prefab == null) return;
        Selection.activeObject = prefab;
        Debug.Log($"[Butter] {PrefabPath} created. Run Tools > Love at First Bite > Setup Fridge Stock to put it in the fridge, " +
                  "or drag the prefab into the scene.");
    }

    /// <summary>Returns the butter prefab, building it first if it is missing or older than the liquid butter.</summary>
    public static GameObject EnsurePrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var meltable = existing != null ? existing.GetComponent<Meltable>() : null;
        bool upToDate = meltable != null &&
                        new SerializedObject(meltable).FindProperty("m_LiquidMaterial").objectReferenceValue != null;
        return upToDate ? existing : Build();
    }

    static GameObject Build()
    {
        var material = BuildMaterial();
        if (material == null) return null;
        var liquid = LiquidMaterials.Liquid();
        var drop = LiquidMaterials.Drop();

        var root = new GameObject("Butter");
        try
        {
            var body = root.AddComponent<Rigidbody>();
            body.mass = Mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // The root origin is the bottom of the block; the cube (mesh + BoxCollider) sits centered above it.
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Block";
            block.transform.SetParent(root.transform, false);
            block.transform.localScale = BlockSize;
            block.transform.localPosition = new Vector3(0f, BlockSize.y * 0.5f, 0f);
            block.GetComponent<Renderer>().sharedMaterial = material;

            root.AddComponent<XRGrabInteractable>();

            var meltable = root.AddComponent<Meltable>();
            var so = new SerializedObject(meltable);
            so.FindProperty("m_Visual").objectReferenceValue = block.transform;
            so.FindProperty("m_LiquidMaterial").objectReferenceValue = liquid;
            so.FindProperty("m_DripMaterial").objectReferenceValue = drop;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder("Assets/Prefabs/Ingredients");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
            if (!success)
            {
                Debug.LogError($"[Butter] Could not save {PrefabPath}.");
                return null;
            }
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static Material BuildMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[Butter] Shader 'Universal Render Pipeline/Lit' not found. Is URP installed?");
                return null;
            }
            EnsureFolder("Assets/Materials/Ingredients");
            material = new Material(shader) { name = "Butter" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        material.SetColor("_BaseColor", SolidColor);
        material.SetFloat("_Smoothness", 0.25f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
#endif
