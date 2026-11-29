using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Memory of what went wrong in the kitchen during this play session. PlateEvaluator reads it to lower the rating.
/// Static on purpose: the alarm that writes and the plate that reads do not know about each other.
///
/// It is emptied when Play Mode starts, including the subscribers of OnIncidentRecorded, so nothing leaks between
/// runs even with "Enter Play Mode Options" (domain reload off). A round manager can call Reset() to start a new round.
/// </summary>
public static class KitchenIncidentLog
{
    static readonly List<SmokeIncident> s_Incidents = new List<SmokeIncident>();

    /// <summary>Raised after an incident was added.</summary>
    public static event Action<SmokeIncident> OnIncidentRecorded;

    /// <summary>All smoke alarms recorded so far, oldest first.</summary>
    public static IReadOnlyList<SmokeIncident> Incidents => s_Incidents;

    /// <summary>Number of smoke alarms recorded so far.</summary>
    public static int SmokeAlarmCount => s_Incidents.Count;

    public static void Record(SmokeIncident incident)
    {
        s_Incidents.Add(incident);
        OnIncidentRecorded?.Invoke(incident);
    }

    /// <summary>Forgets all incidents. Subscribers stay.</summary>
    public static void Reset() => s_Incidents.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        s_Incidents.Clear();
        OnIncidentRecorded = null;
    }
}
