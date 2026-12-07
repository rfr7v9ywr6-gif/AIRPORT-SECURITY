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
    }
}
