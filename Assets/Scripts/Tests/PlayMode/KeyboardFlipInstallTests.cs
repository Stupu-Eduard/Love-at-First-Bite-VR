using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>PlayMode tests: the keyboard flip goes on the shakers and the oil bottle, and on nothing else.</summary>
public class KeyboardFlipInstallTests
{
    readonly List<Object> m_Created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (var obj in m_Created) if (obj != null) Object.Destroy(obj);
        m_Created.Clear();
    }

    GameObject MakeGrabbable(string name)
    {
        var go = new GameObject(name);
        m_Created.Add(go);
        go.AddComponent<Rigidbody>().isKinematic = true;
        go.AddComponent<BoxCollider>();
        go.AddComponent<XRGrabInteractable>();
        return go;
    }

    static GameObject AddSpout(GameObject root)
    {
        var spout = new GameObject("Spout");
        spout.transform.SetParent(root.transform, false);
        spout.AddComponent<ParticleSystem>();
        return spout;
    }

    [UnityTest]
    public IEnumerator Install_OnlyShakersAndOilBottles()
    {
        var shaker = MakeGrabbable("TestShaker");
        AddSpout(shaker).AddComponent<SeasoningShaker>();

        var bottle = MakeGrabbable("TestBottle");
        AddSpout(bottle).AddComponent<LiquidPourer>();

        var steak = MakeGrabbable("TestSteak");

        KeyboardFlip.InstallAll();
        yield return null;

        Assert.IsNotNull(shaker.GetComponent<KeyboardFlip>(), "Salt and pepper can be flipped.");
        Assert.IsNotNull(bottle.GetComponent<KeyboardFlip>(), "The oil bottle can be flipped.");
        Assert.IsNull(steak.GetComponent<KeyboardFlip>(), "Other grabbables are left alone.");

        Assert.AreEqual(0, KeyboardFlip.InstallAll(), "Installing again adds nothing.");

        var manager = Object.FindFirstObjectByType<XRInteractionManager>();
        if (manager != null) m_Created.Add(manager.gameObject);
    }

    [UnityTest]
    public IEnumerator Toggle_TurnsOverAndBack_OnlyWhileHeld()
    {
        var shaker = MakeGrabbable("TestShaker");
        AddSpout(shaker).AddComponent<SeasoningShaker>();
        KeyboardFlip.InstallAll();
        var flip = shaker.GetComponent<KeyboardFlip>();

        flip.Toggle();
        Assert.IsTrue(flip.IsFlipped);
        yield return new WaitForSeconds(0.2f);
        Assert.AreEqual(0f, flip.Angle, "Not held: nothing turns.");

        flip.Toggle();
        Assert.IsFalse(flip.IsFlipped, "Pressing again turns it back.");

        var manager = Object.FindFirstObjectByType<XRInteractionManager>();
        if (manager != null) m_Created.Add(manager.gameObject);
    }
}
