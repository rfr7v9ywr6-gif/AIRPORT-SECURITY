using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity
{
    /// <summary>
    /// 人員の雇用と育成（仕様書 11）。人員は勤務を重ねて経験を積み、レベル（1〜5）が上がる。勤務ごとに給料がかかる。
    /// ・一般検査員：第2検査レーンがあれば、一部の乗客をそちらで担当する（正確さはレベルで上がる）
    /// ・専門検査員：専門分野の違反品の疑いを、X線検査の後に助言する
    /// ・警備員：落ち着かない様子の乗客に気づくことがある。警備への引き継ぎがスムーズになる
    /// ・検疫担当者：検疫対象の疑いを助言する
    /// 助言は確実ではなく、外れることもある（最終判断はプレイヤーが行う）。
    /// </summary>
    public class StaffManager : MonoBehaviour
    {
        public const string Inspector = "inspector", Specialist = "specialist", Guard = "guard", QuarantineOfficer = "quarantine", Dog = "dog";
        public static StaffManager Instance { get; private set; }

        [SerializeField] GrowthCatalog catalog;
        [SerializeField] PassengerCatalog passengerCatalog;
        [SerializeField] Material uniform;

        readonly Dictionary<string, GameObject> npcs = new Dictionary<string, GameObject>();
        readonly System.Random rng = new System.Random(4242);

        /// <summary>テスト用：第2レーンへ回す割合を固定する（負なら通常）</summary>
        public float Lane2ShareOverride { get; set; } = -1f;

        public GrowthCatalog Catalog => catalog;
        public event Action Changed;

        public void Setup(GrowthCatalog c, PassengerCatalog pc, Material u) { catalog = c; passengerCatalog = pc; uniform = u; }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (ProgressManager.Instance != null) ProgressManager.Instance.GameStarted += Refresh;
            if (GameManager.Instance != null && GameManager.Instance.XRay != null) GameManager.Instance.XRay.ScanCompleted += OnScanned;
            if (PassengerManager.Instance != null) PassengerManager.Instance.Spawned += OnPassenger;
            Refresh();
        }

        static SaveData Data => ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;

        public SaveData.StaffEntry Entry(string id) => Data?.Staff(id);
        public bool IsHired(string id) => Entry(id) != null;
        public int LevelOf(string id) => Entry(id)?.level ?? 0;

        public bool CanHire(string id, out string reason)
        {
            reason = null;
            var s = catalog.FindStaff(id);
            var pg = ProgressManager.Instance;
            if (s == null || pg == null) { reason = "雇用できません"; return false; }
            if (IsHired(id)) { reason = "雇用済み"; return false; }
            if (!string.IsNullOrEmpty(s.requiredFacility) && !Data.HasFacility(s.requiredFacility))
            {
                var f = FacilityManager.Instance != null ? FacilityManager.Instance.Catalog.FindFacility(s.requiredFacility) : null;
                reason = $"「{(f != null ? f.name : s.requiredFacility)}」が必要";
                return false;
            }
            if (!pg.CanAfford(s.hireCost)) { reason = $"所持金が足りません（{s.hireCost:N0} 円）"; return false; }
            return true;
        }

        public bool Hire(string id, ItemCategory specialty = ItemCategory.Dangerous)
        {
            if (!CanHire(id, out var reason)) { GameManager.Instance?.Notify(reason); return false; }
            var s = catalog.FindStaff(id);
            if (!ProgressManager.Instance.Spend(s.hireCost)) return false;
            Data.staff.Add(new SaveData.StaffEntry { id = id, specialty = specialty });
            ProgressManager.Instance.Save();
            Refresh();
            GameManager.Instance?.Notify($"{s.name}を雇用しました（給料：勤務1回 {s.wage:N0} 円）");
            Changed?.Invoke();
            return true;
        }

        public void Dismiss(string id)
        {
            var e = Entry(id);
            if (e == null) return;
            Data.staff.Remove(e);
            ProgressManager.Instance.Save();
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>専門検査員の専門分野を切り替える</summary>
        public void CycleSpecialty()
        {
            var e = Entry(Specialist);
            if (e == null) return;
            e.specialty = e.specialty == ItemCategory.Dangerous ? ItemCategory.Contraband : e.specialty == ItemCategory.Contraband ? ItemCategory.Quarantine : ItemCategory.Dangerous;
            ProgressManager.Instance.Save();
            Changed?.Invoke();
        }

        public void SetResting(string id, bool rest)
        {
            var e = Entry(id);
            if (e == null) return;
            e.resting = rest;
            Changed?.Invoke();
        }

        // ---------- 勤務 ----------

        /// <summary>勤務の終わり：給料を払い、経験を積ませる。給料の合計を返す</summary>
        public int OnShiftEnd()
        {
            if (Data == null) return 0;
            int wages = 0;
            foreach (var e in Data.staff)
            {
                var s = catalog.FindStaff(e.id);
                if (s == null) continue;
                wages += s.wage;
                e.shifts++;
                int lv = 1;
                foreach (int need in catalog.staffLevelShifts) if (e.shifts >= need) lv++;
                if (lv > e.level) { e.level = Mathf.Min(5, lv); GameManager.Instance?.Notify($"{s.name}が Lv{e.level} になりました"); }
            }
            return wages;
        }

        /// <summary>第2検査レーンへ回すか（第2レーンと一般検査員が必要）</summary>
        public bool RouteToLane2(System.Random r)
        {
            if (!IsHired(Inspector) || FacilityManager.Instance == null || !FacilityManager.Instance.IsBuilt("lane2")) return false;
            float share = Lane2ShareOverride >= 0f ? Lane2ShareOverride : 0.3f + 0.05f * (LevelOf(Inspector) - 1);
            return r.NextDouble() < share;
        }

        /// <summary>一般検査員の正確さ</summary>
        public float InspectorAccuracy => 0.72f + 0.06f * (LevelOf(Inspector) - 1);

        /// <summary>第2レーンを通り終えた乗客を、一般検査員が判定する</summary>
        public JudgmentResult JudgeLane2(Passenger p)
        {
            var gm = GameManager.Instance;
            return JudgmentManager.Instance?.JudgeStaff(p.Data, InspectorAccuracy, rng, gm != null ? gm.ElapsedOnDuty : 0f);
        }

        // ---------- 助言 ----------

        void OnPassenger(Passenger p)
        {
            // 警備員：落ち着かない様子に気づくことがある（外見や国籍ではなく、振る舞いから）
            var d = p.Data;
            if (!IsHired(Guard)) return;
            float hit = 0.3f + 0.08f * (LevelOf(Guard) - 1);
            bool nervous = d.Honesty == Honesty.Smuggler;
            if ((nervous && rng.NextDouble() < hit) || (!nervous && rng.NextDouble() < 0.05))
                d.Hints.Add("警備員：視線が落ち着かず、荷物をしきりに気にしている様子です（参考情報）");
        }

        void OnScanned(BaggageInstance bag)
        {
            if (bag == null || bag.AdviceGiven) return;
            bag.AdviceGiven = true;
            var sp = Entry(Specialist);
            if (sp != null) Advise(bag, sp.specialty, 0.55f + 0.08f * (sp.level - 1), $"専門検査員（{ItemData.CategoryName(sp.specialty)}）");
            var q = Entry(QuarantineOfficer);
            if (q != null) Advise(bag, ItemCategory.Quarantine, 0.6f + 0.08f * (q.level - 1), "検疫担当者");
        }

        void Advise(BaggageInstance bag, ItemCategory cat, float hit, string who)
        {
            var item = bag.Items.Select(x => x.item).FirstOrDefault(i => i != null && i.IsViolation && i.category == cat);
            if (item != null && rng.NextDouble() < hit) bag.Advice.Add($"{who}：{ItemData.CategoryName(cat)}の可能性がある影が見えます");
            else if (item == null && rng.NextDouble() < 0.04) bag.Advice.Add($"{who}：{ItemData.CategoryName(cat)}の疑いがあるかもしれません（確信はありません）");
        }

        // ---------- 見た目 ----------

        static readonly Dictionary<string, (Vector3 pos, float yaw, string facility)> Spots = new Dictionary<string, (Vector3, float, string)>
        {
            [Inspector] = (new Vector3(L.Lane2X - 2.0f, 0f, 0.6f), 90f, "lane2"),
            [Specialist] = (new Vector3(-4.6f, 0f, -0.9f), 60f, null),
            [Guard] = (new Vector3(0.25f, 0f, 1.2f), -90f, null),
            [QuarantineOfficer] = (new Vector3(-9.6f, 0f, 7.6f), 180f, "quarantine_room"),
        };

        /// <summary>雇用している人員を検査場に立たせる</summary>
        public void Refresh()
        {
            foreach (var kv in Spots)
            {
                bool show = IsHired(kv.Key) && (kv.Value.facility == null || (FacilityManager.Instance != null && FacilityManager.Instance.IsBuilt(kv.Value.facility)));
                npcs.TryGetValue(kv.Key, out var go);
                if (show && go == null)
                {
                    go = new GameObject("Staff_" + kv.Key);
                    go.transform.SetPositionAndRotation(kv.Value.pos, Quaternion.Euler(0, kv.Value.yaw, 0));
                    var body = go.AddComponent<PassengerBody>();
                    body.Build(passengerCatalog, kv.Key.GetHashCode());
                    body.SetUniform(uniform);
                    var col = go.AddComponent<CapsuleCollider>();
                    col.height = 1.75f; col.radius = 0.25f; col.center = new Vector3(0, 0.875f, 0);
                    npcs[kv.Key] = go;
                }
                else if (!show && go != null) { Destroy(go); npcs.Remove(kv.Key); }
            }
            Changed?.Invoke();
        }

        public static string KindName(StaffKind k) => k switch
        {
            StaffKind.Inspector => "一般検査員",
            StaffKind.Specialist => "専門検査員",
            StaffKind.Guard => "警備員",
            StaffKind.Quarantine => "検疫担当者",
            _ => "警察犬とハンドラー",
        };
    }
}
