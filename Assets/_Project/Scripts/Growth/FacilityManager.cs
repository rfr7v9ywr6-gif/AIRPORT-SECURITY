using System;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 施設拡張（仕様書 12）：スタッフルーム・第2検査レーン・検疫検査室・犬舎・情報分析室。
    /// 建てると見た目（FacilityVisual）に反映し、人員の雇用や設備の上位レベル、新しいミッションの条件になる。
    /// </summary>
    public class FacilityManager : MonoBehaviour
    {
        public static FacilityManager Instance { get; private set; }

        [SerializeField] GrowthCatalog catalog;

        public GrowthCatalog Catalog => catalog;
        public event Action Changed;

        public void Setup(GrowthCatalog c) => catalog = c;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (ProgressManager.Instance != null) ProgressManager.Instance.GameStarted += ApplyVisuals;
            ApplyVisuals();
        }

        static SaveData Data => ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;

        public bool IsBuilt(string id) => Data != null && Data.HasFacility(id);

        public bool CanBuild(string id, out string reason)
        {
            reason = null;
            var f = catalog.FindFacility(id);
            var pg = ProgressManager.Instance;
            if (f == null || pg == null) { reason = "建てられません"; return false; }
            if (IsBuilt(id)) { reason = "建設済み"; return false; }
            if (pg.Rank < f.requiredRank) { reason = $"ランク「{pg.Config.RankName(f.requiredRank)}」以上が必要"; return false; }
            if (!pg.CanAfford(f.cost)) { reason = $"所持金が足りません（{f.cost:N0} 円）"; return false; }
            return true;
        }

        public bool Build(string id)
        {
            if (!CanBuild(id, out var reason)) { GameManager.Instance?.Notify(reason); return false; }
            var f = catalog.FindFacility(id);
            if (!ProgressManager.Instance.Spend(f.cost)) return false;
            Data.facilities.Add(id);
            ProgressManager.Instance.Save();
            ApplyVisuals();
            AudioManager.Play(Sfx.PowerOn);
            GameManager.Instance?.Notify($"{f.name}を建設しました");
            Changed?.Invoke();
            return true;
        }

        /// <summary>建てた施設を表示し、まだの場所には「拡張予定地」を表示する</summary>
        public void ApplyVisuals()
        {
            foreach (var v in FindObjectsByType<FacilityVisual>(FindObjectsInactive.Include))
                v.gameObject.SetActive(IsBuilt(v.FacilityId) == v.ShowWhenBuilt);
        }
    }
}
