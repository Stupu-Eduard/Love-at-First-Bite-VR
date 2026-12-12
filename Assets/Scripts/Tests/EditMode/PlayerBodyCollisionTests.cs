using NUnit.Framework;
using UnityEngine;

public class PlayerBodyCollisionTests
{
    [Test]
    public void ComputeOriginPushback_InOpenSpace_IsZero()
    {
        var requested = new Vector3(0.35f, 0f, -0.2f);
        var pushback = PlayerBodyCollision.ComputeOriginPushback(requested, requested);

        Assert.AreEqual(Vector3.zero, pushback);
    }

    [Test]
    public void ComputeOriginPushback_FullyBlockedByWall_NegatesRequestedDelta()
    {
        var requested = new Vector3(0f, 0f, 0.25f);
        var pushback = PlayerBodyCollision.ComputeOriginPushback(requested, Vector3.zero);

        Assert.AreEqual(0f, pushback.x, 1e-5f);
        Assert.AreEqual(0f, pushback.y, 1e-5f);
        Assert.AreEqual(-0.25f, pushback.z, 1e-5f);
    }

    [Test]
    public void ComputeOriginPushback_DiagonalSlideAlongWall_PushesBackOnlyBlockedAxis()
    {
        var requested = new Vector3(0.4f, 0.2f, 0.3f);
        var actual = new Vector3(0.4f, 0.05f, 0.05f);
        var pushback = PlayerBodyCollision.ComputeOriginPushback(requested, actual);

        Assert.AreEqual(0f, pushback.x, 1e-5f);
        Assert.AreEqual(0f, pushback.y, 1e-5f);
        Assert.AreEqual(-0.25f, pushback.z, 1e-5f);
    }

    [Test]
    public void ComputeCapsuleHeight_ClampsTooLowAndTooHigh()
    {
        float low = PlayerBodyCollision.ComputeCapsuleHeight(0.1f, 0.22f);
        Assert.GreaterOrEqual(low, 0.22f * 2f + 0.1f);
        Assert.AreEqual(PlayerBodyCollision.MinCapsuleHeight, low, 1e-5f);

        float normal = PlayerBodyCollision.ComputeCapsuleHeight(1.65f, 0.22f);
        Assert.AreEqual(1.65f, normal, 1e-5f);

        float high = PlayerBodyCollision.ComputeCapsuleHeight(3.5f, 0.22f);
        Assert.AreEqual(PlayerBodyCollision.MaxCapsuleHeight, high, 1e-5f);
    }
}
