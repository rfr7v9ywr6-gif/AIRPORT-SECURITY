namespace AirportSecurity
{
    /// <summary>検査済み荷物の回収カート。持っている荷物を渡すと片付けられる（トレイは荷物置き場に戻る）。</summary>
    public class BaggageReturn : Interactable, IHeldReceiver
    {
        public string ReceiveHint => "荷物を回収する";

        public bool CanReceive(PlayerCarry carry, out string reason)
        {
            reason = null;
            if (carry == null || !carry.IsHolding) { reason = "荷物を持ってくると回収できる"; return false; }
            return true;
        }

        public void Receive(PlayerCarry carry)
        {
            var bag = carry.Release();
            if (bag == null) return;
            string label = bag.Data != null ? bag.Data.Label : "荷物";
            if (bag.IsTray)
            {
                // トレイは荷物置き場の横へ戻す
                bag.PlaceAt(CheckpointLayout.TrayReturnPos, UnityEngine.Quaternion.identity);
                Game?.Notify("トレイを荷物置き場へ戻した");
            }
            else
            {
                BaggageManager.Instance?.Return(bag);
                Game?.Notify($"{label} を回収した");
            }
            AudioManager.PlayAt(Sfx.BagPlace, transform.position);
        }

        public override bool CanInteract(PlayerInteraction player) => player != null && CanReceive(player.Carry, out _);
        public override string GetActionHint(PlayerInteraction player) => CanReceive(player != null ? player.Carry : null, out var r) ? ReceiveHint : r;
        public override void Interact(PlayerInteraction player) => Receive(player.Carry);
    }
}
