using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>プレイヤーが選べる最終判断（仕様書 7）</summary>
    public enum Decision { Pass, AdditionalInspection, Confiscate, Security, Agency, Interview }

    /// <summary>判定の結果</summary>
    public class JudgmentResult
    {
        public string PassengerName;
        public Decision Decision;
        public Disposition Expected;
        public bool Correct;
        public int Points;
        public bool HadViolation;
        public bool Missed;
        public bool Wrongful;
        public float Time;
        /// <summary>乗客が来てから判断するまでの時間（秒）</summary>
        public float Duration;
        /// <summary>判定を待ち始めてから判定するまでの時間（秒）。対応速度の評価に使う</summary>
        public float HandleTime;
        /// <summary>人員（一般検査員）が判定した</summary>
        public bool Staff;
        /// <summary>荷物に入っていた違反品の分類（特別な検査目標に使う）</summary>
        public readonly List<ItemCategory> Categories = new List<ItemCategory>();
        public readonly List<string> Reasons = new List<string>();
        public string Summary => string.Join("\n", Reasons);

        // 勤務評価に使う
        public PassengerData Passenger;
        public string CaseId;
        /// <summary>隠されていた違反品の数・自分で見つけた数</summary>
        public int Concealed, ConcealedFound;
        public bool Interviewed, BodyChecked, UnneededInterview, UnneededBodyCheck, UnneededSecondary;
        /// <summary>手続き：隠された物を確かめてから判断したか</summary>
        public bool ProcedureOk = true;
        /// <summary>二次検査で違反品を正しく記録したか（証拠の取り扱い）</summary>
        public bool EvidenceRecorded;
        public bool NotInspected;
        /// <summary>必要だった処理（違反品ごと）・選んだ処理（複数選択）</summary>
        public readonly List<Disposition> ExpectedSet = new List<Disposition>();
        public readonly List<Disposition> ChosenSet = new List<Disposition>();
        public string ChosenName => ChosenSet.Count > 1 ? string.Join("＋", ChosenSet.Select(RuleSet.Name)) : JudgmentManager.Name(Decision);
    }

    /// <summary>
    /// 最終判断と正誤判定（仕様書 7・8-1）。正しい処理は荷物の中身・申告の有無・規則（RuleSet）で決まる。
    /// 違反の無い乗客を止めることも減点する（全員止めれば正解になるゲームにしない）。
    /// 勤務中の判定を記録し、評価ポイントを集計する。お金への反映は Phase 4。
    /// </summary>
    public class JudgmentManager : MonoBehaviour
    {
        public static JudgmentManager Instance { get; private set; }

        [SerializeField] RuleSet rules;
        [SerializeField] JudgmentConfig config;

        readonly List<JudgmentResult> log = new List<JudgmentResult>();

        public event Action<PassengerData, JudgmentResult> Judged;

        public RuleSet Rules => rules;
        public JudgmentConfig Config => config;
        public IReadOnlyList<JudgmentResult> Log => log;
        public int Points => log.Sum(r => r.Points);
        /// <summary>プレイヤー自身が判定した件数（人員の判定は除く）</summary>
        public int PlayerCount => log.Count(r => !r.Staff);
        public int CorrectCount => log.Count(r => !r.Staff && r.Correct);
        public int ViolationsFound => log.Count(r => !r.Staff && r.HadViolation && r.Decision != Decision.Pass);
        public int MissedCount => log.Count(r => !r.Staff && r.Missed);
        public int WrongfulCount => log.Count(r => !r.Staff && r.Wrongful);
        public int MistakeCount => log.Count(r => !r.Staff && !r.Correct);

        public void Setup(RuleSet r, JudgmentConfig c) { rules = r; config = c; }

        RuleSet defaultRules;
        /// <summary>担当する国・地域の規則を使う（null で標準に戻す）</summary>
        public void SetRules(RuleSet r) { defaultRules ??= rules; rules = r != null ? r : defaultRules; }

        void Awake()
        {
            Instance = this;
            if (rules == null) rules = ScriptableObject.CreateInstance<RuleSet>();
            // 設備レベルで値を変えるため、実行中は複製を使う（アセットを書き換えない）
            config = config == null ? ScriptableObject.CreateInstance<JudgmentConfig>() : Instantiate(config);
        }

        /// <summary>人員（一般検査員）の判定。accuracy の確率で正しい処理を選ぶ</summary>
        public JudgmentResult JudgeStaff(PassengerData p, float accuracy, System.Random rng, float dutyTime)
        {
            var r = new JudgmentResult { PassengerName = p.Name, Staff = true, Time = dutyTime, Duration = Mathf.Max(0f, dutyTime - p.SpawnTime) };
            r.Expected = Expected(p);
            r.HadViolation = r.Expected != Disposition.Pass;
            r.Correct = rng.NextDouble() < accuracy;
            Disposition chosen = r.Correct ? r.Expected : (r.HadViolation ? Disposition.Pass : Disposition.Confiscate);
            r.Decision = chosen switch { Disposition.Confiscate => Decision.Confiscate, Disposition.Agency => Decision.Agency, Disposition.Security => Decision.Security, _ => Decision.Pass };
            if (r.Correct) r.Points = r.HadViolation ? 40 : 20;
            else if (r.HadViolation) { r.Missed = true; r.Points = -120; }
            else { r.Wrongful = true; r.Points = -60; }
            r.Reasons.Add($"第2レーンで一般検査員が対応しました（{(r.Correct ? "正しい判断" : "誤った判断")}）。");
            p.Result = r;
            log.Add(r);
            Judged?.Invoke(p, r);
            return r;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>手続き・公平性・証拠の扱い（勤務評価）を調べ、必要なら加点・減点する</summary>
        void Evaluate(PassengerData p, JudgmentResult r)
        {
            var bag = p.Bag;
            r.Interviewed = p.InterviewRequested;
            r.BodyChecked = p.BodyChecked;
            r.UnneededSecondary = bag != null && (bag.SecondaryDone || bag.SecondaryRequested) && !r.HadViolation;
            if (bag != null)
                for (int i = 0; i < bag.Items.Count; i++)
                    if (bag.Items[i].conceal != Concealment.None && bag.Items[i].item != null && bag.Items[i].item.IsViolation) { r.Concealed++; if (bag.Found.Contains(i)) r.ConcealedFound++; }
            if (p.BodyItems.Count > 0) { r.Concealed += p.BodyItems.Count; if (p.BodyFound) r.ConcealedFound += p.BodyItems.Count; }
            if (r.HadViolation && r.Correct && r.Concealed > 0)
            {
                if (r.ConcealedFound >= r.Concealed) { r.Points += 30; r.Reasons.Add("隠された違反品を自分で見つけてから判断しました（+30）。"); }
                else { r.ProcedureOk = false; r.Reasons.Add("隠された物を確かめないまま判断しました（手続きが不十分）。"); }
            }
            if (!r.HadViolation && p.InterviewRequested && !p.HasRedFlag)
            {
                r.UnneededInterview = true; r.Points -= 15;
                r.Reasons.Add("疑う理由の無い乗客を別室に案内しました（−15）。");
            }
            if (!r.HadViolation && p.BodyChecked)
            {
                r.UnneededBodyCheck = true;
                int pen = p.BodyAlert ? -10 : -30;
                r.Points += pen;
                r.Reasons.Add($"違反の無い乗客に身体検査を依頼しました（{pen}）。" + (p.BodyAlert ? "機器の通知があったため減点は小さめです。" : ""));
            }
            if (bag != null && r.HadViolation && bag.SecondaryDone)
            {
                bool all = true;
                for (int i = 0; i < bag.Items.Count; i++)
                    if (bag.Items[i].item != null && bag.Items[i].item.IsViolation && bag.IsVisible(i) && !bag.SecondaryFlags.Contains(i)) all = false;
                r.EvidenceRecorded = all && bag.SecondaryFlags.Count > 0;
            }
            if (r.Interviewed && p.Contradictions > 0 && r.HadViolation && r.Correct) r.Reasons.Add("別室での問診で矛盾を確かめました。");
        }

        public static Disposition ToDisposition(Decision d) => d switch
        {
            Decision.Pass => Disposition.Pass,
            Decision.Confiscate => Disposition.Confiscate,
            Decision.Security => Disposition.Security,
            Decision.Agency => Disposition.Agency,
            _ => Disposition.Unset,
        };

        public static string Name(Decision d) => d == Decision.AdditionalInspection ? "追加検査（二次検査）" : d == Decision.Interview ? "別室で問診" : RuleSet.Name(ToDisposition(d));

        /// <summary>最終判断ではない指示（追加検査・別室での問診）</summary>
        public static bool IsFinal(Decision d) => d != Decision.AdditionalInspection && d != Decision.Interview;

        /// <summary>違反品ごとに必要な処理（重い順）。複数の違反があれば複数になる</summary>
        public List<Disposition> ExpectedSet(PassengerData p)
        {
            var set = new List<Disposition>();
            if (p.Bag != null)
                foreach (var item in p.Bag.Items.Select(x => x.item).Where(i => i != null).Distinct())
                {
                    var d = rules.Resolve(item, p.IsDeclared(item));
                    if (d > Disposition.Pass && !set.Contains(d)) set.Add(d);
                }
            foreach (var item in p.BodyItems.Where(i => i != null).Distinct()) { var d = rules.Resolve(item, p.IsDeclared(item)); if (d > Disposition.Pass && !set.Contains(d)) set.Add(d); }
            if (p.DocIssue == DocIssue.Impersonation && !set.Contains(Disposition.Security)) set.Add(Disposition.Security);
            if (p.DocIssue == DocIssue.Expired && !set.Contains(Disposition.Agency)) set.Add(Disposition.Agency);
            set.Sort((a, b) => b.CompareTo(a));
            return set;
        }

        /// <summary>この乗客の正しい処理（違反品ごとの処理のうち、いちばん重いもの）</summary>
        public Disposition Expected(PassengerData p, List<string> reasons = null)
        {
            var result = Disposition.Pass;
            if (p.Bag == null) return result;
            foreach (var item in p.Bag.Items.Select(x => x.item).Where(i => i != null).Distinct())
            {
                bool declared = p.IsDeclared(item);
                var d = rules.Resolve(item, declared);
                if (d <= Disposition.Pass && !item.IsViolation) continue; // 問題の無い物は載せない
                reasons?.Add($"・{item.displayName}（{ItemData.CategoryName(item.category)}、{(declared ? "申告あり" : "申告なし")}{Hidden(p.Bag, item)}）→ {RuleSet.Name(d)}");
                if (d > result) result = d;
            }
            // 身体に隠した物（申告されていない）
            foreach (var item in p.BodyItems.Where(i => i != null).Distinct())
            {
                var d = rules.Resolve(item, p.IsDeclared(item));
                reasons?.Add($"・{item.displayName}（身体に隠匿、申告なし）→ {RuleSet.Name(d)}");
                if (d > result) result = d;
            }
            // 書類（なりすましは警備へ、期限切れは担当部署へ）
            if (p.DocIssue == DocIssue.Impersonation) { reasons?.Add("・書類：他人の旅券を使ったなりすまし → 警備担当者・警察へ"); if (Disposition.Security > result) result = Disposition.Security; }
            if (p.DocIssue == DocIssue.Expired) { reasons?.Add("・書類：旅券の有効期限切れ → 担当部署へ"); if (Disposition.Agency > result) result = Disposition.Agency; }
            return result;
        }

        /// <summary>最終判断を評価して記録する（追加検査は最終判断ではないため記録しない）</summary>
        static string Hidden(BaggageInstance bag, ItemData item)
        {
            if (bag == null) return "";
            foreach (var x in bag.Items) if (x.item == item && x.conceal != Concealment.None) return $"、{Concealer.MethodName(x.conceal)}に隠匿";
            return "";
        }

        /// <summary>
        /// 最終判断。extra は一緒に選んだほかの処理（違反品ごとに処理が違うとき、複数選べる）。
        /// いちばん重い処理が合っていれば正しい判断とし、ほかの違反品の処理が足りない・余分なときは加点・減点する。
        /// </summary>
        public JudgmentResult Judge(PassengerData p, Decision decision, float dutyTime = 0f, IList<Decision> extra = null)
        {
            if (!IsFinal(decision)) throw new ArgumentException("追加検査・別室での問診は最終判断ではありません");
            var c = config;
            var r = new JudgmentResult { PassengerName = p.Name, Decision = decision, Time = dutyTime, Duration = Mathf.Max(0f, dutyTime - p.SpawnTime), HandleTime = Mathf.Max(0f, dutyTime - (p.ReadyTime >= 0f ? p.ReadyTime : p.SpawnTime)), Passenger = p, CaseId = p.Case != null ? p.Case.Id : null };
            var detail = new List<string>();
            r.Expected = Expected(p, detail);
            r.HadViolation = r.Expected != Disposition.Pass;
            if (p.Bag != null) foreach (var it in p.Bag.Items) if (it.item != null && it.item.IsViolation && !r.Categories.Contains(it.item.category)) r.Categories.Add(it.item.category);
            var chosen = ToDisposition(decision);
            r.Correct = chosen == r.Expected;

            if (r.Correct)
            {
                r.Points += r.HadViolation ? c.correctViolation : c.correctPass;
                r.Reasons.Add(r.HadViolation ? $"正しい処理です（{RuleSet.Name(r.Expected)}）。" : "違反の無い乗客を正しく通しました。");
            }
            else if (!r.HadViolation)
            {
                r.Wrongful = true;
                r.Points += c.wrongfulStop;
                r.Reasons.Add($"この乗客の荷物に問題はありませんでした。不当に止めています（正しくは{RuleSet.Name(r.Expected)}）。");
            }
            else if (chosen == Disposition.Pass)
            {
                r.Missed = true;
                r.Points += c.missedViolation;
                r.Reasons.Add($"違反品を見逃しました（正しくは{RuleSet.Name(r.Expected)}）。");
            }
            else if (chosen < r.Expected)
            {
                r.Points += c.tooLenient;
                r.Reasons.Add($"処理が軽すぎます（正しくは{RuleSet.Name(r.Expected)}）。");
            }
            else
            {
                r.Points += c.tooStrict;
                r.Reasons.Add($"処理が重すぎます（正しくは{RuleSet.Name(r.Expected)}）。");
            }

            var bag = p.Bag;
            if (bag != null)
            {
                if (bag.Scan != ScanState.Complete && !bag.SecondaryDone)
                {
                    r.Points += c.notInspected;
                    r.NotInspected = true;
                    r.Reasons.Add($"X線検査も二次検査もせずに判定しました（{c.notInspected}）。");
                }
                if ((bag.SecondaryDone || bag.SecondaryRequested) && !r.HadViolation)
                {
                    r.Points += c.unnecessarySecondary;
                    r.Reasons.Add($"必要の無い二次検査でした（{c.unnecessarySecondary}）。");
                }
                if (bag.SecondaryDone && r.HadViolation && r.Correct)
                {
                    bool all = true;
                    for (int i = 0; i < bag.Items.Count; i++)
                        if (bag.Items[i].item != null && bag.Items[i].item.IsViolation && !bag.SecondaryFlags.Contains(i)) all = false;
                    if (all)
                    {
                        r.Points += c.secondaryFoundBonus;
                        r.Reasons.Add($"二次検査で違反品をすべて特定しました（+{c.secondaryFoundBonus}）。");
                    }
                }
            }
            // 検査の速さ（仕様書 8-1：効率的な検査・検査の遅延）
            if (dutyTime > 0f)
            {
                if (r.Correct && r.Duration <= c.fastThreshold) { r.Points += c.fastBonus; r.Reasons.Add($"すばやい検査でした（+{c.fastBonus}）。"); }
                else if (r.Duration > c.slowThreshold) { r.Points += c.slowPenalty; r.Reasons.Add($"検査に時間がかかりすぎました（{c.slowPenalty}）。"); }
            }
            Evaluate(p, r);
            r.ExpectedSet.AddRange(ExpectedSet(p));
            r.ChosenSet.Add(chosen);
            if (extra != null)
            {
                foreach (var e in extra) { var de = ToDisposition(e); if (de > Disposition.Pass && !r.ChosenSet.Contains(de)) r.ChosenSet.Add(de); }
                r.ChosenSet.Sort((a, b) => b.CompareTo(a));
                if (r.Correct && r.ExpectedSet.Count > 1)
                {
                    foreach (var d in r.ExpectedSet.Where(d => d != r.Expected))
                        if (r.ChosenSet.Contains(d)) { r.Points += 15; r.Reasons.Add($"ほかの違反品の処理（{RuleSet.Name(d)}）も正しく選びました（+15）。"); }
                        else { r.Points -= 15; r.Reasons.Add($"ほかの違反品には「{RuleSet.Name(d)}」も必要でした（−15）。"); }
                }
                foreach (var d in r.ChosenSet.Where(d => d != chosen && !r.ExpectedSet.Contains(d)))
                { r.Points -= 15; r.Reasons.Add($"必要の無い処理（{RuleSet.Name(d)}）も選んでいます（−15）。"); }
            }
            if (r.Correct && decision == Decision.Security && StaffManager.Instance != null && StaffManager.Instance.IsHired(StaffManager.Guard))
            {
                r.Points += 20;
                r.Reasons.Add("警備員がスムーズに引き継ぎました（+20）。");
            }
            if (detail.Count > 0) { r.Reasons.Add("【荷物の違反品】"); r.Reasons.AddRange(detail); }
            p.Result = r;
            log.Add(r);
            Judged?.Invoke(p, r);
            return r;
        }
    }
}
