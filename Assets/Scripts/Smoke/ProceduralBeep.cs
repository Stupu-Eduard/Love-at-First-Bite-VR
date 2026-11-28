using UnityEngine;

/// <summary>
/// Makes the alarm sound in code, so no audio file is needed: a sine beep followed by silence.
/// A clip that loops gives "beep, pause, beep, pause".
/// </summary>
public static class ProceduralBeep
{
    public const int DefaultSampleRate = 44100;
    public const float DefaultFrequency = 880f;
    public const float DefaultBeepSeconds = 0.25f;
    public const float DefaultSilenceSeconds = 0.25f;

    // Fade at the start and the end of the beep, so the loop does not click.
    const float FadeSeconds = 0.01f;

    /// <summary>The samples of one beep plus one pause, between -amplitude and amplitude.</summary>
    public static float[] Generate(int sampleRate, float frequency, float beepSeconds, float silenceSeconds, float amplitude)
    {
        int beepSamples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * beepSeconds));
        int silenceSamples = Mathf.Max(0, Mathf.RoundToInt(sampleRate * silenceSeconds));
        int fadeSamples = Mathf.Min(beepSamples / 2, Mathf.RoundToInt(sampleRate * FadeSeconds));

        var samples = new float[beepSamples + silenceSamples];   // the pause stays at zero
        for (int i = 0; i < beepSamples; i++)
        {
            float envelope = 1f;
            if (fadeSamples > 0)
            {
                if (i < fadeSamples) envelope = (float)i / fadeSamples;
                else if (i >= beepSamples - fadeSamples) envelope = (float)(beepSamples - 1 - i) / fadeSamples;
            }

            float t = (float)i / sampleRate;
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * amplitude * envelope;
        }
        return samples;
    }

    /// <summary>The default alarm clip: 880 Hz, 0.25 s beep, 0.25 s pause.</summary>
    public static AudioClip Create()
    {
        var samples = Generate(DefaultSampleRate, DefaultFrequency, DefaultBeepSeconds, DefaultSilenceSeconds, 0.8f);
        var clip = AudioClip.Create("SmokeAlarmBeep", samples.Length, 1, DefaultSampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
