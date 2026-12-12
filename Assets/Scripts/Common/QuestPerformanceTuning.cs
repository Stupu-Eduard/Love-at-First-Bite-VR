using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

/// <summary>
/// Enables medium fixed foveated rendering on standalone XR headsets (Quest 2 / Quest 3) through Unity's OpenXR
/// SRP Foveation API. Reduces peripheral fragment shading cost with negligible visual impact in the center of vision.
/// Safe no-op in the Editor or desktop simulator where no XR display subsystem is running.
/// </summary>
public static class QuestPerformanceTuning
{
    /// <summary>Medium fixed foveation on Meta Quest (0 = off, 1 = max).</summary>
    public const float DefaultFoveationLevel = 0.5f;

    static readonly List<XRDisplaySubsystem> s_Displays = new List<XRDisplaySubsystem>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplyOnStart()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyFoveatedRendering(DefaultFoveationLevel);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyFoveatedRendering(DefaultFoveationLevel);

    /// <summary>Clamps a foveation level to Unity's valid [0, 1] range.</summary>
    public static float ClampFoveationLevel(float level) => Mathf.Clamp01(level);

    /// <summary>Applies fixed foveated rendering to every running XRDisplaySubsystem. Returns how many were configured.</summary>
    public static int ApplyFoveatedRendering(float level = DefaultFoveationLevel)
    {
        float clamped = ClampFoveationLevel(level);
        s_Displays.Clear();
        SubsystemManager.GetSubsystems(s_Displays);

        int applied = 0;
        for (int i = 0; i < s_Displays.Count; i++)
        {
            var display = s_Displays[i];
            if (display == null || !display.running) continue;

            display.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;
            display.foveatedRenderingLevel = clamped;
            applied++;
        }
        return applied;
    }
}
