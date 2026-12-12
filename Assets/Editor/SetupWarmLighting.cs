#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dorm-room lighting (Sprint W7, Task 5): warm point lights (~3000K), no skybox, dark brown-grey ambient.
/// Room is about x -2..2, z -2.2..1.5, ceiling at y 2.55.
/// Menu: Tools > Love at First Bite > Setup Warm Lighting
/// </summary>
public static class SetupWarmLighting
{
    const string RootName = "Lighting";

    // ~3000K as an RGB colour.
    static readonly Color Warm = new Color(1f, 0.71f, 0.42f);

    struct LightDef
    {
        public string Name; public Vector3 Pos; public float Range; public float Intensity;
        public LightDef(string n, Vector3 p, float r, float i) { Name = n; Pos = p; Range = r; Intensity = i; }
    }

    static readonly LightDef[] Lights =
    {
        new LightDef("Light_Kitchen", new Vector3( 0.0f, 2.25f,  0.9f), 5.0f, 2.2f), // over the counter / stove
        new LightDef("Light_Table",   new Vector3( 0.0f, 2.25f, -0.6f), 4.5f, 1.6f), // over the table
        new LightDef("Light_Bed",     new Vector3(-1.5f, 2.2f,  -1.6f), 3.5f, 1.0f), // dim corner by the bed
    };

    [MenuItem("Tools/Love at First Bite/Setup Warm Lighting")]
    public static void Setup()
    {
        // 1) Environment: no skybox, flat dark brown-grey ambient.
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.20f, 0.16f, 0.14f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = 0.3f;

        // Keep the lights' scene IDs and the kitchen's baked light probes when rerunning setup.
        var root = GameObject.Find(RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Setup warm lighting");
        }
        bool baked = root.GetComponent<LightProbeGroup>() != null;

        foreach (var def in Lights)
        {
            var child = root.transform.Find(def.Name);
            if (child == null)
            {
                child = new GameObject(def.Name).transform;
                Undo.RegisterCreatedObjectUndo(child.gameObject, "Create warm light");
                child.SetParent(root.transform, false);
            }
            Undo.RecordObject(child, "Position warm light");
            child.position = def.Pos;

            if (!child.TryGetComponent<Light>(out var l)) l = Undo.AddComponent<Light>(child.gameObject);
            Undo.RecordObject(l, "Configure warm light");
            l.type = LightType.Point;
            l.color = Warm;
            l.range = def.Range;
            l.intensity = def.Intensity;
            l.lightmapBakeType = baked ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
            l.shadows = baked ? LightShadows.Soft : LightShadows.None;
        }

        DynamicGI.UpdateEnvironment();
        var scene = root.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log(baked ? "[Lighting] Warm lights updated. Generate Lighting again after changing the baked scene."
            : "[Lighting] Warm lights updated. Save the scene with Ctrl+S.");
    }
}
#endif
