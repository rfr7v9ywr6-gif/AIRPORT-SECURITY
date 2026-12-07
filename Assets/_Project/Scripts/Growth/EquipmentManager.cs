using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 設備アップグレード（仕様書 10）。レベル1〜5。効果は効率・補助・利便性で、低レベルでもプレイヤーの判断で検査できる。
    /// ・X線検査装置：画像の鮮明さ（ざらつき・輪郭）、ベルトの速さ、Lv3〜 解析支援（要注意物の自動表示）
    /// ・検査モニター：拡大率、使える表示モード、Lv4〜 写っている物の数、Lv5 材質の割合
    /// ・二次検査室：開ける時間、Lv3〜 成分検査キット、Lv5 申告との自動照合
    /// ・検査レーン：ベルトの速さの上乗せ、同時に来る乗客の数
    /// </summary>
    public class EquipmentManager : MonoBehaviour
    {
        public const string XRay = "xray", Monitor = "monitor", Secondary = "secondary", Lane = "lane";
        public static EquipmentManager Instance { get; private set; }

        [SerializeField] GrowthCatalog catalog;

        public GrowthCatalog Catalog => catalog;
        public event Action Changed;

        public void Setup(GrowthCatalog c) => catalog = c;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (ProgressManager.Instance != null) ProgressManager.Instance.GameStarted += Apply;
            Apply();
        }

        static SaveData Data => ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;

        public int Level(string id) => Data != null ? Data.EquipmentLevel(id) : 1;
        int I(string id) => Level(id) - 1;

        /// <summary>解析支援のレベル（0＝なし、1＝危険物、2＝＋密輸品、3＝すべての違反品）</summary>
        public int AnalysisLevel => Mathf.Max(0, Level(XRay) - 2);
        public int AllowedModes => catalog.monitorModes[I(Monitor)];
        public bool ShowsItemCount => Level(Monitor) >= 4;
        public bool ShowsMaterials => Level(Monitor) >= 5;
        public bool HasTestKit => Level(Secondary) >= 3;
        public bool HasAutoMatch => Level(Secondary) >= 5;

        public int NextCost(string id)
        {
            var e = catalog.FindEquipment(id);
            int lv = Level(id);
            return e == null || lv >= 5 ? -1 : e.upgradeCosts[lv - 1];
        }

        public bool CanUpgrade(string id, out string reason)
        {
            reason = null;
            var e = catalog.FindEquipment(id);
            var pg = ProgressManager.Instance;
            if (e == null || pg == null) { reason = "強化できません"; return false; }
            int lv = Level(id);
            if (lv >= 5) { reason = "最高レベル"; return false; }
            if (lv + 1 >= e.facilityGateLevel && !string.IsNullOrEmpty(e.requiredFacility) && !Data.HasFacility(e.requiredFacility))
            {
                var f = FacilityManager.Instance != null ? FacilityManager.Instance.Catalog.FindFacility(e.requiredFacility) : null;
                reason = $"Lv{e.facilityGateLevel} 以上には「{(f != null ? f.name : e.requiredFacility)}」が必要";
                return false;
            }
            int cost = NextCost(id);
            if (!pg.CanAfford(cost)) { reason = $"所持金が足りません（{cost:N0} 円）"; return false; }
            return true;
        }

        public bool Upgrade(string id)
        {
            if (!CanUpgrade(id, out var reason)) { GameManager.Instance?.Notify(reason); return false; }
            int cost = NextCost(id);
            if (!ProgressManager.Instance.Spend(cost)) return false;
            var entry = Data.equipment.Find(x => x.id == id);
            if (entry == null) { entry = new SaveData.LevelEntry { id = id, level = 1 }; Data.equipment.Add(entry); }
            entry.level = Mathf.Clamp(entry.level + 1, 1, 5);
            ProgressManager.Instance.Save();
            Apply();
            AudioManager.Play(Sfx.PowerOn);
            GameManager.Instance?.Notify($"{catalog.FindEquipment(id).name}を Lv{entry.level} に強化しました");
            Changed?.Invoke();
            return true;
        }

        /// <summary>設備レベルの効果を反映する</summary>
        public void Apply()
        {
            var gm = GameManager.Instance;
            var bm = BaggageManager.Instance;
            if (bm != null && bm.XRayConfig != null)
            {
                bm.XRayConfig.noise = catalog.xrayNoise[I(XRay)];
                bm.XRayConfig.edgeEnhance = catalog.xrayEdge[I(XRay)];
            }
            if (gm != null && gm.Belt != null) gm.Belt.Speed = catalog.xrayBeltSpeed[I(XRay)] + catalog.laneBeltBonus[I(Lane)];
            foreach (var display in FindObjectsByType<XRayDisplay>(FindObjectsInactive.Include)) { display.MaxZoom = catalog.monitorMaxZoom[I(Monitor)]; display.Repaint(); }
            if (JudgmentManager.Instance != null) JudgmentManager.Instance.Config.openDuration = catalog.secondaryOpen[I(Secondary)];
            if (PassengerManager.Instance != null) PassengerManager.Instance.ConcurrentBonus = catalog.laneConcurrentBonus[I(Lane)];
        }

        /// <summary>
        /// 解析支援：要注意物の位置（画像の 0〜1 座標の四角）。確実ではなく、見落とすこともある（約85%）。
        /// </summary>
        public List<Rect> AnalysisMarks(BaggageInstance bag)
        {
            var list = new List<Rect>();
            int lv = AnalysisLevel;
            if (bag == null || lv <= 0) return list;
            var size = bag.SizeCm;
            for (int i = 0; i < bag.Items.Count; i++)
            {
                var it = bag.Items[i].item;
                if (it == null || !it.IsViolation) continue;
                // 隠された物：Lv4（AI異常領域マーキング）から、隠した場所を枠で示す
                if (bag.Items[i].conceal != Concealment.None)
                {
                    if (lv < 2) continue;
                    uint hh = (uint)(bag.Id.GetHashCode() * 17 + i * 104729);
                    if (hh % 100 >= 80) continue;
                    if (bag.Items[i].conceal == Concealment.Shell && lv < 3) continue;
                    if (bag.Items[i].conceal == Concealment.Lining || bag.Items[i].conceal == Concealment.Shell)
                    {
                        var sheet = bag.Items[i].conceal == Concealment.Shell ? new XRayShape { size = new Vector2(size.x * 0.5f, 3.6f) } : XRayImage.LiningSheet(bag, it);
                        float cu = (bag.Items[i].position.x + size.x / 2f) / size.x, cv = (bag.Items[i].position.y + size.y / 2f) / size.y;
                        list.Add(Rect.MinMaxRect(Mathf.Clamp01(cu - sheet.size.x / size.x / 2f), Mathf.Clamp01(cv - sheet.size.y / size.y / 2f), Mathf.Clamp01(cu + sheet.size.x / size.x / 2f), Mathf.Clamp01(cv + sheet.size.y / size.y / 2f)));
                        continue;
                    }
                }
                bool target = it.category == ItemCategory.Dangerous || (lv >= 2 && it.category == ItemCategory.Contraband) || lv >= 3;
                if (!target) continue;
                uint h = (uint)(bag.Id.GetHashCode() * 31 + i * 7919);
                if (h % 100 >= 85) continue; // 見落とし
                var fp = bag.Items[i].conceal == Concealment.Container && bag.Items[i].host >= 0 && bag.Items[i].host < bag.Items.Count && bag.Items[bag.Items[i].host].item != null
                    ? bag.Items[bag.Items[i].host].item.Footprint : it.Footprint;
                var p = bag.Items[i].position;
                float u = (p.x + size.x / 2f) / size.x, v = (p.y + size.y / 2f) / size.y;
                // 置いた向きに合わせた大きさ（少し余白を付ける）
                float rot = bag.Items[i].rotation * Mathf.Deg2Rad;
                float ex = Mathf.Abs(Mathf.Cos(rot)) * fp.x + Mathf.Abs(Mathf.Sin(rot)) * fp.y + 3f;
                float ey = Mathf.Abs(Mathf.Sin(rot)) * fp.x + Mathf.Abs(Mathf.Cos(rot)) * fp.y + 3f;
                float w = ex / size.x, hgt = ey / size.y;
                float x0 = Mathf.Clamp01(u - w / 2f), y0 = Mathf.Clamp01(v - hgt / 2f), x1 = Mathf.Clamp01(u + w / 2f), y1 = Mathf.Clamp01(v + hgt / 2f);
                list.Add(Rect.MinMaxRect(x0, y0, x1, y1));
            }
            return list;
        }
    }
}
