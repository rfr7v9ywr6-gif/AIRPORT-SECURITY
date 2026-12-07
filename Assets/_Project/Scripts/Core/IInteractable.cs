namespace AirportSecurity
{
    /// <summary>
    /// 視線を合わせて操作できるもの（仕様書 3-2）。設備・ドア・モニター・端末、後の荷物・乗客・書類などが実装する。
    /// 新しい操作対象はこのインターフェース（または Interactable）を実装するだけで追加できる。
    /// </summary>
    public interface IInteractable
    {
        /// <summary>照準を合わせたときに表示する対象名</summary>
        string DisplayName { get; }
        /// <summary>操作の案内（例：「開ける」）。操作できない場合はその理由</summary>
        string GetActionHint(PlayerInteraction player);
        bool CanInteract(PlayerInteraction player);
        void Interact(PlayerInteraction player);
        /// <summary>照準が合っている間の強調表示</summary>
        void SetHighlighted(bool on);
    }

    /// <summary>電源を入れたり切ったりできる設備（X線装置・金属探知ゲートなど）</summary>
    public interface IPowered
    {
        string DeviceName { get; }
        bool IsOn { get; }
        void SetPower(bool on);
    }
}
