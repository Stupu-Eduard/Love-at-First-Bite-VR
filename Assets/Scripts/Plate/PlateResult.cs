/// <summary>Outcome of judging one plate.</summary>
public readonly struct PlateResult
{
    public PlateResult(int rating, float baseScore, int ingredientCount, int alarmCount)
    {
        Rating = rating;
        BaseScore = baseScore;
        IngredientCount = ingredientCount;
        AlarmCount = alarmCount;
        Order = default;
        TimedOut = false;
    }

    public PlateResult(PlateResult score, ServedOrder order, bool timedOut)
        : this(score.Rating, score.BaseScore, score.IngredientCount, score.AlarmCount)
    {
        Order = order;
        TimedOut = timedOut;
    }

    public ServedOrder Order { get; }
    public bool TimedOut { get; }

    /// <summary>Final rating, 0 to 100.</summary>
    public int Rating { get; }

    /// <summary>Average ingredient score before the alarm penalty.</summary>
    public float BaseScore { get; }

    /// <summary>How many ingredients were on the plate.</summary>
    public int IngredientCount { get; }

    /// <summary>How many smoke alarms were counted against the plate.</summary>
    public int AlarmCount { get; }

    public override string ToString() =>
        $"rating {Rating} (ingredients {IngredientCount}, base {BaseScore:F0}, alarms {AlarmCount})";
}
