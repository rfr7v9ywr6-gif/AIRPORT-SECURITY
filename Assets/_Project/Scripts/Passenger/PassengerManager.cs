using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity
{
    /// <summary>
    /// 乗客の登場と流れ（仕様書 5・Phase 3）。一定の間隔で乗客を出し、列・ゲート・判定待ちの場所の順番を管理する。
    /// 最終判断を受けて、荷物を片付け、乗客を退出させる。勤務ごとの人数や混雑は Phase 4・6 で調整する。
    /// </summary>
    public class PassengerManager : MonoBehaviour
    {
        public static PassengerManager Instance { get; private set; }
        /// <summary>自動テストで乗客を自動で出さないようにする</summary>
        public static bool SuppressAutoSpawn;
        /// <summary>
        /// 1人ずつ検査する：乗客は続けて到着して列で待つが、荷物をベルトに置けるのは前の乗客の対応が終わってから
        /// （テストで同時に検査させるときは false）
        /// </summary>
        public static bool OneAtATime = true;
        [Tooltip("前の乗客の対応が終わってから、列の先頭の乗客が荷物を置き始めるまでの時間（秒）")] [SerializeField] float nextGap = 1.5f;
        [Tooltip("1人ずつ検査するとき、列で待たせておく人数の上限")] [SerializeField] int queueTarget = 3;
        float lastFinished = -100f;

        /// <summary>荷物を置いてから判定が終わるまでの、対応中の乗客（列で待っている人・退出中・第2レーンは数えない）</summary>
        public int InspectingCount { get { int n = 0; foreach (var p in passengers) if (p != null && p.State > PassengerState.Queue && p.State < PassengerState.Leaving && p.State != PassengerState.Lane2) n++; return n; } }
        /// <summary>列で順番を待っている乗客の数</summary>
        public int QueueCount => queue.Count;

        /// <summary>レーン1でまだ対応が終わっていない乗客の数（退出中・第2レーンは数えない）</summary>
        public int LaneActive { get { int n = 0; foreach (var p in passengers) if (p != null && p.State < PassengerState.Leaving) n++; return n; } }

        [SerializeField] PassengerCatalog catalog;
        [Tooltip("同時にいる乗客の上限")] [SerializeField] int maxPassengers = 4;
        [Tooltip("次の乗客が来るまでの時間（秒）")] [SerializeField] Vector2 spawnInterval = new Vector2(18f, 30f);
        [Tooltip("勤務開始から最初の乗客までの時間（秒）")] [SerializeField] float firstDelay = 4f;
        public float FirstDelay { get => firstDelay; set => firstDelay = value; }
        [SerializeField] int seed = 777;

        readonly List<Passenger> passengers = new List<Passenger>();
        readonly List<Passenger> queue = new List<Passenger>();
        Passenger[] waiting;
        Passenger gateUser;
        System.Random rng;
        float nextSpawn = -1f;
        bool running;
        MissionData mission;
        int difficulty = 5;

        /// <summary>この勤務で、まだ来ていない乗客の数</summary>
        public int Quota { get; private set; }
        public bool InShift => running;
        /// <summary>検査レーンの強化で増える、同時に来る乗客の数</summary>
        public int ConcurrentBonus { get; set; }
        /// <summary>動作確認用：乗客を出す仕組みの内部状態</summary>
        public string DebugState => $"running={running} quota={Quota} 次まで={nextSpawn - Time.time:0.0}秒 同時={ActiveCount}/{maxPassengers} 列={queue.Count}（{string.Join(",", queue.Select(q => q == null ? "null" : q.Data.Name + ":" + q.State))}） burst={burst} suppress={SuppressAutoSpawn} 上書き={(NextOverride != null)}";
        int burst;

        /// <summary>この勤務で来る乗客を増やす（混雑イベント）</summary>
        public void AddQuota(int n) { if (running) Quota += n; }

        /// <summary>次の n 人を間隔を空けずに出す（混雑イベント）</summary>
        public void Burst(int n) { burst += n; nextSpawn = Time.time; }

        /// <summary>次に来る乗客を指定する（チュートリアルなど。1回使うと消える）</summary>
        public Func<PassengerData> NextOverride { get; set; }

        /// <summary>タイプと荷物の検査データを指定して乗客を作る</summary>
        public PassengerData CreateFromTemplate(PassengerType type, string templateId)
        {
            var def = catalog.Find(type);
            var t = BaggageManager.Instance != null ? BaggageManager.Instance.Catalog.FindTemplate(templateId) : null;
            return def != null && t != null ? PassengerGenerator.Create(catalog, def, t, rng) : Generate(type);
        }

        public event Action<Passenger> Spawned;

        public PassengerCatalog Catalog => catalog;
        public IReadOnlyList<Passenger> Passengers => passengers;
        public int ActiveCount { get { int n = 0; foreach (var p in passengers) if (p != null && p.State < PassengerState.Leaving) n++; return n; } }
        public int MaxPassengers { get => maxPassengers; set => maxPassengers = value; }
        public System.Random Rng => rng;

        public void Setup(PassengerCatalog c) => catalog = c;

        void Awake()
        {
            Instance = this;
            rng = new System.Random(seed);
            PassengerGenerator.ResetCounter();
            waiting = new Passenger[L.WaitingSlots.Length];
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>勤務を始める：ミッションに合わせて乗客の数・種類・間隔を決める</summary>
        public void BeginShift(MissionData m)
        {
            mission = m;
            burst = 0;
            // くり返し遊べる勤務は、ランクが上がるほど荷物が難しくなる
            int rank = ProgressManager.Instance != null ? ProgressManager.Instance.Rank : 0;
            difficulty = m.repeatable ? Mathf.Clamp(Mathf.Min(m.maxDifficulty, 2) + rank, 1, 5) : m.maxDifficulty;
            Quota = m.passengerCount;
            maxPassengers = m.maxConcurrent + ConcurrentBonus;
            spawnInterval = m.spawnInterval;
            running = true;
            nextSpawn = Time.time + firstDelay;
        }

        public void EndShift()
        {
            running = false;
            Quota = 0;
            mission = null;
        }

        void Update()
        {
            if (!running || SuppressAutoSpawn || catalog == null || Quota <= 0) return;
            var gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Paused) return;
            // 1人ずつ検査：乗客は続けて到着して列で待つ（列は queueTarget 人まで）。検査は列の先頭から1人ずつ
            if (OneAtATime)
            {
                if (Time.time < nextSpawn || queue.Count >= Mathf.Min(queueTarget, L.QueueSlots.Length)) return;
            }
            else if (Time.time < nextSpawn || ActiveCount >= maxPassengers + (burst > 0 ? 2 : 0) || queue.Count >= L.QueueSlots.Length) return;
            PassengerData next = null;
            if (NextOverride != null) { next = NextOverride(); NextOverride = null; }
            var spawned = Spawn(next ?? Generate());
            // 第2レーン（一般検査員）に回す乗客
            if (next == null && StaffManager.Instance != null && StaffManager.Instance.RouteToLane2(rng)) spawned.SendToLane2();
            Quota--;
            if (OneAtATime) { burst = 0; nextSpawn = Time.time + Mathf.Max(6f, 0.6f * Mathf.Lerp(spawnInterval.x, spawnInterval.y, (float)rng.NextDouble())); }
            else if (burst > 0) { burst--; nextSpawn = Time.time + 1.2f; }
            else nextSpawn = Time.time + Mathf.Lerp(spawnInterval.x, spawnInterval.y, (float)rng.NextDouble());
        }

        /// <summary>乗客を作る（勤務中はミッションの種類・難易度に合わせる）</summary>
        public PassengerData Generate(PassengerType? type = null)
        {
            var d = PassengerGenerator.Generate(catalog, rng, type, mission != null ? mission.typeWeights : null, mission != null ? difficulty : 5);
            // 勤務で来る乗客には、隠匿・書類・渡航情報の特徴を付ける（テストで直接作る乗客は変えない）
            if (mission != null) Concealer.Enrich(d, rng, ConcealChance(mission), DocChance(mission), mission.storyChapter);
            return d;
        }

        /// <summary>違反品を隠す割合（初級ではほとんど隠さない。物語が進むほど巧妙になる）</summary>
        public static float ConcealChance(MissionData m)
        {
            if (m.storyChapter > 0) return 0.35f + 0.1f * m.storyChapter;
            int rank = ProgressManager.Instance != null ? ProgressManager.Instance.Rank : 0;
            return m.tier switch
            {
                MissionTier.Beginner => m.repeatable ? Mathf.Min(0.5f, 0.12f * rank) : 0f,
                MissionTier.Intermediate => 0.3f,
                _ => 0.5f,
            };
        }

        public static float DocChance(MissionData m) => m.storyChapter > 0 ? 0.6f : m.tier == MissionTier.Beginner && !m.repeatable ? 0f : 0.4f;

        public Passenger Spawn(PassengerData data)
        {
            var go = new GameObject("Passenger_" + data.Id);
            go.transform.SetPositionAndRotation(L.PassengerSpawn, Quaternion.identity);
            var p = go.AddComponent<Passenger>();
            data.SpawnTime = GameManager.Instance != null ? GameManager.Instance.ElapsedOnDuty : 0f;
            if (mission != null && !string.IsNullOrEmpty(mission.destinationName)) data.Destination = mission.destinationName;
            p.Init(data, catalog);
            passengers.Add(p);
            queue.Add(p);
            Spawned?.Invoke(p);
            return p;
        }

        // ---------- 列 ----------

        public int QueueIndex(Passenger p) => queue.IndexOf(p);

        public Vector3 QueuePosition(int idx)
        {
            if (idx < 0) idx = 0;
            if (idx < L.QueueSlots.Length) return L.QueueSlots[idx];
            return L.QueueSlots[L.QueueSlots.Length - 1] + new Vector3(0, 0, -0.9f * (idx - L.QueueSlots.Length + 1));
        }

        static readonly Collider[] buffer = new Collider[16];

        /// <summary>列の先頭で、ベルトの置き場所が空いているか</summary>
        public bool CanDropBag(Passenger p) => DropBlocker(p) == null;

        /// <summary>荷物を置けない理由（置けるなら null）。動作確認用</summary>
        public string DropBlocker(Passenger p)
        {
            if (QueueIndex(p) != 0) return "列の先頭ではない";
            // 1人ずつ検査：前の乗客の対応（判定・二次検査・別室）が終わり、少し間をおいてから
            if (OneAtATime && InspectingCount > 0) return "前の乗客の対応中";
            if (OneAtATime && Time.time - lastFinished < nextGap) return $"前の乗客の判定から {Time.time - lastFinished:0.0} 秒";
            float len = p.Data.Bag.SizeCm.x / 100f;
            var center = new Vector3(L.Lane1X, L.BeltTop + 0.15f, L.BagDropZ);
            int n = Physics.OverlapBoxNonAlloc(center, new Vector3(0.24f, 0.12f, len / 2f + 0.05f), buffer, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return n == 0 ? null : "置き場所がふさがっている：" + buffer[0].name;
        }

        public void DropBag(Passenger p)
        {
            if (p.BagObject != null || BaggageManager.Instance == null) return;
            var pos = new Vector3(L.Lane1X, L.BeltTop + 0.003f, L.BagDropZ);
            p.BagObject = BaggageManager.Instance.Spawn(p.Data.Bag, pos, Quaternion.identity);
            AudioManager.PlayAt(Sfx.BagPlace, pos);
            queue.Remove(p);
        }

        public void LeaveQueueIfNeeded(Passenger p) => queue.Remove(p);

        // ---------- ゲート・待機場所 ----------

        public bool TryEnterGate(Passenger p)
        {
            if (gateUser != null && gateUser != p && gateUser.State == PassengerState.ThroughGate) return false;
            gateUser = p;
            return true;
        }

        public void LeaveGate(Passenger p) { if (gateUser == p) gateUser = null; }

        public int ClaimWaitingSlot(Passenger p)
        {
            for (int i = 0; i < waiting.Length; i++) if (waiting[i] == p) return i;
            for (int i = 0; i < waiting.Length; i++)
                if (waiting[i] == null) { waiting[i] = p; return i; }
            return -1;
        }

        public void ReleaseWaitingSlot(Passenger p)
        {
            for (int i = 0; i < waiting.Length; i++) if (waiting[i] == p) waiting[i] = null;
        }

        public void Remove(Passenger p)
        {
            ReleaseWaitingSlot(p);
            LeaveGate(p);
            queue.Remove(p);
            passengers.Remove(p);
            if (p != null) Destroy(p.gameObject);
        }

        // ---------- 判定 ----------

        /// <summary>
        /// 最終判断を実行する。追加検査なら二次検査室の前で待たせ、それ以外は採点して荷物を片付け、乗客を退出させる。
        /// </summary>
        public JudgmentResult Resolve(Passenger p, Decision decision, IList<Decision> extra = null)
        {
            var gm = GameManager.Instance;
            if (decision == Decision.Interview)
            {
                p.Data.InterviewRequested = true;
                p.GoToInterview();
                gm?.Notify($"{p.Data.Name} さんを別室（二次検査室の北）へ案内しました。別室で座って詳しく話を聞けます");
                return null;
            }
            if (decision == Decision.AdditionalInspection)
            {
                p.Data.Bag.SecondaryRequested = true;
                p.GoToSecondary();
                gm?.Notify($"{p.Data.Name} さんを二次検査室の中へ案内しました。荷物は係員が検査台へ運びます（自分で運ぶこともできます）");
                return null;
            }
            var result = JudgmentManager.Instance.Judge(p.Data, decision, gm != null ? gm.ElapsedOnDuty : 0f, extra);
            // 荷物を片付ける（手に持っていれば手放す）
            var bag = p.BagObject;
            if (bag != null)
            {
                var carry = gm != null && gm.Interaction != null ? gm.Interaction.Carry : null;
                if (carry != null && carry.Held == bag) carry.Release();
                BaggageManager.Instance?.Remove(bag);
            }
            p.Leave(decision);
            p.Body?.React(decision == Decision.Pass); // 通されたら安心、止められたら肩を落とす
            lastFinished = Time.time;
            AudioManager.Play(Sfx.Stamp, 0.8f);
            AudioManager.Play(result.Correct ? Sfx.Correct : Sfx.Wrong);
            gm?.Notify($"{p.Data.Name} さん：{result.ChosenName}　{(result.Correct ? "正しい判断" : "誤った判断")}（{result.Points:+#;-#;0} pt）");
            return result;
        }
    }
}
