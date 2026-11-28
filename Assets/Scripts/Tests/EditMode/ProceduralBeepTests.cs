using NUnit.Framework;
using UnityEngine;

public class ProceduralBeepTests
{
    const int Rate = 44100;

    static float[] Beep() => ProceduralBeep.Generate(Rate, 880f, 0.25f, 0.25f, 0.5f);

    [Test]
    public void Length_IsBeepPlusPause()
    {
        Assert.AreEqual(Rate / 2, Beep().Length, 1);   // 0.25 s + 0.25 s
    }

    [Test]
    public void TheBeep_IsLoudButNeverAboveTheAmplitude()
    {
        var samples = Beep();
        float peak = 0f;
        for (int i = 0; i < Rate / 4; i++) peak = Mathf.Max(peak, Mathf.Abs(samples[i]));

        Assert.Greater(peak, 0.45f);
        Assert.LessOrEqual(peak, 0.5f + 0.0001f);
    }

    [Test]
    public void ThePause_IsSilent()
    {
        var samples = Beep();
        for (int i = Rate / 4; i < samples.Length; i++)
            Assert.AreEqual(0f, samples[i], "sample " + i);
    }

    [Test]
    public void TheBeep_HasTheRequestedFrequency()
    {
        var samples = Beep();
        int beepSamples = Rate / 4;

        // A sine of f Hz crosses zero 2 x f times per second.
        int crossings = 0;
        for (int i = 1; i < beepSamples; i++)
            if ((samples[i - 1] < 0f) != (samples[i] < 0f)) crossings++;

        float estimated = crossings / 2f / 0.25f;
        Assert.AreEqual(880f, estimated, 20f);
    }

    [Test]
    public void TheBeep_StartsAndEndsAtZero_SoTheLoopDoesNotClick()
    {
        var samples = Beep();
        Assert.AreEqual(0f, samples[0], 0.01f);
        Assert.AreEqual(0f, samples[Rate / 4 - 1], 0.01f);
    }

    [Test]
    public void Create_MakesAMonoClipOfTheRightLength()
    {
        var clip = ProceduralBeep.Create();
        try
        {
            Assert.AreEqual(1, clip.channels);
            Assert.AreEqual(ProceduralBeep.DefaultSampleRate, clip.frequency);
            Assert.AreEqual(0.5f, clip.length, 0.01f);
        }
        finally
        {
            Object.DestroyImmediate(clip);
        }
    }
}
