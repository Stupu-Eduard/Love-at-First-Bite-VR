using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A pan for PlayMode tests: kinematic, with a base, a Contents volume and a HeatSensor, built from code.
/// Items put inside stick to it after a few physics steps. Same layout as in PanTests:
/// base box y 0..0.02, Contents y 0.01..0.15, HeatSensor y -0.03..0.03.
/// </summary>
public class PanTestRig
{
    public static readonly Vector3 InsideOffset = new Vector3(0f, 0.07f, 0f);

    readonly List<Object> m_Created = new List<Object>();
    readonly CookingProfile m_Profile;

    public Pan Pan { get; }
    public Rigidbody Body { get; }

    public PanTestRig(Vector3 position)
    {
        m_Profile = ScriptableObject.CreateInstance<CookingProfile>();
        m_Profile.SetEntries(new[]
        {
            new CookingProfile.Entry
            {
                kind = IngredientKind.Steak,
                almostDoneAt = 1f, cookedAt = 2f, burnedAt = 3f
            }
        });
        m_Created.Add(m_Profile);

        var root = Track(new GameObject("TestPan"));
        root.transform.position = position;

        Body = root.AddComponent<Rigidbody>();
        Body.isKinematic = true;

        var baseCollider = root.AddComponent<BoxCollider>();
        baseCollider.size = new Vector3(0.3f, 0.02f, 0.3f);
        baseCollider.center = new Vector3(0f, 0.01f, 0f);

        var contents = MakeVolume(root.transform, "Contents", new Vector3(0f, 0.08f, 0f), new Vector3(0.26f, 0.14f, 0.26f));
        var sensor = MakeVolume(root.transform, "HeatSensor", Vector3.zero, new Vector3(0.2f, 0.06f, 0.2f));

        Pan = root.AddComponent<Pan>();
        Pan.Configure(contents, sensor);
    }

    /// <summary>A sphere standing in for a steak, inside the pan. Not burned.</summary>
    public Cookable AddSteak() => AddSteakAt(Pan.transform.position + InsideOffset);

    /// <summary>A steak that is already burned, inside the pan.</summary>
    public Cookable AddBurnedSteak()
    {
        var steak = AddSteak();
        steak.AddHeat(1f, 10f);
        return steak;
    }

    /// <summary>A burned steak far from any pan.</summary>
    public Cookable AddBurnedSteakAway(Vector3 position)
    {
        var steak = AddSteakAt(position);
        steak.AddHeat(1f, 10f);
        return steak;
    }

    public Cookable AddSteakAt(Vector3 position)
    {
        var go = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
        go.transform.localScale = Vector3.one * 0.1f;
        go.transform.position = position;

        var body = go.AddComponent<Rigidbody>();
        body.useGravity = false;

        var cookable = go.AddComponent<Cookable>();
        cookable.Configure(IngredientKind.Steak, m_Profile);
        return cookable;
    }

    /// <summary>
    /// A burner under the pan, so the pan gets heat. Change its position to turn the stove up, down or off.
    /// </summary>
    public Burner AddBurner(KnobPosition position)
    {
        var go = Track(new GameObject("TestBurner"));
        go.transform.position = Pan.transform.position;

        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(0.3f, 0.1f, 0.3f);

        var burner = go.AddComponent<Burner>();
        burner.SetPosition(position);

        var zone = go.AddComponent<BurnerZone>();
        zone.Bind(burner);
        return burner;
    }

    public T Track<T>(T obj) where T : Object
    {
        m_Created.Add(obj);
        return obj;
    }

    public void Dispose()
    {
        foreach (var obj in m_Created) if (obj != null) Object.Destroy(obj);
        m_Created.Clear();
    }

    static BoxCollider MakeVolume(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.enabled = false; // used only as a shape
        return box;
    }
}
