using NUnit.Framework;
using UnityEngine;

/// <summary>EditMode tests for the keyboard flip pose math (KeyboardFlip.TurnAround).</summary>
public class KeyboardFlipTests
{
    [Test]
    public void HalfTurn_IsUpsideDown_AndTheGripStaysPut()
    {
        var pose = new Pose(new Vector3(1f, 2f, 3f), Quaternion.Euler(0f, 40f, 0f));
        var grip = new Vector3(0f, 0.12f, 0f); // attach point, in object space

        var turned = KeyboardFlip.TurnAround(pose, grip, 180f);

        Assert.AreEqual(-1f, Vector3.Dot(turned.rotation * Vector3.up, Vector3.up), 1e-4f, "Upside down.");
        var gripBefore = pose.position + pose.rotation * grip;
        var gripAfter = turned.position + turned.rotation * grip;
        Assert.Less(Vector3.Distance(gripBefore, gripAfter), 1e-5f, "The hand keeps holding the same spot.");
    }

    [Test]
    public void NoTurn_ChangesNothing()
    {
        var pose = new Pose(new Vector3(0.5f, 1f, -2f), Quaternion.Euler(10f, 20f, 30f));
        var turned = KeyboardFlip.TurnAround(pose, new Vector3(0f, 0.1f, 0f), 0f);

        Assert.Less(Vector3.Distance(pose.position, turned.position), 1e-6f);
        Assert.Less(Quaternion.Angle(pose.rotation, turned.rotation), 1e-3f);
    }
}
