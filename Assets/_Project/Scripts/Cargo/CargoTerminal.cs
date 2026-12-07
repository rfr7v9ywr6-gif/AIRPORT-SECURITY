namespace AirportSecurity
{
    /// <summary>貨物検査端末。使うと、スキャンした貨物の申告と状況を見て最終判断する画面を開く。</summary>
    public class CargoTerminal : Interactable
    {
        public override bool CanInteract(PlayerInteraction player) => true;
        public override string GetActionHint(PlayerInteraction player) => "貨物の申告を確認して判断する";
        public override void Interact(PlayerInteraction player) => Game?.OpenCargo();
    }
}
