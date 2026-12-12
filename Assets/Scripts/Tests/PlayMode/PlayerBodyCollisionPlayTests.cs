using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.TestTools;

public class PlayerBodyCollisionPlayTests
{
    readonly List<GameObject> m_Created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < m_Created.Count; i++)
            if (m_Created[i] != null) Object.Destroy(m_Created[i]);
        m_Created.Clear();
    }

    GameObject Track(GameObject go)
    {
        m_Created.Add(go);
        return go;
    }

    (Transform origin, Transform cam, PlayerBodyCollision collision) MakeRig(Vector3 startPos)
    {
        var originGo = Track(new GameObject("TestXROrigin"));
        originGo.SetActive(false);
        originGo.transform.position = startPos;

        var cc = originGo.AddComponent<CharacterController>();
        cc.radius = 0.22f;
        cc.height = 1.6f;

        var xrOrigin = originGo.AddComponent<XROrigin>();
        xrOrigin.Origin = originGo;

        var offsetGo = new GameObject("Camera Offset");
        offsetGo.transform.SetParent(originGo.transform, false);
        xrOrigin.CameraFloorOffsetObject = offsetGo;

        var camGo = new GameObject("Main Camera");
        camGo.transform.SetParent(offsetGo.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        var camera = camGo.AddComponent<Camera>();
        xrOrigin.Camera = camera;

        var bodyCollision = originGo.AddComponent<PlayerBodyCollision>();
        originGo.SetActive(true);
        return (originGo.transform, camGo.transform, bodyCollision);
    }

    void MakeWall(Vector3 center, Vector3 size)
    {
        var wall = Track(new GameObject("TestWall"));
        wall.transform.position = center;
        var box = wall.AddComponent<BoxCollider>();
        box.size = size;
        Physics.SyncTransforms();
    }

    [UnityTest]
    public IEnumerator PhysicalHeadMovement_IsBlockedByWall_AndBacksAwayCleanly()
    {
        // Solid wall at z = 1.0, thickness 0.2 -> front face at z = 0.9.
        MakeWall(new Vector3(0f, 1.25f, 1.0f), new Vector3(4f, 2.5f, 0.2f));
        var (_, cam, _) = MakeRig(new Vector3(0f, 0f, 0f));

        yield return null;

        // Simulate walking/leaning 1.5 m forward right through the wall.
        cam.localPosition = new Vector3(0f, 1.5f, 1.5f);
        yield return null;

        float expectedMaxZ = 0.9f - PlayerBodyCollision.BodyRadius + 0.05f;
        Assert.LessOrEqual(cam.position.z, expectedMaxZ, "Player head should be blocked in front of the wall.");

        float blockedWorldZ = cam.position.z;

        // Step backward 0.5 m: player should back away smoothly without sticking.
        cam.localPosition = new Vector3(0f, 1.5f, 1.0f);
        yield return null;

        Assert.AreEqual(blockedWorldZ - 0.5f, cam.position.z, 0.05f, "Backing away from the wall should move freely.");
    }

    [UnityTest]
    public IEnumerator PhysicalHeadMovement_IsBlockedByCounterHeightObstacle()
    {
        // Counter at z = 1.0, height 0.90 m (top at y = 0.90, front face at z = 0.5).
        MakeWall(new Vector3(0f, 0.45f, 1.0f), new Vector3(3f, 0.9f, 1.0f));
        var (_, cam, _) = MakeRig(new Vector3(0f, 0f, -0.5f));

        yield return null;

        // Walk forward 2 m into the counter.
        cam.localPosition = new Vector3(0f, 1.5f, 2.0f);
        yield return null;

        float expectedMaxZ = 0.5f - PlayerBodyCollision.BodyRadius + 0.05f;
        Assert.LessOrEqual(cam.position.z, expectedMaxZ, "Player body should not pass into the kitchen counter.");
    }
}
