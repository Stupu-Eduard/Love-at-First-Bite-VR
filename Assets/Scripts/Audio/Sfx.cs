using UnityEngine;

/// <summary>
/// Plays kitchen sounds in 3D.
/// One-shots go through a small pool of AudioSources, so no objects are created while playing. When all voices are
/// busy, the one started longest ago is reused. Loops (sizzle, gas) use their own AudioSource, made with
/// <see cref="CreateLoop"/> and driven every frame with <see cref="SetLoop"/>.
/// </summary>
public static class Sfx
{
    const int VoiceCount = 12;
    const float SilentVolume = 0.002f;

    static AudioSource[] s_Voices;
    static int s_Next;

    /// <summary>Volume multiplier for every kitchen sound (one-shots and loops).</summary>
    public static float MasterVolume { get; set; } = 1f;

    /// <summary>Plays a clip once at a world position. Returns the AudioSource used, or null when nothing plays.</summary>
    public static AudioSource PlayAt(AudioClip clip, Vector3 position, float volume, float pitch = 1f, float minDistance = 0.4f)
    {
        volume *= MasterVolume;
        if (clip == null || volume <= SilentVolume) return null;

        var source = NextVoice();
        source.transform.position = position;
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.pitch = pitch;
        source.minDistance = minDistance;
        source.Play();
        return source;
    }

    /// <summary>Makes a child with a looping 3D AudioSource. It stays silent until <see cref="SetLoop"/> turns it up.</summary>
    public static AudioSource CreateLoop(Transform parent, Vector3 worldPosition, string name, AudioClip clip, float minDistance)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPosition;

        var source = go.AddComponent<AudioSource>();
        Configure3D(source, minDistance);
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        return source;
    }

    /// <summary>
    /// Sets the volume and pitch of a loop. A silent loop is stopped so it does not use a voice. It starts again at
    /// a random point of the clip, so two pans never sound in step.
    /// </summary>
    public static void SetLoop(AudioSource source, float volume, float pitch)
    {
        if (source == null) return;

        volume *= MasterVolume;
        if (volume <= SilentVolume)
        {
            if (source.isPlaying) source.Stop();
            return;
        }

        source.volume = Mathf.Clamp01(volume);
        source.pitch = pitch;
        if (!source.isPlaying && source.clip != null)
        {
            source.Play();
            source.timeSamples = Random.Range(0, source.clip.samples);
        }
    }

    /// <summary>Common settings: fully 3D, natural fall-off, no Doppler.</summary>
    public static void Configure3D(AudioSource source, float minDistance)
    {
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = minDistance;
        source.maxDistance = 15f;
        source.dopplerLevel = 0f;
    }

    static AudioSource NextVoice()
    {
        if (s_Voices == null || s_Voices[0] == null) CreateVoices();

        // Prefer a free voice. Otherwise take the next one in turn (the oldest).
        for (int i = 0; i < VoiceCount; i++)
        {
            var candidate = s_Voices[(s_Next + i) % VoiceCount];
            if (!candidate.isPlaying)
            {
                s_Next = (s_Next + i + 1) % VoiceCount;
                return candidate;
            }
        }
        var oldest = s_Voices[s_Next];
        s_Next = (s_Next + 1) % VoiceCount;
        return oldest;
    }

    static void CreateVoices()
    {
        var root = new GameObject("SfxVoices");
        Object.DontDestroyOnLoad(root);

        s_Voices = new AudioSource[VoiceCount];
        for (int i = 0; i < VoiceCount; i++)
        {
            var voice = new GameObject("Voice " + i);
            voice.transform.SetParent(root.transform, false);
            var source = voice.AddComponent<AudioSource>();
            Configure3D(source, 0.4f);
            s_Voices[i] = source;
        }
        s_Next = 0;
    }
}
