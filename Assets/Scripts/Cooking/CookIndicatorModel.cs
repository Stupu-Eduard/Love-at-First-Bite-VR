using System;
using UnityEngine;

/// <summary>Hints the cook indicator shows for one ingredient. Several can be on at once.</summary>
[Flags]
public enum CookCue
{
    None = 0,
    /// <summary>The side on the pan is cooked but the side on top is not: time to flip.</summary>
    Flip = 1,
    /// <summary>Both sides are cooked and nothing is burned: time to take it out.</summary>
    Ready = 2,
    /// <summary>The side on the pan is past the middle of the way from cooked to burned.</summary>
    Danger = 4,
    /// <summary>The ingredient is burned.</summary>
    Burned = 8
}

/// <summary>
/// Where the four zones of the cook bar start and end, from 0 (left end) to 1 (right end).
/// The bar spans 0 to burnedAt heat-seconds plus a short tail, so the burned zone is visible too.
/// </summary>
public readonly struct CookBarLayout
{
    /// <summary>Heat-seconds at the right end of the bar.</summary>
    public readonly float SpanHeatSeconds;
    public readonly float AlmostDoneAt;
    public readonly float CookedAt;
    public readonly float BurnedAt;

    public CookBarLayout(float spanHeatSeconds, float almostDoneAt, float cookedAt, float burnedAt)
    {
        SpanHeatSeconds = spanHeatSeconds;
        AlmostDoneAt = almostDoneAt;
        CookedAt = cookedAt;
        BurnedAt = burnedAt;
    }

    /// <summary>Position on the bar (0 to 1) of the given heat-seconds.</summary>
    public float PositionOf(float heatSeconds)
    {
        if (SpanHeatSeconds <= 0f) return 0f;
        return Mathf.Clamp01(heatSeconds / SpanHeatSeconds);
    }

    /// <summary>Left end of the zone of a state.</summary>
    public float StartOf(CookState state)
    {
        switch (state)
        {
            case CookState.AlmostDone: return AlmostDoneAt;
            case CookState.Cooked: return CookedAt;
            case CookState.Burned: return BurnedAt;
            default: return 0f;
        }
    }

    /// <summary>Right end of the zone of a state.</summary>
    public float EndOf(CookState state)
    {
        switch (state)
        {
            case CookState.Raw: return AlmostDoneAt;
            case CookState.AlmostDone: return CookedAt;
            case CookState.Cooked: return BurnedAt;
            default: return 1f;
        }
    }
}

/// <summary>
/// The rules of the cook indicator (bar above each ingredient in a pan), with no Unity objects so they can be tested.
/// </summary>
public static class CookIndicatorModel
{
    /// <summary>The bar goes this much past burnedAt (as a part of burnedAt), so the burned zone has room.</summary>
    public const float BurnedTail = 0.15f;

    /// <summary>Danger starts this far (0 to 1) along the way from cooked to burned.</summary>
    public const float DangerFraction = 0.5f;

    /// <summary>Colors of the four zones. Cooked is green because it is the target.</summary>
    public static readonly Color RawColor = new Color(0.95f, 0.45f, 0.55f);
    public static readonly Color AlmostDoneColor = new Color(0.97f, 0.72f, 0.3f);
    public static readonly Color CookedColor = new Color(0.35f, 0.82f, 0.35f);
    public static readonly Color BurnedColor = new Color(0.3f, 0.06f, 0.06f);

    public static Color ColorOf(CookState state)
    {
        switch (state)
        {
            case CookState.AlmostDone: return AlmostDoneColor;
            case CookState.Cooked: return CookedColor;
            case CookState.Burned: return BurnedColor;
            default: return RawColor;
        }
    }

    /// <summary>True when the thresholds can be drawn: 0 &lt; almostDoneAt &lt; cookedAt &lt; burnedAt. Materials are not needed.</summary>
    public static bool HasValidThresholds(CookingProfile.Entry entry)
    {
        return entry != null && entry.almostDoneAt > 0f && entry.cookedAt > entry.almostDoneAt && entry.burnedAt > entry.cookedAt;
    }

    /// <summary>The bar layout for the entry. False (and an empty layout) when the thresholds are not valid.</summary>
    public static bool TryGetLayout(CookingProfile.Entry entry, out CookBarLayout layout)
    {
        if (!HasValidThresholds(entry))
        {
            layout = default;
            return false;
        }

        float span = entry.burnedAt * (1f + BurnedTail);
        layout = new CookBarLayout(span, entry.almostDoneAt / span, entry.cookedAt / span, entry.burnedAt / span);
        return true;
    }

    /// <summary>Heat-seconds where danger starts for the entry.</summary>
    public static float DangerAt(CookingProfile.Entry entry)
    {
        return entry.cookedAt + DangerFraction * (entry.burnedAt - entry.cookedAt);
    }

    /// <summary>
    /// Hints for an ingredient, from the heat-seconds of the side on the pan (bottom) and of the side on top.
    /// A burned ingredient only gets Burned. Returns None when the thresholds are not valid.
    /// </summary>
    public static CookCue CueFor(CookingProfile.Entry entry, float bottomHeatSeconds, float topHeatSeconds)
    {
        if (!HasValidThresholds(entry)) return CookCue.None;

        float most = Mathf.Max(bottomHeatSeconds, topHeatSeconds);
        if (most >= entry.burnedAt) return CookCue.Burned;

        var cue = CookCue.None;
        if (bottomHeatSeconds >= DangerAt(entry)) cue |= CookCue.Danger;
        if (bottomHeatSeconds >= entry.cookedAt && topHeatSeconds < entry.cookedAt) cue |= CookCue.Flip;
        if (Mathf.Min(bottomHeatSeconds, topHeatSeconds) >= entry.cookedAt) cue |= CookCue.Ready;
        return cue;
    }
}
