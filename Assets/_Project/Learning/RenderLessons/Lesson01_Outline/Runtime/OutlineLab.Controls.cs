using UnityEngine;

namespace RenderingLab.Outline
{
    public sealed partial class OutlineLab
    {
        void OnGUI()
        {
            if (!pipelineApplied || Screen.width < 4 || Screen.height < 4)
                return;
            // 统一用 1120×630 的参考坐标。Game 窗口等比缩放，RT 本身仍保留固定分辨率。
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 630f);
            var previous = GUI.matrix;
            var offset = new Vector3((Screen.width - 1120 * scale) / 2, (Screen.height - 630 * scale) / 2);
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one * scale);
            if (stage == Stage.Comparison2D) DrawAlphaControls(scale, offset);
            if (stage == Stage.Comparison3D) DrawSpatialControls();
            if (stage == Stage.Benchmark) DrawBenchmarkControls();
            GUI.matrix = previous;
        }

        void DrawAlphaControls(float scale, Vector3 offset)
        {
            ResizeAlphaView();
            GUILayout.BeginArea(new Rect(20, 10, 1080, 102), GUI.skin.box);
            GUILayout.Label("2D Outline  |  same source textures  |  width in source texels");
            GUI.changed = false;
            GUILayout.BeginHorizontal();
            Slider(ref alphaWidth, "Width", 0, 24, "0.0", 190);
            colorIndex = GUILayout.Toolbar(colorIndex, colorNames, GUILayout.Width(170));
            placement = GUILayout.Toolbar(placement, placementNames, GUILayout.Width(175));
            pulse = Toggle(pulse, "Breathe");
            gradient = Toggle(gradient, "Gradient");
            trim = Toggle(trim, "Trim mesh");
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            hdrAccent = Toggle(hdrAccent, "HDR ×4");
            bloom = Toggle(bloom, "Bloom");
            if (colorIndex == 2) ColorControls();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            if (GUI.changed) UpdateAlpha();

            var center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            for (int col = 0; col < ShapeNames.Length; col++)
            {
                Vector2 at = AlphaLabelPosition(AlphaPosition(0, col) + Vector3.up * .62f, scale, offset);
                GUI.Label(new Rect(at.x - 53, at.y - 12, 106, 20), ShapeNames[col], center);
            }
            for (int row = 0; row < AlphaNames.Length; row++)
            {
                Vector2 at = AlphaLabelPosition(AlphaPosition(row, 0) - Vector3.right * .62f, scale, offset);
                GUI.Label(new Rect(at.x - 115, at.y - 10, 115, 20), AlphaNames[row]);
            }
        }

        Vector2 AlphaLabelPosition(Vector3 local, float scale, Vector3 offset)
        {
            Vector3 pixel = alphaCamera.WorldToScreenPoint(transform.TransformPoint(local));
            return new Vector2((pixel.x - offset.x) / scale, (Screen.height - pixel.y - offset.y) / scale);
        }

        void DrawSpatialControls()
        {
            GUILayout.BeginArea(new Rect(20, 10, 1080, 137), GUI.skin.box);
            GUILayout.Label("3D Outline  |  same meshes and viewpoint  |  each panel rendered at 480 × 270");
            GUI.changed = false;
            GUILayout.BeginHorizontal();
            Slider(ref hullWidth, "Hull (world)", 0, .3f, "0.000", 195);
            Slider(ref screenWidth, "Edge (px)", 0, 8, "0.0", 195);
            Slider(ref distance, "Distance", 4, 14, "0.0", 195);
            Slider(ref yaw, "Rotation", 0, 360, "0", 195);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            Slider(ref depthThreshold, "Depth threshold", .005f, .2f, "0.000", 248);
            Slider(ref normalThreshold, "Normal threshold", .01f, .8f, "0.00", 248);
            colorIndex = GUILayout.Toolbar(colorIndex, colorNames, GUILayout.Width(190));
            showWall = Toggle(showWall, "Wall");
            occlusion = Toggle(occlusion, "Hidden outline");
            GUILayout.EndHorizontal();
            if (colorIndex == 2)
            {
                GUILayout.BeginHorizontal();
                ColorControls();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
            if (GUI.changed) UpdateRooms();

            for (int i = 0; i < rooms.Count; i++)
            {
                var rect = new Rect(20 + (i % 3) * 365, 173 + (i / 3) * 207, 345, 194);
                GUI.Label(new Rect(rect.x, rect.y - 24, rect.width, 21), spatialNames[i]);
                GUI.DrawTexture(rect, rooms[i].Image, ScaleMode.ScaleToFit, false);
            }
            GUI.Label(new Rect(756, 427, 340, 120),
                "Top: sphere and hard-normal cube\nBottom: cylinder and smooth-normal cube\nOrange: occluded hull outside original projection");
        }

        static void Slider(ref float value, string caption, float min, float max, string format, float width)
        {
            GUILayout.Label(caption + "  " + value.ToString(format), GUILayout.Width(width * .56f));
            value = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(width * .4f));
        }

        static bool Toggle(bool value, string caption) => GUILayout.Toggle(value, caption, GUILayout.ExpandWidth(false));

        void ColorControls()
        {
            Slider(ref customColor.r, "Red", 0, 1, "0.00", 120);
            Slider(ref customColor.g, "Green", 0, 1, "0.00", 120);
            Slider(ref customColor.b, "Blue", 0, 1, "0.00", 120);
        }
    }
}
