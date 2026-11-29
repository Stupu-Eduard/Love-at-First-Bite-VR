using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The outlines of the smoke alarm beacon: a white round base and a red ribbed dome on top, like a ceiling strobe.
/// The origin is the middle of the back (the side that touches the wall or ceiling) and the dome points along +Y.
/// Sizes are in meters: about 13 cm wide and 9 cm tall.
/// </summary>
public static class BeaconShape
{
    /// <summary>Height of the top of the base, where the dome starts.</summary>
    public const float BaseTop = 0.036f;

    /// <summary>The widest radius of the base.</summary>
    public const float BaseRadius = 0.065f;

    /// <summary>The widest radius of the dome. Smaller than the lip of the base, so the dome sits in it.</summary>
    public const float DomeRadius = 0.050f;

    public const float DomeHeight = 0.052f;

    const float DomeStart = 0.034f;       // a little inside the base, so there is no gap
    const float RibDepth = 0.035f;        // how much the ribs go in and out, as a fraction of the radius
    const float RibPitch = 0.0065f;       // distance between two ribs

    public static List<Vector2> BaseProfile()
    {
        // Small chamfers at the corners give soft edges when the normals are smoothed.
        return new List<Vector2>
        {
            new Vector2(0f, 0f),
            new Vector2(0.062f, 0f),
            new Vector2(BaseRadius, 0.003f),
            new Vector2(BaseRadius, 0.011f),
            new Vector2(0.062f, 0.014f),
            new Vector2(0.058f, 0.018f),
            new Vector2(0.056f, 0.024f),
            new Vector2(0.056f, 0.033f),
            new Vector2(0.054f, BaseTop),
            new Vector2(0f, BaseTop)
        };
    }

    public static List<Vector2> DomeProfile(int points = 72)
    {
        points = Mathf.Max(8, points);
        var profile = new List<Vector2>(points + 1);

        for (int i = 0; i <= points; i++)
        {
            float t = (float)i / points;                   // 0 at the bottom, 1 at the top
            float angle = t * Mathf.PI * 0.5f;
            float radius = DomeRadius * Mathf.Cos(angle);
            float y = DomeStart + DomeHeight * Mathf.Sin(angle);

            // Horizontal ribs: strongest on the sides, fading to nothing at the very top.
            float rib = Mathf.Cos(2f * Mathf.PI * (y - DomeStart) / RibPitch);
            float scale = 1f + RibDepth * rib * (1f - t * t);

            profile.Add(new Vector2(radius * scale, y));
        }
        return profile;
    }
}
