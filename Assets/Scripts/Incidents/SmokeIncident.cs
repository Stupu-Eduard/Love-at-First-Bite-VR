/// <summary>
/// One smoke alarm that went off in the kitchen: when it started and which ingredient burned.
/// </summary>
public readonly struct SmokeIncident
{
    public SmokeIncident(float time, IngredientKind kind)
    {
        Time = time;
        Kind = kind;
    }

    /// <summary>Game time (seconds) at which the alarm started.</summary>
    public float Time { get; }

    /// <summary>Kind of the burned ingredient that set the alarm off.</summary>
    public IngredientKind Kind { get; }
}
