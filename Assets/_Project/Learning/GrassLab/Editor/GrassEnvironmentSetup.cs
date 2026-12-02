using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Study.GrassLab.Editor
{
    internal static class GrassEnvironmentSetup
    {
        internal static void Configure()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<GrassController>();
            if (controller.GetComponent<GrassEnvironmentAdapter>()) return;
            var wind = controller.GetComponent<GrassWindController>();
            var adapter = controller.gameObject.AddComponent<GrassEnvironmentAdapter>();
            var sources = new GameObject("Optional RainLab Weather Sources");
            Type rainType = typeof(GrassController).Assembly.GetType("Study.RainLab.RainController");
            Type wetType = typeof(GrassController).Assembly.GetType("Study.RainLab.WetSurfaceController");
            MonoBehaviour rain = null, wet = null;
            if (rainType != null && wetType != null)
            {
                rain = (MonoBehaviour)sources.AddComponent(rainType);
                wet = (MonoBehaviour)sources.AddComponent(wetType);
                // 只复用 RainLab 的输入和湿度演进组件。没有实例化降雨渲染器或运行 RainCourtyard。
                wetType.GetMethod("Configure", new[] { rainType })?.Invoke(wet, new object[] { rain });
            }
            adapter.Configure(controller, wind, rain, wet);
            Camera.main.gameObject.AddComponent<GrassCameraRig>();
            ShareWater();
            AddBackdrop(controller.GetComponent<GrassGenerator>());
        }

        private static void ShareWater()
        {
            var pond = GameObject.Find("Existing Pool Surface");
            Type type = typeof(GrassController).Assembly.GetType("Study.WaterLab.WaterLabSurface");
            if (!pond || type == null) return;
            var component = (MonoBehaviour)pond.AddComponent(type);
            var soil = GameObject.Find("Meadow Terrain").GetComponent<MeshCollider>();
            var rock = GameObject.Find("Existing Shore Stones").GetComponent<MeshCollider>();
            type.GetMethod("ConfigureScene", new[] { typeof(Camera), typeof(MeshCollider), typeof(MeshCollider) })?
                .Invoke(component, new object[] { Camera.main, soil, rock });
            // 只设本场景实例：自然岸边保留水面外观，点击留给本实验面板。
            var serialized = new SerializedObject(component);
            var click = serialized.FindProperty("clickEnabled");
            if (click != null) click.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddBackdrop(GrassGenerator generator)
        {
            string path = GrassSceneBuilder.Root + "/Meshes/Panorama Slopes.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                int span = 32;
                int perimeter = span * 4;
                float[] offsets = { 0f, 3f, 9f, 18f, 33f, 52f, 68f, 87f };
                var points = new Vector3[perimeter * offsets.Length];
                var colors = new Color[points.Length];
                var triangles = new int[(offsets.Length - 1) * perimeter * 6];
                Color green = GrassGeometry.Linear(0.48f, 0.61f, 0.33f);
                Color sage = GrassGeometry.Linear(0.47f, 0.58f, 0.42f);
                Color haze = GrassGeometry.Linear(0.57f, 0.69f, 0.65f);

                for (int i = 0; i < perimeter; i++)
                {
                    int side = i / span;
                    float t = (i % span) / (float)span;
                    Vector2 root = side switch
                    {
                        0 => new Vector2(Mathf.Lerp(-25f, 25f, t), -21f),
                        1 => new Vector2(25f, Mathf.Lerp(-21f, 21f, t)),
                        2 => new Vector2(Mathf.Lerp(25f, -25f, t), 21f),
                        _ => new Vector2(-25f, Mathf.Lerp(21f, -21f, t))
                    };
                    generator.TrySample(Mathf.Clamp(root.x, -24.999f, 24.999f),
                        Mathf.Clamp(root.y, -20.999f, 20.999f), out float border, out _);
                    Vector2 direction = root.normalized;
                    for (int layer = 0; layer < offsets.Length; layer++)
                    {
                        Vector2 at = root + direction * offsets[layer];
                        float noise = Mathf.PerlinNoise(at.x * 0.033f + 50f, at.y * 0.040f + 39.2f);
                        float slope = (noise - 0.34f) * 14f + 2.4f * Mathf.Sin(at.x * 0.090f);
                        float y = Mathf.Lerp(border - 0.017f, slope, Mathf.SmoothStep(0, 1, offsets[layer] / 39f));
                        int index = layer * perimeter + i;
                        points[index] = new Vector3(at.x, y, at.y);
                        colors[index] = Color.Lerp(Color.Lerp(green, sage, noise), haze, offsets[layer] / 87f);
                        if (layer == offsets.Length - 1) continue;
                        int next = layer * perimeter + (i + 1) % perimeter;
                        int k = index * 6;
                        triangles[k] = index;
                        triangles[k + 1] = next;
                        triangles[k + 2] = index + perimeter;
                        triangles[k + 3] = next;
                        triangles[k + 4] = next + perimeter;
                        triangles[k + 5] = index + perimeter;
                    }
                }
                mesh = new Mesh { name = "Panorama Slopes", vertices = points, colors = colors, triangles = triangles };
                mesh.RecalculateNormals();
                AssetDatabase.CreateAsset(mesh, path);
            }
            var material = GrassSceneBuilder.MaterialAsset("Haze Ground", "GrassLab/Haze Ground");
            var backdrop = GrassSceneBuilder.AddMesh("Landscape Beyond the Meadow", mesh, material, null, false);
            backdrop.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
