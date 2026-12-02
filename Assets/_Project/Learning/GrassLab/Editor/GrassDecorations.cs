using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Study.GrassLab.Editor
{
    internal static class GrassDecorations
    {
        private static float Range(System.Random random, float a, float b) => GrassGeometry.Range(random, a, b);
        private static Color Linear(float r, float g, float b) => GrassGeometry.Linear(r, g, b);

        internal static void Configure()
        {
            if (GameObject.Find("Meadow Details")) return;
            var parent = new GameObject("Meadow Details").transform;
            var ground = UnityEngine.Object.FindAnyObjectByType<GrassGenerator>();
            var material = GrassSceneBuilder.MaterialAsset("Meadow Details", "WaterLab/Basin Surface");
            material.SetFloat("_CausticStrength", 0f);
            material.SetFloat("_Grain", 0.19f);
            EditorUtility.SetDirty(material);
            GrassSceneBuilder.AddMesh("Worn Slate Path", Path(ground), material, parent, false);
            GrassSceneBuilder.AddMesh("Meadow Boulders", Boulders(ground), material, parent, false);
            GrassSceneBuilder.AddMesh("Wildflowers and Broadleaf Clumps", Flowers(ground), material, parent, false);

            var sky = GrassSceneBuilder.MaterialAsset("Meadow Sky", "GrassLab/Meadow Sky");
            RenderSettings.skybox = sky;
            Camera.main.clearFlags = CameraClearFlags.Skybox;
            GrassSceneBuilder.NearCamera(Camera.main);
            var camera = Camera.main.GetUniversalAdditionalCameraData();
            camera.renderPostProcessing = true;
            camera.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camera.antialiasingQuality = AntialiasingQuality.High;

            string path = GrassSceneBuilder.Root + "/Lighting/Meadow Look.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var grade = profile.Add<ColorAdjustments>();
                grade.contrast.Override(6);
                grade.saturation.Override(-6);
                grade.postExposure.Override(0.07f);
                AssetDatabase.AddObjectToAsset(grade, profile);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(1.15f);
                bloom.intensity.Override(0.19f);
                bloom.scatter.Override(0.60f);
                AssetDatabase.AddObjectToAsset(bloom, profile);
                EditorUtility.SetDirty(profile);
            }
            var volume = new GameObject("Meadow Look").AddComponent<Volume>();
            volume.priority = 3;
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static Mesh Path(GrassGenerator ground)
        {
            var shape = new DesignMesh();
            var random = new System.Random(991);
            Color gray = Linear(0.61f, 0.62f, 0.55f);
            Color pale = Linear(0.72f, 0.68f, 0.55f);
            for (int i = 0; i < 17; i++)
            {
                float z = -19.1f + 0.78f * i;
                float x = GrassGenerator.PathX(z) + Range(random, -0.10f, 0.10f);
                Vector3 center = OnGround(ground, x, z, 0.085f);
                var ring = new Vector3[8];
                Color tint = Color.Lerp(gray, pale, Range(random, 0.14f, 0.75f));
                for (int j = 0; j < ring.Length; j++)
                {
                    float angle = j * Mathf.PI * 2 / ring.Length;
                    ring[j] = OnGround(ground, x + Mathf.Cos(angle) * Range(random, 0.44f, 0.58f),
                        z + Mathf.Sin(angle) * Range(random, 0.29f, 0.37f), 0.063f);
                }
                for (int j = 0; j < ring.Length; j++)
                {
                    int k = (j + 1) % ring.Length;
                    shape.Face(center, ring[k], ring[j], tint * Range(random, 0.90f, 1.08f));
                    shape.Face(ring[j] - Vector3.up * 0.13f, ring[j], ring[k], tint * 0.61f);
                    shape.Face(ring[j] - Vector3.up * 0.13f, ring[k], ring[k] - Vector3.up * 0.13f, tint * 0.61f);
                }
            }
            return shape.Create("Worn Slate Path");
        }

        private static Mesh Boulders(GrassGenerator ground)
        {
            var shape = new DesignMesh();
            var random = new System.Random(94);
            Vector2[] sites = { new(-6.9f, -9.2f), new(-4.6f, -10.65f) };
            for (int rock = 0; rock < sites.Length; rock++)
            {
                Vector2 at = sites[rock];
                Vector3 basePoint = OnGround(ground, at.x, at.y, -0.08f);
                const int n = 7;
                var lower = new Vector3[n];
                var upper = new Vector3[n];
                var lap = new Vector3[n];
                float size = rock == 0 ? 0.93f : 0.72f;
                Color granite = Linear(0.54f, 0.57f, 0.55f);
                for (int i = 0; i < n; i++)
                {
                    float angle = i * Mathf.PI * 2 / n + 0.4f;
                    Vector3 ray = new Vector3(Mathf.Cos(angle) * size, 0, Mathf.Sin(angle) * size * 0.75f);
                    lower[i] = basePoint + ray;
                    lap[i] = basePoint + ray * Range(random, 0.91f, 1.18f) + Vector3.up * Range(random, 0.23f, 0.38f);
                    upper[i] = basePoint + ray * Range(random, 0.48f, 0.66f) + new Vector3(0.13f, Range(random, 0.61f, 0.82f), 0.05f);
                }
                Vector3 crest = basePoint + new Vector3(0.13f, 0.84f, 0.05f);
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Color color = granite * Range(random, 0.79f, 1.18f);
                    shape.Face(lower[i], lap[i], lower[j], color);
                    shape.Face(lower[j], lap[i], lap[j], color);
                    shape.Face(lap[i], upper[i], lap[j], color);
                    shape.Face(lap[j], upper[i], upper[j], color);
                    shape.Face(crest, upper[j], upper[i], color * 1.05f);
                }
            }
            return shape.Create("Meadow Boulders");
        }

        private static Mesh Flowers(GrassGenerator ground)
        {
            var shape = new DesignMesh();
            var random = new System.Random(10071);
            Vector2[] patches =
            {
                new(8.1f,-14.5f), new(9.4f,-11.8f), new(4.0f,-14.2f), new(2.2f,-12.2f),
                new(-0.1f,-10.1f), new(-2.6f,-9.5f), new(5.85f,-9.2f), new(-6.7f,-7.5f),
                new(8.4f,-4.5f), new(-9.3f,-0.6f), new(2.9f,-6.7f)
            };
            Color stems = Linear(0.31f, 0.53f, 0.24f);
            Color lavender = Linear(0.74f, 0.56f, 0.84f);
            Color cream = Linear(0.97f, 0.92f, 0.70f);
            Color gold = Linear(0.98f, 0.73f, 0.24f);
            for (int group = 0; group < patches.Length; group++)
            for (int i = 0; i < 26; i++)
            {
                Vector2 p = patches[group] + new Vector2(Range(random, -1.10f, 1.10f), Range(random, -0.85f, 0.85f));
                if (p.y < -5.3f && Mathf.Abs(p.x - GrassGenerator.PathX(p.y)) < 0.92f) continue;
                Vector3 foot = OnGround(ground, p.x, p.y, 0);
                if (foot.y < 0.14f) continue;
                float height = Range(random, 0.43f, 0.98f);
                Vector3 tip = foot + new Vector3(Range(random, -0.13f, 0.13f), height, Range(random, -0.13f, 0.13f));
                Vector3 mid = Vector3.Lerp(foot, tip, 0.55f);
                Vector3 thin = new Vector3(0.018f, 0, 0.007f);
                shape.Double(foot - thin, mid, foot + thin, stems);
                shape.Double(mid - thin, tip, mid + thin, stems);
                float seed = Range(random, 0f, 6.28f);
                Color hue = group % 3 == 0 ? lavender : group % 3 == 1 ? cream : gold;
                if (i % 5 == 0) hue = Color.Lerp(hue, cream, 0.65f);
                for (int petal = 0; petal < 5; petal++)
                {
                    float angle = petal * Mathf.PI * 0.4f + seed;
                    Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    Vector3 side = new Vector3(-radial.z, 0, radial.x) * 0.035f;
                    Vector3 end = tip + radial * Range(random, 0.071f, 0.112f) + Vector3.up * 0.020f;
                    shape.Double(tip, end + side, end - side, hue * Range(random, 0.88f, 1.13f));
                    Vector3 heart = tip + Vector3.up * 0.014f;
                    shape.Double(heart, heart + radial * 0.032f + side * 0.48f, heart + radial * 0.032f - side * 0.48f, gold);
                }

                // 局部地被用更宽的三角折面，与长草的线性轮廓形成立体区别。
                if (i % 2 == 0)
                {
                    for (int leaf = 0; leaf < 3; leaf++)
                    {
                        float angle = leaf * 2.16f + seed;
                        Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                        Vector3 side = new Vector3(-radial.z, 0, radial.x);
                        Vector3 start = foot + Vector3.up * 0.04f;
                        Vector3 heart = start + radial * 0.19f + Vector3.up * 0.19f;
                        Vector3 end = start + radial * 0.36f + Vector3.up * 0.14f;
                        shape.Double(start, heart + side * 0.103f, heart, stems * 0.83f);
                        shape.Double(heart, heart + side * 0.103f, end, stems * 1.02f);
                        shape.Double(start, heart, heart - side * 0.103f, stems);
                        shape.Double(heart, end, heart - side * 0.103f, stems * 1.11f);
                    }
                }
            }
            return shape.Create("Wildflower Patches");
        }

        private static Vector3 OnGround(GrassGenerator ground, float x, float z, float offset)
        {
            ground.TrySample(x, z, out float y, out _);
            return new Vector3(x, y + offset, z);
        }

        private sealed class DesignMesh
        {
            private readonly List<Vector3> points = new();
            private readonly List<Color> colors = new();
            public void Face(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                points.Add(a); points.Add(b); points.Add(c);
                colors.Add(color); colors.Add(color); colors.Add(color);
            }
            public void Double(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                Face(a, b, c, color); Face(c, b, a, color);
            }
            public Mesh Create(string name)
            {
                string path = GrassSceneBuilder.Root + "/Meshes/" + name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing) return existing;
                var indices = new int[points.Count];
                for (int i = 0; i < indices.Length; i++) indices[i] = i;
                var mesh = new Mesh { name = name, vertices = points.ToArray(), colors = colors.ToArray(), triangles = indices };
                mesh.RecalculateNormals();
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
        }
    }
}
