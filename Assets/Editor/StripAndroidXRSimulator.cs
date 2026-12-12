using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

/// <summary>Android players use the real headset and controllers. Strip the keyboard simulator from the build copy of each scene.</summary>
public class StripAndroidXRSimulator : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.Android) return;

        foreach (var root in scene.GetRootGameObjects())
        foreach (var simulator in root.GetComponentsInChildren<XRDeviceSimulator>(true))
            Object.DestroyImmediate(simulator.gameObject);
    }
}
