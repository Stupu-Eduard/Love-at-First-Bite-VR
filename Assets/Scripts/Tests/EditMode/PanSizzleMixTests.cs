using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class PanSizzleMixTests
{
    static readonly Vector2 Raw = new Vector2(0f, 0f);
    static readonly Vector2 Cooked = new Vector2(1f, 0f);
    static readonly Vector2 Burned = new Vector2(1f, 1f);

    static PanSizzle.SizzleMix One(Vector2 item, float heat = 1f) =>
        PanSizzle.Mix(heat, new List<Vector2> { item }, 0f);

    [Test]
    public void ColdPan_IsSilent_EvenWithFoodAndButter()
    {
        var mix = PanSizzle.Mix(0f, new List<Vector2> { Raw }, 1f);
        Assert.AreEqual(0f, mix.Sizzle);
        Assert.AreEqual(0f, mix.Crackle);
        Assert.AreEqual(0f, mix.PopRate);
    }

    [Test]
    public void HotEmptyPan_IsSilent()
    {
        var mix = PanSizzle.Mix(1f, new List<Vector2>(), 0f);
        Assert.AreEqual(0f, mix.Sizzle, 1e-5f);
        Assert.AreEqual(0f, mix.Crackle, 1e-5f);
    }

    [Test]
    public void RawFood_SizzlesLouderThanCooked_AndCookedLouderThanBurned()
    {
        Assert.Greater(One(Raw).Sizzle, One(Cooked).Sizzle);
        Assert.Greater(One(Cooked).Sizzle, One(Burned).Sizzle);
    }

    [Test]
    public void BurningFood_CracklesMoreThanCooked_AndCookedMoreThanRaw()
    {
        Assert.Greater(One(Burned).Crackle, One(Cooked).Crackle);
        Assert.Greater(One(Cooked).Crackle, One(Raw).Crackle);
    }

    [Test]
    public void BurnedFood_CracklesMoreThanItSizzles_RawFoodTheOtherWayRound()
    {
        var burned = One(Burned);
        var raw = One(Raw);
        Assert.Greater(burned.Crackle, burned.Sizzle);
        Assert.Greater(raw.Sizzle, raw.Crackle);
    }

    [Test]
    public void BurnedFood_SoundsLower()
    {
        Assert.Less(One(Burned).Pitch, One(Raw).Pitch);
    }

    [Test]
    public void LowHeat_IsQuieterThanHigh()
    {
        Assert.Less(One(Raw, 0.5f).Sizzle, One(Raw, 1f).Sizzle);
        Assert.Less(One(Raw, 0.5f).Pitch, One(Raw, 1f).Pitch);
    }

    [Test]
    public void ButterAlone_SizzlesAndPops_InAHotPan()
    {
        var mix = PanSizzle.Mix(1f, new List<Vector2>(), 1f);
        Assert.Greater(mix.Sizzle, 0.3f);
        Assert.Greater(mix.PopRate, 1f);
    }

    [Test]
    public void ButterMakesFoodSizzleMore()
    {
        var items = new List<Vector2> { Cooked };
        Assert.Greater(PanSizzle.Mix(1f, items, 1f).Sizzle, PanSizzle.Mix(1f, items, 0f).Sizzle);
    }

    [Test]
    public void MoreFood_IsLouder_ButNeverAboveOne()
    {
        var one = PanSizzle.Mix(1f, new List<Vector2> { Raw }, 0f);
        var many = PanSizzle.Mix(1f, new List<Vector2> { Raw, Raw, Raw, Raw, Raw, Raw }, 1f);
        Assert.Greater(many.Sizzle, one.Sizzle);
        Assert.LessOrEqual(many.Sizzle, 1f);
        Assert.LessOrEqual(many.Crackle, 1f);
    }

    [Test]
    public void HeatGain_IsZeroWhenCold_AndOneOnHigh()
    {
        Assert.AreEqual(0f, PanSizzle.HeatGain(0f));
        Assert.AreEqual(1f, PanSizzle.HeatGain(1f), 1e-5f);
        Assert.That(PanSizzle.HeatGain(0.5f), Is.InRange(0.4f, 0.7f));
    }
}
