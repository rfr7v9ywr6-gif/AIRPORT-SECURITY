using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// プレイヤーの進行（仕様書 8・9・15）：評価ポイント（累計）・所持金・経験・ランク・ミッションの解放とクリア。
    /// 評価ポイントは仕事の質、お金は設備購入などに使う（別々に管理する）。勤務が終わるたびに自動でセーブする。
    /// </summary>
    public class ProgressManager : MonoBehaviour
    {
        public static ProgressManager Instance { get; private set; }

        [SerializeField] ProgressConfig config;
        [SerializeField] PlayerConfig playerConfig;

        /// <summary>アプリを閉じるときも保存する（購入・マニュアルの既読など）</summary>
        void OnApplicationQuit() { if (Data != null && Data.shiftsPlayed + Data.equipment.Count + Data.manualSeen.Count > 0) Save(); }

        public SaveData Data { get; private set; }
        public ProgressConfig Config => config;
        public int Money => Data != null ? Data.money : 0;
        public int Evaluation => Data != null ? Data.evaluation : 0;
        public int Rank => Data != null ? Data.rank : 0;
        public string RankName => config.RankName(Rank);
        public IReadOnlyList<MissionData> Missions => config.missions;

        public event Action Changed;
        /// <summary>ゲームを始めた・続きから読み込んだとき（設備・施設・人員の反映に使う）</summary>
        public event Action GameStarted;

        public void Setup(ProgressConfig c, PlayerConfig pc) { config = c; playerConfig = pc; }

        void Awake()
        {
            Instance = this;
            if (config == null) config = ScriptableObject.CreateInstance<ProgressConfig>();
            Data = NewData();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        SaveData NewData()
        {
            var d = new SaveData { money = config.startingMoney };
            RefreshUnlocks(d);
            return d;
        }

        /// <summary>はじめから（continueGame=false）・続きから（true）</summary>
        public void StartGame(bool continueGame)
        {
            SaveData loaded = continueGame ? SaveManager.Load() : null;
            Data = loaded ?? NewData();
            RefreshUnlocks(Data);
            if (continueGame) MigrateSettings();
            if (!continueGame) SaveManager.Save(Data);
            GameStarted?.Invoke();
            Changed?.Invoke();
        }

        public void Save() => SaveManager.Save(Data);

        /// <summary>二次検査の練習を始める：セーブデータを読まず、保存もしない新しいデータで始める（チュートリアルは出さない）</summary>
        public void StartPractice()
        {
            Data = NewData();
            Data.tutorialDone = true;
            RefreshUnlocks(Data);
            GameStarted?.Invoke();
            Changed?.Invoke();
        }

        // ---------- 設定 ----------

        /// <summary>以前のセーブに入っていた設定を、設定ファイルがまだ無いときだけ引き継ぐ</summary>
        void MigrateSettings()
        {
            if (GameSettings.FileExists || Data == null) return;
            GameSettings.Data.mouseSensitivity = Data.mouseSensitivity;
            GameSettings.Data.masterVolume = Data.masterVolume;
            GameSettings.Save();
        }

        // ---------- お金 ----------

        public bool CanAfford(int cost) => Money >= cost;

        public bool Spend(int cost)
        {
            if (cost < 0 || Money < cost) return false;
            Data.money -= cost;
            Save();
            Changed?.Invoke();
            return true;
        }

        public void AddMoney(int amount) { Data.money += amount; Changed?.Invoke(); }

        // ---------- ミッション ----------

        public MissionData FindMission(string id) => config.missions.Find(m => m != null && m.id == id);

        public bool IsUnlocked(MissionData m) => IsUnlocked(Data, m);

        bool IsUnlocked(SaveData d, MissionData m)
        {
            if (m != null && m.IsStory) return StoryManager.IsAvailable(d, m);
            if (m == null || d.rank < m.requiredRank) return false;
            if (!string.IsNullOrEmpty(m.requiredStaff) && d.Staff(m.requiredStaff) == null) return false;
            if (!string.IsNullOrEmpty(m.requiredFacility) && !d.HasFacility(m.requiredFacility)) return false;
            foreach (var p in m.prerequisites) if (p != null && !d.IsCleared(p.id)) return false;
            return true;
        }

        public bool IsCleared(MissionData m) => m != null && Data.IsCleared(m.id);

        /// <summary>体験用の進行設定のあとに、解放済みミッションの一覧を更新する</summary>
        public void RefreshUnlocksNow() { if (Data != null) RefreshUnlocks(Data); }

        /// <summary>解放済みミッションの一覧を更新し、新しく解放されたものを返す</summary>
        List<MissionData> RefreshUnlocks(SaveData d)
        {
            var added = new List<MissionData>();
            foreach (var m in config.missions)
                if (m != null && IsUnlocked(d, m) && !d.unlockedMissions.Contains(m.id)) { d.unlockedMissions.Add(m.id); added.Add(m); }
            return added;
        }

        /// <summary>勤務の結果を反映する（評価・お金・クリア・解放・昇進）して保存する</summary>
        public void ApplyShift(ShiftResult r)
        {
            var d = Data;
            var rec = d.Record(r.Mission.id, true);
            rec.plays++;
            r.FirstClear = r.Cleared && !rec.cleared;
            r.MissionReward = r.Cleared ? (r.FirstClear ? r.Mission.clearReward : Mathf.RoundToInt(r.Mission.clearReward * config.repeatClearRate)) : 0;
            if (r.Cleared)
            {
                rec.cleared = true;
                if (string.IsNullOrEmpty(rec.bestGrade) || GradeValue(r.Grade) > GradeValue(rec.bestGrade)) rec.bestGrade = r.Grade;
            }
            rec.bestPoints = Mathf.Max(rec.bestPoints, r.Points);

            d.evaluation = Mathf.Max(0, d.evaluation + r.Points);
            d.experience += r.Correct;
            d.shiftsPlayed++;
            d.totalInspected += r.Inspected;
            d.totalCorrect += r.Correct;
            d.totalMissed += r.Missed;
            d.totalViolationsFound += r.ViolationsFound;
            d.lastMissionId = r.Mission.id;

            // 昇進
            int newRank = config.RankIndexFor(d.evaluation);
            r.OldRank = d.rank;
            if (newRank > d.rank)
            {
                for (int i = d.rank + 1; i <= newRank; i++) r.PromotionReward += config.ranks[i].promotionReward;
                d.rank = newRank;
            }
            r.NewRank = d.rank;
            d.money = Mathf.Max(0, d.money + r.Salary + r.CorrectReward + r.MissionReward + r.PromotionReward - r.Wages);
            r.Unlocked.AddRange(RefreshUnlocks(d));
            Save();
            Changed?.Invoke();
        }

        /// <summary>ストーリーの章を終えたときの評価（昇進に使う）</summary>
        public void AddStoryEvaluation(int points, ShiftResult r)
        {
            if (points <= 0 || Data == null) return;
            Data.evaluation += points;
            if (r != null) r.StoryBonus += points;
            int newRank = config.RankIndexFor(Data.evaluation);
            if (newRank > Data.rank)
            {
                int reward = 0;
                for (int i = Data.rank + 1; i <= newRank; i++) reward += config.ranks[i].promotionReward;
                Data.money += reward;
                if (r != null) { r.PromotionReward += reward; if (r.OldRank > Data.rank) r.OldRank = Data.rank; }
                Data.rank = newRank;
            }
            if (r != null) r.NewRank = Data.rank;
            Save();
            Changed?.Invoke();
        }

        public static int GradeValue(string g) => g switch { "S" => 5, "A" => 4, "B" => 3, "C" => 2, "D" => 1, _ => 0 };

        /// <summary>次のランクまでに必要な評価ポイント（最高ランクなら -1）</summary>
        public int PointsToNextRank()
        {
            if (Rank + 1 >= config.ranks.Count) return -1;
            return Mathf.Max(0, config.ranks[Rank + 1].requiredEvaluation - Evaluation);
        }

        public float Accuracy => Data.totalInspected == 0 ? 0f : (float)Data.totalCorrect / Data.totalInspected;
        public int ClearedCount => config.missions.Count(m => m != null && Data.IsCleared(m.id));
    }
}
