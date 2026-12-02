using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Study.RainLab.Editor
{
    internal static class RainLabBuild
    {
        [MenuItem("Tools/Rain Lab/Build Windows Development Player")]
        private static void BuildFromMenu()
        {
            string folder = EditorUtility.SaveFolderPanel("Build Rain Lab for Windows", "", "RainLab");
            if (string.IsNullOrEmpty(folder)) return;
            BuildAt(Path.Combine(folder, "RainLab.exe"));
        }

        internal static BuildReport BuildAt(string executable)
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            bool frameTiming = PlayerSettings.enableFrameTimingStats;
            bool detectApis = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
            GraphicsDeviceType[] oldApis = PlayerSettings.GetGraphicsAPIs(target);
            string title = PlayerSettings.productName;
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            FullScreenMode screen = PlayerSettings.fullScreenMode;
            try
            {
                // 只在构建 RainLab 时启用帧时与 DX12，退出后按原值恢复工程设置。
                PlayerSettings.enableFrameTimingStats = true;
                PlayerSettings.productName = "RainLab";
                PlayerSettings.defaultScreenWidth = 1440;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D12 });
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { RainLabSceneBuilder.ScenePath },
                    locationPathName = executable,
                    target = target,
                    options = BuildOptions.Development
                });
                Debug.Log($"[RainLab build] {report.summary.result}, errors={report.summary.totalErrors}, " +
                    $"warnings={report.summary.totalWarnings}, bytes={report.summary.totalSize}.");
                return report;
            }
            finally
            {
                PlayerSettings.SetGraphicsAPIs(target, oldApis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, detectApis);
                PlayerSettings.enableFrameTimingStats = frameTiming;
                PlayerSettings.productName = title;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.fullScreenMode = screen;
            }
        }
    }
}
