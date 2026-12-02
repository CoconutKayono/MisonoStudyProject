using UnityEditor;
using UnityEngine;

namespace RenderingLab.Outline
{
    // 输入和结果都用原始 128² 纹素对齐。PSD、Sprite Atlas 或第三方工具不参与。
    internal static class OutlineTextureBaker
    {
        const int Size = 128;
        const float DistanceRange = 24;
        const float BakedWidth = 5;
        internal static readonly string[] Shapes =
            { "Circle", "Rectangle", "Point", "Diagonal", "Hole", "Translucent", "Transparent" };

        internal static Texture2D Bake(string path, int shape, int output)
        {
            var alpha = new float[Size * Size];
            var inside = new bool[alpha.Length];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // 用 4×4 子样本生成 Alpha 抗锯齿。半透明圆的内部覆盖率固定为 0.55。
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                    if (Contains(shape, new Vector2(x + (sx + .5f) / 4, y + (sy + .5f) / 4) - Vector2.one * 64))
                        hits++;
                int index = y * Size + x;
                alpha[index] = (shape == 5 ? .55f : 1f) * hits / 16f;
                inside[index] = alpha[index] >= .5f;
            }

            bool linear = output == 1;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create = texture == null;
            if (create)
                texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, linear);
            texture.name = Shapes[shape] + (output == 1 ? "_SDF" : output == 2 ? "_Baked" : "");
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            float[] toInside = output != 0 ? SquaredDistance(inside, true) : null;
            float[] toOutside = output != 0 ? SquaredDistance(inside, false) : null;
            var pixels = new Color[alpha.Length];
            Color fill = shape == 5 ? new Color(.98f, .53f, .31f) : new Color(.35f, .72f, .92f);
            for (int i = 0; i < pixels.Length; i++)
            {
                // 距离从像素中心到最近异类中心。减半纹素使两侧在边界附近连续过零。
                float distance = output == 0 ? 0 : inside[i]
                    ? .5f - Mathf.Sqrt(toOutside[i]) : Mathf.Sqrt(toInside[i]) - .5f;
                if (output == 1)
                {
                    float encoded = .5f + Mathf.Clamp(distance, -DistanceRange, DistanceRange) / (2 * DistanceRange);
                    pixels[i] = new Color(encoded, encoded, encoded, 1);
                }
                else
                {
                    // 烘焙为黑色外线。按覆盖率混合后转回直通 RGB，用 AlphaBaked.shader 读取。
                    float a = alpha[i];
                    float outer = output == 2 && distance <= BakedWidth && distance >= 0 ? 1 - a : 0;
                    float fraction = a + outer > 0 ? a / (a + outer) : 1;
                    Color color = QualitySettings.activeColorSpace == ColorSpace.Linear
                        ? (fill.linear * fraction).gamma : fill * fraction;
                    pixels[i] = new Color(color.r, color.g, color.b, a + outer);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            if (create) AssetDatabase.CreateAsset(texture, path);
            else
            {
                EditorUtility.SetDirty(texture);
                AssetDatabase.SaveAssetIfDirty(texture);
            }
            return texture;
        }

        static bool Contains(int shape, Vector2 p)
        {
            float r = p.magnitude;
            switch (shape)
            {
                case 0: return r < 38;
                case 1: return Mathf.Abs(p.x) < 41 && Mathf.Abs(p.y) < 29;
                case 2: return p.y > -33 && p.y < 41 && Mathf.Abs(p.x) < (41 - p.y) * .55f;
                case 3: return Mathf.Abs(p.y - .77f * p.x) < 2.5f && Mathf.Abs(p.x) < 40;
                case 4: return r < 39 && (p - new Vector2(8, 2)).magnitude > 22;
                case 5: return r < 37;
                default: return false;
            }
        }

        static float[] SquaredDistance(bool[] mask, bool seed)
        {
            // 欧氏距离的平方是 dx²+dy²，可先逐行取最小，再逐列取最小。
            // 每轴枚举所有候选，规模小、可重现，也不会把斜线距离当成曼哈顿距离。
            const float unreachable = 1e6f;
            var horizontal = new float[mask.Length];
            var result = new float[mask.Length];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float best = unreachable;
                for (int otherX = 0; otherX < Size; otherX++)
                    if (mask[y * Size + otherX] == seed)
                        best = Mathf.Min(best, (x - otherX) * (x - otherX));
                horizontal[y * Size + x] = best;
            }
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float best = unreachable;
                for (int otherY = 0; otherY < Size; otherY++)
                    best = Mathf.Min(best, horizontal[otherY * Size + x] + (y - otherY) * (y - otherY));
                result[y * Size + x] = best;
            }
            return result;
        }
    }
}
