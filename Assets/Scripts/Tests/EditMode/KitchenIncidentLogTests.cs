using System.Collections.Generic;
using NUnit.Framework;

public class KitchenIncidentLogTests
{
    [SetUp]
    public void SetUp() => KitchenIncidentLog.Reset();

    [TearDown]
    public void TearDown() => KitchenIncidentLog.Reset();

    [Test]
    public void StartsEmpty()
    {
        Assert.AreEqual(0, KitchenIncidentLog.SmokeAlarmCount);
        Assert.AreEqual(0, KitchenIncidentLog.Incidents.Count);
    }

    [Test]
    public void Record_CountsEachAlarm_AndKeepsTheOrder()
    {
        KitchenIncidentLog.Record(new SmokeIncident(1.5f, IngredientKind.Steak));
        KitchenIncidentLog.Record(new SmokeIncident(9f, IngredientKind.Mushroom));

        Assert.AreEqual(2, KitchenIncidentLog.SmokeAlarmCount);
        Assert.AreEqual(1.5f, KitchenIncidentLog.Incidents[0].Time);
        Assert.AreEqual(IngredientKind.Steak, KitchenIncidentLog.Incidents[0].Kind);
        Assert.AreEqual(IngredientKind.Mushroom, KitchenIncidentLog.Incidents[1].Kind);
    }

    [Test]
    public void Record_RaisesTheEventOncePerIncident()
    {
        var seen = new List<SmokeIncident>();
        void Handler(SmokeIncident incident) => seen.Add(incident);

        KitchenIncidentLog.OnIncidentRecorded += Handler;
        try
        {
            KitchenIncidentLog.Record(new SmokeIncident(2f, IngredientKind.Steak));
            KitchenIncidentLog.Record(new SmokeIncident(8f, IngredientKind.Steak));
        }
        finally
        {
            KitchenIncidentLog.OnIncidentRecorded -= Handler;
        }

        Assert.AreEqual(2, seen.Count);
        Assert.AreEqual(8f, seen[1].Time);
    }

    [Test]
    public void Reset_ForgetsTheIncidents()
    {
        KitchenIncidentLog.Record(new SmokeIncident(1f, IngredientKind.Steak));
        KitchenIncidentLog.Reset();

        Assert.AreEqual(0, KitchenIncidentLog.SmokeAlarmCount);
    }

    [Test]
    public void Reset_KeepsTheSubscribers()
    {
        int calls = 0;
        void Handler(SmokeIncident incident) => calls++;

        KitchenIncidentLog.OnIncidentRecorded += Handler;
        try
        {
            KitchenIncidentLog.Reset();
            KitchenIncidentLog.Record(new SmokeIncident(1f, IngredientKind.Steak));
        }
        finally
        {
            KitchenIncidentLog.OnIncidentRecorded -= Handler;
        }

        Assert.AreEqual(1, calls);
    }
}
