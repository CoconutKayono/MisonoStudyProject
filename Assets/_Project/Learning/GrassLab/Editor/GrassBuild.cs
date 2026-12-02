using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Study.GrassLab.Editor
{
    internal static class GrassBuild
    {
        [MenuItem("Tools/Grass Lab/Build Windows Development Player")]
        private static void BuildFromMenu()
        {
            string folder = EditorUtility.SaveFolderPanel("Build Grass Lab for Windows", "", "GrassLab");
            if (!string.IsNullOrEmpty(folder)) BuildAt(Path.Combine(folder, "GrassLab.exe"));
        }

        internal static BuildReport BuildAt(string executable)
        {
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            bool profile = PlayerSettings.enableFrameTimingStats;
            bool automatic = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
            GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(target);
            string name = PlayerSettings.productName;
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            FullScreenMode screen = PlayerSettings.fullScreenMode;
            try
            {
                // 单独构建实验场景，构建后恢复工程原有默认值。
                PlayerSettings.enableFrameTimingStats = true;
                PlayerSettings.productName = "GrassLab";
                PlayerSettings.defaultScreenWidth = 1540;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D12 });
                var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { GrassSceneBuilder.ScenePath },
                    locationPathName = executable,
                    target = target,
                    options = BuildOptions.Development
                });
                Debug.Log($"[GrassLab build] {result.summary.result}, errors={result.summary.totalErrors}, " +
                    $"warnings={result.summary.totalWarnings}, bytes={result.summary.totalSize}.");
                return result;
            }
            finally
            {
                PlayerSettings.SetGraphicsAPIs(target, apis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, automatic);
                PlayerSettings.enableFrameTimingStats = profile;
                PlayerSettings.productName = name;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.fullScreenMode = screen;
            }
        }
    }
}
