using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// PlayMode tests for the salt and pepper shakers: when grains fall, and the specks they leave on food.
/// The shaker is built from code like Salt.prefab: a root with a "Spout" child whose +Z points out of the cap.
/// Holding is not required here (no XR rig), so the tests only turn the root.
/// </summary>
public class SeasoningTests
{
    readonly List<Object> m_Created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in m_Created) if (obj != null) Object.Destroy(obj);
        m_Created.Clear();
    }

    T Track<T>(T obj) where T : Object
    {
        m_Created.Add(obj);
        return obj;
    }

    SeasoningShaker MakeShaker(Vector3 position, bool upsideDown, float speckChance = 1f)
    {
        var root = Track(new GameObject("TestShaker"));
        root.transform.SetPositionAndRotation(position, upsideDown ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity);

        var spout = new GameObject("Spout");
        spout.transform.SetParent(root.transform, false);
        spout.transform.localPosition = new Vector3(0f, 0.094f, 0f);
        spout.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var particles = spout.AddComponent<ParticleSystem>();
        SeasoningShaker.SetUpParticles(particles, Color.white, null);
        var shaker = spout.AddComponent<SeasoningShaker>();
        shaker.Configure(null, onlyWhenHeld: false, speckChance);
        return shaker;
    }

    Cookable MakeFood(Vector3 position, Vector3 size)
    {
        var go = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        go.transform.position = position;
        go.transform.localScale = size;
        var body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        return go.AddComponent<Cookable>();
    }

    [Test]
    public void Rate_IsZeroBelowThePourAngle()
    {
        Assert.AreEqual(0f, SeasoningShaker.RateFor(0f, 100f, 110f, 25f, 120f, 25f));
        Assert.AreEqual(0f, SeasoningShaker.RateFor(100f, 100f, 110f, 25f, 120f, 25f), "Shaking a shaker that is not turned over pours nothing.");
    }

    [Test]
    public void Rate_UpsideDown_PoursAndShakingPoursMore()
    {
        float still = SeasoningShaker.RateFor(180f, 0f, 110f, 25f, 120f, 25f);
        float shaken = SeasoningShaker.RateFor(180f, 25f, 110f, 25f, 120f, 25f);

        Assert.AreEqual(25f, still, 0.001f);
        Assert.AreEqual(145f, shaken, 0.001f);
    }

    [UnityTest]
    public IEnumerator Shaker_Upright_EmitsNothing()
    {
        var shaker = MakeShaker(new Vector3(0f, 5f, 0f), upsideDown: false);

        yield return new WaitForSeconds(0.3f);

        Assert.AreEqual(0f, shaker.CurrentRate);
        Assert.AreEqual(0, shaker.GetComponent<ParticleSystem>().particleCount);
    }

    [UnityTest]
    public IEnumerator Shaker_UpsideDown_EmitsGrains()
    {
        var shaker = MakeShaker(new Vector3(0f, 5f, 0f), upsideDown: true);

        yield return new WaitForSeconds(0.3f);

        Assert.Greater(shaker.CurrentRate, 0f);
        Assert.Greater(shaker.GetComponent<ParticleSystem>().particleCount, 0);
    }

    [UnityTest]
    public IEnumerator Grains_LandingOnFood_LeaveSpecks_WithoutCooking()
    {
        var food = MakeFood(new Vector3(0f, 0f, 0f), new Vector3(0.3f, 0.02f, 0.3f));
        MakeShaker(new Vector3(0f, 0.3f, 0f), upsideDown: true);

        yield return new WaitForSeconds(1.5f);

        var specks = food.GetComponent<SeasoningSpecks>();
        Assert.IsNotNull(specks, "Grains hitting food must add specks to it.");
        Assert.Greater(specks.Count, 0);
        Assert.AreEqual(CookState.Raw, food.State, "Seasoning must not change the cook state.");
        Assert.AreEqual(0f, food.HeatSeconds);
        foreach (var collider in food.transform.Find(SeasoningSpecks.ContainerName).GetComponentsInChildren<Collider>())
            Assert.Fail($"Speck '{collider.name}' must not have a collider.");
    }

    [UnityTest]
    public IEnumerator Specks_StopAtTheLimit()
    {
        var food = MakeFood(new Vector3(10f, 0f, 0f), Vector3.one * 0.1f);
        var specks = SeasoningSpecks.For(food);
        specks.MaxSpecks = 3;

        int added = 0;
        for (int i = 0; i < 5; i++)
            if (specks.Add(null, 0.003f, food.transform.position + Vector3.up * 0.05f, Vector3.up)) added++;

        yield return null;

        Assert.AreEqual(3, added);
        Assert.AreEqual(3, specks.Count);
    }

    [UnityTest]
    public IEnumerator Clone_KeepsOnlySpecksOnItsOwnMesh()
    {
        // A knife half is a clone of the whole piece whose mesh is swapped for the half mesh right after
        // Instantiate. Here the clone gets the left half of the cube: the speck on the right must go.
        var food = MakeFood(new Vector3(20f, 0f, 0f), Vector3.one * 0.1f);
        var specks = SeasoningSpecks.For(food);
        var top = food.transform.position + Vector3.up * 0.05f;
        specks.Add(null, 0.003f, top + Vector3.left * 0.025f, Vector3.up);
        specks.Add(null, 0.003f, top + Vector3.right * 0.025f, Vector3.up);
        yield return null;
        Assert.AreEqual(2, specks.Count, "Specks on the whole piece stay.");

        var clone = Track(Object.Instantiate(food.gameObject));
        clone.GetComponent<MeshFilter>().sharedMesh = Track(LeftHalfOfCube());
        yield return null; // Start of the clone prunes
        yield return null; // Destroy happens at the end of the frame

        Assert.AreEqual(1, clone.GetComponent<SeasoningSpecks>().Count);
        Assert.AreEqual(2, specks.Count, "The original is not touched.");
    }

    // The unit cube squeezed to x -0.5..0.
    static Mesh LeftHalfOfCube()
    {
        var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mesh = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
        Object.Destroy(temp);

        var vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++) vertices[i].x = (vertices[i].x - 0.5f) * 0.5f;
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        return mesh;
    }
}
