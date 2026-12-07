using UnityEngine;

namespace AirportSecurity
{
    /// <summary>ベルトの操作パネル。押すたびにベルトを動かす・止める。ランプはベルトが動いている間だけ緑に光る。</summary>
    public class ConveyorButton : Interactable
    {
        [SerializeField] ConveyorBelt belt;
        [SerializeField] IndicatorLamp lamp;
        [SerializeField] Transform buttonCap;

        public void Setup(ConveyorBelt b, IndicatorLamp l, Transform cap) { belt = b; lamp = l; buttonCap = cap; }

        public override bool CanInteract(PlayerInteraction player) => belt != null && (belt.Running || belt.HasPower);

        public override string GetActionHint(PlayerInteraction player)
        {
            if (belt == null) return "使えない";
            if (!belt.Running && !belt.HasPower) return "X線装置の電源が入っていないため動かせない";
            return belt.Running ? "ベルトを止める" : "ベルトを動かす";
        }

        public override void Interact(PlayerInteraction player)
        {
            bool on = !belt.Running;
            belt.SetRunning(on);
            Game?.Notify(on ? "手荷物ベルトを動かした" : "手荷物ベルトを止めた");
        }

        void Update()
        {
            if (lamp != null) lamp.Set(belt != null && belt.Running ? IndicatorLamp.State.Green : IndicatorLamp.State.Off);
            if (buttonCap != null)
            {
                var p = buttonCap.localPosition;
                p.y = Mathf.MoveTowards(p.y, belt != null && belt.Running ? 0.006f : 0.012f, Time.deltaTime * 0.1f);
                buttonCap.localPosition = p;
            }
        }
    }
}
