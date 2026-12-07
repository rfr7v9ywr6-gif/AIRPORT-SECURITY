using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 証拠管理（CASE FILE の中身）。見つけた証拠を自動で保存・整理し、証拠どうしの関連を記録する。
    /// プレイヤーが関連付けた組は「関連の可能性」として残り、警察の照合で本当に関連していると分かったときだけ確定する。
    /// </summary>
    public class EvidenceManager : MonoBehaviour
    {
        public static EvidenceManager Instance { get; private set; }
        public event Action<SaveData.EvidenceRecord> Added;
        public event Action Changed;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        static SaveData Data => ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;
        public IReadOnlyList<SaveData.EvidenceRecord> All => Data != null ? Data.evidence : (IReadOnlyList<SaveData.EvidenceRecord>)Array.Empty<SaveData.EvidenceRecord>();
        public bool Has(string id) => Data != null && Data.evidence.Exists(e => e.id == id);
        public int NewCount => Data == null ? 0 : Data.evidence.Count(e => e.isNew);
        public int KeyCollected => Data == null ? 0 : Data.evidence.Count(e => e.key);

        static string Now()
        {
            var sm = ShiftManager.Instance;
            var pg = ProgressManager.Instance;
            string mission = sm != null && sm.Mission != null ? sm.Mission.title : "勤務外";
            return $"勤務{(pg != null ? pg.Data.shiftsPlayed + 1 : 0)}回目　{mission}　{(sm != null ? ShiftManager.FormatTime(sm.Elapsed) : "")}";
        }

        /// <summary>ストーリーの証拠を登録する（既にあれば何もしない）</summary>
        public SaveData.EvidenceRecord AddStory(string id, PassengerData p)
        {
            var d = Data;
            var def = StoryCatalog.FindEvidence(id);
            if (d == null || def == null || Has(id)) return null;
            var e = new SaveData.EvidenceRecord
            {
                id = id, name = def.Name, description = def.Desc, caseId = def.CaseId, category = def.Category, importance = def.Importance, key = def.Key,
                passengerId = p?.Id ?? "", passengerName = p?.Name ?? "", bagId = p?.Bag?.Id ?? "", flightId = p?.FlightNo ?? "", foundAt = Now(),
            };
            d.evidence.Add(e);
            Added?.Invoke(e);
            Changed?.Invoke();
            GameManager.Instance?.Notify($"CASE FILE に証拠を登録しました：{def.Name}（C キーで確認）");
            AudioManager.Play(Sfx.Correct, 0.5f);
            return e;
        }

        /// <summary>通常業務での押収（ストーリーに関係しない記録）</summary>
        public void AddRecord(PassengerData p, JudgmentResult r)
        {
            var d = Data;
            if (d == null || p == null) return;
            var items = p.Bag != null ? p.Bag.Items.Where(x => x.item != null && x.item.IsViolation).Select(x => x.item.displayName).Distinct().ToList() : new List<string>();
            items.AddRange(p.BodyItems.Select(i => i.displayName + "（身体）"));
            if (p.DocIssue == DocIssue.Impersonation) items.Add("なりすまし（他人の旅券）");
            if (items.Count == 0) return;
            int n = d.evidence.Count(e => e.caseId == "GENERAL") + 1;
            var rec = new SaveData.EvidenceRecord
            {
                id = $"REC-{n:000}", name = $"押収記録：{string.Join("・", items)}", category = EvidenceCategory.Record, importance = 1, caseId = "GENERAL",
                description = $"{p.Name}（{p.Origin}{(string.IsNullOrEmpty(p.Transit) ? "" : "・" + p.Transit + "経由")}、{p.FlightNo}便）。処理：{JudgmentManager.Name(r.Decision)}。" + (p.Bag != null && !string.IsNullOrEmpty(p.Bag.TagMark) ? $"荷物タグ：{p.Bag.TagMark}。" : ""),
                passengerId = p.Id, passengerName = p.Name, bagId = p.Bag?.Id ?? "", flightId = p.FlightNo, foundAt = Now(), isNew = false,
            };
            d.evidence.Add(rec);
            // 古い一般の記録は 40 件まで
            var general = d.evidence.Where(e => e.caseId == "GENERAL").ToList();
            if (general.Count > 40) d.evidence.Remove(general[0]);
            Changed?.Invoke();
        }

        public void MarkSeen(string id) { var e = Data?.evidence.Find(x => x.id == id); if (e != null && e.isNew) { e.isNew = false; Changed?.Invoke(); } }

        // ---------- 関連 ----------

        public SaveData.LinkRecord FindLink(string a, string b) => Data?.links.Find(l => (l.a == a && l.b == b) || (l.a == b && l.b == a));
        public IEnumerable<SaveData.LinkRecord> LinksOf(string id) => Data == null ? Enumerable.Empty<SaveData.LinkRecord>() : Data.links.Where(l => l.a == id || l.b == id);

        /// <summary>2つの証拠を「関連の可能性」として結ぶ</summary>
        public SaveData.LinkRecord Link(string a, string b)
        {
            if (Data == null || a == b || !Has(a) || !Has(b)) return null;
            var l = FindLink(a, b);
            if (l != null) return l;
            l = new SaveData.LinkRecord { a = a, b = b, state = 0 };
            Data.links.Add(l);
            Changed?.Invoke();
            return l;
        }

        public void Unlink(string a, string b) { var l = FindLink(a, b); if (l != null) { Data.links.Remove(l); Changed?.Invoke(); } }

        /// <summary>警察に照合を依頼する。本当に関連していれば確定、そうでなければ「確認できず」</summary>
        public bool Verify(string a, string b)
        {
            var l = Link(a, b);
            if (l == null) return false;
            bool ok = StoryCatalog.IsTrueLink(a, b);
            l.state = ok ? 1 : 2;
            Changed?.Invoke();
            StoryManager.Instance?.OnLinksChanged();
            ProgressManager.Instance?.Save();
            return ok;
        }

        public static string LinkStateName(int s) => s switch { 1 => "関連を確認", 2 => "照合で確認できず（関連の可能性）", _ => "関連の可能性（未確認）" };
    }
}
