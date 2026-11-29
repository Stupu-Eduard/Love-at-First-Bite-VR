using NUnit.Framework;

public class SmokeAlarmLampTests
{
    [Test]
    public void TheLamp_FlashesWithThePeriod()
    {
        // Period 0.4 s: lit in the first half of each period, dark in the second.
        Assert.IsTrue(SmokeAlarm.LampOn(0f, 0.4f));
        Assert.IsTrue(SmokeAlarm.LampOn(0.19f, 0.4f));
        Assert.IsFalse(SmokeAlarm.LampOn(0.21f, 0.4f));
        Assert.IsFalse(SmokeAlarm.LampOn(0.39f, 0.4f));
        Assert.IsTrue(SmokeAlarm.LampOn(0.4f, 0.4f));
        Assert.IsTrue(SmokeAlarm.LampOn(8.01f, 0.4f));
        Assert.IsFalse(SmokeAlarm.LampOn(8.3f, 0.4f));
    }

    [Test]
    public void ZeroPeriod_KeepsTheLampLit()
    {
        Assert.IsTrue(SmokeAlarm.LampOn(3.3f, 0f));
    }
}
