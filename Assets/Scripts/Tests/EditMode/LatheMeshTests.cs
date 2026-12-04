using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class LatheMeshTests
{
    static readonly Vector2[] Wall = { new Vector2(1f, 0f), new Vector2(1f, 1f) };

    static Mesh Build(IReadOnlyList<Vector2> outline, int segments)
    {
        return LatheMesh.Build(outline, segments);
    }

    [Test]
    public void VertexAndTriangleCounts_FollowTheOutlineAndSegments()
    {
        var outline = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        var mesh = Build(outline, 8);
        try
        {
            Assert.AreEqual(4 * 9, mesh.vertexCount);          // 4 rows x (8 + 1) columns
            Assert.AreEqual(3 * 8 * 2, mesh.triangles.Length / 3);
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void AllIndices_PointToRealVertices()
    {
        var mesh = Build(BeaconShape.DomeProfile(), 24);
        try
        {
            foreach (int index in mesh.triangles)
            {
                Assert.GreaterOrEqual(index, 0);
                Assert.Less(index, mesh.vertexCount);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void Normals_AreUnitLength()
    {
        var mesh = Build(BeaconShape.BaseProfile(), 16);
        try
        {
            foreach (var normal in mesh.normals)
                Assert.AreEqual(1f, normal.magnitude, 0.001f);
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void ASideWall_HasNormalsPointingOutwards()
    {
        var mesh = Build(Wall, 8);
        try
        {
            // Column 0 is at angle 0, so the vertex is at +X and its normal must be +X.
            Assert.AreEqual(1f, mesh.vertices[0].x, 0.001f);
            Assert.AreEqual(1f, mesh.normals[0].x, 0.001f);
            Assert.AreEqual(0f, mesh.normals[0].y, 0.001f);

            // A quarter turn later the vertex is at +Z and the normal too.
            Assert.AreEqual(1f, mesh.vertices[2].z, 0.001f);
            Assert.AreEqual(1f, mesh.normals[2].z, 0.001f);
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void TheFirstAndLastColumn_AreAtTheSamePlace()
    {
        var mesh = Build(Wall, 12);
        try
        {
            Assert.AreEqual(0f, Vector3.Distance(mesh.vertices[0], mesh.vertices[12]), 0.001f);
            Assert.AreEqual(0f, Vector3.Distance(mesh.normals[0], mesh.normals[12]), 0.001f);
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void FrontFaces_LookOutwards()
    {
        var mesh = Build(Wall, 8);
        try
        {
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var b = vertices[triangles[i + 1]];
                var c = vertices[triangles[i + 2]];

                // Unity front faces are clockwise; for a left-handed system the face normal is (b - a) x (c - a).
                var faceNormal = Vector3.Cross(b - a, c - a);
                var center = (a + b + c) / 3f;
                var outwards = new Vector3(center.x, 0f, center.z);

                Assert.Greater(Vector3.Dot(faceNormal, outwards), 0f, "triangle " + i / 3);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void FewerSegmentsThanThree_AreRaisedToThree()
    {
        var mesh = Build(Wall, 1);
        try
        {
            Assert.AreEqual(2 * (LatheMesh.MinSegments + 1), mesh.vertexCount);
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void AnOutlineWithoutTwoPoints_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => LatheMesh.Build(null, 8));
        Assert.Throws<ArgumentException>(() => LatheMesh.Build(new[] { Vector2.zero }, 8));
    }
}

public class BeaconShapeTests
{
    [Test]
    public void Outlines_GoUpwards_AndStayOnTheRightSideOfTheAxis()
    {
        foreach (var outline in new[] { BeaconShape.BaseProfile(), BeaconShape.DomeProfile() })
        {
            for (int i = 0; i < outline.Count; i++)
            {
                Assert.GreaterOrEqual(outline[i].x, 0f, "radius at point " + i);
                if (i > 0) Assert.GreaterOrEqual(outline[i].y, outline[i - 1].y - 1e-6f, "height at point " + i);
            }
        }
    }

    [Test]
    public void TheBase_StartsAndEndsOnTheAxis()
    {
        var profile = BeaconShape.BaseProfile();
        Assert.AreEqual(0f, profile[0].x);
        Assert.AreEqual(0f, profile[0].y);
        Assert.AreEqual(0f, profile[profile.Count - 1].x);
        Assert.AreEqual(BeaconShape.BaseTop, profile[profile.Count - 1].y, 1e-6f);
    }

    [Test]
    public void TheDome_EndsOnTheAxis_AtTheTop()
    {
        var profile = BeaconShape.DomeProfile();
        var top = profile[profile.Count - 1];

        Assert.AreEqual(0f, top.x, 0.0005f);
        Assert.AreEqual(0.086f, top.y, 0.002f);   // the whole alarm is about 9 cm tall
    }

    [Test]
    public void TheDome_FitsInsideTheLipOfTheBase()
    {
        float widest = 0f;
        foreach (var point in BeaconShape.DomeProfile()) widest = Mathf.Max(widest, point.x);

        Assert.Less(widest, 0.054f);
        Assert.Greater(widest, 0.045f, "The dome should be nearly as wide as the lip.");
    }

    [Test]
    public void TheDome_HasRibs()
    {
        // With ribs the radius goes up and down along the dome, so it is not monotonic.
        var profile = BeaconShape.DomeProfile();
        int turns = 0;
        for (int i = 2; i < profile.Count; i++)
        {
            float before = profile[i - 1].x - profile[i - 2].x;
            float after = profile[i].x - profile[i - 1].x;
            if (before * after < 0f) turns++;
        }
        Assert.GreaterOrEqual(turns, 4);
    }
}
