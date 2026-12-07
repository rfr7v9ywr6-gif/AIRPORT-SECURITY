using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AirportSecurity.EditorTools
{
    /// <summary>
    /// エディタを開いたとき、検査所のシーンが無い・古い場合は自動で作り直して開く。
    /// 再生（▶）は常に検査所のシーンから始まる。
    /// </summary>
    [InitializeOnLoad]
    public static class AutoSetup
    {
        static AutoSetup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += Check;
        }

        static bool SceneIsStale()
        {
            if (!File.Exists(CheckpointBuilder.ScenePath)) return true;
            var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(CheckpointBuilder.ScenePath), @"\n  version: (\d+)");
            return !m.Success || int.Parse(m.Groups[1].Value) < CheckpointBuilder.Version;
        }

        static void Check()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += Check;
                return;
            }
            if (SceneIsStale())
            {
                Debug.Log("[AirportSecurity] 検査所のシーンを最新の内容で作りました。");
                CheckpointBuilder.RebuildAndOpen();
            }
            else
            {
                var active = SceneManager.GetActiveScene();
                if (active.path != CheckpointBuilder.ScenePath && !active.isDirty) EditorSceneManager.OpenScene(CheckpointBuilder.ScenePath);
            }
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(CheckpointBuilder.ScenePath);
        }

        [MenuItem("Airport Security/▶ Play", priority = 0)]
        static void PlayNow()
        {
            if (EditorApplication.isPlaying) return;
            if (SceneIsStale()) CheckpointBuilder.RebuildAndOpen();
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(CheckpointBuilder.ScenePath);
            EditorApplication.isPlaying = true;
        }
    }
}
