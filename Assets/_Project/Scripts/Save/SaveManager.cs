using System;
using System.IO;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// セーブ・ロード（仕様書 15）。JSON で保存し、書き込み途中で壊れないように一時ファイルに書いてから置き換える。
    /// 1つ前のデータをバックアップとして残し、読み込みに失敗したらバックアップから戻す。
    /// </summary>
    public static class SaveManager
    {
        /// <summary>自動テスト・自己診断ではファイルに書かない</summary>
        public static bool UseInMemory;
        static string memory, memoryBackup;

        public static string Folder => Application.persistentDataPath;
        /// <summary>セーブファイルの名前（通常は "save"。体験用の起動では別の名前を使い、普段のセーブを書き換えない）</summary>
        public static string SlotName = "save";
        public static string FilePath => Path.Combine(Folder, SlotName + ".json");
        public static string BackupPath => Path.Combine(Folder, SlotName + ".bak.json");
        /// <summary>最後の読み込みで起きたこと（壊れていた・バックアップから戻した など）</summary>
        public static string LastMessage { get; private set; } = "";

        public static bool Exists => UseInMemory ? memory != null : File.Exists(FilePath) || File.Exists(BackupPath);

        static string Checksum(SaveData d)
        {
            var c = d.checksum;
            d.checksum = "";
            string json = JsonUtility.ToJson(d);
            d.checksum = c;
            unchecked
            {
                uint h = 2166136261;
                foreach (char ch in json) { h ^= ch; h *= 16777619; }
                return h.ToString("X8");
            }
        }

        /// <summary>true のあいだは保存しない（二次検査の練習中。練習の結果でセーブデータを変えない）</summary>
        public static bool Suspended;

        public static void Save(SaveData d)
        {
            if (Suspended) return;
            d.version = SaveData.CurrentVersion;
            d.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            d.checksum = Checksum(d);
            string json = JsonUtility.ToJson(d, true);
            if (UseInMemory) { memoryBackup = memory; memory = json; return; }
            try
            {
                Directory.CreateDirectory(Folder);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(FilePath)) File.Copy(FilePath, BackupPath, true);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AirportSecurity] セーブに失敗しました: " + e.Message);
            }
        }

        /// <summary>読み込む。無ければ null。壊れていればバックアップを試す</summary>
        public static SaveData Load()
        {
            LastMessage = "";
            string main = UseInMemory ? memory : (File.Exists(FilePath) ? SafeRead(FilePath) : null);
            var d = Parse(main);
            if (d != null) return d;
            string backup = UseInMemory ? memoryBackup : (File.Exists(BackupPath) ? SafeRead(BackupPath) : null);
            var b = Parse(backup);
            if (b != null)
            {
                LastMessage = main != null ? "セーブデータが壊れていたため、1つ前のデータから復元しました" : "";
                return b;
            }
            if (main != null || backup != null) LastMessage = "セーブデータが壊れていたため、読み込めませんでした";
            return null;
        }

        static string SafeRead(string path)
        {
            try { return File.ReadAllText(path); } catch { return null; }
        }

        static SaveData Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var d = JsonUtility.FromJson<SaveData>(json);
                if (d == null || d.version <= 0 || d.version > SaveData.CurrentVersion) return null;
                // 古い版のデータは項目が増えてチェックサムが合わないため、版が同じときだけ確かめる
                if (d.version == SaveData.CurrentVersion && !string.IsNullOrEmpty(d.checksum) && d.checksum != Checksum(d)) return null;
                return d;
            }
            catch { return null; }
        }

        public static void Delete()
        {
            if (UseInMemory) { memory = memoryBackup = null; return; }
            try { if (File.Exists(FilePath)) File.Delete(FilePath); if (File.Exists(BackupPath)) File.Delete(BackupPath); } catch { }
        }

        /// <summary>テスト用：保存されている文字列を直接書き換える（壊れたデータの再現）</summary>
        public static void CorruptForTest(string json) { if (UseInMemory) memory = json; else File.WriteAllText(FilePath, json); }
    }
}
