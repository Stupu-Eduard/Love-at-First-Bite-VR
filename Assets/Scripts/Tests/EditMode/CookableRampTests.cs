using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Cookable with materials that use the per-side shader: one material for every state, each side shows its own state,
/// and the thin axis of the mesh decides which side is which.
/// </summary>
public class CookableRampTests
{
    static readonly Color RawColor = new Color(0.7f, 0.1f, 0.1f);
    static readonly Color AlmostDoneColor = new Color(0.5f, 0.2f, 0.1f);
    static readonly Color CookedColor = new Color(0.3f, 0.15f, 0.05f);
    static readonly Color BurnedColor = new Color(0.01f, 0.01f, 0.01f);

    GameObject m_Go;
    Cookable m_Cookable;
    CookingProfile m_Profile;
    Material[] m_Mats;
    Mesh m_FlatMesh;
    Renderer m_Renderer;

    [SetUp]
    public void SetUp()
    {
        var shader = Shader.Find("LoveAtFirstBite/CookableSear");
        Assert.IsNotNull(shader, "The CookableSear shader is missing or does not compile.");

        m_Mats = new[]
        {
            Make(shader, RawColor), Make(shader, AlmostDoneColor), Make(shader, CookedColor), Make(shader, BurnedColor)
        };

        m_Profile = ScriptableObject.CreateInstance<CookingProfile>();
        m_Profile.SetEntries(new[]
        {
            new CookingProfile.Entry
            {
                kind = IngredientKind.Steak,
                almostDoneAt = 10f, cookedAt = 20f, burnedAt = 40f,
                raw = m_Mats[0], almostDone = m_Mats[1], cooked = m_Mats[2], burned = m_Mats[3]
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
        foreach (var m in m_Mats) Object.DestroyImmediate(m);
        if (m_FlatMesh != null) Object.DestroyImmediate(m_FlatMesh);
    }

    static Material Make(Shader shader, Color color)
    {
        var material = new Material(shader);
        material.SetColor("_BaseColor", color);
        return material;
    }

    MaterialPropertyBlock Block()
    {
        var block = new MaterialPropertyBlock();
        m_Renderer.GetPropertyBlock(block);
        return block;
    }

    // A mesh with no triangles but the given bounds is enough: Cookable only reads the size.
    void UseMeshWithSize(Vector3 size)
    {
        m_FlatMesh = new Mesh { name = "FlatTest" };
        m_FlatMesh.bounds = new Bounds(Vector3.zero, size);
        m_Go.GetComponent<MeshFilter>().sharedMesh = m_FlatMesh;
    }

    [Test]
    public void OneMaterial_IsUsedForEveryState()
    {
        Assert.AreSame(m_Mats[0], m_Renderer.sharedMaterial);

        m_Cookable.AddHeat(1f, 12f);
        Assert.AreEqual(CookState.AlmostDone, m_Cookable.State);
        Assert.AreSame(m_Mats[0], m_Renderer.sharedMaterial, "The material must not change with the state.");

        m_Cookable.AddHeat(1f, 40f);
        Assert.AreEqual(CookState.Burned, m_Cookable.State);
        Assert.AreSame(m_Mats[0], m_Renderer.sharedMaterial);
    }

    [Test]
    public void TheRenderer_GetsTheFourStateColors()
    {
        m_Cookable.AddHeat(1f, 1f);
        var block = Block();

        Assert.AreEqual(1f, block.GetFloat("_CookRamp"));
        AssertColor(RawColor, block.GetColor("_RawColor"));
        AssertColor(AlmostDoneColor, block.GetColor("_AlmostDoneColor"));
        AssertColor(CookedColor, block.GetColor("_CookedColor"));
        AssertColor(BurnedColor, block.GetColor("_BurnedColor"));
    }

    [Test]
    public void TheStatesStartAtTheirFractionOfTheBurnHeat()
    {
        m_Cookable.AddHeat(1f, 1f);
        var block = Block();

        Assert.AreEqual(0.25f, block.GetFloat("_AlmostDoneAt"), 0.001f);   // 10 of 40
        Assert.AreEqual(0.5f, block.GetFloat("_CookedAt"), 0.001f);        // 20 of 40
    }

    [Test]
    public void EachSideShowsItsOwnCooking()
    {
        m_Cookable.AddHeat(1f, 30f);                                  // the down side
        m_Go.transform.rotation = Quaternion.Euler(180f, 0f, 0f);
        m_Cookable.AddHeat(1f, 4f);                                   // the other side, a little

        var block = Block();
        Assert.AreEqual(0.75f, block.GetFloat("_SearDown"), 0.003f);
        Assert.AreEqual(0.1f, block.GetFloat("_SearUp"), 0.003f);
    }

    [Test]
    public void TheRenderer_GetsTheFlatAxis()
    {
        m_Cookable.AddHeat(1f, 1f);

        var axis = Block().GetVector("_SearAxis");
        Assert.AreEqual(0f, axis.x, 0.001f);
        Assert.AreEqual(1f, axis.y, 0.001f);
        Assert.AreEqual(0f, axis.z, 0.001f);
    }

    [Test]
    public void ThinAlongZ_TheAxisIsZ_AndTheSideIsDecidedByIt()
    {
        UseMeshWithSize(new Vector3(1f, 1f, 0.1f));

        // The +Z side points up: the -Z side is down, so it gets the heat.
        m_Go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        m_Cookable.AddHeat(1f, 5f);
        Assert.AreEqual(Vector3.forward, m_Cookable.FlatAxis);
        Assert.AreEqual(5f, m_Cookable.HeatDownSeconds, 0.001f);
        Assert.AreEqual(0f, m_Cookable.HeatUpSeconds);

        // Turned over: the +Z side points down, so the other side gets the heat.
        m_Go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        m_Cookable.AddHeat(1f, 3f);
        Assert.AreEqual(5f, m_Cookable.HeatDownSeconds, 0.001f);
        Assert.AreEqual(3f, m_Cookable.HeatUpSeconds, 0.001f);

        Assert.AreEqual(1f, Block().GetVector("_SearAxis").z, 0.001f);
    }

    [Test]
    public void ANewMesh_GivesANewFlatAxis()
    {
        m_Cookable.AddHeat(1f, 1f);
        Assert.AreEqual(Vector3.up, m_Cookable.FlatAxis);

        UseMeshWithSize(new Vector3(0.1f, 1f, 1f));   // thin along X
        m_Cookable.AddHeat(1f, 1f);

        Assert.AreEqual(Vector3.right, m_Cookable.FlatAxis);
        Assert.AreEqual(1f, Block().GetVector("_SearAxis").x, 0.001f);
    }

    [Test]
    public void TheOverrideAxis_WinsOverTheShapeOfTheMesh()
    {
        UseMeshWithSize(new Vector3(0.358f, 0.410f, 0.413f));   // a whole mushroom: the thin axis would be X
        m_Cookable.SetFlatAxisOverride(Vector3.up);

        m_Cookable.AddHeat(1f, 5f);

        Assert.AreEqual(Vector3.up, m_Cookable.FlatAxis);
        Assert.AreEqual(5f, m_Cookable.HeatDownSeconds, 0.001f);
        Assert.AreEqual(0f, Block().GetVector("_SearAxis").x, 0.001f);
        Assert.AreEqual(1f, Block().GetVector("_SearAxis").y, 0.001f);
    }

    [Test]
    public void WithoutAnOverride_AWholeMushroomUsesItsThinAxis()
    {
        UseMeshWithSize(new Vector3(0.358f, 0.410f, 0.413f));

        m_Cookable.AddHeat(1f, 1f);

        Assert.AreEqual(Vector3.right, m_Cookable.FlatAxis);
    }

    [Test]
    public void TheOverrideAxis_IsNormalized_AndFlipsWithTheObject()
    {
        m_Cookable.SetFlatAxisOverride(new Vector3(0f, 3f, 0f));
        m_Go.transform.rotation = Quaternion.Euler(180f, 0f, 0f);

        m_Cookable.AddHeat(1f, 4f);

        Assert.AreEqual(Vector3.up, m_Cookable.FlatAxis);
        Assert.AreEqual(4f, m_Cookable.HeatUpSeconds, 0.001f);
        Assert.AreEqual(0f, m_Cookable.HeatDownSeconds);
    }

    [Test]
    public void ClearingTheOverride_GoesBackToTheThinAxis()
    {
        UseMeshWithSize(new Vector3(0.358f, 0.410f, 0.413f));
        m_Cookable.SetFlatAxisOverride(Vector3.up);
        m_Cookable.AddHeat(1f, 1f);
        Assert.AreEqual(Vector3.up, m_Cookable.FlatAxis);

        m_Cookable.SetFlatAxisOverride(Vector3.zero);
        m_Cookable.AddHeat(1f, 1f);

        Assert.AreEqual(Vector3.right, m_Cookable.FlatAxis);
    }

    [TestCase(1f, 0.2f, 1f, 0f, 1f, 0f)]
    [TestCase(1f, 1f, 0.2f, 0f, 0f, 1f)]
    [TestCase(0.2f, 1f, 1f, 1f, 0f, 0f)]
    [TestCase(1f, 1f, 1f, 0f, 1f, 0f)]      // a tie goes to Y
    [TestCase(0.5f, 1f, 0.5f, 0f, 0f, 1f)]  // X and Z tie: Z
    [TestCase(-1f, -0.2f, -1f, 0f, 1f, 0f)]
    public void FlatAxisOf_IsTheSmallestDimension(float sx, float sy, float sz, float ex, float ey, float ez)
    {
        Assert.AreEqual(new Vector3(ex, ey, ez), Cookable.FlatAxisOf(new Vector3(sx, sy, sz)));
    }

    static void AssertColor(Color expected, Color actual)
    {
        Assert.AreEqual(expected.r, actual.r, 0.002f);
        Assert.AreEqual(expected.g, actual.g, 0.002f);
        Assert.AreEqual(expected.b, actual.b, 0.002f);
    }
}
