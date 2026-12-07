using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AirportSecurity.EditorTools
{
    /// <summary>Mac 用のアプリを作る（メニュー「Airport Security > Build Mac App」）。デスクトップに保存し、ダブルクリックで遊べる。</summary>
    public static class BuildTools
    {
        public const string AppName = "AIRPORT SECURITY";

        [MenuItem("Airport Security/Build Mac App")]
        public static void BuildMac()
        {
            if (!System.IO.File.Exists(CheckpointBuilder.ScenePath)) CheckpointBuilder.BuildFromCommandLine();
            string path = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), AppName + ".app");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { CheckpointBuilder.ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            };
            PlayerSettings.productName = AppName;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true; // 自己診断を裏で動かせるように（遊ぶときにも支障はない）
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[AirportSecurity] Mac build: {report.summary.result} → {path}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Windows 版（64bit・Mono）。デスクトップの「AIRPORT SECURITY Windows」フォルダに作る（フォルダごと zip にして配る）</summary>
        public static void BuildWindows()
        {
            if (!System.IO.File.Exists(CheckpointBuilder.ScenePath)) CheckpointBuilder.BuildFromCommandLine();
            string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), AppName + " Windows");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { CheckpointBuilder.ScenePath },
                locationPathName = System.IO.Path.Combine(dir, AppName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            PlayerSettings.productName = AppName;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x); // Mac では Windows 用の IL2CPP は作れない
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[AirportSecurity] Windows build: {report.summary.result} → {dir}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
