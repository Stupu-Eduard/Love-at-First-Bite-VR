using NUnit.Framework;
using UnityEngine;

/// <summary>EditMode tests for the liquid level and spill math of a pan (LiquidVolume).</summary>
public class LiquidVolumeTests
{
    const float Radius = 0.1f;
    const float Height = 0.025f;

    static Vector3 Tilted(float degrees) => Quaternion.Euler(0f, 0f, degrees) * Vector3.up;

    [Test]
    public void Upright_LevelIsVolumeOverFloorArea()
    {
        var shape = new LiquidVolume(Radius, Height);
        float volume = 5e-5f; // 50 ml
        float expected = volume / (Mathf.PI * Radius * Radius);

        Assert.AreEqual(expected, shape.LevelFor(Vector3.up, volume), 1e-5f);
    }

    [Test]
    public void Upright_HoldsTheWholeCylinder()
    {
        var shape = new LiquidVolume(Radius, Height);
        Assert.AreEqual(shape.MaxVolume, shape.Capacity(Vector3.up), shape.MaxVolume * 0.001f);
    }

    [Test]
    public void Tilted_HoldsLessThanUpright_AndLevelMatchesVolume()
    {
        var shape = new LiquidVolume(Radius, Height);
        var up = Tilted(10f);
        float capacity = shape.Capacity(up);

        Assert.Less(capacity, shape.Capacity(Vector3.up));
        Assert.Greater(capacity, 0f);

        float volume = capacity * 0.5f;
        float level = shape.LevelFor(up, volume);
        Assert.AreEqual(volume, shape.VolumeBelow(up, level), volume * 0.01f);
    }

    [Test]
    public void SmallAmount_RunsToTheLowSide()
    {
        var shape = new LiquidVolume(Radius, Height);
        var up = Tilted(10f);
        float level = shape.LevelFor(up, 1e-5f);

        // The surface is below the floor center, so the middle of the pan is dry and the liquid sits on one side.
        Assert.Less(level, 0f);
        Assert.Greater(level, shape.FloorLevel(up));
    }

    [Test]
    public void UpsideDownOrOnItsSide_HoldsNothing()
    {
        var shape = new LiquidVolume(Radius, Height);
        Assert.AreEqual(0f, shape.Capacity(Vector3.down));
        Assert.AreEqual(0f, shape.Capacity(Tilted(90f)));
    }

    [Test]
    public void LowestRimPoint_IsOnTheSideThatGoesDown()
    {
        var shape = new LiquidVolume(Radius, Height);
        // World up leans toward the pan's +X, so the pan's -X side is the low one.
        var up = new Vector3(Mathf.Sin(20f * Mathf.Deg2Rad), Mathf.Cos(20f * Mathf.Deg2Rad), 0f);
        var lip = shape.LowestRimPoint(up);

        Assert.AreEqual(-Radius, lip.x, 1e-5f);
        Assert.AreEqual(Height, lip.y, 1e-5f);
    }

    // ---- Closed bottle ----

    [TestCase(0f)]
    [TestCase(60f)]
    [TestCase(90f)]
    [TestCase(150f)]
    [TestCase(180f)]
    public void Bottle_KeepsItsVolumeInAnyOrientation(float degrees)
    {
        var bottle = new LiquidVolume(0.03f, 0.17f);
        float volume = bottle.MaxVolume * 0.4f;
        var up = Tilted(degrees);

        float level = bottle.ClosedLevelFor(up, volume);

        // Lying on its side the columns are cut all at once, so the volume moves in steps of a few cells.
        Assert.AreEqual(volume, bottle.ClosedVolumeBelow(up, level), volume * 0.02f);
    }

    [Test]
    public void Bottle_UpsideDown_LiquidGathersAtTheCap()
    {
        var bottle = new LiquidVolume(0.03f, 0.17f);
        // Upside down the cap end (y = 0.17 in the bottle) is the lowest point, at level -0.17.
        float level = bottle.ClosedLevelFor(Vector3.down, bottle.MaxVolume * 0.25f);

        Assert.AreEqual(-0.17f + 0.17f * 0.25f, level, 1e-4f);
    }

    [Test]
    public void Flow_NothingAboveTheSurface_MoreWhenDeeper_Capped()
    {
        Assert.AreEqual(0f, LiquidPourer.FlowFor(-0.01f, 1.2e-4f, 3e-5f));
        Assert.AreEqual(0f, LiquidPourer.FlowFor(0f, 1.2e-4f, 3e-5f));

        float shallow = LiquidPourer.FlowFor(0.01f, 1.2e-4f, 3e-5f);
        float deeper = LiquidPourer.FlowFor(0.04f, 1.2e-4f, 3e-5f);
        Assert.Greater(shallow, 0f);
        Assert.AreEqual(shallow * 2f, deeper, 1e-9f, "Flow grows with the square root of the depth.");
        Assert.AreEqual(3e-5f, LiquidPourer.FlowFor(1f, 1.2e-4f, 3e-5f));
    }
}