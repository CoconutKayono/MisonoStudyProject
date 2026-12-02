
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GrassPatchGenerator : MonoBehaviour
{
    [Header("Grass Settings")]
    [Range(1, 4000)]
    public int bladeCount = 500;

    [Min(0.1f)]
    public float patchSize = 5f;

    [Min(0.05f)]
    public float bladeHeight = 0.6f;

    [Min(0.005f)]
    public float bladeWidth = 0.09f;

    public Material grassMaterial;

    private Mesh generatedMesh;

    private void Start()
    {
        if (grassMaterial == null)
        {
            Debug.LogError("Please assign Grass Material.");
            return;
        }

        var random = new System.Random(2026);

        var vertices = new List<Vector3>(bladeCount * 7);
        var uvs = new List<Vector2>(bladeCount * 7);
        var triangles = new List<int>(bladeCount * 15);

        for (int i = 0; i < bladeCount; i++)
        {
            // Random position on XZ plane
            float x = ((float)random.NextDouble() - 0.5f)
                      * patchSize;
            float z = ((float)random.NextDouble() - 0.5f)
                      * patchSize;

            Vector3 root = new Vector3(x, 0f, z);

            // Random blade height
            float height = bladeHeight * Mathf.Lerp(
                0.7f, 1.3f, (float)random.NextDouble());

            // Random horizontal orientation
            float angle = (float)random.NextDouble()
                          * Mathf.PI * 2f;

            Vector3 right = new Vector3(
                Mathf.Cos(angle), 0f, Mathf.Sin(angle));

            int start = vertices.Count;

            // Three rows, two vertices per row
            for (int row = 0; row < 3; row++)
            {
                float t = row / 3f;
                float halfWidth = bladeWidth * 0.5f * (1f - t);

                Vector3 center = root + Vector3.up * (height * t);

                vertices.Add(center - right * halfWidth);
                vertices.Add(center + right * halfWidth);

                uvs.Add(new Vector2(0f, t));
                uvs.Add(new Vector2(1f, t));
            }

            // One vertex at the tip
            vertices.Add(root + Vector3.up * height);
            uvs.Add(new Vector2(0.5f, 1f));

            // Four triangles between the three rows
            for (int row = 0; row < 2; row++)
            {
                int a = start + row * 2;

                AddTriangle(triangles, a, a + 2, a + 1);
                AddTriangle(triangles, a + 1, a + 2, a + 3);
            }

            // Final triangle at the tip
            AddTriangle(triangles,
                start + 4, start + 6, start + 5);
        }

        generatedMesh = new Mesh();
        generatedMesh.name = "Procedural Grass Patch";

        generatedMesh.SetVertices(vertices);
        generatedMesh.SetUVs(0, uvs);
        generatedMesh.SetTriangles(triangles, 0);

        generatedMesh.RecalculateBounds();

        // Leave extra bounds for vertex animation
        Bounds bounds = generatedMesh.bounds;
        bounds.Expand(Vector3.one * 1f);
        generatedMesh.bounds = bounds;

        GetComponent<MeshFilter>().sharedMesh = generatedMesh;
        GetComponent<MeshRenderer>().sharedMaterial = grassMaterial;
    }

    private static void AddTriangle(
        List<int> triangles, int a, int b, int c)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
    }

    private void OnDestroy()
    {
        if (generatedMesh != null)
            Destroy(generatedMesh);
    }
}
