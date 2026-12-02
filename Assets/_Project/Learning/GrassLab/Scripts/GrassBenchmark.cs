using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Study.GrassLab
{
    public sealed class GrassBenchmark : MonoBehaviour
    {
        private enum Trial { Low, Medium, High, Wide, ShadowHQ, Wind, Interaction, ShadowsOff, FrozenSelection }
        [SerializeField, Range(60, 480)] private int samples = 240;
        [SerializeField, Range(1, 6)] private float warmSeconds = 3f;

        private bool running;
        private string DefaultOutput => Path.Combine(Application.persistentDataPath, "GrassLabBenchmark");

        private void Start()
        {
            if (Application.isEditor) return;
            string[] arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "-grasslab-benchmark");
            if (at < 0) return;
            if (Application.isBatchMode)
            {
                Debug.LogError("GrassLab needs a rendered window for GPU benchmarking.");
                Application.Quit(2);
                return;
            }
            int output = Array.IndexOf(arguments, "-grasslab-results");
            string path = output >= 0 && output + 1 < arguments.Length ? arguments[output + 1] : DefaultOutput;
            StartCoroutine(Sample(path, true));
        }

        private void Update()
        {
            if (Application.isEditor || Application.isBatchMode || running || Keyboard.current == null ||
                !Keyboard.current.f9Key.wasPressedThisFrame) return;
            StartCoroutine(Sample(DefaultOutput, false));
        }

        private IEnumerator Sample(string folder, bool quit)
        {
            running = true;
            Directory.CreateDirectory(folder);
            Debug.Log("[GrassLab benchmark] Results: " + Path.GetFullPath(folder));
            var skip = new WaitForEndOfFrame();
            var grass = GetComponent<GrassController>();
            var lod = GetComponent<GrassLODController>();
            var wind = GetComponent<GrassWindController>();
            var contact = GetComponent<GrassInteraction>();
            var renderer = GetComponent<GrassIndirectRenderer>();
            var actors = GetComponent<GrassTestActors>();
            var rig = Camera.main.GetComponent<GrassCameraRig>();
            var panel = GetComponent<GrassLabPanel>();
            var weather = GetComponent<GrassEnvironmentAdapter>();
            bool savedLink = weather.Linked, savedWide = rig.IsWide, savedPanel = panel.Visible;
            bool savedHigh = lod.highQualityShadows, savedInteraction = contact.enabled;
            bool savedWalk = actors.AutoWalk, savedBackground = Application.runInBackground;
            float savedDensity = grass.density, savedLOD = lod.lodDistance, savedShadow = lod.shadowDistance;
            Vector3 savedFlow = new Vector3(wind.windStrength, wind.gustStrength, wind.localTurbulence);
            int sync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            weather.SetLinked(false);
            Application.runInBackground = true;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            using var drawCount = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            using var graphics = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory", 1);
            using var selection = ProfilerRecorder.StartNew(GrassIndirectRenderer.CullMarker, 1);
            using var field = ProfilerRecorder.StartNew(GrassInteraction.UpdateMarker, 1);
            var cpu = new List<double>(samples + 8);
            var gpu = new List<double>(samples + 8);
            var timings = new FrameTiming[8];
            var result = new StringBuilder();
            result.AppendLine("case,width,height,quality,pipeline,api,gpu,frames,observed_fps,cpu_samples,cpu_p50_ms,cpu_p95_ms,gpu_samples,gpu_p50_ms,gpu_p95_ms,draw_calls_mean,unity_gfx_mib_mean,candidates,near,mid,far,shadow,visible_triangles,grass_buffers_bytes,selection_submit_cpu_mean_ms,field_submit_cpu_mean_ms,render_scale,msaa,vsync");

            yield return skip;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "GrassLab-Controls.png"));
            yield return skip;
            panel.SetVisible(false);
            actors.AutoWalk = false;
            actors.ResetDemonstration();

            foreach (Trial trial in (Trial[])Enum.GetValues(typeof(Trial)))
            {
                // 中密度是共同对照。其余场景逐项启用范围、阴影、风或交互。
                renderer.ReuseSelectionForBenchmark = false;
                actors.ResetDemonstration();
                grass.density = trial == Trial.Low ? 0.29f : trial == Trial.High ? 1f : trial == Trial.Wide ? 0.91f : 0.65f;
                rig.UseWide(trial == Trial.Wide);
                lod.lodDistance = trial == Trial.Wide ? 1.52f : 1f;
                lod.shadowDistance = trial == Trial.ShadowHQ ? 32f : trial == Trial.ShadowsOff ? 0f : 16f;
                lod.highQualityShadows = trial == Trial.ShadowHQ;
                bool animateWind = trial == Trial.Wind || trial == Trial.Interaction;
                wind.windStrength = animateWind ? 0.77f : 0f;
                wind.gustStrength = animateWind ? 0.63f : 0f;
                wind.localTurbulence = animateWind ? 0.52f : 0f;
                contact.enabled = trial == Trial.Interaction;
                actors.AutoWalk = contact.enabled;
                if (actors.AutoWalk) actors.RollSphere();

                // 等待一帧后可冻结当前的可见列表。用同一摄像机和实例数估计选择/计数复制的完整整帧影响。
                yield return skip;
                if (trial == Trial.FrozenSelection) renderer.ReuseSelectionForBenchmark = true;
                double warm = Time.realtimeSinceStartupAsDouble + warmSeconds;
                do
                {
                    yield return skip;
                    FrameTimingManager.CaptureFrameTimings();
                } while (Time.realtimeSinceStartupAsDouble < warm);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "GrassLab-" + trial + ".png"));
                double settle = Time.realtimeSinceStartupAsDouble + 0.60;
                do
                {
                    yield return skip;
                    FrameTimingManager.CaptureFrameTimings();
                } while (Time.realtimeSinceStartupAsDouble < settle);

                cpu.Clear();
                gpu.Clear();
                ulong last = FrameTimestamp(timings);
                var calls = new Mean();
                var memory = new Mean();
                var cull = new Mean();
                var step = new Mean();
                double start = Time.realtimeSinceStartupAsDouble;
                for (int frame = 0; frame < samples; frame++)
                {
                    yield return skip;
                    FrameTimingManager.CaptureFrameTimings();
                    uint count = FrameTimingManager.GetLatestTimings((uint)timings.Length, timings);
                    ulong high = last;
                    for (int i = 0; i < count; i++)
                    {
                        FrameTiming t = timings[i];
                        if (t.frameStartTimestamp <= last) continue;
                        high = Math.Max(high, t.frameStartTimestamp);
                        if (t.cpuFrameTime > 0) cpu.Add(t.cpuFrameTime);
                        if (t.gpuFrameTime > 0) gpu.Add(t.gpuFrameTime);
                    }
                    last = high;
                    Add(ref calls, drawCount, 1);
                    Add(ref memory, graphics, 1048576);
                    if (!renderer.ReuseSelectionForBenchmark) Add(ref cull, selection, 1000000);
                    if (contact.enabled) Add(ref step, field, 1000000);
                }
                double fps = samples / (Time.realtimeSinceStartupAsDouble - start);
                int near = Instances(renderer.NearArguments), mid = Instances(renderer.MiddleArguments);
                int far = Instances(renderer.FarArguments), shadow = Instances(renderer.ShadowArguments);
                if (near + mid + far <= 0 || (calls.Count == 0 && gpu.Count == 0))
                {
                    Debug.LogError("[GrassLab benchmark] No rendered grass found in the benchmark frame.");
                    break;
                }

                long tri = (long)near * renderer.NearTrianglesPerCluster + (long)mid * renderer.MiddleTrianglesPerCluster +
                    (long)far * renderer.FarTrianglesPerCluster;
                cpu.Sort();
                gpu.Sort();
                var pipeline = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                string quality = QualitySettings.names[QualitySettings.GetQualityLevel()];
                string row = FormattableString.Invariant($"{trial},{Screen.width},{Screen.height},{quality},{pipeline.name},{SystemInfo.graphicsDeviceType},{SystemInfo.graphicsDeviceName},{samples},{fps:F2},{cpu.Count},{Percentile(cpu,0.5)},{Percentile(cpu,0.95)},{gpu.Count},{Percentile(gpu,0.5)},{Percentile(gpu,0.95)},{calls},{memory},{renderer.CandidateCount},{near},{mid},{far},{shadow},{tri},{renderer.BufferBytes+contact.Bytes},{cull},{step},{pipeline.renderScale:F2},{pipeline.msaaSampleCount},{QualitySettings.vSyncCount}");
                result.AppendLine(row);
                File.WriteAllText(Path.Combine(folder, "grasslab-performance.csv"), result.ToString());
                Debug.Log("[GrassLab benchmark] " + row);
            }

            renderer.ReuseSelectionForBenchmark = false;
            grass.density = savedDensity;
            lod.lodDistance = savedLOD;
            lod.shadowDistance = savedShadow;
            lod.highQualityShadows = savedHigh;
            wind.windStrength = savedFlow.x;
            wind.gustStrength = savedFlow.y;
            wind.localTurbulence = savedFlow.z;
            contact.enabled = savedInteraction;
            actors.AutoWalk = savedWalk;
            rig.UseWide(savedWide);
            weather.SetLinked(savedLink);
            panel.SetVisible(savedPanel);
            Application.runInBackground = savedBackground;
            Application.targetFrameRate = cap;
            QualitySettings.vSyncCount = sync;
            running = false;
            if (quit) Application.Quit(0);
        }

        private static ulong FrameTimestamp(FrameTiming[] timings)
        {
            uint count = FrameTimingManager.GetLatestTimings((uint)timings.Length, timings);
            ulong time = 0;
            for (int i = 0; i < count; i++) time = Math.Max(time, timings[i].frameStartTimestamp);
            return time;
        }

        private static int Instances(GraphicsBuffer buffer)
        {
            if (buffer == null) return 0;
            var request = AsyncGPUReadback.Request(buffer);
            request.WaitForCompletion(); // 仅在采样窗口结束后读计数。
            return request.hasError ? -1 : (int)request.GetData<GraphicsBuffer.IndirectDrawIndexedArgs>()[0].instanceCount;
        }

        private static void Add(ref Mean average, ProfilerRecorder recorder, double scale)
        {
            if (recorder.Valid && recorder.Count > 0 && recorder.LastValue > 0)
                average.Add(recorder.LastValue / scale);
        }

        private static string Percentile(List<double> values, double percentile)
        {
            if (values.Count == 0) return "N/A";
            int index = Mathf.Clamp((int)Math.Ceiling(values.Count * percentile) - 1, 0, values.Count - 1);
            return values[index].ToString("F3", CultureInfo.InvariantCulture);
        }

        private struct Mean
        {
            private double sum;
            public int Count { get; private set; }
            public void Add(double number) { sum += number; Count++; }
            public override string ToString() => Count == 0 ? "N/A" :
                (sum / Count).ToString("F3", CultureInfo.InvariantCulture);
        }
    }
}
