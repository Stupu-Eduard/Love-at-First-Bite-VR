#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

/// <summary>
/// Batch self-check for the menu + tutorial wiring and Quest Android performance setup. Opens both scenes and
/// asserts the key objects and settings exist, so problems show up in the log instead of at runtime on the headset.
/// Menu: Tools > Love at First Bite > Validate Build (also runnable with -executeMethod ValidateBuild.Run).
/// </summary>
public static class ValidateBuild
{
    static int s_Problems;
    static readonly StringBuilder s_Log = new StringBuilder();

    [MenuItem("Tools/Love at First Bite/Validate Build")]
    public static void Run()
    {
        s_Problems = 0;
        s_Log.Clear();

        CheckBuildSettings();
        CheckQuestPerformance();
        CheckMainMenu();
        CheckTutorial();
        CheckSampleScenePerformance();

        s_Log.Insert(0, s_Problems == 0
            ? "[Validate] ALL CHECKS PASSED.\n"
            : $"[Validate] {s_Problems} PROBLEM(S) FOUND.\n");

        if (s_Problems == 0) Debug.Log(s_Log.ToString());
        else Debug.LogError(s_Log.ToString());
    }

    static void Ok(string msg) => s_Log.AppendLine("  OK   " + msg);
    static void Fail(string msg) { s_Problems++; s_Log.AppendLine("  FAIL " + msg); }

    static void CheckBuildSettings()
    {
        s_Log.AppendLine("Build Settings:");
        var scenes = EditorBuildSettings.scenes;
        if (scenes.Length < 2) { Fail("fewer than 2 scenes in Build Settings."); return; }
        if (scenes[0].path.EndsWith("MainMenu.unity") && scenes[0].enabled) Ok("MainMenu is the first scene.");
        else Fail("MainMenu is not the first enabled scene.");
        bool hasSample = false;
        foreach (var s in scenes) if (s.path.EndsWith("SampleScene.unity") && s.enabled) hasSample = true;
        if (hasSample) Ok("SampleScene is in Build Settings."); else Fail("SampleScene missing from Build Settings.");
    }

    static void CheckMainMenu()
    {
        s_Log.AppendLine("MainMenu scene:");
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);

        var controller = Object.FindFirstObjectByType<MainMenuController>();
        if (controller == null) { Fail("no MainMenuController in MainMenu."); return; }
        Ok("MainMenuController present.");

        if (Object.FindFirstObjectByType<Canvas>() != null) Ok("Canvas present."); else Fail("no Canvas.");
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null) Ok("EventSystem present.");
        else Fail("no EventSystem (UI won't respond in VR).");

        int buttons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Length;
        if (buttons >= 2) Ok($"{buttons} buttons present."); else Fail($"expected >=2 buttons, found {buttons}.");

        if (Camera.main != null) Ok("Main Camera (XR rig) present."); else Fail("no Main Camera / XR rig.");
    }

    static void CheckTutorial()
    {
        s_Log.AppendLine("SampleScene + Tutorial:");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var mgr = Object.FindFirstObjectByType<TutorialManager>();
        if (mgr == null) { Fail("no TutorialManager in SampleScene."); return; }
        Ok("TutorialManager present.");

        var so = new SerializedObject(mgr);
        CheckRef(so, "m_Canvas", "tutorial canvas");
        CheckRef(so, "m_StepText", "step text");
        CheckRef(so, "m_ProgressText", "progress text");
        CheckRef(so, "m_Legend", "cook-state legend");
        CheckRef(so, "m_Highlighter", "highlighter");
        CheckRef(so, "m_Camera", "camera");

        var steps = so.FindProperty("m_Steps");
        if (steps == null || steps.arraySize == 0) { Fail("no tutorial steps."); return; }
        Ok($"{steps.arraySize} tutorial steps.");

        int withTarget = 0, withText = 0;
        for (int i = 0; i < steps.arraySize; i++)
        {
            var e = steps.GetArrayElementAtIndex(i);
            if (!string.IsNullOrWhiteSpace(e.FindPropertyRelative("Text").stringValue)) withText++;
            if (e.FindPropertyRelative("Target").objectReferenceValue != null) withTarget++;
        }
        if (withText == steps.arraySize) Ok("every step has text."); else Fail($"{steps.arraySize - withText} step(s) with no text.");
        Ok($"{withTarget}/{steps.arraySize} steps have a highlight target (others intentionally none).");

        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null) Ok("EventSystem present.");
        else Fail("no EventSystem in SampleScene (tutorial UI won't respond in VR).");

        // Mechanics presence is informational, not a failure: the tutorial has a manual fallback.
        bool hasBurner = Object.FindFirstObjectByType<Burner>() != null;
        bool hasPan = Object.FindFirstObjectByType<Pan>() != null;
        bool hasCookable = Object.FindFirstObjectByType<Cookable>() != null;
        s_Log.AppendLine($"  INFO functional cooking in scene -> Burner:{hasBurner} Pan:{hasPan} Cookable:{hasCookable} " +
                         "(false = that step needs the Continue fallback).");
    }

    static void CheckQuestPerformance()
    {
        s_Log.AppendLine("Quest / Android Build & Performance (Task 9):");

        if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP)
            Ok("Android scripting backend is IL2CPP.");
        else Fail("Android scripting backend must be IL2CPP.");

        if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0)
            Ok("Android target architecture includes ARM64.");
        else Fail("Android target architecture must include ARM64.");

        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        if (apis != null && apis.Length > 0 && apis[0] == GraphicsDeviceType.Vulkan)
            Ok("Android primary Graphics API is Vulkan.");
        else Fail("Android primary Graphics API should be Vulkan.");

        if (PlayerSettings.colorSpace == ColorSpace.Linear) Ok("Color space is Linear.");
        else Fail("Color space should be Linear.");

        if ((int)PlayerSettings.Android.minSdkVersion >= 29)
            Ok($"Android Min SDK is API {(int)PlayerSettings.Android.minSdkVersion}.");
        else Fail($"Android Min SDK ({(int)PlayerSettings.Android.minSdkVersion}) should be >= 29 for Quest 2/3.");

        if (PlayerSettings.Android.applicationEntry == AndroidApplicationEntry.GameActivity)
            Ok("Android Application Entry is GameActivity.");
        else Fail("Android Application Entry should be GameActivity for Unity 6 + Meta Quest.");

        var xrGeneral = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        bool hasOpenXR = false;
        if (xrGeneral != null && xrGeneral.Manager != null)
        {
            foreach (var loader in xrGeneral.Manager.activeLoaders)
                if (loader is OpenXRLoader) hasOpenXR = true;
        }
        if (hasOpenXR) Ok("Android XR Loader includes OpenXR.");
        else Fail("Android XR Loader is missing OpenXR.");

        var openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        if (openXr == null)
        {
            Fail("Android OpenXRSettings asset not found.");
        }
        else
        {
            if (openXr.renderMode == OpenXRSettings.RenderMode.SinglePassInstanced)
                Ok("OpenXR render mode is Single Pass Instanced (Multi-view).");
            else Fail("OpenXR render mode should be Single Pass Instanced.");

            if (openXr.latencyOptimization == OpenXRSettings.LatencyOptimization.PrioritizeInputPolling)
                Ok("OpenXR latency optimization is PrioritizeInputPolling.");
            else Fail("OpenXR latency optimization should be PrioritizeInputPolling.");

            CheckOpenXRFeature<MetaQuestFeature>(openXr, "Meta Quest Support");
            CheckOpenXRFeature<OculusTouchControllerProfile>(openXr, "Oculus Touch Controller Profile (Quest 2)");
            CheckOpenXRFeature<MetaQuestTouchPlusControllerProfile>(openXr, "Meta Quest Touch Plus Profile (Quest 3)");
            CheckOpenXRFeature<FoveatedRenderingFeature>(openXr, "Foveated Rendering");
        }

        var mobileRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        if (mobileRp == null)
        {
            Fail("Assets/Settings/Mobile_RPAsset.asset not found.");
        }
        else
        {
            if (!mobileRp.supportsMainLightShadows && !mobileRp.supportsAdditionalLightShadows)
                Ok("Mobile URP realtime shadows disabled (baked lighting only).");
            else Fail("Mobile URP still has realtime shadows enabled.");

            if (!mobileRp.supportsHDR) Ok("Mobile URP HDR disabled (LDR tile memory optimization).");
            else Fail("Mobile URP HDR should be disabled for Quest performance.");

            if (mobileRp.msaaSampleCount >= 2) Ok($"Mobile URP MSAA is {mobileRp.msaaSampleCount}x.");
            else Fail($"Mobile URP MSAA is {mobileRp.msaaSampleCount}x (2x or 4x recommended for VR).");

            if (mobileRp.useSRPBatcher) Ok("Mobile URP SRP Batcher enabled.");
            else Fail("Mobile URP SRP Batcher should be enabled.");
        }
    }

    static void CheckOpenXRFeature<T>(OpenXRSettings settings, string label) where T : OpenXRFeature
    {
        var feature = settings.GetFeature<T>();
        if (feature != null && feature.enabled) Ok($"OpenXR Android feature enabled: {label}.");
        else Fail($"OpenXR Android feature missing or disabled: {label}.");
    }

    static void CheckSampleScenePerformance()
    {
        // SampleScene is already open after CheckTutorial().
        s_Log.AppendLine("SampleScene Baked Lighting & Smoke (Task 9):");

        if (Lightmapping.lightingDataAsset != null) Ok($"Baked LightingDataAsset assigned ({Lightmapping.lightingDataAsset.name}).");
        else Fail("SampleScene has no baked LightingDataAsset.");

        var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int realtimeLights = 0;
        for (int i = 0; i < lights.Length; i++)
            if (lights[i].lightmapBakeType != LightmapBakeType.Baked) realtimeLights++;
        if (lights.Length > 0 && realtimeLights == 0) Ok($"All {lights.Length} active scene lights are Baked.");
        else Fail($"Expected >0 baked lights and 0 realtime lights, found {lights.Length} total ({realtimeLights} non-baked).");

        if (Object.FindFirstObjectByType<LightProbeGroup>() != null) Ok("LightProbeGroup present for dynamic objects.");
        else Fail("No LightProbeGroup in SampleScene (dynamic objects won't receive baked light).");

        var emitters = Object.FindObjectsByType<SmokeEmitter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (emitters.Length == 0)
        {
            Fail("No SmokeEmitter found in SampleScene.");
        }
        else
        {
            int maxParticles = 0;
            for (int i = 0; i < emitters.Length; i++)
            {
                var ps = emitters[i].GetComponentInChildren<ParticleSystem>(true);
                if (ps != null && ps.main.maxParticles > maxParticles) maxParticles = ps.main.maxParticles;
            }
            if (maxParticles > 0 && maxParticles <= 30)
                Ok($"{emitters.Length} SmokeEmitter(s) capped at <= {maxParticles} max particles.");
            else Fail($"SmokeEmitter maxParticles={maxParticles} (expected 1..30 for Quest).");
        }
    }

    static void CheckRef(SerializedObject so, string prop, string label)
    {
        var p = so.FindProperty(prop);
        if (p != null && p.objectReferenceValue != null) Ok($"{label} wired.");
        else Fail($"{label} ({prop}) not wired.");
    }
}
#endif
