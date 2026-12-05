using UnityEngine;

/// <summary>
/// Liquid inside an open cylinder (the inside of a pan): where its flat surface stands for a given amount and tilt,
/// how much the cylinder holds at that tilt before it spills, and where it spills.
///
/// Everything is in the frame of the cylinder: the origin is the center of the floor, +Y runs along the axis to the
/// rim. <c>up</c> is the world up direction written in this frame, so an upright pan has up = (0, 1, 0).
/// A "level" is the height of the liquid surface above the origin, measured along world up.
///
/// The floor is cut into equal-area cells. In each cell the liquid column reaches up to the tilted surface, clamped
/// between the floor and the rim, so the volume is exact for an upright pan and smooth for any tilt.
/// Plain C#, no Unity objects, so it can be tested in EditMode.
/// </summary>
public sealed class LiquidVolume
{
    const int Rings = 8;
    const int BisectionSteps = 24;

    /// <summary>Below this, up.y means the pan is on its side or upside down and holds nothing.</summary>
    public const float MinUpY = 0.02f;

    readonly Vector2[] m_Cells;
    readonly float m_CellArea;

    public float Radius { get; }
    public float Height { get; }

    /// <summary>Volume of the whole cylinder, floor to rim.</summary>
    public float MaxVolume => Mathf.PI * Radius * Radius * Height;

    public LiquidVolume(float radius, float height)
    {
        Radius = Mathf.Max(1e-4f, radius);
        Height = Mathf.Max(1e-4f, height);

        // Ring k spans radii k/Rings .. (k+1)/Rings and is cut into 6 * (2k + 1) cells, so every cell has the same area.
        int count = 6 * Rings * Rings;
        m_Cells = new Vector2[count];
        m_CellArea = Mathf.PI * Radius * Radius / count;

        int i = 0;
        for (int k = 0; k < Rings; k++)
        {
            int segments = 6 * (2 * k + 1);
            float r = Radius * (k + 0.5f) / Rings;
            for (int s = 0; s < segments; s++)
            {
                float a = (s + 0.5f) / segments * Mathf.PI * 2f;
                m_Cells[i++] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
        }
    }

    /// <summary>Volume of liquid whose surface stands at the given level.</summary>
    public float VolumeBelow(Vector3 up, float level)
    {
        if (up.y <= MinUpY) return 0f;

        float sum = 0f;
        for (int i = 0; i < m_Cells.Length; i++)
        {
            var c = m_Cells[i];
            float top = (level - c.x * up.x - c.y * up.z) / up.y;
            sum += Mathf.Clamp(top, 0f, Height);
        }
        return sum * m_CellArea;
    }

    /// <summary>Level of the lowest point of the rim. Liquid above it pours out.</summary>
    public float RimLevel(Vector3 up) => Height * up.y - Radius * HorizontalLength(up);

    /// <summary>Level of the lowest point of the floor, where the first drop gathers.</summary>
    public float FloorLevel(Vector3 up) => -Radius * HorizontalLength(up);

    /// <summary>Most liquid the cylinder holds at this tilt. 0 when it is on its side or upside down.</summary>
    public float Capacity(Vector3 up) => up.y <= MinUpY ? 0f : VolumeBelow(up, RimLevel(up));

    /// <summary>Level of the surface for the given volume. Never above the rim.</summary>
    public float LevelFor(Vector3 up, float volume)
    {
        float low = FloorLevel(up);
        float high = RimLevel(up);
        if (volume <= 0f || up.y <= MinUpY || high <= low) return low;
        if (volume >= VolumeBelow(up, high)) return high;

        for (int i = 0; i < BisectionSteps; i++)
        {
            float mid = (low + high) * 0.5f;
            if (VolumeBelow(up, mid) < volume) low = mid;
            else high = mid;
        }
        return (low + high) * 0.5f;
    }

    /// <summary>The point of the rim (in the cylinder frame) that is lowest, where liquid pours out.</summary>
    public Vector3 LowestRimPoint(Vector3 up)
    {
        var across = new Vector2(up.x, up.z);
        var direction = across.sqrMagnitude < 1e-8f ? Vector2.right : -across.normalized;
        return new Vector3(direction.x * Radius, Height, direction.y * Radius);
    }

    // ---- Closed container (a bottle): liquid stays inside in every orientation. ----

    /// <summary>Volume below the given level when the cylinder is closed at both ends (a bottle). Works upside down.</summary>
    public float ClosedVolumeBelow(Vector3 up, float level)
    {
        float sum = 0f;
        for (int i = 0; i < m_Cells.Length; i++)
        {
            var c = m_Cells[i];
            float across = c.x * up.x + c.y * up.z;
            if (Mathf.Abs(up.y) < 1e-6f)
            {
                if (across <= level) sum += Height;
                continue;
            }
            // Along the column the height above the origin is across + y * up.y; keep the part below the level.
            float t = Mathf.Clamp((level - across) / up.y, 0f, Height);
            sum += up.y > 0f ? t : Height - t;
        }
        return sum * m_CellArea;
    }

    /// <summary>Level of the surface in a closed cylinder (a bottle) holding the given volume, in any orientation.</summary>
    public float ClosedLevelFor(Vector3 up, float volume)
    {
        float across = Radius * HorizontalLength(up);
        float low = Mathf.Min(0f, Height * up.y) - across;
        float high = Mathf.Max(0f, Height * up.y) + across;
        if (volume <= 0f) return low;
        if (volume >= MaxVolume) return high;

        for (int i = 0; i < BisectionSteps; i++)
        {
            float mid = (low + high) * 0.5f;
            if (ClosedVolumeBelow(up, mid) < volume) low = mid;
            else high = mid;
        }
        return (low + high) * 0.5f;
    }

    static float HorizontalLength(Vector3 up) => new Vector2(up.x, up.z).magnitude;
}
