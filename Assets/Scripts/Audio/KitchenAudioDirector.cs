using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Gives the kitchen its sounds without editing the scene or the prefabs (so nobody has to merge SampleScene).
/// When Play starts it makes one hidden object that, once a second, adds the missing sound components:
///  - <see cref="PanSizzle"/> on every Pan,
///  - <see cref="BurnerAudio"/> on every Burner and <see cref="KnobAudio"/> on every Knob,
///  - <see cref="ShakerAudio"/> on every SeasoningShaker,
///  - <see cref="ImpactSound"/> on every grabbable object with a Rigidbody (also those spawned later: fridge stock,
///    cut halves, butter).
/// A component that is already there (for example added by hand to tune it) is left as it is.
/// It also adds an AudioListener to the main camera if the scene has none, otherwise nothing would be heard.
///
/// Set <see cref="AutoAttach"/> to false before Play (for example in a test) to switch all of this off.
/// </summary>
public class KitchenAudioDirector : MonoBehaviour
{
    const float ScanInterval = 1f;

    static KitchenAudioDirector s_Instance;

    /// <summary>When false, no director is created and a running one stops adding components.</summary>
    public static bool AutoAttach { get; set; } = true;

    float m_NextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!AutoAttach || s_Instance != null) return;

        SfxLibrary.Prewarm();

        var go = new GameObject("KitchenAudioDirector");
        DontDestroyOnLoad(go);
        s_Instance = go.AddComponent<KitchenAudioDirector>();
    }

    void Update()
    {
        if (!AutoAttach || Time.unscaledTime < m_NextScan) return;
        m_NextScan = Time.unscaledTime + ScanInterval;
        AttachAll();
    }

    /// <summary>Adds the missing sound components to everything in the loaded scenes.</summary>
    public static void AttachAll()
    {
        var pans = Pan.Active;
        for (int i = 0; i < pans.Count; i++) Ensure<PanSizzle>(pans[i]);

        foreach (var burner in FindObjectsByType<Burner>(FindObjectsSortMode.None)) Ensure<BurnerAudio>(burner);
        foreach (var knob in FindObjectsByType<Knob>(FindObjectsSortMode.None)) Ensure<KnobAudio>(knob);
        foreach (var shaker in FindObjectsByType<SeasoningShaker>(FindObjectsSortMode.None)) Ensure<ShakerAudio>(shaker);

        foreach (var grab in FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None))
        {
            if (grab.TryGetComponent<Rigidbody>(out _)) Ensure<ImpactSound>(grab);
        }

        EnsureListener();
    }

    static void Ensure<T>(Component host) where T : Component
    {
        if (host != null && !host.TryGetComponent<T>(out _)) host.gameObject.AddComponent<T>();
    }

    static void EnsureListener()
    {
        if (FindAnyObjectByType<AudioListener>() != null) return;
        var camera = Camera.main;
        if (camera != null) camera.gameObject.AddComponent<AudioListener>();
    }
}
