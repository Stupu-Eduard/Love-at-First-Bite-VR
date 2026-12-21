using System;
using UnityEngine;

/// <summary>Optional scene adapter for Emma. Complete with the subtitle actually shown.</summary>
public abstract class MealPresentation : MonoBehaviour
{
    public abstract bool TryPlay(PlateResult result, Action<string> onFinished);
    public abstract void Cancel();
}
