using System;
using NUnit.Framework;

public class SfxSynthTests
{
    static readonly (string Name, Func<int, float[]> Make)[] Loops =
    {
        ("Sizzle", s => SfxSynth.Sizzle(s)),
        ("Crackle", s => SfxSynth.Crackle(s)),
        ("Gas", s => SfxSynth.Gas(s)),
        ("Grains", s => SfxSynth.Grains(s)),
    };

    static readonly (string Name, Func<int, float[]> Make)[] OneShots =
    {
        ("Pop", SfxSynth.Pop), ("KnobClick", SfxSynth.KnobClick), ("Ignition", SfxSynth.Ignition),
        ("GasOff", SfxSynth.GasOff), ("Thud", SfxSynth.Thud), ("Clang", SfxSynth.Clang), ("Clink", SfxSynth.Clink),
        ("Knock", SfxSynth.Knock), ("Chop", SfxSynth.Chop), ("Rattle", SfxSynth.Rattle),
    };

    [Test]
    public void EverySound_StaysBetweenMinusOneAndOne_AndIsNotSilent()
    {
        foreach (var (name, make) in Loops) CheckRange(name, make(1));
        foreach (var (name, make) in OneShots) CheckRange(name, make(1));
    }

    [Test]
    public void Loops_HaveTheRequestedLength()
    {
        Assert.AreEqual(SfxSynth.Samples(3f), SfxSynth.Sizzle(1).Length);
        Assert.AreEqual(SfxSynth.Samples(2f), SfxSynth.Sizzle(1, 2f).Length);
        Assert.AreEqual(SfxSynth.Samples(4f), SfxSynth.Crackle(1).Length);
    }

    [Test]
    public void Loops_JoinWithoutAJump()
    {
        // The step from the last sample back to the first must look like any other step in the loop.
        foreach (var (name, make) in Loops)
        {
            var s = make(3);
            float seam = Math.Abs(s[0] - s[s.Length - 1]);
            float typical = 0f;
            for (int i = 1; i < s.Length; i++) typical = Math.Max(typical, Math.Abs(s[i] - s[i - 1]));
            Assert.LessOrEqual(seam, typical, name);
        }
    }

    [Test]
    public void Loops_HaveSimilarLoudness_SoTheyCanBeMixedByVolume()
    {
        foreach (var (name, make) in Loops)
            Assert.That(SfxSynth.Rms(make(2)), Is.InRange(0.1f, 0.3f), name);
    }

    [Test]
    public void OneShots_EndInSilence()
    {
        foreach (var (name, make) in OneShots)
        {
            var s = make(2);
            Assert.AreEqual(0f, s[s.Length - 1], 1e-4f, name);
        }
    }

    [Test]
    public void SameSeed_GivesTheSameSound_OtherSeedADifferentOne()
    {
        CollectionAssert.AreEqual(SfxSynth.Pop(5), SfxSynth.Pop(5));
        CollectionAssert.AreNotEqual(SfxSynth.Pop(5), SfxSynth.Pop(6));
    }

    [Test]
    public void Crackle_IsSpikierThanSizzle()
    {
        // Burning sounds like separate pops: the peaks stand much higher above the average than in the steady sizzle.
        float Crest(float[] s) => SfxSynth.Peak(s) / SfxSynth.Rms(s);
        Assert.Greater(Crest(SfxSynth.Crackle(1)), Crest(SfxSynth.Sizzle(1)));
    }

    static void CheckRange(string name, float[] s)
    {
        Assert.Greater(s.Length, 0, name);
        Assert.LessOrEqual(SfxSynth.Peak(s), 1f, name);
        Assert.Greater(SfxSynth.Rms(s), 0.01f, name);
        foreach (var v in s) Assert.IsFalse(float.IsNaN(v), name);
    }
}
