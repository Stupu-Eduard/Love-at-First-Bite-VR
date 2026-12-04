using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The AudioClips of the kitchen, made once from <see cref="SfxSynth"/> the first time they are asked for.
/// One-shots come in a few variations (different seeds), so a sound that repeats does not sound copied.
/// Generating all of them takes a few milliseconds and about 2 MB of memory.
/// </summary>
public static class SfxLibrary
{
    const int OneShotVariations = 4;

    static readonly Dictionary<string, AudioClip[]> s_Clips = new Dictionary<string, AudioClip[]>();

    // Loops.
    public static AudioClip Sizzle => Get("Sizzle", 1, s => SfxSynth.Sizzle(s));
    public static AudioClip Crackle => Get("Crackle", 1, s => SfxSynth.Crackle(s));
    public static AudioClip Gas => Get("Gas", 1, s => SfxSynth.Gas(s));
    public static AudioClip Grains => Get("Grains", 1, s => SfxSynth.Grains(s));

    // One-shots: each call returns one of the variations at random.
    public static AudioClip Pop => Get("Pop", OneShotVariations, SfxSynth.Pop);
    public static AudioClip KnobClick => Get("KnobClick", 2, SfxSynth.KnobClick);
    public static AudioClip Ignition => Get("Ignition", 2, SfxSynth.Ignition);
    public static AudioClip GasOff => Get("GasOff", 1, SfxSynth.GasOff);
    public static AudioClip Thud => Get("Thud", OneShotVariations, SfxSynth.Thud);
    public static AudioClip Clang => Get("Clang", 3, SfxSynth.Clang);
    public static AudioClip Clink => Get("Clink", 3, SfxSynth.Clink);
    public static AudioClip Knock => Get("Knock", OneShotVariations, SfxSynth.Knock);
    public static AudioClip Chop => Get("Chop", OneShotVariations, SfxSynth.Chop);
    public static AudioClip Rattle => Get("Rattle", OneShotVariations, SfxSynth.Rattle);

    /// <summary>Makes every clip now (at scene load) instead of on first use, which could stutter mid-game.</summary>
    public static void Prewarm()
    {
        var all = new[] { Sizzle, Crackle, Gas, Grains, Pop, KnobClick, Ignition, GasOff, Thud, Clang, Clink, Knock, Chop, Rattle };
    }

    static AudioClip Get(string name, int variations, Func<int, float[]> make)
    {
        if (!s_Clips.TryGetValue(name, out var clips) || clips[0] == null)
        {
            clips = new AudioClip[variations];
            for (int i = 0; i < variations; i++) clips[i] = Create($"{name}_{i}", make(Seed(name, i)));
            s_Clips[name] = clips;
        }
        return clips.Length == 1 ? clips[0] : clips[UnityEngine.Random.Range(0, clips.Length)];
    }

    static AudioClip Create(string name, float[] samples)
    {
        var clip = AudioClip.Create(name, samples.Length, 1, SfxSynth.SampleRate, false);
        clip.SetData(samples, 0);
        // Made at runtime and kept only by this class: without this flag Resources.UnloadUnusedAssets
        // (called on scene loads) would destroy it.
        clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return clip;
    }

    // Stable seed from the name, so a sound is the same every run.
    static int Seed(string name, int variation)
    {
        int hash = 17;
        foreach (char c in name) hash = hash * 31 + c;
        return hash + variation * 7919;
    }
}
