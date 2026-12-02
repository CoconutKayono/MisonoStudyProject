using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Study.RainLab.Editor
{
    internal static class RainLabGeometry
    {
        private static Mesh Bake(string name, List<Vector3> points)
        {
            string directory = RainLabSceneBuilder.Root + "/Meshes";
            if (!AssetDatabase.IsValidFolder(directory))
                AssetDatabase.CreateFolder(RainLabSceneBuilder.Root, "Meshes");
            string path = directory + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var indices = new int[points.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = name, vertices = points.ToArray(), triangles = indices };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void Face(List<Vector3> points, Vector3 a, Vector3 b, Vector3 c)
        {
            points.Add(a);
            points.Add(b);
            points.Add(c);
        }

        internal static Mesh Rock()
        {
            var points = new List<Vector3>();
            const int sides = 7;
            var lower = new Vector3[sides];
            var belt = new Vector3[sides];
            var top = new Vector3[sides];
            var random = new System.Random(236);
            for (int i = 0; i < sides; i++)
            {
                float a = i * (Mathf.PI * 2f / sides);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float radius = 0.43f + (float)random.NextDouble() * 0.19f;
                lower[i] = dir * radius * 0.82f;
                belt[i] = dir * radius + Vector3.up * (0.24f + (float)random.NextDouble() * 0.16f);
                top[i] = dir * radius * 0.64f + new Vector3(0.13f, 0.71f + (float)random.NextDouble() * 0.16f, 0.08f);
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Face(points, lower[i], belt[i], lower[j]);
                Face(points, lower[j], belt[i], belt[j]);
                Face(points, belt[i], top[i], belt[j]);
                Face(points, belt[j], top[i], top[j]);
                Face(points, new Vector3(0.13f, 0.85f, 0.08f), top[j], top[i]);
            }
            return Bake("FacetedBasalt", points);
        }

        internal static Texture2D PuddleMask()
        {
            string folder = RainLabSceneBuilder.Root + "/Textures";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(RainLabSceneBuilder.Root, "Textures");
            string path = folder + "/CourtyardDepressions.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 uv = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                // 主洼地由几个浅椭圆相接。边缘加稳态噪声，R 在 CPU 和 GPU 代表同一潜在水深。
                float basin = Mathf.Max(Ellipse(uv, new Vector2(0.40f, 0.56f), new Vector2(0.38f, 0.31f)),
                    0.87f * Ellipse(uv, new Vector2(0.31f, 0.34f), new Vector2(0.28f, 0.21f)));
                basin = Mathf.Max(basin, 0.65f * Ellipse(uv, new Vector2(0.66f, 0.26f), new Vector2(0.25f, 0.18f)));
                basin = Mathf.Max(basin, 0.56f * Ellipse(uv, new Vector2(0.74f, 0.70f), new Vector2(0.15f, 0.20f)));
                float noise = Mathf.PerlinNoise(uv.x * 16f + 11f, uv.y * 16f + 44f) - 0.5f;
                float depth = Mathf.Clamp01(basin + basin * noise * 0.38f);
                pixels[y * size + x] = new Color32((byte)Mathf.RoundToInt(depth * 255f), 0, 0, 255);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Courtyard Depressions",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        private static float Ellipse(Vector2 p, Vector2 center, Vector2 radii)
        {
            Vector2 d = (p - center) / radii;
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - d.magnitude) * 1.34f));
        }

        internal static Mesh Leaf()
        {
            var points = new List<Vector3>();
            var root = Vector3.zero;
            var mid = new Vector3(0, 0.61f, 0.47f);
            var left = new Vector3(-0.25f, 0.52f, 0.56f);
            var right = new Vector3(0.25f, 0.52f, 0.56f);
            var tip = new Vector3(0.08f, 0.51f, 1.19f);
            Face(points, root, left, mid);
            Face(points, root, mid, right);
            Face(points, mid, left, tip);
            Face(points, mid, tip, right);
            // 上下双面几何让从任意方位采光，并为雨滴射线保留有意义的叶片法线。
            for (int i = 0; i < 12; i += 3)
                Face(points, points[i + 2], points[i + 1], points[i]);
            return Bake("CourtyardLeaf", points);
        }
    }
}
