#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// The two materials every liquid in a pan uses (melted butter now, oil later), made once and shared:
///  - PanLiquid.mat with the LoveAtFirstBite/PanLiquid shader, for the liquid itself. The color is set per pan
///    at runtime, so one material serves every liquid;
///  - LiquidDrop.mat (URP Particles/Unlit, white), for the drops that pour out of a tilted pan; each drop takes the
///    color of the liquid.
/// Being referenced from prefabs also puts the shader in the build.
/// </summary>
public static class LiquidMaterials
{
    const string Folder = "Assets/Materials/Liquids";

    public static Material Liquid() => LoadOrCreate("PanLiquid", "LoveAtFirstBite/PanLiquid", null);

    /// <summary>
    /// Same shader, for the liquid inside a bottle. Drawn just before the other transparent objects, so the glass
    /// around it is drawn over it and not the other way around.
    /// </summary>
    public static Material BottleLiquid() => LoadOrCreate("BottleLiquid", "LoveAtFirstBite/PanLiquid", m => m.renderQueue = 2990);

    public static Material Drop() => LoadOrCreate("LiquidDrop", "Universal Render Pipeline/Particles/Unlit", m => m.SetColor("_BaseColor", Color.white));

    static Material LoadOrCreate(string name, string shaderName, System.Action<Material> setUp)
    {
        string path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"[Liquids] Shader '{shaderName}' not found.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Materials", "Liquids");
        material = new Material(shader) { name = name };
        setUp?.Invoke(material);
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
}
#endif
