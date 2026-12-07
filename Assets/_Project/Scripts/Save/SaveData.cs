using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// セーブデータ（仕様書 15）。ランク・評価ポイント・所持金・経験・ミッションの進行・設定などを保存する。
    /// 設備レベル・雇用・施設は Phase 5 で使う（項目だけ先に用意）。
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 2;

        [Serializable]
        public class MissionRecord
        {
            public string id;
            public bool cleared;
            public string bestGrade = "";
            public int bestPoints;
            public int plays;
        }

        [Serializable]
        public class LevelEntry { public string id; public int level; }

        /// <summary>雇用している人員（警察犬を含む）</summary>
        [Serializable]
        public class StaffEntry
        {
            public string id;
            public int level = 1;
            public int shifts;
            [Tooltip("専門検査員の専門分野")] public ItemCategory specialty = ItemCategory.Dangerous;
            [Tooltip("警察犬の体力（0〜100）")] public float stamina = 100f;
            public bool resting;
        }

        public int version = CurrentVersion;
        public string savedAt;
        public int rank;
        /// <summary>累計の評価ポイント（昇進に使う）</summary>
        public int evaluation;
        public int money;
        /// <summary>経験（正しく対応した乗客の累計）</summary>
        public int experience;
        public int shiftsPlayed;
        public int totalInspected;
        public int totalCorrect;
        public int totalMissed;
        public int totalViolationsFound;
        public string lastMissionId = "";
        public List<string> unlockedMissions = new List<string>();
        public List<MissionRecord> missions = new List<MissionRecord>();

        // Phase 5 で使う
        public List<LevelEntry> equipment = new List<LevelEntry>();
        public List<StaffEntry> staff = new List<StaffEntry>();
        public List<string> facilities = new List<string>();

        // マニュアル・チュートリアル
        [Serializable]
        public class CountEntry { public string id; public int count; }
        public bool tutorialDone;
        public List<string> manualUnlocked = new List<string>();
        public List<string> manualSeen = new List<string>();
        public List<CountEntry> discoveries = new List<CountEntry>();

        // ---------- メインストーリー・証拠（CASE FILE）・連絡 ----------
        [Serializable]
        public class EvidenceRecord
        {
            public string id, name, description, caseId, passengerId, passengerName, bagId, flightId, foundAt;
            public EvidenceCategory category;
            public int importance;
            public bool key, isNew = true;
        }

        /// <summary>証拠どうしの関連（0＝関連の可能性、1＝照合で確認、2＝照合で確認できず）</summary>
        [Serializable]
        public class LinkRecord { public string a, b; public int state; }

        [Serializable]
        public class MessageRecord { public string id, sender, title, body, receivedAt; public int tier; public bool read; }

        /// <summary>事件の結果（1＝正しく処理、2＝見逃し・誤り）</summary>
        [Serializable]
        public class CaseRecord { public string id; public int state; }

        /// <summary>いまの章（1〜5、6＝完結）・終えたストーリーの勤務の数・同じ勤務のやり直し回数</summary>
        public int storyChapter = 1;
        public int storyProgress;
        public int storyRetries;
        public string ending = "";
        public List<EvidenceRecord> evidence = new List<EvidenceRecord>();
        public List<LinkRecord> links = new List<LinkRecord>();
        public List<MessageRecord> messages = new List<MessageRecord>();
        public List<CaseRecord> cases = new List<CaseRecord>();
        public List<string> storyFlags = new List<string>();

        public CaseRecord Case(string id, bool create = false)
        {
            var c = cases.Find(x => x.id == id);
            if (c == null && create) { c = new CaseRecord { id = id }; cases.Add(c); }
            return c;
        }

        // 設定
        public float mouseSensitivity = 0.12f;
        public float masterVolume = 0.8f;

        /// <summary>壊れていないか確かめるための値</summary>
        public string checksum;

        public MissionRecord Record(string id, bool create = false)
        {
            var r = missions.Find(m => m.id == id);
            if (r == null && create) { r = new MissionRecord { id = id }; missions.Add(r); }
            return r;
        }

        public int EquipmentLevel(string id) { var e = equipment.Find(x => x.id == id); return e != null ? Mathf.Clamp(e.level, 1, 5) : 1; }
        public StaffEntry Staff(string id) => staff.Find(x => x.id == id);
        public bool HasFacility(string id) => !string.IsNullOrEmpty(id) && facilities.Contains(id);

        public bool IsCleared(string id) { var r = Record(id); return r != null && r.cleared; }
    }
}
