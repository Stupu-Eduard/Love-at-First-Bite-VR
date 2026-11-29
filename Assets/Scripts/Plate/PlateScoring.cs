using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The rating rules, with no Unity objects so they can be tested alone.
/// Rating = average ingredient score - alarms x penalty, rounded and kept between 0 and 100.
/// A plate without ingredients is rated 0, whatever the alarms.
/// </summary>
public static class PlateScoring
{
    public static PlateResult Compute(IReadOnlyList<CookState> states, int alarmCount, ScoringRules rules)
    {
        if (rules == null) rules = new ScoringRules();
        alarmCount = Mathf.Max(0, alarmCount);

        int count = states != null ? states.Count : 0;
        if (count == 0) return new PlateResult(0, 0f, 0, alarmCount);

        float total = 0f;
        for (int i = 0; i < count; i++) total += rules.ScoreFor(states[i]);
        float average = total / count;

        float rating = Mathf.Clamp(average - alarmCount * rules.alarmPenalty, 0f, 100f);
        return new PlateResult(Mathf.RoundToInt(rating), average, count, alarmCount);
    }
}
