using System;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 視線の先の操作（仕様書 3-2）。カメラ中央から Raycast し、操作できる対象（IInteractable）を見つけて
    /// 対象名と操作を HUD に出す。E / 左クリックで操作する。壁や設備の向こうの対象は選ばない。
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] PlayerConfig config;
        [SerializeField] Transform cameraTransform;
        [SerializeField] PlayerCarry carry;

        static readonly RaycastHit[] hits = new RaycastHit[16];

        IInteractable target;
        float cooldown;

        /// <summary>操作したとき（対象）</summary>
        public event Action<IInteractable> Interacted;
        /// <summary>操作できなかったとき（理由）</summary>
        public event Action<string> Refused;

        public IInteractable Target => target;
        public PlayerCarry Carry => carry;
        public bool InputEnabled { get; set; } = true;
        public float Range => config.interactRange;

        void Awake()
        {
            if (config == null) config = ScriptableObject.CreateInstance<PlayerConfig>();
        }

        void Update()
        {
            cooldown -= Time.deltaTime;
            UpdateTarget();
        }

        /// <summary>視線の先を調べる</summary>
        public void UpdateTarget()
        {
            IInteractable found = null;
            var gm = GameManager.Instance;
            // モニターから離れた直後など、カメラが元の位置へ戻る途中は対象を選ばない（視線の位置がずれているため）
            var view = gm != null && gm.Player != null ? gm.Player.View : null;
            bool active = InputEnabled && (gm == null || gm.State == GameState.Playing) && (view == null || view.FocusBlend <= 0f);
            if (cameraTransform != null && active)
            {
                var ray = new Ray(cameraTransform.position, cameraTransform.forward);
                int n = Physics.RaycastNonAlloc(ray, hits, Range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var h = hits[i];
                    if (h.distance >= best || h.collider.transform.IsChildOf(transform)) continue;
                    var it = h.collider.GetComponentInParent<IInteractable>();
                    if (it != null) { best = h.distance; found = it; }
                    else if (!h.collider.isTrigger) { best = h.distance; found = null; } // 遮るもの
                }
            }
            if (!ReferenceEquals(found, target))
            {
                if (target is UnityEngine.Object o && o != null) target.SetHighlighted(false);
                found?.SetHighlighted(true);
                target = found;
            }
        }

        /// <summary>E / 左クリック：照準の先を操作する</summary>
        public bool Interact()
        {
            if (!InputEnabled || cooldown > 0f) return false;
            UpdateTarget();
            // 荷物を持っているとき：受け取れる物には渡し、ボタンなどは操作し、それ以外は見ている場所に置く
            if (carry != null && carry.IsHolding)
            {
                cooldown = config.interactCooldown;
                if (target is IHeldReceiver receiver)
                {
                    if (receiver.CanReceive(carry, out var why)) { receiver.Receive(carry); Interacted?.Invoke(target); return true; }
                    Refused?.Invoke(why); AudioManager.Play(Sfx.Deny); return false;
                }
                if (target == null || target is Baggage)
                {
                    if (carry.TryPlace(out var reason)) return true;
                    Refused?.Invoke(reason); AudioManager.Play(Sfx.Deny); return false;
                }
            }
            if (target == null) return false;
            cooldown = config.interactCooldown;
            if (!target.CanInteract(this))
            {
                Refused?.Invoke(target.GetActionHint(this));
                AudioManager.Play(Sfx.Deny);
                return false;
            }
            target.Interact(this);
            Interacted?.Invoke(target);
            return true;
        }

        /// <summary>連打防止の待ち時間をなくす（自動テスト・自己診断用）</summary>
        public void ResetCooldown() => cooldown = 0f;

        /// <summary>画面に出す案内（対象名・操作・操作できるか）。何も無ければ false</summary>
        public bool Describe(out string name, out string hint, out bool can)
        {
            name = hint = null; can = false;
            if (carry != null && carry.IsHolding)
            {
                if (target is IHeldReceiver r) { name = target.DisplayName; can = r.CanReceive(carry, out var why); hint = can ? r.ReceiveHint : why; return true; }
                if (target != null && !(target is Baggage)) { name = target.DisplayName; can = target.CanInteract(this); hint = target.GetActionHint(this); return true; }
                name = $"{carry.Held.DisplayName} を持っている";
                can = carry.FindPlacement(out _, out _, out var reason);
                hint = can ? "ここに置く" : reason;
                return true;
            }
            if (target == null) return false;
            name = target.DisplayName; can = target.CanInteract(this); hint = target.GetActionHint(this);
            return true;
        }

        /// <summary>操作できない状態にするときは強調表示を消す</summary>
        public void ClearTarget()
        {
            if (target is UnityEngine.Object o && o != null) target.SetHighlighted(false);
            target = null;
        }
    }
}
