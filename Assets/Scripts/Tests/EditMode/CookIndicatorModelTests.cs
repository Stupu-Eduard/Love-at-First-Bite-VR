using NUnit.Framework;

public class CookIndicatorModelTests
{
    static CookingProfile.Entry Entry(float a = 10f, float c = 20f, float b = 40f) => new CookingProfile.Entry
    {
        kind = IngredientKind.Steak,
        almostDoneAt = a, cookedAt = c, burnedAt = b
    };

    [Test]
    public void Layout_ZonesFollowThresholds_AndLeaveRoomForBurned()
    {
        Assert.IsTrue(CookIndicatorModel.TryGetLayout(Entry(), out var layout));

        float span = 40f * (1f + CookIndicatorModel.BurnedTail);
        Assert.AreEqual(span, layout.SpanHeatSeconds, 1e-4f);
        Assert.AreEqual(10f / span, layout.AlmostDoneAt, 1e-5f);
        Assert.AreEqual(20f / span, layout.CookedAt, 1e-5f);
        Assert.AreEqual(40f / span, layout.BurnedAt, 1e-5f);
        Assert.Less(layout.BurnedAt, 1f, "the burned zone must have some width");
    }

    [Test]
    public void Layout_ZonesAreContiguous()
    {
        CookIndicatorModel.TryGetLayout(Entry(), out var layout);

        Assert.AreEqual(0f, layout.StartOf(CookState.Raw));
        Assert.AreEqual(layout.EndOf(CookState.Raw), layout.StartOf(CookState.AlmostDone));
        Assert.AreEqual(layout.EndOf(CookState.AlmostDone), layout.StartOf(CookState.Cooked));
        Assert.AreEqual(layout.EndOf(CookState.Cooked), layout.StartOf(CookState.Burned));
        Assert.AreEqual(1f, layout.EndOf(CookState.Burned));
    }

    [Test]
    public void Layout_FasterIngredient_HasSameProportionsWhenThresholdsScale()
    {
        CookIndicatorModel.TryGetLayout(Entry(10f, 20f, 40f), out var steak);
        CookIndicatorModel.TryGetLayout(Entry(6f, 12f, 24f), out var mushroom);

        Assert.AreEqual(steak.CookedAt, mushroom.CookedAt, 1e-5f);
        Assert.Less(mushroom.SpanHeatSeconds, steak.SpanHeatSeconds);
    }

    [Test]
    public void PositionOf_IsClampedBetweenZeroAndOne()
    {
        CookIndicatorModel.TryGetLayout(Entry(), out var layout);

        Assert.AreEqual(0f, layout.PositionOf(-5f));
        Assert.AreEqual(0f, layout.PositionOf(0f));
        Assert.AreEqual(layout.CookedAt, layout.PositionOf(20f), 1e-5f);
        Assert.AreEqual(1f, layout.PositionOf(1000f));
    }

    [Test]
    public void PositionOf_EmptyLayout_IsZero()
    {
        Assert.AreEqual(0f, default(CookBarLayout).PositionOf(10f));
    }

    [TestCase(0f, 20f, 40f)]
    [TestCase(10f, 10f, 40f)]
    [TestCase(10f, 20f, 20f)]
    [TestCase(10f, 20f, 15f)]
    public void Layout_RejectsBadThresholds(float a, float c, float b)
    {
        Assert.IsFalse(CookIndicatorModel.TryGetLayout(Entry(a, c, b), out _));
        Assert.AreEqual(CookCue.None, CookIndicatorModel.CueFor(Entry(a, c, b), 100f, 100f));
    }

    [Test]
    public void Layout_RejectsMissingEntry()
    {
        Assert.IsFalse(CookIndicatorModel.TryGetLayout(null, out _));
        Assert.AreEqual(CookCue.None, CookIndicatorModel.CueFor(null, 30f, 30f));
    }

    [Test]
    public void Layout_DoesNotNeedMaterials()
    {
        Assert.IsTrue(CookIndicatorModel.TryGetLayout(Entry(), out _));
    }

    [Test]
    public void Cue_RawFood_HasNoHint()
    {
        Assert.AreEqual(CookCue.None, CookIndicatorModel.CueFor(Entry(), 0f, 0f));
        Assert.AreEqual(CookCue.None, CookIndicatorModel.CueFor(Entry(), 15f, 0f));
    }

    [Test]
    public void Cue_PanSideCooked_TopRaw_AsksToFlip()
    {
        Assert.AreEqual(CookCue.Flip, CookIndicatorModel.CueFor(Entry(), 20f, 0f));
        Assert.AreEqual(CookCue.Flip, CookIndicatorModel.CueFor(Entry(), 25f, 19.9f));
    }

    [Test]
    public void Cue_TopCooked_PanSideRaw_DoesNotAskToFlip()
    {
        // Already flipped: the cooked side is on top, the raw one is cooking.
        Assert.AreEqual(CookCue.None, CookIndicatorModel.CueFor(Entry(), 0f, 25f));
    }

    [Test]
    public void Cue_BothSidesCooked_IsReady()
    {
        Assert.AreEqual(CookCue.Ready, CookIndicatorModel.CueFor(Entry(), 20f, 20f));
        Assert.AreEqual(CookCue.Ready, CookIndicatorModel.CueFor(Entry(), 22f, 35f));
    }

    [Test]
    public void Cue_PanSideCloseToBurning_IsDanger()
    {
        float danger = CookIndicatorModel.DangerAt(Entry());
        Assert.AreEqual(30f, danger, 1e-4f);

        Assert.AreEqual(CookCue.Flip, CookIndicatorModel.CueFor(Entry(), 29.9f, 0f));
        Assert.AreEqual(CookCue.Flip | CookCue.Danger, CookIndicatorModel.CueFor(Entry(), 30f, 0f));
        Assert.AreEqual(CookCue.Ready | CookCue.Danger, CookIndicatorModel.CueFor(Entry(), 35f, 20f));
    }

    [Test]
    public void Cue_TopSideCloseToBurning_IsNotDanger()
    {
        // The top side does not get heat, so it cannot burn any further.
        Assert.AreEqual(CookCue.Ready, CookIndicatorModel.CueFor(Entry(), 20f, 35f));
    }

    [Test]
    public void Cue_Burned_OnlyReportsBurned()
    {
        Assert.AreEqual(CookCue.Burned, CookIndicatorModel.CueFor(Entry(), 40f, 0f));
        Assert.AreEqual(CookCue.Burned, CookIndicatorModel.CueFor(Entry(), 0f, 40f));
        Assert.AreEqual(CookCue.Burned, CookIndicatorModel.CueFor(Entry(), 45f, 45f));
    }

    [Test]
    public void ColorOf_GivesEachStateItsOwnColor()
    {
        var raw = CookIndicatorModel.ColorOf(CookState.Raw);
        var almost = CookIndicatorModel.ColorOf(CookState.AlmostDone);
        var cooked = CookIndicatorModel.ColorOf(CookState.Cooked);
        var burned = CookIndicatorModel.ColorOf(CookState.Burned);

        Assert.AreNotEqual(raw, almost);
        Assert.AreNotEqual(almost, cooked);
        Assert.AreNotEqual(cooked, burned);
        Assert.AreNotEqual(raw, burned);
    }
}
