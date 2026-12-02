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

namespace Study.RainLab
{
    // 只在独立 Player 收到命令行选项或 F9 时运行。常规游玩不采样。
    public sealed class RainLabBenchmark : MonoBehaviour
    {
        [SerializeField] private RainController weather;
        [SerializeField] private RainLabPanel panel;
        [SerializeField, Min(60)] private int sampleFrames = 240;
        [SerializeField, Min(1f)] private float warmupSeconds = 3.5f;
        private bool running;
        private string DefaultFolder => Path.Combine(Application.persistentDataPath, "RainLabBenchmark");

        public void Configure(RainController controller, RainLabPanel controls)
        {
            weather = controller;
            panel = controls;
        }

        private void Start()
        {
            if (!weather || Application.isEditor) return;
            string[] arguments = Environment.GetCommandLineArgs();
            if (Array.IndexOf(arguments, "-rainlab-benchmark") < 0) return;
            int output = Array.IndexOf(arguments, "-rainlab-results");
            if (Application.isBatchMode)
            {
                Debug.LogError("RainLab performance sampling requires a rendered Player window. Remove -batchmode.");
                Application.Quit(2);
                return;
            }
            string folder = output >= 0 && output < arguments.Length - 1 ? arguments[output + 1] : DefaultFolder;
            StartCoroutine(Run(folder, true));
        }

        private void Update()
        {
            if (Application.isEditor || Application.isBatchMode || running || !weather || Keyboard.current == null ||
                !Keyboard.current.f9Key.wasPressedThisFrame) return;
            StartCoroutine(Run(DefaultFolder, false));
        }

        private IEnumerator Run(string folder, bool quitWhenDone)
        {
            running = true;
            Directory.CreateDirectory(folder);
            Debug.Log("[RainLab benchmark] Results: " + Path.GetFullPath(folder));
            bool background = Application.runInBackground;
            int vSync = QualitySettings.vSyncCount;
            int cap = Application.targetFrameRate;
            bool controls = panel && panel.ControlsVisible;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var emitter = weather.GetComponent<RainEmitter>();
            var collision = weather.GetComponent<RainCollisionManager>();
            var splash = weather.GetComponentInChildren<RainSplashEmitter>();
            var puddle = weather.GetComponent<PuddleController>();
            var samples = new FrameTiming[8];
            var cpu = new List<double>(sampleFrames);
            var gpu = new List<double>(sampleFrames);
            var end = new WaitForEndOfFrame();
            using var draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            using var gfx = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory", 1);
            using var physics = ProfilerRecorder.StartNew(RainCollisionManager.CollisionMarker, 1);
            var table = new StringBuilder();
            table.AppendLine("preset,width,height,quality,pipeline,api,gpu,frames,observed_fps,cpu_samples,cpu_p50_ms,cpu_p95_ms,gpu_samples,gpu_p50_ms,gpu_p95_ms,draw_calls_mean,unity_gfx_mib_mean,bulk_drops,tracked_drops_mean,splash_particles_mean,raycasts_mean,collision_cpu_ms_mean,rainlab_gpu_buffer_bytes,render_scale,msaa,vsync,timing_feature");

            // 先保留一张面板图。截图发生在任何采样窗口之外。
            yield return end;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "RainLab-Controls.png"));
            yield return end;
            if (panel) panel.SetVisible(false);

            foreach (RainPreset preset in new[] { RainPreset.Light, RainPreset.Moderate, RainPreset.Heavy, RainPreset.Storm })
            {
                weather.ApplyPreset(preset);
                double deadline = Time.realtimeSinceStartupAsDouble + warmupSeconds;
                do
                {
                    yield return end;
                    FrameTimingManager.CaptureFrameTimings();
                } while (Time.realtimeSinceStartupAsDouble < deadline);

                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "RainLab-" + preset + ".png"));
                double screenshotSettle = Time.realtimeSinceStartupAsDouble + 0.65;
                do
                {
                    yield return end;
                    FrameTimingManager.CaptureFrameTimings();
                } while (Time.realtimeSinceStartupAsDouble < screenshotSettle);

                cpu.Clear();
                gpu.Clear();
                ulong last = 0;
                uint available = FrameTimingManager.GetLatestTimings((uint)samples.Length, samples);
                for (int i = 0; i < available; i++) last = Math.Max(last, samples[i].frameStartTimestamp);
                var drawCount = new Mean();
                var gfxMemory = new Mean();
                var physicsTime = new Mean();
                var tracked = new Mean();
                var splashCount = new Mean();
                var rays = new Mean();
                double start = Time.realtimeSinceStartupAsDouble;
                for (int frame = 0; frame < sampleFrames; frame++)
                {
                    yield return end;
                    FrameTimingManager.CaptureFrameTimings();
                    available = FrameTimingManager.GetLatestTimings((uint)samples.Length, samples);
                    // Unity 返回最新数据。时间戳用于去重，GPU 的零时长视为不可用。
                    ulong highest = last;
                    for (int i = 0; i < available; i++)
                    {
                        FrameTiming timing = samples[i];
                        if (timing.frameStartTimestamp <= last) continue;
                        highest = Math.Max(highest, timing.frameStartTimestamp);
                        if (timing.cpuFrameTime > 0) cpu.Add(timing.cpuFrameTime);
                        if (timing.gpuFrameTime > 0) gpu.Add(timing.gpuFrameTime);
                    }
                    last = highest;
                    if (draw.Valid && draw.Count > 0 && draw.LastValue > 0) drawCount.Add(draw.LastValue);
                    if (gfx.Valid && gfx.Count > 0 && gfx.LastValue > 0) gfxMemory.Add(gfx.LastValue / 1048576.0);
                    if (physics.Valid && physics.Count > 0 && physics.LastValue > 0)
                        physicsTime.Add(physics.LastValue / 1000000.0);
                    tracked.Add(emitter.VisibleTrackedCount);
                    rays.Add(collision.RaycastsLastFrame);
                    splashCount.Add(splash.ParticleCount);
                }

                double fps = sampleFrames / (Time.realtimeSinceStartupAsDouble - start);
                cpu.Sort();
                gpu.Sort();
                string quality = QualitySettings.names[QualitySettings.GetQualityLevel()];
                string pipeline = GraphicsSettings.currentRenderPipeline.name;
                var urp = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                string row = FormattableString.Invariant($"{preset},{Screen.width},{Screen.height},{quality},{pipeline},{SystemInfo.graphicsDeviceType},{SystemInfo.graphicsDeviceName},{sampleFrames},{fps:F2},{cpu.Count},{Quantile(cpu, 0.5)},{Quantile(cpu, 0.95)},{gpu.Count},{Quantile(gpu, 0.5)},{Quantile(gpu, 0.95)},{drawCount},{gfxMemory},{emitter.BulkDropCount},{tracked},{splashCount},{rays},{physicsTime},{emitter.BufferBytes + puddle.StateBytes},{urp.renderScale:F2},{urp.msaaSampleCount},{QualitySettings.vSyncCount},{FrameTimingManager.IsFeatureEnabled()}");
                table.AppendLine(row);
                File.WriteAllText(Path.Combine(folder, "rainlab-performance.csv"), table.ToString());
                Debug.Log("[RainLab benchmark] " + row);
            }
            Application.runInBackground = background;
            QualitySettings.vSyncCount = vSync;
            Application.targetFrameRate = cap;
            if (panel)
            {
                panel.ApplyPreset(RainPreset.Storm);
                panel.SetVisible(controls);
            }
            running = false;
            if (quitWhenDone) Application.Quit(0);
        }

        private static string Quantile(List<double> values, double percentile)
        {
            if (values.Count == 0) return "N/A";
            int at = Math.Clamp((int)Math.Ceiling(values.Count * percentile) - 1, 0, values.Count - 1);
            return values[at].ToString("F3", CultureInfo.InvariantCulture);
        }

        private struct Mean
        {
            private double sum;
            private int count;
            public void Add(double value) { sum += value; count++; }
            public override string ToString() => count > 0
                ? (sum / count).ToString("F3", CultureInfo.InvariantCulture) : "N/A";
        }
    }
}
