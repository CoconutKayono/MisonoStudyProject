using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Study.GrassLab.Editor
{
    internal static class GrassGeometry
    {
        internal static Mesh Cluster(string name, int bladeCount, int rows)
        {
            string path = GrassSceneBuilder.Root + "/Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var points = new List<Vector3>();
            var profile = new List<Vector4>();
            var anchors = new List<Vector4>();
            var indices = new List<int>();
            var random = new System.Random(2549);
            for (int blade = 0; blade < bladeCount; blade++)
            {
                float angle = blade * 2.39996f + Range(random, -0.32f, 0.32f);
                Vector2 forward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 origin = forward * Range(random, 0.025f, 0.144f);
                Vector4 anchor = new Vector4(origin.x, origin.y, forward.x, forward.y);
                float height = Range(random, 0.49f, 0.84f);
                float width = Range(random, 0.020f, 0.049f);
                float bend = Range(random, 0.145f, 0.46f);
                int first = points.Count;
                for (int row = 0; row < rows; row++)
                {
                    // 中上段加密，尖端单独收束。中间一列顶点沿法向抬起，形成折脊。
                    float t = Mathf.Pow((float)row / rows, 0.86f);
                    float h = height * (t - 0.074f * t * t * t * t);
                    float taper = Mathf.Sin((0.14f + 0.77f * t) * Mathf.PI) * (1f - 0.48f * t);
                    for (int column = -1; column <= 1; column++)
                    {
                        points.Add(new Vector3(column * width * taper, h, column == 0 ? width * taper * 0.31f : 0));
                        profile.Add(new Vector4(t, column, height, bend));
                        anchors.Add(anchor);
                    }
                    if (row == 0) continue;
                    int a = first + (row - 1) * 3;
                    for (int column = 0; column < 2; column++)
                    {
                        int q = a + column;
                        Tri(indices, q, q + 1, q + 3);
                        Tri(indices, q + 1, q + 4, q + 3);
                    }
                }
                int tip = points.Count;
                points.Add(new Vector3(0, height * 0.926f, 0));
                profile.Add(new Vector4(1, 0, height, bend));
                anchors.Add(anchor);
                Tri(indices, tip - 3, tip - 2, tip);
                Tri(indices, tip - 2, tip - 1, tip);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetUVs(0, profile);
            mesh.SetUVs(1, anchors);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = new Bounds(Vector3.up * 0.5f, new Vector3(3.4f, 2.6f, 3.4f));
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        internal static Mesh Ground(Mesh baseline)
        {
            string path = GrassSceneBuilder.Root + "/Meshes/Meadow Terrain.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            Vector3[] points = baseline.vertices;
            var colors = new Color[points.Length];
            Color meadow = Linear(0.49f, 0.62f, 0.31f);
            Color moss = Linear(0.35f, 0.48f, 0.25f);
            Color earth = Linear(0.67f, 0.57f, 0.41f);
            Color shallows = Linear(0.68f, 0.72f, 0.54f);
            Color deep = Linear(0.43f, 0.53f, 0.42f);
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float outside = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.72f, 1.48f, p.y));
                float twoSlopes = Bell(p.x + 13.1f, p.z - 0.4f, 8.5f, 9f) * 1.7f +
                    Bell(p.x - 15.8f, p.z - 7.5f, 7.5f, 9f) * 2.5f;
                float flat = Bell(p.x + 2.3f, p.z + 13.2f, 6.3f, 6.1f) * outside * 0.67f;
                p.y += twoSlopes * outside;
                p.y = Mathf.Lerp(p.y, 1.08f, flat);
                points[i] = p;
                float variation = Mathf.PerlinNoise(p.x * 0.38f + 24.8f, p.z * 0.43f + 18.7f);
                Color grass = Color.Lerp(moss, meadow, variation);
                Color bed = Color.Lerp(deep, shallows, Mathf.InverseLerp(-2.4f, -0.13f, p.y));
                Color soil = Color.Lerp(earth, grass, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.02f, 0.57f, p.y)));
                if (p.z < -5.3f)
                {
                    float distance = Mathf.Abs(p.x - GrassGenerator.PathX(p.z)) + (variation - 0.5f) * 0.33f;
                    soil = Color.Lerp(earth, soil, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.61f, 1.16f, distance)));
                }
                colors[i] = Color.Lerp(bed, soil, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.06f, 0.26f, p.y)));
            }
            // 保留水线周围原高度。只重做本实验的坡地与颜色，源 Mesh 只读。
            var mesh = new Mesh { name = "Meadow Terrain", vertices = points, triangles = baseline.triangles, colors = colors };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static float Bell(float x, float z, float ax, float az) =>
            Mathf.Exp(-(x * x / (ax * ax) + z * z / (az * az)) * 2.6f);
        internal static Color Linear(float r, float g, float b) => new Color(r, g, b, 1).linear;
        internal static float Range(System.Random random, float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
        internal static void Tri(List<int> triangles, int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }
    }
}
