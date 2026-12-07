using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>勤務の結果（仕様書 8-3）</summary>
    public class ShiftResult
    {
        public MissionData Mission;
        public int Inspected, Correct, ViolationsFound, Missed, Wrongful, Mistakes, Unhandled;
        public float AverageTime, Duration;
        public int Points;
        public int Salary, CorrectReward, MissionReward, PromotionReward;
        /// <summary>人員の給料・人員が対応した乗客</summary>
        public int Wages, StaffHandled, StaffCorrect, StaffReward;
        /// <summary>イベントの加点・減点、起きたイベントの数、特別な検査目標</summary>
        public int EventPoints, Events, ObjectiveFound;
        public bool ObjectiveMet = true;
        public string Grade;
        public float Accuracy;
        public bool Cleared, FirstClear, TimeUp;
        public int OldRank, NewRank;
        public readonly List<MissionData> Unlocked = new List<MissionData>();
        public int TotalMoney => Salary + CorrectReward + MissionReward + PromotionReward;
        /// <summary>勤務評価の項目（名前・0〜100・説明）</summary>
        public readonly List<(string name, int score, string note)> Ratings = new List<(string, int, string)>();
        /// <summary>ストーリーの進行（章の完了など）</summary>
        public readonly List<string> StoryNotes = new List<string>();
        public int StoryBonus;
        public int OverallScore => Ratings.Count == 0 ? 0 : Mathf.RoundToInt((float)Ratings.Average(x => x.score));
        public int NetMoney => TotalMoney - Wages;
    }

    /// <summary>
    /// 勤務（仕様書 2・8・9）。ミッションを選んで勤務を始め、決められた人数の乗客に対応するか、制限時間が来たら終える。
    /// 終わると結果をまとめ、ProgressManager に反映（報酬・クリア・昇進・セーブ）して結果画面を出す。
    /// </summary>
    public class ShiftManager : MonoBehaviour
    {
        public static ShiftManager Instance { get; private set; }

        readonly List<Passenger> spawned = new List<Passenger>();
        int logStart;

        public MissionData Mission { get; private set; }
        public bool OnDuty { get; private set; }
        public float Elapsed { get; private set; }
        public float TimeLeft => Mission == null || Mission.timeLimit <= 0f ? -1f : Mathf.Max(0f, Mission.timeLimit - Elapsed);
        public int Handled => JudgmentManager.Instance != null ? JudgmentManager.Instance.Log.Count - logStart : 0;
        /// <summary>この勤務で対応する人数（ミッションの人数＋混雑で増えた分）</summary>
        public int Target => Mission == null ? 0 : Mission.passengerCount + extra;
        int extra, eventPoints;

        /// <summary>混雑イベント：この勤務の人数を増やす</summary>
        public void AddExtraPassengers(int n) { if (!OnDuty) return; extra += n; PassengerManager.Instance?.AddQuota(n); }

        /// <summary>イベントの加点・減点</summary>
        public void AddEventPoints(int p) { if (OnDuty) eventPoints += p; }
        public ShiftResult LastResult { get; private set; }

        public event Action<MissionData> ShiftStarted;
        public event Action<ShiftResult> ShiftEnded;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var pm = PassengerManager.Instance;
            if (pm != null) pm.Spawned += p => { if (OnDuty) spawned.Add(p); };
        }

        public bool CanStart(MissionData m, out string reason)
        {
            reason = null;
            var pg = ProgressManager.Instance;
            if (m == null) { reason = "ミッションを選んでください"; return false; }
            if (OnDuty) { reason = "勤務中です"; return false; }
            if (pg != null && !pg.IsUnlocked(m)) { reason = "まだ解放されていません"; return false; }
            return true;
        }

        public bool StartShift(MissionData m)
        {
            if (!CanStart(m, out var reason)) { GameManager.Instance?.Notify(reason); return false; }
            if (m.IsStory && ProgressManager.Instance != null && !StoryManager.IsAvailable(ProgressManager.Instance.Data, m)) { GameManager.Instance?.Notify("ストーリーの順番がまだ来ていません"); return false; }
            Mission = m;
            OnDuty = true;
            Elapsed = 0f;
            extra = 0; eventPoints = 0;
            spawned.Clear();
            logStart = JudgmentManager.Instance != null ? JudgmentManager.Instance.Log.Count : 0;
            if (m.isCargo) CargoManager.Instance?.BeginShift(m);
            else PassengerManager.Instance?.BeginShift(m);
            JudgmentManager.Instance?.SetRules(m.ruleSet);
            AudioManager.Play(Sfx.PaChime, 0.6f);
            GameManager.Instance?.Notify($"勤務開始：{m.title}（{(m.isCargo ? $"貨物 {m.passengerCount} 件" : $"乗客 {m.passengerCount} 人")}）" + (string.IsNullOrEmpty(m.airportName) ? "" : $"　勤務地：{m.airportName}"));
            ShiftStarted?.Invoke(m);
            return true;
        }

        void Update()
        {
            if (!OnDuty) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.State == GameState.Title || gm.State == GameState.Paused) return;
            Elapsed += Time.deltaTime;
            // 結果画面などを開いている間は終わらせない
            if (gm.State != GameState.Playing) return;
            var pm = PassengerManager.Instance;
            var cm = CargoManager.Instance;
            bool allSpawned = (pm == null || pm.Quota <= 0) && (cm == null || cm.Quota <= 0);
            bool allHandled = spawned.All(p => p == null || p.Data.Result != null || p.State >= PassengerState.Leaving) && (cm == null || cm.Pending == 0);
            if (allSpawned && allHandled && Handled >= Target) EndShift(false);
            else if (Mission.timeLimit > 0f && Elapsed >= Mission.timeLimit) EndShift(true);
        }

        /// <summary>勤務を終える（timeUp：時間切れ）</summary>
        public ShiftResult EndShift(bool timeUp)
        {
            if (!OnDuty) return null;
            OnDuty = false;
            var pm = PassengerManager.Instance;
            var jm = JudgmentManager.Instance;
            var pg = ProgressManager.Instance;
            var cfg = pg != null ? pg.Config : ScriptableObject.CreateInstance<ProgressConfig>();

            // 対応できなかった乗客を数えて帰す
            int unhandled = pm != null ? pm.Quota : 0;
            foreach (var p in spawned)
                if (p != null && p.State == PassengerState.Lane2) { unhandled++; pm?.Remove(p); }
                else if (p != null && p.Data.Result == null && p.State < PassengerState.Leaving)
                {
                    unhandled++;
                    if (p.BagObject != null) BaggageManager.Instance?.Remove(p.BagObject);
                    p.Leave(Decision.Pass);
                }
            pm?.EndShift();
            if (CargoManager.Instance != null) unhandled += CargoManager.Instance.EndShift();
            jm?.SetRules(null);

            var all = jm != null ? jm.Log.Skip(logStart).ToList() : new List<JudgmentResult>();
            var log = all.Where(x => !x.Staff).ToList();
            var staffLog = all.Where(x => x.Staff).ToList();
            var r = new ShiftResult { Mission = Mission, TimeUp = timeUp, Duration = Elapsed, Unhandled = unhandled };
            r.Inspected = log.Count;
            r.Correct = log.Count(x => x.Correct);
            r.ViolationsFound = log.Count(x => x.HadViolation && x.Decision != Decision.Pass);
            r.Missed = log.Count(x => x.Missed);
            r.Wrongful = log.Count(x => x.Wrongful);
            r.Mistakes = log.Count(x => !x.Correct);
            r.AverageTime = log.Count > 0 ? log.Average(x => x.Duration) : 0f;
            r.StaffHandled = staffLog.Count;
            r.StaffCorrect = staffLog.Count(x => x.Correct);
            r.EventPoints = eventPoints;
            r.Events = EventManager.Instance != null ? EventManager.Instance.EventsThisShift : 0;
            r.Points = all.Sum(x => x.Points) + unhandled * cfg.unhandledPenalty + eventPoints;
            if (Mission.useObjective)
            {
                r.ObjectiveFound = log.Count(x => x.Correct && x.HadViolation && x.Categories.Contains(Mission.objectiveCategory));
                r.ObjectiveMet = r.ObjectiveFound >= Mission.objectiveCount;
            }
            int total = r.Inspected + r.Unhandled;
            r.Accuracy = total == 0 ? 0f : (float)r.Correct / total;
            r.Grade = cfg.Grade(r.Accuracy, r.Missed + r.Unhandled);
            r.Cleared = r.Accuracy >= Mission.requiredAccuracy && r.Missed <= Mission.maxMissed && total > 0 && r.ObjectiveMet;
            r.Salary = Mission.salary;
            r.CorrectReward = r.Correct * cfg.rewardPerCorrect + r.StaffCorrect * (cfg.rewardPerCorrect / 2);
            r.StaffReward = r.StaffCorrect * (cfg.rewardPerCorrect / 2);
            r.Wages = StaffManager.Instance != null ? StaffManager.Instance.OnShiftEnd() : 0;
            Rate(r, log);
            pg?.ApplyShift(r);
            LastResult = r;
            AudioManager.Play(Sfx.ShiftEnd, 0.9f);
            ShiftEnded?.Invoke(r);
            GameManager.Instance?.ShowShiftResult();
            return r;
        }

        /// <summary>勤務評価（仕様書 7）：見つけた数だけでなく、見逃し・不必要な検査・手続き・公平性も評価する</summary>
        static void Rate(ShiftResult r, List<JudgmentResult> log)
        {
            int viol = log.Count(x => x.HadViolation), found = log.Count(x => x.HadViolation && x.Correct);
            int concealed = log.Sum(x => x.Concealed), concealedFound = log.Sum(x => x.ConcealedFound);
            int unneeded = log.Count(x => x.UnneededSecondary) + log.Count(x => x.UnneededInterview) + log.Count(x => x.UnneededBodyCheck);
            int procFail = log.Count(x => !x.ProcedureOk || x.NotInspected);
            int handled = log.Count(x => x.HadViolation && x.Correct && x.Passenger != null && x.Passenger.Bag != null && x.Passenger.Bag.SecondaryDone);
            int recorded = log.Count(x => x.EvidenceRecorded);
            int wrongful = log.Count(x => x.Wrongful), bodyUnneeded = log.Count(x => x.UnneededBodyCheck), interviewUnneeded = log.Count(x => x.UnneededInterview);
            int C(float v) => Mathf.Clamp(Mathf.RoundToInt(v), 0, 100);
            r.Ratings.Add(("検査精度", C(r.Accuracy * 100f), $"正答率 {r.Accuracy * 100f:0}%"));
            // 対応速度：判定を待ち始めてから判定するまで。二次検査・問診の分は時間に余裕を持たせ、正しい判断なら下げすぎない（慎重さも評価する）
            var timed = log.Where(x => !x.Staff && x.Passenger != null).ToList();
            if (timed.Count > 0)
            {
                float score = (float)timed.Average(x =>
                {
                    float allow = 90f + (x.Passenger.Bag != null && x.Passenger.Bag.SecondaryRequested ? 90f : 0f) + (x.Passenger.InterviewRequested ? 90f : 0f);
                    float ratio = x.HandleTime / allow;
                    float s = ratio <= 1f ? 100f : Mathf.Max(40f, 100f - (ratio - 1f) * 60f);
                    return x.Correct ? Mathf.Max(70f, s) : s;
                });
                float avg = (float)timed.Average(x => x.HandleTime);
                r.Ratings.Add(("対応速度", C(score), $"1人あたり平均 {Mathf.RoundToInt(avg)} 秒（二次検査・問診は時間に余裕あり。正しい判断なら慎重さも評価）"));
            }
            r.Ratings.Add(("違法物の発見", viol == 0 ? 100 : C(100f * found / viol), viol == 0 ? "違反のある乗客はいなかった" : $"{found}/{viol} 件を正しく処理" + (concealed > 0 ? $"（隠された物 {concealedFound}/{concealed}）" : "")));
            r.Ratings.Add(("重要な異常の見逃し", C(100 - 40 * (r.Missed + r.Unhandled)), r.Missed + r.Unhandled == 0 ? "見逃しなし" : $"見逃し {r.Missed} 件・未対応 {r.Unhandled} 人"));
            r.Ratings.Add(("不必要な追加検査", C(100 - 20 * unneeded), unneeded == 0 ? "必要な検査だけを行った" : $"不必要な二次検査・別室・身体検査 {unneeded} 件"));
            r.Ratings.Add(("適切な手続き", C(100 - 25 * procFail), procFail == 0 ? "手順どおりに確認してから判断" : $"確認が不十分なまま判断 {procFail} 件"));
            r.Ratings.Add(("緊急事態への対応", r.Events == 0 ? 100 : C(80 + r.EventPoints / 2f), r.Events == 0 ? "緊急事態なし" : $"イベント {r.Events} 件（{r.EventPoints:+#;-#;0} pt）"));
            r.Ratings.Add(("証拠の適切な取り扱い", handled == 0 ? 100 : C(50 + 50f * recorded / handled), handled == 0 ? "記録が必要な押収なし" : $"二次検査で違反品を記録 {recorded}/{handled} 件"));
            r.Ratings.Add(("判断の公平性", C(100 - 30 * wrongful - 15 * (bodyUnneeded + interviewUnneeded)), wrongful + bodyUnneeded + interviewUnneeded == 0 ? "正常な乗客を不必要に止めなかった" : $"不当な足止め {wrongful} 件・不必要な問診や身体検査 {bodyUnneeded + interviewUnneeded} 件"));
        }

        public static string FormatTime(float s)
        {
            int t = Mathf.Max(0, Mathf.FloorToInt(s));
            return $"{t / 60:00}:{t % 60:00}";
        }
    }
}
