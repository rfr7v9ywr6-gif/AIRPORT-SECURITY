using System.Linq;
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

        /// <summary>Windows 版（Intel / AMD の 64bit）。デスクトップの「AIRPORT SECURITY Windows x64」フォルダに作る</summary>
        public static void BuildWindows() => BuildWindowsFor("x64");

        /// <summary>Windows 版（Arm の 64bit。Snapdragon などの Windows on Arm）。「AIRPORT SECURITY Windows ARM64」フォルダに作る</summary>
        public static void BuildWindowsArm64() => BuildWindowsFor("ARM64");

        static void BuildWindowsFor(string arch)
        {
            if (!System.IO.File.Exists(CheckpointBuilder.ScenePath)) CheckpointBuilder.BuildFromCommandLine();
            string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), $"{AppName} Windows {arch}");
            SetWindowsArchitecture(arch);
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
            SetWindowsArchitecture("x64"); // 設定を元に戻す
            Debug.Log($"[AirportSecurity] Windows {arch} build: {report.summary.result} → {dir}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Windows 版の CPU（x64 / ARM64）を選ぶ。Windows 用の追加部品が無い環境でもコンパイルできるよう、リフレクションで設定する</summary>
        static void SetWindowsArchitecture(string arch)
        {
            var t = System.AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("UnityEditor.WindowsStandalone.UserBuildSettings")).FirstOrDefault(x => x != null);
            var prop = t?.GetProperty("architecture", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop != null) { prop.SetValue(null, System.Enum.Parse(prop.PropertyType, arch)); Debug.Log($"[AirportSecurity] Windows architecture = {prop.GetValue(null)}"); }
            else EditorUserBuildSettings.SetPlatformSettings(BuildPipeline.GetBuildTargetName(BuildTarget.StandaloneWindows64), "Architecture", arch);
        }
    }
}
