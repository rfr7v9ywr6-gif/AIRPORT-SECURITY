using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 税関検査マニュアルの進行。項目はミッションの解放や勤務中の発見で増え、増えたら通知する。
    /// 勤務中に判定した違反品は「発見記録」として残り、後から復習できる。
    /// 表示する国・地域の規則は、勤務中ならそのミッションの国、それ以外は標準（日本）。
    /// </summary>
    public class ManualManager : MonoBehaviour
    {
        public static ManualManager Instance { get; private set; }

        [SerializeField] ManualCatalog catalog;
        [SerializeField] RuleSet defaultCountry;

        public ManualCatalog Catalog => catalog;
        public RuleSet DefaultCountry => defaultCountry;
        /// <summary>担当している国・地域</summary>
        public RuleSet CurrentCountry
        {
            get
            {
                var sm = ShiftManager.Instance;
                return sm != null && sm.OnDuty && sm.Mission != null && sm.Mission.ruleSet != null ? sm.Mission.ruleSet : defaultCountry;
            }
        }
        /// <summary>最後に開いた項目（チュートリアルで使う）</summary>
        public string LastViewed { get; private set; }

        public event Action Changed;
        public event Action<List<ManualCatalog.Entry>> EntriesUnlocked;

        public void Setup(ManualCatalog c, RuleSet def) { catalog = c; defaultCountry = def; }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var pg = ProgressManager.Instance;
            if (pg != null) { pg.GameStarted += () => SyncUnlocks(false); pg.Changed += () => SyncUnlocks(true); }
            if (JudgmentManager.Instance != null) JudgmentManager.Instance.Judged += OnJudged;
            SyncUnlocks(false);
        }

        static SaveData Data => ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;

        public bool IsUnlocked(ManualCatalog.Entry e) => e != null && Data != null && Data.manualUnlocked.Contains(e.id);
        public bool IsNew(ManualCatalog.Entry e) => IsUnlocked(e) && !Data.manualSeen.Contains(e.id);
        public int NewCount => catalog.entries.Count(IsNew);
        public int Discoveries(ManualCatalog.Entry e) { var c = Data?.discoveries.Find(x => x.id == e.id); return c != null ? c.count : 0; }

        /// <summary>ミッションの解放に合わせて項目を解放する</summary>
        public void SyncUnlocks(bool notify)
        {
            if (Data == null || catalog == null) return;
            var added = new List<ManualCatalog.Entry>();
            foreach (var e in catalog.entries)
                if (!IsUnlocked(e) && (string.IsNullOrEmpty(e.unlockMission) || Data.unlockedMissions.Contains(e.unlockMission)))
                    added.Add(e);
            Unlock(added, notify, null);
        }

        void Unlock(List<ManualCatalog.Entry> added, bool notify, string reason)
        {
            if (added.Count == 0) return;
            var before = new HashSet<ManualCategory>(catalog.entries.Where(IsUnlocked).Select(e => e.category));
            foreach (var e in added) Data.manualUnlocked.Add(e.id);
            if (notify)
            {
                var newCats = added.Select(e => e.category).Distinct().Where(c => !before.Contains(c)).ToList();
                string head = reason ?? "検査マニュアルに新しい情報が追加されました";
                string names = string.Join("・", added.Take(2).Select(e => e.subcategory)) + (added.Count > 2 ? $" ほか{added.Count - 2}件" : "");
                string cat = newCats.Count > 0 ? $"（新しいカテゴリー：{string.Join("・", newCats.Select(ManualCatalog.CategoryName))}）" : "";
                GameManager.Instance?.Notify($"{head}：{names}{cat}（Hキーで確認）");
                AudioManager.Play(Sfx.Notify);
            }
            EntriesUnlocked?.Invoke(added);
            Changed?.Invoke();
        }

        void OnJudged(PassengerData p, JudgmentResult r)
        {
            if (r.Staff || p.Bag == null) return;
            foreach (var item in p.Bag.Items.Select(x => x.item).Where(i => i != null && i.IsViolation).Distinct()) RecordDiscovery(item);
        }

        /// <summary>勤務中に見つけた違反品を記録する（まだ載っていなければマニュアルに追加する）</summary>
        public void RecordDiscovery(ItemData item)
        {
            var e = catalog.ForItem(item);
            if (e == null || Data == null) return;
            var c = Data.discoveries.Find(x => x.id == e.id);
            if (c == null) { c = new SaveData.CountEntry { id = e.id }; Data.discoveries.Add(c); }
            c.count++;
            if (!IsUnlocked(e)) Unlock(new List<ManualCatalog.Entry> { e }, true, $"勤務中に見つけた「{e.subcategory}」がマニュアルに追加されました");
            Changed?.Invoke();
        }

        public void MarkSeen(ManualCatalog.Entry e)
        {
            if (e == null || Data == null) return;
            LastViewed = e.id;
            if (IsUnlocked(e) && !Data.manualSeen.Contains(e.id)) { Data.manualSeen.Add(e.id); Changed?.Invoke(); }
        }

        public void SaveProgress() => ProgressManager.Instance?.Save();

        /// <summary>この国での判定</summary>
        public ManualStatus Status(ManualCatalog.Entry e, RuleSet country)
        {
            if (country != null && country.TryGetManualRule(e.id, out var r)) return r.status;
            var item = e.items.FirstOrDefault();
            if (item == null) return ManualStatus.Allowed;
            return item.defaultRule switch { ItemRule.Allowed => ManualStatus.Allowed, ItemRule.DeclareRequired => ManualStatus.Conditional, _ => ManualStatus.Prohibited };
        }

        public string Note(ManualCatalog.Entry e, RuleSet country, out bool gameOnly)
        {
            gameOnly = false;
            if (country != null && country.TryGetManualRule(e.id, out var r)) { gameOnly = r.gameOnly; if (!string.IsNullOrEmpty(r.note)) return r.note; }
            return Status(e, country) switch { ManualStatus.Allowed => "持ち込みに問題はありません", ManualStatus.Conditional => "申告と検査が必要です", _ => "持ち込みはできません" };
        }

        /// <summary>名前・小分類・別名・アイテム名で探す（大文字小文字・ひらがなカタカナは区別しない）</summary>
        public List<ManualCatalog.Entry> Search(string query, ManualCategory? category, bool discoveredOnly)
        {
            string q = Normalize(query);
            return catalog.entries.Where(e =>
            {
                if (category.HasValue && e.category != category.Value) return false;
                if (discoveredOnly && Discoveries(e) == 0) return false;
                if (string.IsNullOrEmpty(q)) return true;
                if (!IsUnlocked(e)) return false;
                string hay = Normalize(e.title + " " + e.subcategory + " " + e.keywords + " " + string.Join(" ", e.items.Where(i => i != null).Select(i => i.displayName)));
                return hay.Contains(q);
            }).ToList();
        }

        /// <summary>カタカナをひらがなに、英字を小文字にそろえる</summary>
        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var chars = s.Trim().ToLowerInvariant().ToCharArray();
            for (int i = 0; i < chars.Length; i++) if (chars[i] >= 'ァ' && chars[i] <= 'ヶ') chars[i] = (char)(chars[i] - 0x60);
            return new string(chars);
        }
    }
}
