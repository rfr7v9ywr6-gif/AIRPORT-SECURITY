using UnityEngine;

namespace AirportSecurity
{
    /// <summary>設備の電源スイッチ。対象は IPowered を実装したコンポーネント（X線装置・金属探知ゲートなど）。</summary>
    public class PowerSwitch : Interactable
    {
        [SerializeField] MonoBehaviour device;
        [SerializeField] Transform lever;

        public IPowered Device => device as IPowered;

        public void Setup(MonoBehaviour target, Transform leverTransform) { device = target; lever = leverTransform; }

        public override string DisplayName => Device != null ? $"{Device.DeviceName}の電源" : displayName;
        public override bool CanInteract(PlayerInteraction player) => Device != null;
        public override string GetActionHint(PlayerInteraction player) => Device == null ? "使えない" : Device is XRayMachine x && x.Broken ? "故障中（点検パネルで再起動）" : Device.IsOn ? "電源を切る" : "電源を入れる";

        public override void Interact(PlayerInteraction player)
        {
            bool on = !Device.IsOn;
            Device.SetPower(on);
            AudioManager.PlayAt(Sfx.Switch, transform.position);
            Game?.Notify($"{Device.DeviceName}の電源を{(on ? "入れた" : "切った")}");
        }

        void Update()
        {
            if (lever == null || Device == null) return;
            var target = Quaternion.Euler(Device.IsOn ? -25f : 25f, 0f, 0f);
            lever.localRotation = Quaternion.RotateTowards(lever.localRotation, target, 400f * Time.deltaTime);
        }
    }
}
