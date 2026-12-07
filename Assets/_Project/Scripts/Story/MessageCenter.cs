using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 警察・上司・専門職員からの連絡（仕様書 6）。届いた連絡はセーブに残り、CASE FILE でいつでも読み返せる。
    /// 勤務中は少し時間をおいて届く（重要な連絡は通知とともに）。
    /// </summary>
    public class MessageCenter : MonoBehaviour
    {
        public static MessageCenter Instance { get; private set; }
        public event Action<SaveData.MessageRecord> Received;

        readonly List<(string id, float at)> queue = new List<(string, float)>();

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        static SaveData Data => ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;
        public IReadOnlyList<SaveData.MessageRecord> All => Data != null ? Data.messages : (IReadOnlyList<SaveData.MessageRecord>)Array.Empty<SaveData.MessageRecord>();
        public int Unread => Data == null ? 0 : Data.messages.Count(m => !m.read);
        public bool Has(string id) => Data != null && Data.messages.Exists(m => m.id == id);
        public bool Pending(string id) => queue.Exists(q => q.id == id);

        /// <summary>連絡を送る（delay 秒後に届く。既に届いた・予定にある連絡は送らない）</summary>
        public void Send(string id, float delay = 0f)
        {
            if (string.IsNullOrEmpty(id) || Has(id) || Pending(id) || StoryCatalog.FindMessage(id) == null) return;
            if (delay <= 0f) Deliver(id);
            else queue.Add((id, Time.time + delay));
        }

        void Update()
        {
            for (int i = queue.Count - 1; i >= 0; i--)
                if (Time.time >= queue[i].at) { var id = queue[i].id; queue.RemoveAt(i); Deliver(id); }
        }

        /// <summary>予定の連絡をすぐに届ける（勤務の終わり・テスト）</summary>
        public void Flush() { foreach (var q in queue.ToList()) Deliver(q.id); queue.Clear(); }

        void Deliver(string id)
        {
            var d = Data;
            var m = StoryCatalog.FindMessage(id);
            if (d == null || m == null || Has(id)) return;
            var rec = new SaveData.MessageRecord { id = id, sender = m.Sender, title = m.Title, body = m.Body, tier = m.Tier, receivedAt = DateTime.Now.ToString("HH:mm") };
            d.messages.Add(rec);
            // 警察からの捜査情報は証拠としても残す
            if (m.Tier >= 2 && EvidenceManager.Instance != null && !d.evidence.Exists(e => e.id == "PI-" + id))
                d.evidence.Add(new SaveData.EvidenceRecord { id = "PI-" + id, name = m.Title, description = m.Body, category = EvidenceCategory.Police, importance = m.Tier, caseId = "POLICE", foundAt = rec.receivedAt, isNew = true });
            AudioManager.Play(Sfx.PaChime, 0.7f);
            GameManager.Instance?.Notify($"{m.Sender}から連絡が届きました：{m.Title}（C キー：CASE FILE）");
            Received?.Invoke(rec);
        }

        public void MarkRead(string id) { var m = Data?.messages.Find(x => x.id == id); if (m != null) m.read = true; }

        public static string TierName(int t) => t switch { 1 => "注意喚起", 2 => "捜査情報", 3 => "重要情報", _ => "業務連絡" };
    }
}
