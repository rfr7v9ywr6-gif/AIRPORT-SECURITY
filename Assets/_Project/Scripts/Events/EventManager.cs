using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// ランダムイベント（仕様書 13）。勤務中、ミッションの頻度に合わせて起きる。同時に起きるのは1つまでで、
    /// 間隔を空けて、通常の検査ができなくならないようにする。結果は勤務の評価ポイントに加える。
    /// ・故障：X線装置が止まる。点検パネルで再起動する（設備のレベル・設備管理室で起きにくく、早く直る）
    /// ・混雑：乗客がまとめて到着する（この勤務の人数が増える）
    /// ・トラブル：判定待ちの乗客が口論。話しかけて仲裁する（警備員がいれば自動で収まる）
    /// ・不審物：持ち主不明の荷物が置かれる。見つけて警備に通報する
    /// ・探知犬の反応：探知犬が列の乗客に強く反応する（警察犬がいるときだけ）
    /// ・監査：次の数件の判断が監査され、正しければ加点・誤れば減点
    /// ・特別検査の要請：指定の便で来た乗客を重点的に検査する（正しく処理すれば加点）
    /// </summary>
    public class EventManager : MonoBehaviour
    {
        public static EventManager Instance { get; private set; }

        [SerializeField] EventConfig config;
        [SerializeField] Transform[] suspiciousSpots;

        readonly System.Random rng = new System.Random(2027);
        float nextEvent = -1f, activeTimer;
        int auditLeft;
        Passenger troubled;
        SuspiciousBag suspicious;
        GameObject auditor;
        readonly List<EventType> forced = new List<EventType>();

        public EventConfig Config => config;
        /// <summary>いま起きているイベント（無ければ null）</summary>
        public EventType? Active { get; private set; }
        public int EventsThisShift { get; private set; }
        public int AuditLeft => auditLeft;
        public SuspiciousBag Suspicious => suspicious;
        public Passenger Troubled => troubled;

        public event Action<EventType> Started;

        public void Setup(EventConfig c, Transform[] spots) { config = c; suspiciousSpots = spots; }

        void Awake()
        {
            Instance = this;
            // 実行中は複製を使う（アセットを書き換えない）
            config = config == null ? ScriptableObject.CreateInstance<EventConfig>() : Instantiate(config);
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var sm = ShiftManager.Instance;
            if (sm != null) { sm.ShiftStarted += OnShiftStarted; sm.ShiftEnded += r => Clear(); }
            if (JudgmentManager.Instance != null) JudgmentManager.Instance.Judged += OnJudged;
        }

        void OnShiftStarted(MissionData m)
        {
            Clear();
            EventsThisShift = 0;
            forced.Clear();
            if (m != null) forced.AddRange(m.forcedEvents);
            nextEvent = config.firstDelay * (0.8f + 0.4f * (float)rng.NextDouble());
        }

        void Clear()
        {
            Active = null;
            auditLeft = 0;
            if (troubled != null && troubled.Data != null) troubled.Data.Trouble = false;
            troubled = null;
            if (suspicious != null) Destroy(suspicious.gameObject);
            suspicious = null;
            if (auditor != null) Destroy(auditor);
            var gm = GameManager.Instance;
            if (gm != null && gm.XRay != null && gm.XRay.Broken) gm.XRay.Repair();
        }

        void Update()
        {
            var sm = ShiftManager.Instance;
            var gm = GameManager.Instance;
            if (sm == null || gm == null || !sm.OnDuty) return;
            if (gm.State == GameState.Paused || gm.State == GameState.Title) return;
            float dt = Time.deltaTime;
            UpdateActive(dt);
            var m = sm.Mission;
            if (Active.HasValue || m == null || gm.State != GameState.Playing) return;
            if (m.eventRate <= 0f && forced.Count == 0) return;
            if (sm.Elapsed < nextEvent) return;
            var type = forced.Count > 0 ? forced[0] : Pick();
            if (forced.Count > 0) forced.RemoveAt(0);
            if (type.HasValue) Trigger(type.Value);
            float rate = Mathf.Max(0.2f, m.eventRate);
            nextEvent = sm.Elapsed + Mathf.Max(config.minGap, 60f / rate * (0.6f + 0.8f * (float)rng.NextDouble()));
        }

        EventType? Pick()
        {
            var options = new List<(EventType t, float w)>();
            foreach (EventType t in Enum.GetValues(typeof(EventType)))
            {
                if (!Available(t)) continue;
                float w = config.WeightOf(t);
                if (t == EventType.Malfunction)
                {
                    // 設備のレベルと設備管理室で故障は起きにくくなる
                    int lv = EquipmentManager.Instance != null ? EquipmentManager.Instance.Level(EquipmentManager.XRay) : 1;
                    w *= Mathf.Max(0.2f, 1f - 0.15f * (lv - 1));
                    if (FacilityManager.Instance != null && FacilityManager.Instance.IsBuilt("maintenance_room")) w *= 0.5f;
                }
                if (w > 0f) options.Add((t, w));
            }
            if (options.Count == 0) return null;
            double r = rng.NextDouble() * options.Sum(o => o.w);
            foreach (var o in options) { r -= o.w; if (r <= 0) return o.t; }
            return options[0].t;
        }

        public bool Available(EventType t)
        {
            var gm = GameManager.Instance;
            var pm = PassengerManager.Instance;
            var sm = ShiftManager.Instance;
            bool cargo = sm != null && sm.Mission != null && sm.Mission.isCargo;
            return t switch
            {
                EventType.Malfunction => gm != null && gm.XRay != null && gm.XRay.IsOn && !cargo,
                EventType.Congestion => !cargo,
                EventType.Trouble => pm != null && pm.Passengers.Any(p => p != null && p.State == PassengerState.Waiting && p.Data.Result == null),
                EventType.DogReaction => !cargo && FindAnyObjectByType<DogUnit>() is DogUnit d && d.Working && pm != null && pm.Passengers.Any(p => p != null && p.State == PassengerState.Queue),
                EventType.Intel => !cargo && pm != null && pm.Quota > 0,
                _ => true,
            };
        }

        /// <summary>イベントを起こす（テストからも呼べる）</summary>
        public bool Trigger(EventType t)
        {
            if (!Available(t)) return false;
            var gm = GameManager.Instance;
            var pm = PassengerManager.Instance;
            var sm = ShiftManager.Instance;
            EventsThisShift++;
            AudioManager.Play(Sfx.GateAlarm, 0.25f);
            switch (t)
            {
                case EventType.Malfunction:
                    gm.XRay.Break();
                    Active = t;
                    gm.Notify("⚠ X線検査装置が故障しました。装置の手前の「点検パネル」で点検・再起動してください");
                    break;
                case EventType.Congestion:
                    sm.AddExtraPassengers(config.congestionPassengers);
                    pm.Burst(config.congestionPassengers + 1);
                    gm.Notify($"⚠ 到着便が重なり、検査所が混雑しています（乗客 +{config.congestionPassengers} 人）");
                    break;
                case EventType.Trouble:
                    troubled = pm.Passengers.Where(p => p != null && p.State == PassengerState.Waiting && p.Data.Result == null).OrderBy(_ => rng.Next()).First();
                    troubled.Data.Trouble = true;
                    activeTimer = config.troubleLimit;
                    Active = t;
                    gm.Notify($"⚠ 判定待ちの場所で乗客同士のトラブルです。{troubled.Data.Name} さんに話しかけて仲裁してください");
                    break;
                case EventType.Suspicious:
                    {
                        var spot = suspiciousSpots != null && suspiciousSpots.Length > 0 ? suspiciousSpots[rng.Next(suspiciousSpots.Length)] : null;
                        var go = new GameObject("SuspiciousBag");
                        go.transform.position = spot != null ? spot.position : new Vector3(-3f, 0f, 6f);
                        suspicious = go.AddComponent<SuspiciousBag>();
                        suspicious.Build(BaggageManager.Instance != null ? BaggageManager.Instance.Catalog : null);
                        activeTimer = config.suspiciousLimit;
                        Active = t;
                        gm.Notify("⚠ 持ち主の分からない荷物が放置されているとの連絡がありました。場所を探して警備に通報してください");
                        break;
                    }
                case EventType.DogReaction:
                    {
                        var dog = FindAnyObjectByType<DogUnit>();
                        var p = pm.Passengers.Where(x => x != null && x.State == PassengerState.Queue).OrderBy(_ => rng.Next()).First();
                        dog.ForceReact(p);
                        break;
                    }
                case EventType.Audit:
                    auditLeft = config.auditCount;
                    Active = t;
                    SpawnAuditor();
                    gm.Notify($"⚠ 検査監査が始まりました。次の {auditLeft} 件の判断が監査されます");
                    break;
                case EventType.Intel:
                    {
                        string flight = $"AS{rng.Next(100, 999)}";
                        pm.NextOverride = () =>
                        {
                            var types = new[] { PassengerType.Smuggler, PassengerType.Courier, PassengerType.Mistaken };
                            var d = pm.Generate(types[rng.Next(types.Length)]);
                            d.Intel = true;
                            d.Hints.Add($"特別検査の要請：{flight} 便の乗客。重点的に検査すること");
                            gm.Notify($"特別検査の要請の対象者が到着しました：{d.Name} さん（{flight} 便）");
                            return d;
                        };
                        gm.Notify($"⚠ 特別検査の要請：次に到着する {flight} 便の乗客を重点的に検査してください");
                        break;
                    }
            }
            Started?.Invoke(t);
            return true;
        }

        void UpdateActive(float dt)
        {
            if (!Active.HasValue) return;
            var gm = GameManager.Instance;
            var sm = ShiftManager.Instance;
            switch (Active.Value)
            {
                case EventType.Malfunction:
                    if (!gm.XRay.Broken) End("X線検査装置が復旧しました");
                    break;
                case EventType.Trouble:
                    if (troubled == null || troubled.Data == null) { Active = null; break; }
                    if (gm.State == GameState.Talk && gm.TalkTarget == troubled) { sm.AddEventPoints(config.troubleResolved); troubled.Data.Trouble = false; End($"トラブルを仲裁しました（+{config.troubleResolved}）"); break; }
                    if (StaffManager.Instance != null && StaffManager.Instance.IsHired(StaffManager.Guard) && config.troubleLimit - activeTimer > 8f)
                    { troubled.Data.Trouble = false; End("警備員がトラブルを仲裁しました"); break; }
                    activeTimer -= dt;
                    if (activeTimer <= 0f) { sm.AddEventPoints(config.troublePenalty); troubled.Data.Trouble = false; End($"トラブルへの対応が遅れました（{config.troublePenalty}）"); }
                    break;
                case EventType.Suspicious:
                    if (suspicious == null) { Active = null; break; }
                    if (suspicious.Reported) { sm.AddEventPoints(config.suspiciousReported); Destroy(suspicious.gameObject, 0.5f); suspicious = null; End($"不審物を警備に通報しました（+{config.suspiciousReported}）"); break; }
                    activeTimer -= dt;
                    if (activeTimer <= 0f) { sm.AddEventPoints(config.suspiciousPenalty); Destroy(suspicious.gameObject); suspicious = null; End($"不審物を見つけられませんでした（{config.suspiciousPenalty}）"); }
                    break;
                case EventType.Audit:
                    if (auditLeft <= 0) { if (auditor != null) Destroy(auditor); End("検査監査が終わりました"); }
                    break;
            }
        }

        void End(string message)
        {
            Active = null;
            troubled = null;
            GameManager.Instance?.Notify(message);
        }

        void OnJudged(PassengerData p, JudgmentResult r)
        {
            if (r.Staff) return;
            var sm = ShiftManager.Instance;
            if (auditLeft > 0)
            {
                auditLeft--;
                int pts = r.Correct ? config.auditBonus : config.auditPenalty;
                r.Points += pts;
                r.Reasons.Add($"検査監査：{(r.Correct ? "適切な判断" : "不適切な判断")}（{pts:+#;-#;0}）");
            }
            if (p.Intel && r.Correct)
            {
                r.Points += config.intelBonus;
                r.Reasons.Add($"特別検査の要請に正しく対応しました（+{config.intelBonus}）");
            }
            if (p.Trouble && Active == EventType.Trouble) { p.Trouble = false; }
        }

        void SpawnAuditor()
        {
            if (auditor != null) Destroy(auditor);
            auditor = new GameObject("Auditor");
            auditor.transform.SetPositionAndRotation(new Vector3(-4.9f, 0f, -1.4f), Quaternion.Euler(0, 50f, 0));
            var body = auditor.AddComponent<PassengerBody>();
            body.Build(PassengerManager.Instance != null ? PassengerManager.Instance.Catalog : null, 31337);
        }

        /// <summary>HUD に出すイベントの状況</summary>
        public string StatusText
        {
            get
            {
                if (!Active.HasValue) return "";
                return Active.Value switch
                {
                    EventType.Malfunction => "⚠ X線装置の故障：点検パネルで再起動",
                    EventType.Trouble => $"⚠ 乗客同士のトラブル：{troubled?.Data?.Name} さんを仲裁（残り {Mathf.CeilToInt(activeTimer)} 秒）",
                    EventType.Suspicious => $"⚠ 不審物：放置荷物を探して通報（残り {Mathf.CeilToInt(activeTimer)} 秒）",
                    EventType.Audit => $"監査中：残り {auditLeft} 件の判断",
                    _ => "",
                };
            }
        }
    }
}
