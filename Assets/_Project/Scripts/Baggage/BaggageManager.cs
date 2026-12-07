using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 荷物の生成と管理（仕様書 4-1）。検査データから荷物を作って置き、回収された荷物を数える。
    /// Phase 3 からは乗客が荷物を持って来る（PassengerManager がここを使う）。
    /// </summary>
    public class BaggageManager : MonoBehaviour
    {
        public static BaggageManager Instance { get; private set; }

        [SerializeField] BaggageCatalog catalog;
        [SerializeField] XRayConfig xrayConfig;
        [Tooltip("同時に出しておける荷物の数（トレイを除く）")] [SerializeField] int maxActiveBags = 6;
        [Tooltip("出てくる荷物の難易度の上限")] [Range(1, 5)] [SerializeField] int maxDifficulty = 5;
        [Tooltip("荷物の組み合わせを決める乱数の種")] [SerializeField] int seed = 20261201;
        [Tooltip("開始時に荷物を置く場所（空なら置かない）")] [SerializeField] Transform initialSpot;

        readonly List<Baggage> active = new List<Baggage>();
        System.Random rng;

        public event Action<Baggage> Spawned;
        public event Action<Baggage> Returned;

        public BaggageCatalog Catalog => catalog;
        public XRayConfig XRayConfig => xrayConfig;
        public IReadOnlyList<Baggage> Active => active;
        public int ReturnedCount { get; private set; }
        public int MaxActiveBags => maxActiveBags;

        public void Setup(BaggageCatalog c, XRayConfig x, Transform spot) { catalog = c; xrayConfig = x; initialSpot = spot; }

        void Awake()
        {
            Instance = this;
            BaggageGenerator.ResetCounter();
            rng = new System.Random(seed);
            // 設備レベルで値を変えるため、実行中は複製を使う（アセットを書き換えない）
            xrayConfig = xrayConfig == null ? ScriptableObject.CreateInstance<XRayConfig>() : Instantiate(xrayConfig);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (initialSpot != null && catalog != null) Spawn(CreateNextData(), initialSpot.position, initialSpot.rotation);
        }

        public BaggageInstance CreateNextData()
        {
            var t = catalog.PickTemplate(rng, maxDifficulty);
            return BaggageGenerator.Generate(t, rng.Next());
        }

        public BaggageInstance CreateFromTemplate(string templateId, int dataSeed)
        {
            var t = catalog.FindTemplate(templateId);
            return t == null ? null : BaggageGenerator.Generate(t, dataSeed);
        }

        public BaggageInstance CreateTrayData()
        {
            if (catalog == null || catalog.trayTemplate == null) return new BaggageInstance { Id = BaggageGenerator.NextId(), BagType = BagType.Tray, Declaration = "なし" };
            return BaggageGenerator.Generate(catalog.trayTemplate, rng.Next());
        }

        public bool CanSpawn(out string reason)
        {
            reason = null;
            if (catalog == null) { reason = "荷物のデータがありません"; return false; }
            active.RemoveAll(b => b == null);
            if (active.Count >= maxActiveBags) { reason = $"荷物が多すぎます（{active.Count}/{maxActiveBags}）。検査済みの荷物を回収してください"; return false; }
            return true;
        }

        /// <summary>荷物を作って置く（底面の中心が position）</summary>
        public Baggage Spawn(BaggageInstance data, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(data.Label);
            go.transform.SetPositionAndRotation(position, rotation);
            var renderers = BagVisuals.Build(go.transform, data, catalog, new System.Random(data.Id.GetHashCode()));
            var size = new Vector3(data.SizeCm.y, data.SizeCm.z, data.SizeCm.x) / 100f;
            var col = go.AddComponent<BoxCollider>();
            col.size = size;
            col.center = new Vector3(0f, size.y / 2f, 0f);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var bag = go.AddComponent<Baggage>();
            bag.Configure(data.Label, renderers.ToArray());
            bag.Init(data);
            active.Add(bag);
            Spawned?.Invoke(bag);
            return bag;
        }

        /// <summary>判定の後に荷物を片付ける（乗客へ返却・没収品として保管。回収数には数えない）</summary>
        public void Remove(Baggage bag)
        {
            if (bag == null) return;
            active.Remove(bag);
            Destroy(bag.gameObject);
        }

        /// <summary>検査済みの荷物を回収する</summary>
        public void Return(Baggage bag)
        {
            if (bag == null) return;
            active.Remove(bag);
            ReturnedCount++;
            Returned?.Invoke(bag);
            Destroy(bag.gameObject);
        }
    }
}
