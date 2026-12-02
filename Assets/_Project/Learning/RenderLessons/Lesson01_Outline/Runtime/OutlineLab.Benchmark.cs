using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace RenderingLab.Outline
{
    public sealed partial class OutlineLab
    {
        const int warmupFrames = 120, sampleFrames = 180, repeats = 3;
        const int targetWidth = 1280, targetHeight = 720;
        static readonly string[] benchSpatialNames =
        {
            "3D Baseline", "3D Hull", "Depth buffer", "Normal buffer", "Both buffers",
            "Depth edges", "Normal edges", "Depth + Normal"
        };
        static readonly OutlineScreenFeature.EdgeMode[] benchSpatialModes =
        {
            OutlineScreenFeature.EdgeMode.Off, OutlineScreenFeature.EdgeMode.Off,
            OutlineScreenFeature.EdgeMode.DepthOnlyBuffer, OutlineScreenFeature.EdgeMode.NormalOnlyBuffer,
            OutlineScreenFeature.EdgeMode.BothBuffers, OutlineScreenFeature.EdgeMode.Depth,
            OutlineScreenFeature.EdgeMode.Normal, OutlineScreenFeature.EdgeMode.Combined
        };
        static readonly string[] benchKinds = { "2D", "3D" };
        readonly FrameTiming[] latestTiming = new FrameTiming[1];
        readonly List<Renderer> benchCoverage = new();
        readonly List<Material> benchMaterials = new();
        readonly List<MeshRenderer> benchQuads = new();
        GameObject benchRoot;
        RenderTexture benchImage;
        Camera benchCamera;
        Room benchRoom;
        int benchKind, benchMethod, benchCount = 64;
        string countText = "64", benchStatus = "", resultPath = "";
        bool sampling;
        int previousSync, previousLimit, lastRenderedFrame;

        void BuildBenchmark()
        {
            benchCamera = null;
            benchRoom = null;
            benchCoverage.Clear();
            benchQuads.Clear();
            foreach (Material material in benchMaterials) Destroy(material);
            benchMaterials.Clear();
            if (benchRoot != null)
            {
                // Destroy 延迟到帧末。先禁用上一组，防止同一帧出现两台相机。
                benchRoot.SetActive(false);
                Destroy(benchRoot);
            }
            if (benchImage != null)
            {
                owned.Remove(benchImage);
                Destroy(benchImage);
            }
            if (rooms.Count != 0)
            {
                Room old = rooms[0];
                foreach (Material material in new[] { old.Hull, old.OccludedHull })
                {
                    owned.Remove(material);
                    Destroy(material);
                }
                rooms.Clear();
            }

            if (benchKind == 0)
            {
                benchRoot = new GameObject("2D benchmark");
                benchRoot.transform.SetParent(transform, false);
                benchImage = MakeTarget(targetWidth, targetHeight, "2D benchmark target");
                benchCamera = MakeCamera(benchRoot.transform, "Single benchmark camera");
                benchCamera.targetTexture = benchImage;
                benchCamera.orthographic = true;
                benchCamera.transform.localPosition = new Vector3(0, 0, -10);
                int columns = Mathf.CeilToInt(Mathf.Sqrt(benchCount * 16f / 9f));
                int rows = Mathf.CeilToInt(benchCount / (float)columns);
                float gap = 1.10f;
                benchCamera.orthographicSize = Mathf.Max(rows * gap * .55f, columns * gap * .55f * 9f / 16f);
                for (int i = 0; i < benchCount; i++)
                {
                    int shape = i % ShapeNames.Length;
                    Vector3 at = new((i % columns - (columns - 1) * .5f) * gap,
                        ((rows - 1) * .5f - i / columns) * gap, 0);
                    // 使用占位材质生成 Quad，随后整组切到每种算法统一的七份材质。
                    var renderer = MakeAlphaQuad(benchRoot.transform, 0, shape, at, body);
                    benchQuads.Add(renderer);
                    benchCoverage.Add(renderer);
                }
            }
            else
            {
                benchRoom = BuildRoom(0, targetWidth, targetHeight, benchCount, false);
                benchRoot = benchRoom.Root.gameObject;
                benchImage = benchRoom.Image;
                benchCamera = benchRoom.Camera;
                benchCoverage.AddRange(benchRoom.Bodies);
                int columns = Mathf.CeilToInt(Mathf.Sqrt(benchCount * 1.7f));
                int rows = Mathf.CeilToInt(benchCount / (float)columns);
                float halfHeight = Mathf.Max(rows, columns * 9f / 16f) * .67f;
                distance = Mathf.Max(4f, halfHeight / Mathf.Tan(19 * Mathf.Deg2Rad) + 1);
                benchCamera.farClipPlane = Mathf.Max(60, distance + 10);
                UpdateRooms();
            }
            SetBenchmarkMethod(benchMethod);
        }

        void SetBenchmarkMethod(int method)
        {
            benchMethod = method;
            if (benchKind == 1)
            {
                SetRoomMode(benchRoom, method == 1, benchSpatialModes[method], false);
                return;
            }

            foreach (Material old in benchMaterials) Destroy(old);
            benchMaterials.Clear();
            for (int shape = 0; shape < ShapeNames.Length; shape++)
            {
                Material material = CreateAlphaMaterial(method, shape);
                owned.Remove(material);
                benchMaterials.Add(material);
            }
            for (int i = 0; i < benchQuads.Count; i++)
                benchQuads[i].sharedMaterial = benchMaterials[i % ShapeNames.Length];
        }

        void DrawBenchmarkControls()
        {
            if (sampling)
            {
                GUI.Label(new Rect(22, 12, 1050, 28), benchStatus);
                return;
            }
            GUILayout.BeginArea(new Rect(20, 12, 1080, 155), GUI.skin.box);
            GUILayout.Label("Outline Benchmark  |  single camera  |  1280 × 720  |  HDR RT, no post-processing or MSAA");
            GUILayout.BeginHorizontal();
            int kind = GUILayout.Toolbar(benchKind, benchKinds, GUILayout.Width(110));
            if (kind != benchKind)
            {
                benchKind = kind;
                benchMethod = 0;
                BuildBenchmark();
            }
            string[] choices = benchKind == 0 ? AlphaNames : benchSpatialNames;
            int method = GUILayout.Toolbar(benchMethod, choices);
            if (method != benchMethod) SetBenchmarkMethod(method);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Object count", GUILayout.Width(85));
            countText = GUILayout.TextField(countText, 3, GUILayout.Width(54));
            if (GUILayout.Button("Apply", GUILayout.Width(65)) && int.TryParse(countText, out int newCount))
            {
                benchCount = Mathf.Clamp(newCount, 1, 256);
                countText = benchCount.ToString();
                BuildBenchmark();
            }
            if (GUILayout.Button("Measure entire family", GUILayout.Width(175)))
                StartCoroutine(Measure(true));
            if (GUILayout.Button("Measure selected", GUILayout.Width(140)))
                StartCoroutine(Measure(false));
            GUILayout.Label("120 warmup + 180 sample frames × 3 repeats per case");
            GUILayout.EndHorizontal();
            if (resultPath.Length > 0) GUILayout.Label(resultPath);
            if (benchStatus.Length > 0) GUILayout.Label(benchStatus);
            GUILayout.EndArea();
            if (benchImage != null)
                GUI.DrawTexture(new Rect(171, 174, 778, 438), benchImage, ScaleMode.ScaleToFit, false);
        }

        // 计时覆盖整帧。独立收集同一 FrameTiming 中的 CPU 与 GPU 字段，拒绝零值及重复帧。
        IEnumerator Measure(bool suite)
        {
            sampling = true;
            previousSync = QualitySettings.vSyncCount;
            previousLimit = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            lastRenderedFrame = -1;
            RenderPipelineManager.endCameraRendering += RecordBenchmarkRender;
            var rows = new StringBuilder("family,case,repeat,render_n,cpu_n,cpu_p50_ms,cpu_p95_ms,gpu_n,gpu_p50_ms,gpu_p95_ms\n");
            int first = suite ? 0 : benchMethod;
            int last = suite ? (benchKind == 0 ? AlphaNames.Length : benchSpatialNames.Length) - 1 : benchMethod;
            string family = benchKinds[benchKind];
            float coverage = EstimateProjectedCoverage();
            try
            {
                // 每轮交替正向与反向，降低测试顺序和温度漂移对某一方案的偏差。
                for (int repeat = 0; repeat < repeats; repeat++)
                for (int i = first; i <= last; i++)
                {
                    int method = repeat % 2 == 0 ? i : last - (i - first);
                    SetBenchmarkMethod(method);
                    string label = (benchKind == 0 ? AlphaNames : benchSpatialNames)[method];
                    benchStatus = $"Measuring {label}    Repeat {repeat + 1}/{repeats}";
                    ulong lastTimestamp = 0;
                    var cpu = new List<double>(sampleFrames);
                    var gpu = new List<double>(sampleFrames);
                    int rendered = 0, consecutiveRendered = 0;
                    for (int frame = 0; frame < warmupFrames + sampleFrames; frame++)
                    {
                        // Unity 的 GPU 结果可能延迟若干帧。先预热，再按时间戳读取独立记录。
                        int captureFrame = Time.frameCount;
                        FrameTimingManager.CaptureFrameTimings();
                        yield return null;
                        // 隐藏窗口等状态下游戏循环可能继续而相机不渲染。拒绝这类计时。
                        consecutiveRendered = lastRenderedFrame >= captureFrame ? consecutiveRendered + 1 : 0;
                        if (frame < warmupFrames) continue;
                        if (consecutiveRendered != 0) rendered++;
                        if (consecutiveRendered < 5 || FrameTimingManager.GetLatestTimings(1, latestTiming) == 0)
                            continue;
                        FrameTiming timing = latestTiming[0];
                        if (timing.frameStartTimestamp <= lastTimestamp) continue;
                        lastTimestamp = timing.frameStartTimestamp;
                        if (timing.cpuFrameTime > 0 && double.IsFinite(timing.cpuFrameTime)) cpu.Add(timing.cpuFrameTime);
                        if (timing.gpuFrameTime > 0 && double.IsFinite(timing.gpuFrameTime)) gpu.Add(timing.gpuFrameTime);
                    }
                    rows.AppendLine($"{family},{label},{repeat + 1},{rendered},{Statistics(cpu)},{Statistics(gpu)}");
                }

                string folder = Path.Combine(Application.persistentDataPath, "OutlineBenchmark");
                Directory.CreateDirectory(folder);
                resultPath = Path.Combine(folder, $"{family}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.csv");
                string metadata = FormattableString.Invariant(
                    $"# Unity {Application.unityVersion} | {SystemInfo.operatingSystem} | {SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsDeviceVersion}\n") +
                    FormattableString.Invariant(
                    $"# Editor={Application.isEditor} | timingEnabled={FrameTimingManager.IsFeatureEnabled()} | {targetWidth}x{targetHeight} | count={benchCount} | projected bounds coverage={coverage:P1}\n") +
                    $"# warmup={warmupFrames} sample_window={sampleFrames} repeats={repeats} vSync=0 targetFrameRate=-1 MSAA=1 renderScale=1 HDR=on Bloom=off\n";
                File.WriteAllText(resultPath, metadata + rows, Encoding.UTF8);
                Debug.Log("Outline Benchmark saved: " + resultPath, this);
                benchStatus = "Measurement finished. Check render_n and timing sample counts for availability.";
            }
            finally
            {
                RestoreBenchmarkTiming();
            }
        }

        void RecordBenchmarkRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera == benchCamera) lastRenderedFrame = Time.frameCount;
        }

        void RestoreBenchmarkTiming()
        {
            if (!sampling) return;
            RenderPipelineManager.endCameraRendering -= RecordBenchmarkRender;
            QualitySettings.vSyncCount = previousSync;
            Application.targetFrameRate = previousLimit;
            sampling = false;
        }

        static string Statistics(List<double> values)
        {
            if (values.Count == 0) return "0,N/A,N/A";
            values.Sort();
            int middle = values.Count / 2;
            double median = values.Count % 2 == 0 ? (values[middle - 1] + values[middle]) / 2 : values[middle];
            double p95 = values[Mathf.CeilToInt(values.Count * .95f) - 1];
            return string.Format(CultureInfo.InvariantCulture, "{0},{1:F4},{2:F4}", values.Count, median, p95);
        }

        float EstimateProjectedCoverage()
        {
            // 投影包围矩形的屏内并集，用 128×72 网格估算。包含几何外的透明区域，
            // 可用于同场景可重复比较，但不是 GPU 实际着色覆盖或 overdraw。
            const int columns = 128, rows = 72;
            var occupied = new bool[columns * rows];
            foreach (Renderer bodyRenderer in benchCoverage)
            {
                Bounds bounds = bodyRenderer.bounds;
                var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (int k = 0; k < 8; k++)
                {
                    Vector3 sign = new((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1);
                    Vector3 view = benchCamera.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                    min = Vector2.Min(min, view);
                    max = Vector2.Max(max, view);
                }
                for (int y = Mathf.Max(0, Mathf.CeilToInt(min.y * rows - .5f)); y < rows && y + .5f <= max.y * rows; y++)
                for (int x = Mathf.Max(0, Mathf.CeilToInt(min.x * columns - .5f)); x < columns && x + .5f <= max.x * columns; x++)
                    occupied[y * columns + x] = true;
            }
            int covered = 0;
            foreach (bool pixel in occupied)
                if (pixel) covered++;
            return covered / (float)occupied.Length;
        }
    }
}
