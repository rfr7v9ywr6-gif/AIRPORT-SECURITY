using UnityEngine;

namespace AirportSecurity
{
    /// <summary>イベント「不審物」：持ち主の分からない放置荷物。見つけて E で警備に通報する。</summary>
    public class SuspiciousBag : Interactable
    {
        public bool Reported { get; private set; }

        public void Build(BaggageCatalog cat)
        {
            var data = new BaggageInstance { Id = "放置", BagType = BagType.Duffel, Declaration = "" };
            var rs = BagVisuals.Build(transform, data, cat, new System.Random(5));
            var col = gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(0.3f, 0.26f, 0.58f);
            col.center = new Vector3(0, 0.13f, 0);
            Configure("持ち主の分からない荷物", rs.ToArray());
        }

        public override bool CanInteract(PlayerInteraction player) => !Reported;
        public override string GetActionHint(PlayerInteraction player) => Reported ? "通報済み" : "触らずに警備担当者へ通報する";

        public override void Interact(PlayerInteraction player)
        {
            Reported = true;
            AudioManager.Play(Sfx.Button);
        }
    }
}
