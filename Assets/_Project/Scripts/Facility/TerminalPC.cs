namespace AirportSecurity
{
    /// <summary>職員用の業務端末。使うと端末画面（TerminalUI）を開く。</summary>
    public class TerminalPC : Interactable
    {
        public override string GetActionHint(PlayerInteraction player) => "業務端末を使う";
        public override void Interact(PlayerInteraction player) => Game?.OpenTerminal();
    }
}
