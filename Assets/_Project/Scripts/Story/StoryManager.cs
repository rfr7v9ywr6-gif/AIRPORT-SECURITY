using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// メインストーリー「OPERATION: BLACK NETWORK」の進行（全5章）。
    /// ストーリーの勤務（MissionData.storyChapter）を順に担当し、通常の乗客にまじって来る事件の乗客を検査する。
    /// 正しく処理する・隠された物を見つけると証拠が CASE FILE に登録され、警察から連絡が届く。
    /// 重要な事件を見逃した勤務は1回だけやり直せる（2回目は先へ進む：進行不能にしない）。結末は集めた証拠と最終作戦で決まる。
    /// </summary>
    public class StoryManager : MonoBehaviour
    {
        public const string TrainingMission = "m01_training";
        public static StoryManager Instance { get; private set; }

        readonly List<StoryCase> pending = new List<StoryCase>();
        int spawnedThisShift;
        bool storyShift;

        /// <summary>最終作戦が終わり、エンディングを見せる（結果画面を閉じたあと）</summary>
        public string PendingEnding { get; set; }
        public event Action Changed;

        static SaveData D => ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;
        public int Chapter => D != null ? Mathf.Clamp(D.storyChapter, 1, 6) : 1;
        public bool Completed => D != null && D.storyChapter > 5;
        public ChapterDef ChapterInfo => StoryCatalog.Chapter(Mathf.Min(Chapter, 5));

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var sm = ShiftManager.Instance;
            if (sm != null) { sm.ShiftStarted += OnShiftStarted; sm.ShiftEnded += OnShiftEnded; }
            if (PassengerManager.Instance != null) PassengerManager.Instance.Spawned += p => { if (storyShift) spawnedThisShift++; };
            if (JudgmentManager.Instance != null) JudgmentManager.Instance.Judged += OnJudged;
        }

        // ---------- 解放 ----------

        /// <summary>ストーリーの勤務を始められるか（順番どおり。最初の勤務は研修を担当したあと）</summary>
        public static bool IsAvailable(SaveData d, MissionData m)
        {
            if (m == null || !m.IsStory) return true;
            if (d.storyChapter > 5) return false;
            if (m.storyIndex != d.storyProgress + 1) return false;
            if (m.storyIndex == 1) { var r = d.Record(TrainingMission); return r != null && r.plays > 0; }
            return true;
        }

        public MissionData CurrentMission
        {
            get
            {
                var pg = ProgressManager.Instance;
                if (pg == null || D == null) return null;
                return pg.Missions.FirstOrDefault(m => m != null && m.IsStory && m.storyIndex == D.storyProgress + 1);
            }
        }

        public bool Retrying => D != null && D.storyRetries > 0;

        /// <summary>次にやること（HUD・CASE FILE に表示）</summary>
        public string Objective
        {
            get
            {
                var d = D;
                if (d == null) return "";
                if (Completed) return $"ストーリー完結（{EndingName(d.ending)}）。通常業務を続けられます";
                var r = d.Record(TrainingMission);
                if (r == null || r.plays == 0) return "業務端末で「研修：はじめての勤務」を担当する";
                var sm = ShiftManager.Instance;
                var m = CurrentMission;
                if (sm != null && sm.OnDuty && sm.Mission != null && sm.Mission.IsStory)
                {
                    if (sm.Mission.id == "s4_2" || sm.Mission.id == "s4_3") if (!EvidenceManager.Instance.Has("EV22")) return "CASE-008：CASE FILE で取引メモと関係する証拠を関連付け、照合を依頼する";
                    if (sm.Mission.id == "s5_3") return "最終作戦：組織の印・便・書類を手がかりに、運び屋3人と「カラス」を確保する";
                    return $"{sm.Mission.title}：通常業務を続けながら、気になる乗客を調べる";
                }
                if (m == null) return "";
                if (m.storyIndex >= 9 && m.storyIndex <= 10 && EvidenceManager.Instance != null && !EvidenceManager.Instance.Has("EV22") && EvidenceManager.Instance.Has("EV16"))
                    return $"CASE FILE で証拠を照合する／業務端末で「{m.title}」を始める";
                return $"業務端末でストーリーの勤務「{m.title}」を始める" + (Retrying ? "（再調査）" : "");
            }
        }

        // ---------- 勤務 ----------

        void OnShiftStarted(MissionData m)
        {
            pending.Clear();
            spawnedThisShift = 0;
            storyShift = m != null && m.IsStory;
            if (!storyShift) return;
            pending.AddRange(StoryCatalog.CasesFor(m.id).OrderBy(c => c.SpawnAt));
            var def = StoryCatalog.FindMission(m.id);
            if (def != null && !string.IsNullOrEmpty(def.StartMessage)) MessageCenter.Instance?.Send(def.StartMessage, 2f);
            if (m.id == "s4_4") MessageCenter.Instance?.Send("G5", 5f);
            if (m.id == "s4_3" && EvidenceManager.Instance != null && !EvidenceManager.Instance.Has("EV22")) MessageCenter.Instance?.Send("P09", 20f);
            Changed?.Invoke();
        }

        void Update()
        {
            if (!storyShift || pending.Count == 0) return;
            var pm = PassengerManager.Instance;
            var sm = ShiftManager.Instance;
            if (pm == null || sm == null || !sm.OnDuty || pm.NextOverride != null || pm.Quota <= 0) return;
            var next = pending[0];
            // 指定の順番に来る（残りの人数が足りなくなったら、すぐに出す）
            if (spawnedThisShift + 1 >= next.SpawnAt || pm.Quota <= pending.Count)
            {
                pending.RemoveAt(0);
                pm.NextOverride = () => BuildPassenger(next);
            }
        }

        /// <summary>事件の乗客を作る（通常の乗客と同じデータの形）</summary>
        public static PassengerData BuildPassenger(StoryCase c)
        {
            var pm = PassengerManager.Instance;
            var cat = pm != null ? pm.Catalog : null;
            var bc = BaggageManager.Instance != null ? BaggageManager.Instance.Catalog : null;
            var def = cat != null ? cat.Find(c.Type) : null;
            var p = new PassengerData
            {
                Id = "PA-" + c.Id, Name = c.Name, Origin = c.Origin, Destination = cat != null ? cat.destination : "日本（東京）",
                Purpose = c.Purpose ?? "観光", Type = c.Type, Honesty = c.Honesty, WalkSpeed = def != null ? def.walkSpeed : 1.2f,
                AppearanceSeed = c.Seed, Case = c,
            };
            var items = new List<ItemData>();
            foreach (var ci in c.Items) { var it = bc != null ? bc.FindItem(ci.id) : null; if (it != null) items.Add(it); }
            p.Bag = BaggageGenerator.FromItems(c.Bag, items, c.Declaration, c.Seed);
            p.Bag.Owner = p.Name; p.Bag.Passenger = p;
            for (int i = 0; i < c.Items.Length && i < p.Bag.Items.Count; i++)
                if (c.Items[i].conceal != Concealment.None) Concealer.Hide(p.Bag, i, c.Items[i].conceal, c.Items[i].host);
            Documents.Fill(p, new System.Random(c.Seed));
            Documents.SetFlight(p, string.IsNullOrEmpty(c.Flight) ? p.FlightNo : c.Flight, c.Transit);
            if (!string.IsNullOrEmpty(c.BoardingFrom)) p.Boarding.From = c.BoardingFrom;
            if (!string.IsNullOrEmpty(c.Hotel)) p.Hotel = c.Hotel;
            p.StayDays = c.Stay; p.TicketStayDays = c.TicketStay > 0 ? c.TicketStay : c.Stay;
            p.Nervous = c.Nervous; p.PackedByOther = c.PackedByOther; p.AdmitsPackedByOther = c.AdmitsPacked;
            p.Bag.TagMark = c.TagMark ?? ""; p.Bag.ReinforcedBottom = c.Reinforced;
            if (c.Doc == DocIssue.Impersonation) Documents.MakeImpersonation(p, new System.Random(c.Seed));
            else if (c.Doc == DocIssue.MaidenName) Documents.MakeMaidenName(p);
            else p.DocIssue = c.Doc;
            foreach (var b in c.Body) { var it = bc != null ? bc.FindItem(b) : null; if (it != null) p.BodyItems.Add(it); }
            p.Form.FoodAnimalPlant = c.DeclFood; p.Form.CashValuables = c.DeclCash; p.Form.Prohibited = c.DeclNg; p.Form.Contents = c.Declaration;
            return p;
        }

        // ---------- 証拠 ----------

        void OnJudged(PassengerData p, JudgmentResult r)
        {
            if (r.Staff || D == null) return;
            var ev = EvidenceManager.Instance;
            if (p.Case != null)
            {
                var rec = D.Case(p.Case.Id, true);
                rec.state = r.Correct ? 1 : 2;
                if (r.Correct)
                {
                    foreach (var id in p.Case.OnJudge) ev?.AddStory(id, p);
                    // 見つけていなかった物は、引き継いだ後に警察の捜索で判明する（重要な証拠にはならない）
                    foreach (var id in p.Case.OnDiscover)
                        if (ev != null && !ev.Has(id)) { var e = ev.AddStory(id, p); if (e != null) { e.key = false; e.description += "\n（引き継ぎ後、警察の捜索で判明。検査の時点では見つけていなかった）"; } }
                    MessageCenter.Instance?.Send(p.Case.MessageOnJudge, 8f);
                }
                Changed?.Invoke();
                ProgressManager.Instance?.Save();
                return;
            }
            if (r.Correct && r.HadViolation && (r.Decision == Decision.Security || r.Decision == Decision.Agency))
            {
                ev?.AddRecord(p, r);
                // 通常業務での摘発のあと、ときどき警察から注意喚起が届く
                var mc = MessageCenter.Instance;
                if (mc != null && r.Decision == Decision.Security && UnityEngine.Random.value < 0.4f)
                {
                    string tip = r.Concealed > 0 ? (p.BodyItems.Count > 0 ? "G4" : p.Bag != null && p.Bag.Items.Any(x => x.conceal == Concealment.Shell) ? "G5" : p.Bag != null && p.Bag.Items.Any(x => x.conceal == Concealment.Lining) ? "G2" : "G1") : p.DocIssue == DocIssue.Impersonation ? "G3" : null;
                    if (tip != null) mc.Send(tip, 10f);
                }
            }
        }

        /// <summary>隠された物・身体の物を見つけたとき（開披検査・専門職員の確認）</summary>
        public void OnDiscovered(PassengerData p)
        {
            if (p == null || p.Case == null) return;
            foreach (var id in p.Case.OnDiscover) EvidenceManager.Instance?.AddStory(id, p);
        }

        /// <summary>証拠の照合が変わったとき（CASE-008：取引メモの記号）</summary>
        public void OnLinksChanged()
        {
            var ev = EvidenceManager.Instance;
            if (ev == null || ev.Has("EV22")) return;
            if (StoryCatalog.Case008Links.All(l => { var k = ev.FindLink(l.a, l.b); return k != null && k.state == 1; }))
            {
                ev.AddStory("EV22", null);
                D.Case("CASE-008", true).state = 1;
                Changed?.Invoke();
            }
        }

        void OnShiftEnded(ShiftResult r)
        {
            storyShift = false;
            pending.Clear();
            var d = D;
            if (d == null || r == null || r.Mission == null || !r.Mission.IsStory) return;
            MessageCenter.Instance?.Flush();
            var m = r.Mission;
            var def = StoryCatalog.FindMission(m.id);
            var cases = StoryCatalog.CasesFor(m.id).ToList();
            var missed = cases.Where(c => c.Key && !c.Innocent && (d.Case(c.Id) == null || d.Case(c.Id).state != 1)).ToList();
            foreach (var c in cases) d.Case(c.Id, true);
            bool final = def != null && def.Final;
            if (missed.Count > 0 && !final && d.storyRetries == 0)
            {
                d.storyRetries = 1;
                r.StoryNotes.Add($"<color=#FFB060>重要な事件（{string.Join("・", missed.Select(c => c.Id))}）を処理できませんでした。この勤務をもう一度担当して再調査できます（次は先へ進みます）。</color>");
                ProgressManager.Instance.Save();
                Changed?.Invoke();
                return;
            }
            d.storyRetries = 0;
            d.storyProgress = Mathf.Max(d.storyProgress, m.storyIndex);
            r.StoryNotes.Add($"<color=#80F29A>ストーリー：「{m.title}」を終えました。</color>");
            var next = ProgressManager.Instance.Missions.FirstOrDefault(x => x != null && x.IsStory && x.storyIndex == d.storyProgress + 1);
            if (next == null || next.storyChapter != m.storyChapter) CompleteChapter(m.storyChapter, r);
            if (final)
            {
                d.ending = ComputeEnding(d);
                d.storyChapter = 6;
                PendingEnding = d.ending;
                r.StoryNotes.Add($"<color=#FFD34D>{StoryCatalog.OperationName}　結果：{EndingName(d.ending)}</color>");
            }
            ProgressManager.Instance.Save();
            Changed?.Invoke();
        }

        static readonly int[] ChapterBonus = { 0, 300, 600, 900, 1200, 0 };

        void CompleteChapter(int ch, ShiftResult r)
        {
            var d = D;
            if (ch >= 5) return;
            d.storyChapter = ch + 1;
            r.StoryNotes.Add($"<color=#FFD34D>第{ch}章「{StoryCatalog.Chapter(ch).Title}」完了 → 第{ch + 1}章「{StoryCatalog.Chapter(ch + 1).Title}」へ</color>");
            string msg = ch switch { 1 => "M_CH1_END", 2 => "P02", 3 => "P04", 4 => "P05", _ => null };
            MessageCenter.Instance?.Send(msg);
            ProgressManager.Instance.AddStoryEvaluation(ChapterBonus[ch], r);
        }

        public static string ComputeEnding(SaveData d)
        {
            int keys = d.evidence.Count(e => e.key);
            float ratio = keys / (float)Mathf.Max(1, StoryCatalog.KeyEvidenceCount);
            bool boss = d.Case("FINAL-BOSS")?.state == 1;
            int targets = new[] { "FINAL-1", "FINAL-2", "FINAL-3" }.Count(id => d.Case(id)?.state == 1);
            bool success = boss && targets >= 2;
            if (success && ratio >= 0.7f) return "COMPLETE";
            if (success || (ratio >= 0.7f && targets >= 2)) return "PARTIAL";
            return "FAILURE";
        }

        public static string EndingName(string e) => e switch
        {
            "COMPLETE" => "COMPLETE ENDING：完全摘発",
            "PARTIAL" => "PARTIAL ENDING：部分摘発",
            "FAILURE" => "FAILURE ENDING：捜査失敗",
            _ => "未完",
        };

        /// <summary>テスト・自動操作用：章・進行を直接決める</summary>
        public void DebugSetProgress(int storyProgress, int chapter)
        {
            if (D == null) return;
            D.storyProgress = storyProgress; D.storyChapter = chapter; D.storyRetries = 0;
            D.Record(TrainingMission, true).plays = Mathf.Max(1, D.Record(TrainingMission).plays);
            Changed?.Invoke();
        }
    }
}
