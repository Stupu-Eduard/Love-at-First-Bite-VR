using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds a mesh by turning a 2D outline around the vertical axis, like a lathe.
/// Each outline point is (distance from the axis, height). The outline must go from the bottom up
/// and from the axis outwards, so the outside faces the viewer and the normals point out.
/// Normals are computed from the outline, so the surface looks smooth without a visible seam.
/// To get a sharp edge, put two outline points very close to each other (a small chamfer).
/// </summary>
public static class LatheMesh
{
    public const int MinSegments = 3;

    public static Mesh Build(IReadOnlyList<Vector2> outline, int segments)
    {
        if (outline == null || outline.Count < 2)
            throw new ArgumentException("The outline needs at least 2 points.", nameof(outline));

        segments = Mathf.Max(MinSegments, segments);
        int rows = outline.Count;
        int columns = segments + 1;   // the first and last column are at the same place, so the texture can wrap

        var vertices = new Vector3[rows * columns];
        var normals = new Vector3[rows * columns];
        var uvs = new Vector2[rows * columns];

        // How far along the outline each point is, from 0 to 1, for the vertical texture coordinate.
        var along = new float[rows];
        for (int i = 1; i < rows; i++) along[i] = along[i - 1] + Vector2.Distance(outline[i - 1], outline[i]);
        float length = Mathf.Max(along[rows - 1], 1e-6f);

        for (int i = 0; i < rows; i++)
        {
            var previous = outline[Mathf.Max(i - 1, 0)];
            var next = outline[Mathf.Min(i + 1, rows - 1)];
            var tangent = next - previous;

            // Turn the tangent a quarter to the right: for an outline that goes up, that points outwards.
            var normal = new Vector2(tangent.y, -tangent.x);
            normal = normal.sqrMagnitude < 1e-10f ? Vector2.up : normal.normalized;

            for (int j = 0; j < columns; j++)
            {
                float angle = 2f * Mathf.PI * j / segments;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                int index = i * columns + j;

                vertices[index] = new Vector3(outline[i].x * cos, outline[i].y, outline[i].x * sin);
                normals[index] = new Vector3(normal.x * cos, normal.y, normal.x * sin);
                uvs[index] = new Vector2((float)j / segments, along[i] / length);
            }
        }

        var triangles = new int[(rows - 1) * segments * 6];
        int t = 0;
        for (int i = 0; i < rows - 1; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                int a = i * columns + j;
                int b = (i + 1) * columns + j;
                int c = a + 1;
                int d = b + 1;

                // Clockwise seen from outside, which is the front face in Unity.
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                triangles[t++] = c; triangles[t++] = b; triangles[t++] = d;
            }
        }

        var mesh = new Mesh { name = "Lathe" };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
