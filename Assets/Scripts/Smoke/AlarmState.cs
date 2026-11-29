/// <summary>What changed during one AlarmState.Update call.</summary>
public readonly struct AlarmChange
{
    public AlarmChange(bool started, bool newIncident, bool stopped)
    {
        Started = started;
        NewIncident = newIncident;
        Stopped = stopped;
    }

    /// <summary>The alarm went from off to on.</summary>
    public bool Started { get; }

    /// <summary>The start counts as a new incident (it did not follow the previous alarm too closely).</summary>
    public bool NewIncident { get; }

    /// <summary>The alarm went from on to off.</summary>
    public bool Stopped { get; }
}

/// <summary>
/// The on/off logic of the smoke alarm, with no Unity objects so it can be tested alone.
///
/// The alarm follows the smoke exactly: it is on while there is smoke, off as soon as there is none.
/// A start is a "new incident" only when at least <c>retriggerWindow</c> seconds passed since the alarm last stopped.
/// This keeps the log clean when a burned item is taken out and put back, or jitters for a moment
/// (a Pan detaches and re-sticks an item), because that would otherwise count as several alarms.
/// </summary>
public class AlarmState
{
    readonly float m_RetriggerWindow;
    float m_LastStop = float.NegativeInfinity;

    public AlarmState(float retriggerWindow = 2f)
    {
        m_RetriggerWindow = retriggerWindow < 0f ? 0f : retriggerWindow;
    }

    public bool IsActive { get; private set; }

    /// <summary>Tells the state whether there is smoke now, at the given time in seconds.</summary>
    public AlarmChange Update(bool smoke, float time)
    {
        if (smoke && !IsActive)
        {
            IsActive = true;
            bool newIncident = time - m_LastStop >= m_RetriggerWindow;
            return new AlarmChange(true, newIncident, false);
        }

        if (!smoke && IsActive)
        {
            IsActive = false;
            m_LastStop = time;
            return new AlarmChange(false, false, true);
        }

        return default;
    }

    /// <summary>Turns the alarm off and forgets when it last stopped.</summary>
    public void Reset()
    {
        IsActive = false;
        m_LastStop = float.NegativeInfinity;
    }
}
