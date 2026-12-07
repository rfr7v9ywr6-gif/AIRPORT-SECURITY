using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AirportSecurity
{
    /// <summary>設定の内容（セーブデータとは別に保存する：どのセーブでも同じ設定を使う）</summary>
    [Serializable]
    public class SettingsData
    {
        [Serializable] public class Binding { public string action; public string path; }

        public int version = 1;
        public float mouseSensitivity = 0.12f;
        public bool invertY;
        public float fieldOfView = 70f;
        public float masterVolume = 0.8f;
        public float sfxVolume = 1f;
        public float ambienceVolume = 0.6f;
        /// <summary>画質（0＝低、1＝中、2＝高）</summary>
        public int quality = 2;
        public bool fullscreen = true;
        /// <summary>「次にやること」の案内を出す</summary>
        public bool showGuide = true;
        /// <summary>ガイドの表示（0＝詳しく：おすすめ＋できること、1＝おすすめ1行だけ、2＝表示しない）。G キーで切り替える</summary>
        public int guideMode = 0;
        public List<Binding> bindings = new List<Binding>();
    }

    /// <summary>
    /// 設定（仕様書 3-1・16-12）：マウス感度・上下反転・視野角・音量・画質・画面・案内・キー配置。
    /// settings.json に保存し、起動時に読み込む。キー配置は InputBindings の初期値に「変更分」を重ねる。
    /// </summary>
    public static class GameSettings
    {
        /// <summary>自動テストではファイルに書かない</summary>
        public static bool UseInMemory;
        static bool Mem => UseInMemory || SaveManager.UseInMemory;
        static SettingsData data;
        static string memory;

        public static event Action Changed;

        /// <summary>変更できるキー（アクション名と表示名）</summary>
        public static readonly (string action, string label)[] Rebindable =
        {
            ("forward", "前へ移動"), ("back", "後ろへ移動"), ("left", "左へ移動"), ("right", "右へ移動"),
            ("dash", "小走り"), ("interact", "調べる・操作する"), ("info", "勤務情報"), ("manual", "検査マニュアル"), ("casefile", "CASE FILE"), ("guide", "ガイドの表示切り替え"),
        };

        static string Path => System.IO.Path.Combine(Application.persistentDataPath, "settings.json");
        public static bool FileExists => Mem ? memory != null : File.Exists(Path);

        public static SettingsData Data
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        public static void Load()
        {
            string json = null;
            try { json = Mem ? memory : (File.Exists(Path) ? File.ReadAllText(Path) : null); } catch { }
            try { data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<SettingsData>(json); } catch { data = null; }
            data ??= new SettingsData();
            Clamp();
        }

        static void Clamp()
        {
            data.mouseSensitivity = Mathf.Clamp(data.mouseSensitivity, 0.02f, 0.5f);
            data.fieldOfView = Mathf.Clamp(data.fieldOfView, 55f, 95f);
            data.masterVolume = Mathf.Clamp01(data.masterVolume);
            data.sfxVolume = Mathf.Clamp01(data.sfxVolume);
            data.ambienceVolume = Mathf.Clamp01(data.ambienceVolume);
            data.quality = Mathf.Clamp(data.quality, 0, 2);
            data.bindings ??= new List<SettingsData.Binding>();
        }

        /// <summary>保存して、変更を各所に知らせる</summary>
        public static void Save()
        {
            Clamp();
            string json = JsonUtility.ToJson(data, true);
            if (Mem) memory = json;
            else
            {
                try { Directory.CreateDirectory(Application.persistentDataPath); File.WriteAllText(Path, json); }
                catch (Exception e) { Debug.LogWarning("[AirportSecurity] 設定を保存できませんでした: " + e.Message); }
            }
            Changed?.Invoke();
        }

        public static void ResetToDefault()
        {
            data = new SettingsData();
            Save();
        }

        /// <summary>テスト用：保存されている設定を消す</summary>
        public static void ClearForTest() { memory = null; data = null; }

        // ---------- キー配置 ----------

        /// <summary>アクションの初期のキー（InputBindings の値）</summary>
        public static string DefaultPath(InputBindings b, string action) => action switch
        {
            "forward" => b.forward, "back" => b.back, "left" => b.left, "right" => b.right,
            "dash" => b.dash, "interact" => b.interact, "info" => b.info, "manual" => string.IsNullOrEmpty(b.manual) ? "<Keyboard>/h" : b.manual,
            "menu" => b.menu, "inspect" => b.inspect, "cancel" => b.cancel, "look" => b.look, "casefile" => "<Keyboard>/c", "guide" => "<Keyboard>/g",
            _ => null,
        };

        static InputBindings defaults;
        static InputBindings Defaults => defaults != null ? defaults : (defaults = ScriptableObject.CreateInstance<InputBindings>());
        public static void SetDefaults(InputBindings b) { if (b != null) defaults = b; }

        /// <summary>いま使うキー（変更していればそのキー）</summary>
        public static string PathFor(string action)
        {
            var o = Data.bindings.Find(x => x.action == action);
            return o != null && !string.IsNullOrEmpty(o.path) ? o.path : DefaultPath(Defaults, action);
        }

        /// <summary>キーを変える。ほかの操作と重なったら、その操作に元のキーを入れ替える</summary>
        public static void Rebind(string action, string path)
        {
            string old = PathFor(action);
            foreach (var (other, _) in Rebindable)
                if (other != action && PathFor(other) == path) SetOverride(other, old);
            SetOverride(action, path);
            Save();
        }

        static void SetOverride(string action, string path)
        {
            var o = Data.bindings.Find(x => x.action == action);
            if (o == null) { o = new SettingsData.Binding { action = action }; Data.bindings.Add(o); }
            o.path = path;
        }

        /// <summary>キーの表示名（例：E、Tab）</summary>
        public static string KeyName(string action)
        {
            var p = PathFor(action);
            if (string.IsNullOrEmpty(p)) return "?";
            var s = InputControlPath.ToHumanReadableString(p, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return s.Length == 1 ? s.ToUpperInvariant() : s;
        }

        public static string QualityName(int q) => q switch { 0 => "低", 1 => "中", _ => "高" };
    }
}
