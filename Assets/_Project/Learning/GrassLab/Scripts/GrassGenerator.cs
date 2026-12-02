using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Study.GrassLab
{
    [DisallowMultipleComponent]
    public sealed class GrassGenerator : MonoBehaviour
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Root
        {
            public Vector4 origin; // 世界 XYZ，w 为草簇高度随机倍率。
            public Vector4 shape;  // 偏航弧度、叶宽倍率、弯曲倍率、颜色随机数。
            public Vector4 site;   // 稳定密度随机数、草种随机数、地形草种偏置、区域覆盖率。
        }

        [Header("Deterministic Placement")]
        [SerializeField] private Mesh terrain;
        [SerializeField] private MeshCollider shorelineStones;
        [SerializeField] private int columns = 225;
        [SerializeField] private int rows = 193;
        [SerializeField] private Vector2 center = new Vector2(-0.8f, -0.8f);
        [SerializeField] private Vector2 extent = new Vector2(23.8f, 19.4f);
        [SerializeField, Range(0.12f, 0.45f)] private float spacing = 0.158f;
        [SerializeField] private int seed = 74721;
        [SerializeField, Range(14, 65)] private float maximumSlope = 36f;
        [SerializeField] private float waterLevel;

        private Vector3[] vertices;
        private Vector3[] normals;
        private Bounds sampleBounds;
        public int Seed => seed;
        public Bounds FieldBounds => new Bounds(new Vector3(center.x, 1.6f, center.y),
            new Vector3(extent.x * 2 + 5, 12, extent.y * 2 + 5));

        public void Configure(Mesh ground, MeshCollider stones, int rowWidth, int rowCount)
        {
            terrain = ground;
            shorelineStones = stones;
            columns = rowWidth;
            rows = rowCount;
        }

        public static float PathX(float z) =>
            4.55f + 1.23f * Mathf.Sin((z + 11.4f) * 0.25f) + Mathf.Max(0f, -z - 13f) * 0.22f;

        public Root[] Generate()
        {
            Prepare();
            int nx = Mathf.CeilToInt(extent.x * 2 / spacing);
            int nz = Mathf.CeilToInt(extent.y * 2 / spacing);
            var found = new List<Root>(nx * nz);
            var random = new System.Random(seed);
            float cosine = Mathf.Cos(maximumSlope * Mathf.Deg2Rad);
            float startX = center.x - extent.x, startZ = center.y - extent.y;
            float stoneTop = shorelineStones ? shorelineStones.bounds.max.y + 0.5f : 0;

            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                // 分层抖动保证大区域覆盖，又打散每个格点。再用低频贴图打断等密度轮廓。
                float wx = startX + (x + Next(random)) * spacing;
                float wz = startZ + (z + Next(random)) * spacing;
                if (wx > center.x + extent.x || wz > center.y + extent.y ||
                    !TrySample(wx, wz, out float y, out Vector3 normal) ||
                    y < waterLevel + 0.047f || normal.y < cosine)
                    continue;

                float fromPath = Mathf.Abs(wx - PathX(wz));
                if (wz < -5.3f && fromPath < 0.72f) continue;
                if (Mathf.Abs(wx + 6.9f) < 1.05f && Mathf.Abs(wz + 9.2f) < 0.76f) continue;
                if (Mathf.Abs(wx + 4.6f) < 0.87f && Mathf.Abs(wz + 10.65f) < 0.65f) continue;
                if (shorelineStones && y < waterLevel + 1.35f &&
                    shorelineStones.Raycast(new Ray(new Vector3(wx, stoneTop, wz), Vector3.down),
                        out RaycastHit stone, stoneTop - y - 0.035f) && stone.point.y > y + 0.035f)
                    continue;

                float patches = Mathf.PerlinNoise(wx * 0.23f + 39.0f, wz * 0.26f + 52.2f);
                float fields = Mathf.PerlinNoise(wx * 0.086f + 17.0f, wz * 0.097f + 78f);
                float coverage = Mathf.Lerp(0.21f, 0.96f, Mathf.SmoothStep(0, 1, fields * 1.55f - 0.21f));
                coverage *= Mathf.Lerp(0.65f, 1.23f, patches);
                if (wz < -5.3f) coverage *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 1.39f, fromPath));
                coverage *= Mathf.Lerp(0.38f, 1.02f, Mathf.InverseLerp(waterLevel + 0.04f, waterLevel + 0.46f, y));
                coverage *= Mathf.Lerp(0.32f, 1f, Mathf.InverseLerp(cosine, 0.99f, normal.y));
                if (coverage <= 0.009f) continue;

                float typeBias = (Mathf.PerlinNoise(wx * 0.12f + 86.1f, wz * 0.105f + 19.3f) - 0.5f) * 0.46f;
                typeBias += 0.20f * (1f - Mathf.InverseLerp(waterLevel, waterLevel + 0.85f, y));
                found.Add(new Root
                {
                    origin = new Vector4(wx, y - 0.011f, wz, Mathf.Lerp(0.73f, 1.29f, Next(random))),
                    shape = new Vector4(Next(random) * Mathf.PI * 2f, Mathf.Lerp(0.77f, 1.27f, Next(random)),
                        Mathf.Lerp(0.67f, 1.38f, Next(random)), Next(random)),
                    site = new Vector4(Next(random), Next(random), typeBias, Mathf.Clamp01(coverage))
                });
            }
            return found.ToArray();
        }

        public bool TrySample(float x, float z, out float y, out Vector3 normal)
        {
            y = 0;
            normal = Vector3.up;
            Prepare();
            float px = (x - sampleBounds.min.x) / sampleBounds.size.x * (columns - 1);
            float pz = (z - sampleBounds.min.z) / sampleBounds.size.z * (rows - 1);
            if (px < 0 || px >= columns - 1 || pz < 0 || pz >= rows - 1) return false;
            int ix = (int)px, iz = (int)pz;
            float u = px - ix, v = pz - iz;
            int a = iz * columns + ix;
            // 与原地形两三角一致，使用实际平面片 XZ 重心插值，避免草根浮离网格。
            if (u + v <= 1f)
            {
                y = vertices[a].y * (1 - u - v) + vertices[a + 1].y * u + vertices[a + columns].y * v;
                normal = (normals[a] * (1 - u - v) + normals[a + 1] * u + normals[a + columns] * v).normalized;
            }
            else
            {
                int d = a + columns + 1;
                y = vertices[d].y * (u + v - 1) + vertices[a + columns].y * (1 - u) + vertices[a + 1].y * (1 - v);
                normal = (normals[d] * (u + v - 1) + normals[a + columns] * (1 - u) + normals[a + 1] * (1 - v)).normalized;
            }
            return true;
        }

        private void Prepare()
        {
            if (vertices != null) return;
            if (!terrain || terrain.vertexCount != columns * rows)
                throw new InvalidOperationException("GrassLab needs its baked, rectangular height grid.");
            vertices = terrain.vertices;
            normals = terrain.normals;
            sampleBounds = terrain.bounds;
        }

        private static float Next(System.Random random) => (float)random.NextDouble();
    }
}
