using UnityEngine;

namespace AirportSecurity
{
    /// <summary>X線検査装置の点検パネル。故障したときに E で点検・再起動する（設備管理室があると早い）。</summary>
    public class RepairPanel : Interactable
    {
        [SerializeField] XRayMachine machine;
        [SerializeField] IndicatorLamp lamp;
        float progress = -1f;

        public bool Repairing => progress >= 0f;
        public void Setup(XRayMachine m, IndicatorLamp l) { machine = m; lamp = l; }

        float Duration
        {
            get
            {
                var c = EventManager.Instance != null ? EventManager.Instance.Config : null;
                bool room = FacilityManager.Instance != null && FacilityManager.Instance.IsBuilt("maintenance_room");
                return c == null ? 3f : room ? c.repairTimeWithRoom : c.repairTime;
            }
        }

        public override bool CanInteract(PlayerInteraction player) => machine != null && machine.Broken && !Repairing;
        public override string GetActionHint(PlayerInteraction player) =>
            machine == null ? "使えない" : Repairing ? $"点検中…（{progress / Duration * 100f:0}%）" : machine.Broken ? "点検・再起動する" : "異常なし";

        public override void Interact(PlayerInteraction player)
        {
            progress = 0f;
            AudioManager.PlayAt(Sfx.Switch, transform.position);
            Game?.Notify("点検しています…");
        }

        void Update()
        {
            if (lamp != null) lamp.Set(machine != null && machine.Broken ? (Mathf.Repeat(Time.time, 0.6f) < 0.3f ? IndicatorLamp.State.Red : IndicatorLamp.State.Off) : IndicatorLamp.State.Green);
            if (!Repairing) return;
            progress += Time.deltaTime;
            if (progress >= Duration) { progress = -1f; machine.Repair(); }
        }

        /// <summary>すぐに直す（テスト用）</summary>
        public void FinishNow() { if (Repairing) progress = 999f; }
    }
}
