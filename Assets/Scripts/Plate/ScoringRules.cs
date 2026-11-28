using System;
using UnityEngine;

/// <summary>
/// Points each cook state is worth on a plate (0 to 100) and how many points each smoke alarm takes off.
/// Serializable so PlateEvaluator shows it in the Inspector.
/// </summary>
[Serializable]
public class ScoringRules
{
    public float rawScore = 20f;
    public float almostDoneScore = 60f;
    public float cookedScore = 100f;
    public float burnedScore = 0f;

    [Tooltip("Points taken off the rating for each smoke alarm.")]
    public float alarmPenalty = 15f;

    public float ScoreFor(CookState state)
    {
        switch (state)
        {
            case CookState.AlmostDone: return almostDoneScore;
            case CookState.Cooked: return cookedScore;
            case CookState.Burned: return burnedScore;
            default: return rawScore;
        }
    }
}
