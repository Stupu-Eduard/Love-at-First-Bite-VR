using NUnit.Framework;
using UnityEngine;

public class CookableSearTests
{
    GameObject m_Go;
    Cookable m_Cookable;
    CookingProfile m_Profile;
    Material m_Material;
    Renderer m_Renderer;

    [SetUp]
    public void SetUp()
    {
        m_Material = new Material(Shader.Find("Sprites/Default"));
        m_Profile = ScriptableObject.CreateInstance<CookingProfile>();
        m_Profile.SetEntries(new[]
        {
            new CookingProfile.Entry
            {
                kind = IngredientKind.Steak,
                almostDoneAt = 10f, cookedAt = 20f, burnedAt = 40f,
                raw = m_Material, almostDone = m_Material, cooked = m_Material, burned = m_Material
            }
        });

        m_Go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        m_Renderer = m_Go.GetComponent<Renderer>();
        m_Cookable = m_Go.AddComponent<Cookable>();
        m_Cookable.Configure(IngredientKind.Steak, m_Profile, m_Renderer);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Go);
        Object.DestroyImmediate(m_Profile);
        Object.DestroyImmediate(m_Material);
    }

    void Flip() => m_Go.transform.rotation = Quaternion.Euler(180f, 0f, 0f);

    float SentValue(string property)
    {
        var block = new MaterialPropertyBlock();
        m_Renderer.GetPropertyBlock(block);
        return block.GetFloat(property);
    }

    [Test]
    public void LyingFlat_TheHeatGoesToTheDownSide()
    {
        m_Cookable.AddHeat(1f, 8f);

        Assert.AreEqual(8f, m_Cookable.HeatDownSeconds, 0.001f);
        Assert.AreEqual(0f, m_Cookable.HeatUpSeconds);
    }

    [Test]
    public void FlippedOver_TheHeatGoesToTheUpSide()
    {
        Flip();
        m_Cookable.AddHeat(1f, 8f);

        Assert.AreEqual(0f, m_Cookable.HeatDownSeconds);
        Assert.AreEqual(8f, m_Cookable.HeatUpSeconds, 0.001f);
    }

    [Test]
    public void FlippingKeepsWhatEachSideAlreadyHas()
    {
        m_Cookable.AddHeat(1f, 10f);
        Flip();
        m_Cookable.AddHeat(1f, 5f);

        Assert.AreEqual(10f, m_Cookable.HeatDownSeconds, 0.001f);
        Assert.AreEqual(5f, m_Cookable.HeatUpSeconds, 0.001f);

        m_Go.transform.rotation = Quaternion.identity;
        m_Cookable.AddHeat(1f, 2f);

        Assert.AreEqual(12f, m_Cookable.HeatDownSeconds, 0.001f);
        Assert.AreEqual(5f, m_Cookable.HeatUpSeconds, 0.001f);
    }

    [Test]
    public void HeatSeconds_IsTheMostCookedSide()
    {
        m_Cookable.AddHeat(1f, 6f);
        Flip();
        m_Cookable.AddHeat(1f, 9f);

        Assert.AreEqual(9f, m_Cookable.HeatSeconds, 0.001f);
    }

    [Test]
    public void OneBurntSide_MakesTheWholeFoodBurned()
    {
        m_Cookable.AddHeat(1f, 41f);   // the other side is still raw

        Assert.AreEqual(CookState.Burned, m_Cookable.State);
        Assert.AreEqual(0f, m_Cookable.HeatUpSeconds);
    }

    [Test]
    public void TheStateFollowsWhicheverSideIsMoreCooked()
    {
        m_Cookable.AddHeat(1f, 15f);
        Assert.AreEqual(CookState.AlmostDone, m_Cookable.State);

        Flip();
        m_Cookable.AddHeat(1f, 25f);   // the new side reaches Cooked

        Assert.AreEqual(CookState.Cooked, m_Cookable.State);
    }

    [Test]
    public void TheState_NeverGoesBackWhenTheFoodIsFlipped()
    {
        m_Cookable.AddHeat(1f, 41f);
        Flip();
        m_Cookable.AddHeat(1f, 1f);

        Assert.AreEqual(CookState.Burned, m_Cookable.State);
    }

    [Test]
    public void Sear_IsTheSideHeatOverTheBurnThreshold()
    {
        m_Cookable.AddHeat(1f, 20f);

        Assert.AreEqual(0.5f, m_Cookable.SearDown, 0.001f);
        Assert.AreEqual(0f, m_Cookable.SearUp);
    }

    [Test]
    public void Sear_IsNeverAboveOne()
    {
        m_Cookable.AddHeat(1f, 500f);

        Assert.AreEqual(1f, m_Cookable.SearDown, 0.001f);
    }

    [Test]
    public void WithoutAProfile_ThereIsNoSear_ButTheHeatIsKept()
    {
        var go = new GameObject("NoProfile");
        try
        {
            var cookable = go.AddComponent<Cookable>();
            cookable.AddHeat(1f, 10f);

            Assert.AreEqual(0f, cookable.SearDown);
            Assert.AreEqual(10f, cookable.HeatDownSeconds, 0.001f);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void TheRenderer_GetsTheSearOfEachSide()
    {
        m_Cookable.AddHeat(1f, 20f);
        Flip();
        m_Cookable.AddHeat(1f, 10f);

        Assert.AreEqual(0.5f, SentValue("_SearDown"), 0.003f);
        Assert.AreEqual(0.25f, SentValue("_SearUp"), 0.003f);
    }

    [Test]
    public void TheSearSurvivesAChangeOfState()
    {
        m_Cookable.AddHeat(1f, 12f);   // crosses AlmostDone, so the material is swapped
        Assert.AreEqual(CookState.AlmostDone, m_Cookable.State);

        Assert.AreEqual(0.3f, SentValue("_SearDown"), 0.003f);

        m_Cookable.AddHeat(1f, 10f);   // crosses Cooked
        Assert.AreEqual(0.55f, SentValue("_SearDown"), 0.003f);
    }

    [Test]
    public void AdoptState_CopiesBothSides_AndTheSear()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            var renderer = go.GetComponent<Renderer>();
            var piece = go.AddComponent<Cookable>();
            piece.Configure(IngredientKind.Steak, m_Profile, renderer);

            piece.AdoptState(CookState.Cooked, 25f, 5f);

            Assert.AreEqual(CookState.Cooked, piece.State);
            Assert.AreEqual(25f, piece.HeatDownSeconds, 0.001f);
            Assert.AreEqual(5f, piece.HeatUpSeconds, 0.001f);

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(0.625f, block.GetFloat("_SearDown"), 0.003f);
            Assert.AreEqual(0.125f, block.GetFloat("_SearUp"), 0.003f);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void AdoptState_WithOneHeatValue_SetsBothSidesTheSame()
    {
        m_Cookable.AdoptState(CookState.AlmostDone, 12f);

        Assert.AreEqual(12f, m_Cookable.HeatDownSeconds, 0.001f);
        Assert.AreEqual(12f, m_Cookable.HeatUpSeconds, 0.001f);
    }

    [Test]
    public void CookAndBurnProgress_FollowTheMostCookedSide()
    {
        m_Cookable.AddHeat(1f, 10f);
        Assert.AreEqual(0.5f, m_Cookable.CookProgress, 0.001f);

        Flip();
        m_Cookable.AddHeat(1f, 30f);   // the up side is at 30: cooked and half way to burned
        Assert.AreEqual(1f, m_Cookable.CookProgress, 0.001f);
        Assert.AreEqual(0.5f, m_Cookable.BurnProgress, 0.001f);
    }
}
