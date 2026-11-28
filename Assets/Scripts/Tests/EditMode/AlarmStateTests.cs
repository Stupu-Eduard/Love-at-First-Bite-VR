using NUnit.Framework;

public class AlarmStateTests
{
    [Test]
    public void StartsOff()
    {
        Assert.IsFalse(new AlarmState().IsActive);
    }

    [Test]
    public void NoSmoke_DoesNothing()
    {
        var state = new AlarmState();
        var change = state.Update(false, 1f);

        Assert.IsFalse(change.Started);
        Assert.IsFalse(change.Stopped);
        Assert.IsFalse(state.IsActive);
    }

    [Test]
    public void FirstSmoke_StartsTheAlarm_AsANewIncident()
    {
        var state = new AlarmState();
        var change = state.Update(true, 5f);

        Assert.IsTrue(change.Started);
        Assert.IsTrue(change.NewIncident);
        Assert.IsFalse(change.Stopped);
        Assert.IsTrue(state.IsActive);
    }

    [Test]
    public void SmokeThatContinues_ChangesNothing()
    {
        var state = new AlarmState();
        state.Update(true, 1f);

        var change = state.Update(true, 2f);

        Assert.IsFalse(change.Started);
        Assert.IsFalse(change.NewIncident);
        Assert.IsFalse(change.Stopped);
        Assert.IsTrue(state.IsActive);
    }

    [Test]
    public void WhenTheSmokeEnds_TheAlarmStopsAtOnce()
    {
        var state = new AlarmState();
        state.Update(true, 1f);

        var change = state.Update(false, 1.01f);

        Assert.IsTrue(change.Stopped);
        Assert.IsFalse(state.IsActive);
    }

    [Test]
    public void RestartInsideTheWindow_StartsAgain_ButIsNotANewIncident()
    {
        var state = new AlarmState(2f);
        state.Update(true, 0f);
        state.Update(false, 1f);

        var change = state.Update(true, 2.5f);   // 1.5 s after it stopped

        Assert.IsTrue(change.Started, "The alarm must sound again.");
        Assert.IsFalse(change.NewIncident, "But it must not count twice.");
        Assert.IsTrue(state.IsActive);
    }

    [Test]
    public void RestartExactlyAtTheWindow_IsANewIncident()
    {
        var state = new AlarmState(2f);
        state.Update(true, 0f);
        state.Update(false, 1f);

        Assert.IsTrue(state.Update(true, 3f).NewIncident);
    }

    [Test]
    public void RestartAfterTheWindow_IsANewIncident()
    {
        var state = new AlarmState(2f);
        state.Update(true, 0f);
        state.Update(false, 1f);

        Assert.IsTrue(state.Update(true, 10f).NewIncident);
    }

    [Test]
    public void TheWindowIsMeasuredFromTheLastStop()
    {
        var state = new AlarmState(2f);
        state.Update(true, 0f);
        state.Update(false, 0.5f);
        Assert.IsFalse(state.Update(true, 1f).NewIncident);
        state.Update(false, 1.5f);

        // 1.9 s after the last stop, 3.4 s after the first one.
        Assert.IsFalse(state.Update(true, 3.4f).NewIncident);
    }

    [Test]
    public void Reset_TurnsOffAndForgetsTheLastStop()
    {
        var state = new AlarmState(2f);
        state.Update(true, 0f);
        state.Update(false, 1f);
        state.Reset();

        Assert.IsFalse(state.IsActive);
        Assert.IsTrue(state.Update(true, 1.5f).NewIncident);
    }

    [Test]
    public void ZeroWindow_EveryStartIsANewIncident()
    {
        var state = new AlarmState(0f);
        state.Update(true, 0f);
        state.Update(false, 0.1f);

        Assert.IsTrue(state.Update(true, 0.1f).NewIncident);
    }
}
