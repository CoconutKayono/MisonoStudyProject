using System.Collections.Generic;
using UnityEngine;

namespace Study.WaterLab.Editor
{
    internal static class WaterLabGeometry
    {
        internal const float WaterLevel = 0f;
        private const float RadiusX = 8.35f;
        private const float RadiusZ = 5.45f;

        private static float OuterShape(float angle)
        {
            // 地形、岸石和水网格依据同一条不规则岸线，仍保留自然的局部变化。
            return 1f + 0.083f * Mathf.Sin(3f * angle + 0.65f) +
                0.048f * Mathf.Cos(5f * angle - 1.4f) + 0.024f * Mathf.Sin(8f * angle);
        }

        private static float BasinRadius(float x, float z)
        {
            float u = x / RadiusX;
            float v = z / RadiusZ;
            return Mathf.Sqrt(u * u + v * v) / OuterShape(Mathf.Atan2(v, u));
        }

        private static Vector2 ShorePoint(float angle, float radius)
        {
            float r = radius * OuterShape(angle);
            return new Vector2(Mathf.Cos(angle) * RadiusX * r, Mathf.Sin(angle) * RadiusZ * r);
        }

        internal static float FloorHeight(float x, float z)
        {
            float r = BasinRadius(x, z);
            float deep = -2.45f + 2.24f * Smooth(0.16f, 0.97f, r);
            float bank = 1.00f * Smooth(0.93f, 1.16f, r);
            float hill = 1.20f * Smooth(1.23f, 2.1f, r);
            float noise = Mathf.PerlinNoise(x * 0.27f + 18f, z * 0.29f + 20f) - 0.5f;
            return deep + bank + hill + noise * Mathf.Lerp(0.17f, 0.84f, Smooth(0.88f, 1.52f, r));
        }

        internal static Mesh Basin()
        {
            Color sand = Linear(0.72f, 0.65f, 0.48f);
            Color gravel = Linear(0.49f, 0.57f, 0.49f);
            Color shallows = Linear(0.68f, 0.73f, 0.55f);
            Color field = Linear(0.44f, 0.59f, 0.33f);
            return Grid("Basin", 224, 192, 25f, 21f, false, (x, z, y) =>
            {
                float noise = Mathf.PerlinNoise(x * 0.61f + 26f, z * 0.68f + 17f);
                float bedNoise = Mathf.PerlinNoise(x * 3.3f + 71f, z * 2.9f + 51f);
                Color bed = Color.Lerp(gravel, shallows, Smooth(-2.10f, -0.32f, y));
                Color bank = Color.Lerp(sand, field, Smooth(0.08f, 0.98f, y + (noise - 0.5f) * 0.6f));
                return Color.Lerp(bed, bank, Smooth(-0.13f, 0.32f, y)) * (0.78f + 0.30f * noise + 0.11f * bedNoise);
            });
        }

        internal static Mesh WaterGrid()
        {
            return Grid("Water Grid", 144, 100, 10.1f, 7.3f, true, null);
        }

        private static Mesh Grid(string name, int nx, int nz, float extentX, float extentZ, bool water,
            System.Func<float, float, float, Color> colorAt)
        {
            var vertices = new Vector3[(nx + 1) * (nz + 1)];
            var triangles = new int[nx * nz * 6];
            var colors = water ? null : new Color[vertices.Length];
            var shore = water ? new Vector2[vertices.Length] : null;
            int stride = nx + 1;
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                int index = z * stride + x;
                float px = Mathf.Lerp(-extentX, extentX, (float)x / nx);
                float pz = Mathf.Lerp(-extentZ, extentZ, (float)z / nz);
                float bed = FloorHeight(px, pz);
                vertices[index] = new Vector3(px, water ? WaterLevel : bed, pz);
                if (water)
                    shore[index] = new Vector2(Smooth(0.035f, 0.73f, WaterLevel - bed), 0f);
                else
                    colors[index] = colorAt(px, pz, bed);

                if (x == nx || z == nz) continue;
                int face = (z * nx + x) * 6;
                triangles[face] = index;
                triangles[face + 1] = index + stride;
                triangles[face + 2] = index + 1;
                triangles[face + 3] = index + 1;
                triangles[face + 4] = index + stride;
                triangles[face + 5] = index + stride + 1;
            }
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            if (water)
            {
                mesh.uv2 = shore;
                // 若只用顶点原位计算包围盒，波顶可能在相机裁剪边界被提前剔除。
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(2 * extentX, 1.20f, 2 * extentZ));
            }
            else
            {
                mesh.colors = colors;
                mesh.RecalculateNormals();
            }
            return mesh;
        }

        internal static Mesh Stones()
        {
            var mesh = new PaintedMesh();
            var random = new System.Random(3347);
            Color cool = Linear(0.49f, 0.57f, 0.59f);
            Color warm = Linear(0.73f, 0.66f, 0.52f);
            Color pale = Linear(0.69f, 0.74f, 0.68f);

            // 不均匀岩石簇把画面分成几处岸和空隙，可看到底部向深槽过渡。
            float[] groups = { 0.20f, 0.70f, 1.18f, 1.62f, 2.43f, 3.24f, 3.83f, 4.53f, 5.47f };
            for (int group = 0; group < groups.Length; group++)
            {
                for (int i = 0; i < 19; i++)
                {
                    float angle = groups[group] + Range(random, -0.26f, 0.26f);
                    float r = Range(random, 0.89f, 1.26f);
                    Vector2 p = ShorePoint(angle, r);
                    float magnitude = i < 5 ? Range(random, 0.56f, 1.22f) : Range(random, 0.14f, 0.55f);
                    float height = magnitude * Range(random, 0.44f, 1.05f);
                    if (i < 3 && (group == 1 || group == 2 || group == 3)) height *= 1.6f;
                    Stone(mesh, random, p, magnitude, height, Color.Lerp(cool, warm, Range(random, 0f, 1f)));
                }
            }
            for (int i = 0; i < 180; i++)
            {
                Vector2 p = ShorePoint(Range(random, 0f, Mathf.PI * 2f), Range(random, 0.43f, 0.98f));
                float magnitude = i < 24 ? Range(random, 0.30f, 0.60f) : Range(random, 0.074f, 0.28f);
                Stone(mesh, random, p, magnitude, magnitude * Range(random, 0.27f, 0.58f),
                    Color.Lerp(cool, pale, Range(random, 0.20f, 1f)));
            }
            return mesh.Finish("Shore and Shallow Stones");
        }

        private static void Stone(PaintedMesh mesh, System.Random random, Vector2 p, float size, float height, Color color)
        {
            const int sides = 7;
            var rings = new Vector3[3, sides];
            float bearing = Range(random, 0f, Mathf.PI * 2f);
            float depth = Range(random, 0.63f, 1.05f);
            Vector3 position = new Vector3(p.x, FloorHeight(p.x, p.y) - 0.035f, p.y);
            float lean = Range(random, -0.24f, 0.24f);
            for (int i = 0; i < sides; i++)
            {
                float angle = bearing + Mathf.PI * 2f * i / sides;
                float radius = size * Range(random, 0.82f, 1.17f);
                Vector3 rim = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius * depth);
                rings[0, i] = position + rim * 0.74f + Vector3.down * (height * 0.43f);
                rings[1, i] = position + rim + Vector3.up * height * Range(random, 0.25f, 0.60f);
                rings[2, i] = position + rim * Range(random, 0.38f, 0.71f) +
                    new Vector3(lean * size, height * Range(random, 0.83f, 1.04f), 0f);
            }
            Vector3 top = position + new Vector3(lean * size, height * 1.03f, 0f);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                for (int ring = 0; ring < 2; ring++)
                {
                    Vector3 a = rings[ring, i], b = rings[ring + 1, i];
                    Vector3 c = rings[ring + 1, next], d = rings[ring, next];
                    Color tint = color * Range(random, 0.78f, 1.15f);
                    mesh.Face(a, b, d, tint);
                    mesh.Face(d, b, c, tint);
                }
                mesh.Face(top, rings[2, next], rings[2, i], color * Range(random, 0.92f, 1.12f));
            }
        }

        internal static Mesh Plants()
        {
            var mesh = new PaintedMesh();
            var random = new System.Random(97);
            Color forest = Linear(0.21f, 0.39f, 0.22f);
            Color green = Linear(0.45f, 0.65f, 0.27f);
            Color tip = Linear(0.71f, 0.78f, 0.39f);
            for (int clump = 0; clump < 205; clump++)
            {
                float angle = Range(random, 0f, Mathf.PI * 2f);
                float r = Range(random, 1.015f, 1.64f);
                Vector2 p = ShorePoint(angle, r);
                float baseY = FloorHeight(p.x, p.y);
                if (baseY < 0.02f) continue;
                Vector3 origin = new Vector3(p.x, baseY - 0.02f, p.y);
                bool reed = r < 1.13f && clump % 4 == 0;
                int bladeCount = reed ? 12 : 7;
                for (int i = 0; i < bladeCount; i++)
                {
                    Vector3 root = origin + new Vector3(Range(random, -0.18f, 0.18f), 0f, Range(random, -0.18f, 0.18f));
                    float bearing = Range(random, 0f, Mathf.PI * 2f);
                    Vector3 outward = new Vector3(Mathf.Cos(bearing), 0, Mathf.Sin(bearing));
                    Vector3 across = new Vector3(-outward.z, 0, outward.x);
                    float height = Range(random, 0.19f, 0.51f) * (reed ? 1.85f : 1f);
                    float width = Range(random, 0.023f, 0.064f) * (reed ? 0.76f : 1f);
                    Vector3 knee = root + Vector3.up * (0.61f * height) + outward * (0.25f * height);
                    Vector3 end = root + Vector3.up * height + outward * (0.60f * height);
                    Color mid = Color.Lerp(forest, green, Range(random, 0.12f, 1f));
                    mesh.TwoSides(root - across * width, knee - across * width * 0.73f, root + across * width, forest, mid, forest);
                    mesh.TwoSides(root + across * width, knee - across * width * 0.73f, knee + across * width * 0.73f, forest, mid, mid);
                    mesh.TwoSides(knee - across * width * 0.73f, end, knee + across * width * 0.73f, mid, tip, mid);
                }
                if (reed) AddFlowerStems(mesh, random, origin, green);
            }
            return mesh.Finish("Bank Grasses and Flowers");
        }

        private static void AddFlowerStems(PaintedMesh mesh, System.Random random, Vector3 origin, Color green)
        {
            Color lavender = Linear(0.72f, 0.62f, 0.89f);
            Color cream = Linear(0.92f, 0.78f, 0.58f);
            for (int stem = 0; stem < 4; stem++)
            {
                Vector3 end = origin + new Vector3(Range(random, -0.31f, 0.31f), Range(random, 0.48f, 0.82f), Range(random, -0.31f, 0.31f));
                Vector3 width = new Vector3(0.012f, 0f, 0.006f);
                mesh.TwoSides(origin - width, end - width, origin + width, green, green, green);
                mesh.TwoSides(origin + width, end - width, end + width, green, green, green);
                for (int petal = 0; petal < 5; petal++)
                {
                    float angle = petal * Mathf.PI * 0.4f;
                    Vector3 ray = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    Vector3 side = new Vector3(-ray.z, 0, ray.x) * 0.028f;
                    Color color = stem < 3 ? lavender : cream;
                    mesh.TwoSides(end, end + ray * 0.076f - side, end + ray * 0.076f + side, cream, color, color);
                }
            }
        }

        internal static Mesh Grove()
        {
            var mesh = new PaintedMesh();
            var random = new System.Random(1187);
            // 疏密不匀的远岸把注意力留在水面，并为烘焙反射提供有辨识度的轮廓。
            var locations = new[]
            {
                new Vector3(-14.3f, 4.9f, 2.3f), new Vector3(-11.5f, 4.1f, 4.0f),
                new Vector3(-12.4f, 5.1f, 7.8f), new Vector3(-8.7f, 4.8f, 6.4f),
                new Vector3(-8.3f, 5.6f, 11.0f), new Vector3(-4.5f, 4.2f, 8.1f),
                new Vector3(-2.4f, 5.5f, 11.4f), new Vector3(1.1f, 4.4f, 9.2f),
                new Vector3(4.8f, 4.8f, 9.4f), new Vector3(6.5f, 5.9f, 13.2f)
            };
            Color bark = Linear(0.40f, 0.31f, 0.24f);
            Color jade = Linear(0.22f, 0.43f, 0.31f);
            Color lime = Linear(0.56f, 0.71f, 0.36f);
            Color moss = Linear(0.36f, 0.55f, 0.35f);
            for (int i = 0; i < locations.Length; i++)
            {
                Vector3 p = locations[i];
                float height = p.y;
                p.y = FloorHeight(p.x, p.z) - 0.03f;
                Vector3 crown = p + new Vector3(Range(random, -0.48f, 0.48f), height, Range(random, -0.43f, 0.43f));
                Vector3 fork = Vector3.Lerp(p, crown, 0.57f);
                Pillar(mesh, p, fork, height * 0.061f, height * 0.036f, bark);
                Pillar(mesh, fork, crown, height * 0.036f, height * 0.014f, bark);
                for (int branch = 0; branch < 6; branch++)
                {
                    float angle = branch * 2.40f + i * 1.43f;
                    Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    float length = height * Range(random, 0.15f, 0.33f);
                    Vector3 tip = crown + outward * length + Vector3.down * height * (0.12f + 0.045f * branch);
                    if (branch < 4) Pillar(mesh, fork, tip, height * 0.028f, height * 0.010f, bark);
                    Color leaf = Color.Lerp(i % 3 == 0 ? jade : moss, lime, Range(random, 0.17f, 0.81f));
                    Canopy(mesh, random, tip, height * Range(random, 0.19f, 0.31f), height * Range(random, 0.14f, 0.24f), leaf);
                }
                Canopy(mesh, random, crown + Vector3.up * (height * 0.07f), height * 0.34f, height * 0.23f, Color.Lerp(moss, lime, 0.65f));
            }
            for (int i = 0; i < 52; i++)
            {
                float angle = Range(random, 0f, Mathf.PI * 2f);
                Vector2 p = ShorePoint(angle, Range(random, 1.25f, 2.04f));
                float radius = Range(random, 0.24f, 0.72f);
                Vector3 center = new Vector3(p.x, FloorHeight(p.x, p.y) + radius * 0.37f, p.y);
                if (i % 3 == 0) center.y -= 0.12f;
                Canopy(mesh, random, center, radius, radius * 0.83f, Color.Lerp(jade, lime, Range(random, 0.16f, 0.63f)));
            }
            return mesh.Finish("Spring Grove");
        }

        private static void Pillar(PaintedMesh mesh, Vector3 basePoint, Vector3 top, float baseRadius, float topRadius, Color tint)
        {
            const int sides = 7;
            Vector3 axis = (top - basePoint).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.forward).normalized;
            Vector3 across = Vector3.Cross(side, axis);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float b = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 rimA = side * Mathf.Cos(a) + across * Mathf.Sin(a);
                Vector3 rimB = side * Mathf.Cos(b) + across * Mathf.Sin(b);
                Vector3 bottomA = basePoint + rimA * baseRadius;
                Vector3 bottomB = basePoint + rimB * baseRadius;
                Vector3 topA = top + rimA * topRadius;
                Vector3 topB = top + rimB * topRadius;
                Color color = tint * Mathf.Lerp(0.79f, 1.20f, (float)i / (sides - 1));
                mesh.Face(bottomA, topA, bottomB, color);
                mesh.Face(bottomB, topA, topB, color);
            }
        }

        private static void Canopy(PaintedMesh mesh, System.Random random, Vector3 center, float radius, float height, Color tint)
        {
            const int sides = 8;
            var lower = new Vector3[sides];
            var widest = new Vector3[sides];
            var upper = new Vector3[sides];
            float turn = Range(random, 0f, Mathf.PI * 2f);
            for (int i = 0; i < sides; i++)
            {
                float a = turn + i * Mathf.PI * 2f / sides;
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * Range(random, 0.76f, 1.24f);
                lower[i] = center + radial * 0.64f - Vector3.up * height * Range(random, 0.49f, 0.66f);
                widest[i] = center + radial + Vector3.up * height * Range(random, -0.18f, 0.27f);
                upper[i] = center + radial * Range(random, 0.44f, 0.76f) + Vector3.up * height * Range(random, 0.64f, 0.98f);
            }
            Vector3 top = center + Vector3.up * height * 1.08f;
            Vector3 basePoint = center - Vector3.up * height * 0.75f;
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                float variation = Range(random, 0.84f, 1.12f);
                mesh.Face(basePoint, lower[i], lower[next], tint * (0.68f * variation));
                mesh.Face(lower[i], widest[i], lower[next], tint * (0.84f * variation));
                mesh.Face(lower[next], widest[i], widest[next], tint * (0.92f * variation));
                mesh.Face(widest[i], upper[i], widest[next], tint * variation);
                mesh.Face(widest[next], upper[i], upper[next], tint * (1.05f * variation));
                mesh.Face(top, upper[next], upper[i], tint * (1.12f * variation));
            }
        }

        private static Color Linear(float r, float g, float b) => new Color(r, g, b, 1).linear;
        private static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());
        private static float Smooth(float low, float high, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(low, high, value));

        // 烘焙为三组静态网格，避免一颗卵石或一簇草发起一次独立绘制。
        private sealed class PaintedMesh
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<int> indices = new();
            private readonly List<Color> colors = new();

            public void Face(Vector3 a, Vector3 b, Vector3 c, Color color) => Face(a, b, c, color, color, color);

            private void Face(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                indices.Add(vertices.Count); vertices.Add(a); colors.Add(ca);
                indices.Add(vertices.Count); vertices.Add(b); colors.Add(cb);
                indices.Add(vertices.Count); vertices.Add(c); colors.Add(cc);
            }

            public void TwoSides(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                Face(a, b, c, ca, cb, cc);
                Face(c, b, a, cc, cb, ca);
            }

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
