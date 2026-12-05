#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Builds OilBottle.prefab from the oil dispenser in condiment_bottles_set__crafted_by_jerovdl.glb
/// ("Condiment Bottles Set" by Jerovdl, Sketchfab, CC-BY 4.0: credit the author).
///
/// The oil bottle node (OliveOil) is copied out of the set and scaled to <see cref="BottleHeight"/>, with its
/// bottom center on the prefab origin. Its parts are found by material name: the oil inside (Cond_Oil), the glass
/// (Cond_Glass) and the black spout (Cond_BlackPlastic). The oil mesh gets the BottleLiquid material so its level
/// follows the amount left; the stream starts just above the top of the spout.
///
/// The prefab gets a Rigidbody, a 12-sided convex collider around the glass (flat sides, so it does not roll
/// away), an XRGrabInteractable held at mid-height and a "Spout" child with the stream particles and
/// <see cref="LiquidPourer"/>. Running it again overwrites the prefab and keeps its GUID.
/// Menu: Tools > Love at First Bite > Create Oil Bottle Prefab
/// </summary>
public static class CreateOilBottle
{
    const string GlbPath = "Assets/Models/Props/Oil/condiment_bottles_set__crafted_by_jerovdl.glb";
    const string ColliderPath = "Assets/Models/Props/Oil/OilBottle_Collider.asset";
    const string PrefabFolder = "Assets/Prefabs/Kitchen";
    const string PrefabPath = PrefabFolder + "/OilBottle.prefab";

    const string BottleNode = "OliveOil";
    const string OilMaterial = "Cond_Oil";
    const string GlassMaterial = "Cond_Glass";
    const string SpoutMaterial = "Cond_BlackPlastic";

    /// <summary>Height of the bottle in meters, spout included (a kitchen oil dispenser).</summary>
    const float BottleHeight = 0.27f;
    const float Mass = 0.4f;
    const int ColliderSides = 12;

    [MenuItem("Tools/Love at First Bite/Create Oil Bottle Prefab")]
    public static void Create()
    {
        var set = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        if (set == null)
        {
            Debug.LogError($"[Oil] {GlbPath} not found or not imported. Is glTFast installed (Package Manager) and the GLB in that folder?");
            return;
        }

        var source = FindChild(set.transform, BottleNode);
        if (source == null)
        {
            Debug.LogError($"[Oil] No '{BottleNode}' node in {GlbPath}.");
            return;
        }

        var root = new GameObject("OilBottle");
        try
        {
            // Copy of the oil bottle, upright, bottom center on the origin.
            var model = Object.Instantiate(source.gameObject, root.transform, false);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            var oil = FindRenderer(model, OilMaterial, exclude: SpoutMaterial);
            var glass = FindRenderer(model, GlassMaterial, exclude: null);
            var spout = FindRenderer(model, SpoutMaterial, exclude: null);
            if (oil == null || glass == null || spout == null)
            {
                Debug.LogError($"[Oil] Could not find the oil ({oil != null}), glass ({glass != null}) and spout ({spout != null}) parts by material name.");
                return;
            }

            var all = BoundsOf(model);
            float scale = BottleHeight / Mathf.Max(1e-4f, all.size.y);
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(-all.center.x * scale, -all.min.y * scale, -all.center.z * scale);
            Physics.SyncTransforms();

            var oilBounds = oil.bounds;
            var glassBounds = glass.bounds;
            var spoutBounds = spout.bounds;

            // The oil inside becomes the level-following liquid.
            var bottleLiquid = LiquidMaterials.BottleLiquid();
            var oilMaterials = oil.sharedMaterials;
            for (int i = 0; i < oilMaterials.Length; i++) oilMaterials[i] = bottleLiquid;
            oil.sharedMaterials = oilMaterials;
            oil.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var body = root.AddComponent<Rigidbody>();
            body.mass = Mass;
            body.angularDamping = 1f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var hull = root.AddComponent<MeshCollider>();
            hull.sharedMesh = BuildPrism(Mathf.Max(glassBounds.extents.x, glassBounds.extents.z), glassBounds.max.y);
            hull.convex = true;

            var frame = new GameObject("LiquidFrame");
            frame.transform.SetParent(root.transform, false);
            frame.transform.localPosition = new Vector3(oilBounds.center.x, oilBounds.min.y, oilBounds.center.z);

            var attach = new GameObject("Attach");
            attach.transform.SetParent(root.transform, false);
            attach.transform.localPosition = new Vector3(0f, glassBounds.max.y * 0.45f, 0f);

            var spoutObject = new GameObject("Spout");
            spoutObject.transform.SetParent(root.transform, false);
            spoutObject.transform.localPosition = new Vector3(spoutBounds.center.x, spoutBounds.max.y + 0.005f, spoutBounds.center.z);
            var stream = spoutObject.AddComponent<ParticleSystem>();
            LiquidPourer.SetUpStream(stream, LiquidMaterials.Drop());

            var pourer = spoutObject.AddComponent<LiquidPourer>();
            var so = new SerializedObject(pourer);
            so.FindProperty("m_Frame").objectReferenceValue = frame.transform;
            so.FindProperty("m_BodyRadius").floatValue = Mathf.Max(oilBounds.extents.x, oilBounds.extents.z);
            so.FindProperty("m_BodyHeight").floatValue = oilBounds.size.y;
            so.FindProperty("m_LiquidRenderer").objectReferenceValue = oil;
            so.FindProperty("m_PanLiquidMaterial").objectReferenceValue = LiquidMaterials.Liquid();
            so.FindProperty("m_DripMaterial").objectReferenceValue = LiquidMaterials.Drop();
            so.ApplyModifiedPropertiesWithoutUndo();

            var grab = root.AddComponent<XRGrabInteractable>();
            grab.attachTransform = attach.transform;

            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Kitchen");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
            if (!success)
            {
                Debug.LogError($"[Oil] Could not save {PrefabPath}.");
                return;
            }

            float liters = Mathf.PI * so.FindProperty("m_BodyRadius").floatValue * so.FindProperty("m_BodyRadius").floatValue *
                           oilBounds.size.y * 1000f;
            Selection.activeObject = prefab;
            Debug.Log($"[Oil] {PrefabPath} created ({BottleHeight * 100f:F0} cm, holds {liters:F2} l). Drag it into the scene next to the stove " +
                      "(replace the oil bottle of the set), then Ctrl+S. Credit: 'Condiment Bottles Set' by Jerovdl, CC-BY 4.0.");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static Transform FindChild(Transform parent, string namePart)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name.Contains(namePart)) return t;
        return null;
    }

    static Renderer FindRenderer(GameObject model, string materialPart, string exclude)
    {
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null) continue;
                if (!material.name.Contains(materialPart)) continue;
                if (exclude != null && material.name.Contains(exclude)) continue;
                return renderer;
            }
        }
        return null;
    }

    static Bounds BoundsOf(GameObject go)
    {
        Physics.SyncTransforms();
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    // Upright prism with ColliderSides flat sides, bottom at y = 0. Saved as an asset so the collider is readable.
    static Mesh BuildPrism(float radius, float height)
    {
        var vertices = new Vector3[ColliderSides * 2];
        for (int i = 0; i < ColliderSides; i++)
        {
            float a = i / (float)ColliderSides * Mathf.PI * 2f;
            var p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            vertices[i] = p;
            vertices[i + ColliderSides] = p + Vector3.up * height;
        }

        var triangles = new System.Collections.Generic.List<int>();
        for (int i = 0; i < ColliderSides; i++)
        {
            int j = (i + 1) % ColliderSides;
            triangles.AddRange(new[] { i, i + ColliderSides, j, j, i + ColliderSides, j + ColliderSides });
            if (i > 0 && i < ColliderSides - 1)
            {
                triangles.AddRange(new[] { 0, i, i + 1 });
                triangles.AddRange(new[] { ColliderSides, ColliderSides + i + 1, ColliderSides + i });
            }
        }

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ColliderPath);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "OilBottle_Collider";
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, ColliderPath);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }
}
#endif
