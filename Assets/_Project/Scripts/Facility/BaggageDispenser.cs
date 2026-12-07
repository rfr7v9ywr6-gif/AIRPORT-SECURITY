namespace AirportSecurity
{
    /// <summary>
    /// 研修用の荷物の受け取り場所。検査データから次の荷物を作って手渡す。
    /// Phase 3 からは乗客が荷物を持って来るため、研修用として残す。
    /// </summary>
    public class BaggageDispenser : Interactable
    {
        public override bool CanInteract(PlayerInteraction player) =>
            player != null && player.Carry != null && !player.Carry.IsHolding && BaggageManager.Instance != null && BaggageManager.Instance.CanSpawn(out _);

        public override string GetActionHint(PlayerInteraction player)
        {
            if (player == null || player.Carry == null) return "使えない";
            if (player.Carry.IsHolding) return "手がふさがっている";
            if (BaggageManager.Instance == null) return "使えない";
            if (!BaggageManager.Instance.CanSpawn(out var reason)) return reason;
            return "研修用の荷物を受け取る";
        }

        public override void Interact(PlayerInteraction player)
        {
            var mgr = BaggageManager.Instance;
            var hold = player.Carry.HoldPoint;
            var bag = mgr.Spawn(mgr.CreateNextData(), hold.position, hold.rotation);
            player.Carry.Pickup(bag);
            Game?.Notify($"{bag.Data.Label} を受け取った。ベルトに置いて X線検査をしよう");
        }
    }
}
