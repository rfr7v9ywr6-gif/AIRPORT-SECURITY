using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 大型貨物検査（仕様書 Phase 6）。大型貨物検査エリアで、木箱の貨物を大型X線ゲートに通して検査する。
    /// 貨物には荷主と貨物の申告（品名・申告書）がある。判定は貨物検査端末で行い、乗客と同じ規則・採点を使う。
    /// </summary>
    public class CargoManager : MonoBehaviour
    {
        public static CargoManager Instance { get; private set; }

        [SerializeField] ConveyorBelt belt;
        [SerializeField] XRayMachine machine;
        [SerializeField] Transform spawnPoint;
        [SerializeField] List<string> templateIds = new List<string> { "cargo_general", "cargo_electronics", "cargo_fruit", "cargo_meat", "cargo_counterfeit", "cargo_ivory", "cargo_drugs" };
        [SerializeField] List<string> consignees = new List<string> { "サクラ物産", "ブルーオーシャン商事", "ノースゲート貿易", "グローバルリンク通商", "ミナト交易", "アトラス・インポート", "ひまわり商会" };
        [SerializeField] Vector2 spawnInterval = new Vector2(10f, 16f);

        readonly List<(Baggage crate, PassengerData owner)> crates = new List<(Baggage, PassengerData)>();
        readonly System.Random rng = new System.Random(808);
        float nextSpawn;
        bool running;
        int maxDifficulty = 5;

        public int Quota { get; private set; }
        /// <summary>まだ判定していない貨物の数</summary>
        public int Pending => crates.Count(c => c.owner.Result == null);
        public IReadOnlyList<(Baggage crate, PassengerData owner)> Crates => crates;
        public XRayMachine Machine => machine;
        public ConveyorBelt Belt => belt;

        public event Action<Baggage> CrateSpawned;

        public void Setup(ConveyorBelt b, XRayMachine m, Transform spawn) { belt = b; machine = m; spawnPoint = spawn; }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void BeginShift(MissionData m)
        {
            Quota = m.passengerCount;
            maxDifficulty = m.maxDifficulty;
            running = true;
            nextSpawn = Time.time + 1f;
        }

        /// <summary>勤務の終わり：残った貨物を片付け、対応できなかった数を返す</summary>
        public int EndShift()
        {
            if (!running) return 0;
            running = false;
            int left = Quota + Pending;
            foreach (var c in crates) if (c.crate != null) BaggageManager.Instance?.Remove(c.crate);
            crates.Clear();
            Quota = 0;
            return left;
        }

        void Update()
        {
            crates.RemoveAll(c => c.crate == null && c.owner.Result != null);
            if (!running || Quota <= 0 || Time.time < nextSpawn || spawnPoint == null) return;
            if (!SpotClear()) return;
            Spawn();
        }

        static readonly Collider[] buffer = new Collider[8];
        bool SpotClear()
        {
            var size = BagSpec.Size(BagType.Crate) / 100f;
            int n = Physics.OverlapBoxNonAlloc(spawnPoint.position + Vector3.up * (size.z / 2f + 0.05f), new Vector3(size.y / 2f, size.z / 2f - 0.05f, size.x / 2f + 0.1f), buffer, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return n == 0;
        }

        /// <summary>貨物を1つ作ってコンベアに置く</summary>
        public Baggage Spawn(string templateId = null)
        {
            var bc = BaggageManager.Instance.Catalog;
            var options = templateIds.Select(bc.FindTemplate).Where(t => t != null && t.difficulty <= maxDifficulty).ToList();
            if (options.Count == 0) options = templateIds.Select(bc.FindTemplate).Where(t => t != null).ToList();
            var tpl = templateId != null ? bc.FindTemplate(templateId) : options[rng.Next(options.Count)];
            bool bad = tpl.requiredItems.Any(i => i.IsViolation);
            var def = new PassengerCatalog.TypeDef
            {
                type = PassengerType.Business, label = "荷主",
                honesty = bad ? (rng.NextDouble() < 0.6 ? Honesty.Smuggler : Honesty.Forgetful) : Honesty.Honest,
            };
            def.purposes.Add("輸入貨物");
            var owner = PassengerGenerator.Create(PassengerManager.Instance.Catalog, def, tpl, rng);
            owner.Name = consignees[rng.Next(consignees.Count)];
            owner.IsCargo = true;
            owner.Bag.Owner = owner.Name + "（荷主）";
            owner.SpawnTime = GameManager.Instance != null ? GameManager.Instance.ElapsedOnDuty : 0f;
            var crate = BaggageManager.Instance.Spawn(owner.Bag, spawnPoint.position, Quaternion.identity);
            crates.Add((crate, owner));
            Quota--;
            nextSpawn = Time.time + Mathf.Lerp(spawnInterval.x, spawnInterval.y, (float)rng.NextDouble());
            CrateSpawned?.Invoke(crate);
            return crate;
        }

        /// <summary>貨物の最終判断（追加検査なら開披検査の画面を開く）</summary>
        public JudgmentResult Resolve(PassengerData owner, Decision decision)
        {
            var entry = crates.Find(c => c.owner == owner);
            var gm = GameManager.Instance;
            if (decision == Decision.AdditionalInspection)
            {
                owner.Bag.SecondaryRequested = true;
                if (entry.crate != null) { gm.CloseOverlay(); gm.OpenInspection(entry.crate); }
                return null;
            }
            var r = JudgmentManager.Instance.Judge(owner, decision, gm != null ? gm.ElapsedOnDuty : 0f);
            if (entry.crate != null) BaggageManager.Instance?.Remove(entry.crate);
            AudioManager.Play(Sfx.Stamp, 0.8f);
            AudioManager.Play(r.Correct ? Sfx.Correct : Sfx.Wrong);
            gm?.Notify($"貨物（{owner.Name}）：{JudgmentManager.Name(decision)}　{(r.Correct ? "正しい判断" : "誤った判断")}（{r.Points:+#;-#;0} pt）");
            return r;
        }
    }
}
