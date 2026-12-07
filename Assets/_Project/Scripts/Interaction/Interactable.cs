using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 操作対象の共通部分：対象名と、照準が合っている間の強調表示（色を少し明るくする）。
    /// 具体的な操作は派生クラス（ドア・スイッチ・モニターなど）で書く。
    /// </summary>
    public abstract class Interactable : MonoBehaviour, IInteractable
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color HighlightTint = new Color(1f, 0.92f, 0.55f);

        [SerializeField] protected string displayName = "設備";
        [SerializeField] protected Renderer[] highlightRenderers;

        MaterialPropertyBlock block;

        public virtual string DisplayName => displayName;
        public bool IsHighlighted { get; private set; }

        public abstract string GetActionHint(PlayerInteraction player);
        public virtual bool CanInteract(PlayerInteraction player) => true;
        public abstract void Interact(PlayerInteraction player);

        public void Configure(string name, params Renderer[] renderers)
        {
            displayName = name;
            highlightRenderers = renderers;
        }

        public void SetHighlighted(bool on)
        {
            IsHighlighted = on;
            if (highlightRenderers == null) return;
            block ??= new MaterialPropertyBlock();
            foreach (var r in highlightRenderers)
            {
                if (r == null) continue;
                if (!on) { r.SetPropertyBlock(null); continue; }
                var mat = r.sharedMaterial;
                Color c = mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.gray;
                block.Clear();
                block.SetColor(BaseColorId, Color.Lerp(c, HighlightTint, 0.4f));
                r.SetPropertyBlock(block);
            }
        }

        protected static GameManager Game => GameManager.Instance;
    }
}
