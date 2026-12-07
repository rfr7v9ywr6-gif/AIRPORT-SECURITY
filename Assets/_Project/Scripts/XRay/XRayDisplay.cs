using System;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// X線画面の表示状態（仕様書 4-2）：表示中の荷物・表示モード・拡大率・表示位置・印。
    /// 3D空間のモニターと、注視したときのX線検査画面（XRayScreenUI）の両方がこれを表示する。
    /// 新しい荷物がトンネルに入ると、その荷物を自動で表示する。
    /// </summary>
    public class XRayDisplay : MonoBehaviour
    {
        [SerializeField] XRayMachine machine;
        [SerializeField] XRayConfig config;
        [SerializeField] float maxZoom = 4f;

        Texture2D texture;
        bool dirty, followLatest = true;

        public event Action Changed;

        /// <summary>X線検査画面で見ている間は、新しい荷物が入っても表示を切り替えない</summary>
        public bool HoldSelection { get; set; }

        public XRayMachine Machine => machine;
        public BaggageInstance Current { get; private set; }
        public Texture2D Texture => texture;
        public XRayViewMode Mode { get; private set; } = XRayViewMode.Color;
        public float Zoom { get; private set; } = 1f;
        /// <summary>表示の中心（画像の 0〜1 座標）</summary>
        public Vector2 Center { get; private set; } = new Vector2(0.5f, 0.5f);
        public XRayConfig Config => BaggageManager.Instance != null && BaggageManager.Instance.XRayConfig != null ? BaggageManager.Instance.XRayConfig : config;
        /// <summary>最大の拡大率（検査モニターのレベルで上がる）</summary>
        public float MaxZoom { get => maxZoom; set { maxZoom = Mathf.Max(1f, value); Zoom = Mathf.Min(Zoom, maxZoom); } }
        public int HistoryIndex => Current == null || machine == null ? -1 : IndexOf(Current);

        public void Setup(XRayMachine m, XRayConfig c) { machine = m; config = c; }

        void OnEnable() { if (machine != null) machine.ScanUpdated += OnScan; }
        void OnDisable() { if (machine != null) machine.ScanUpdated -= OnScan; }
        void OnDestroy() { if (texture != null) Destroy(texture); }

        void OnScan(BaggageInstance bag)
        {
            if (followLatest && !HoldSelection && bag != Current && bag == machine.Latest) Select(bag, true);
            if (bag == Current) dirty = true;
        }

        void LateUpdate()
        {
            if (dirty) Repaint();
        }

        int IndexOf(BaggageInstance b) { for (int i = 0; i < machine.History.Count; i++) if (machine.History[i] == b) return i; return -1; }

        public void Select(BaggageInstance bag, bool follow = false)
        {
            followLatest = follow || (machine != null && bag == machine.Latest);
            if (Current != bag) { Current = bag; Zoom = 1f; Center = new Vector2(0.5f, 0.5f); }
            if (bag == null) { Changed?.Invoke(); return; }
            var img = bag.GetImage(Config);
            if (texture == null || texture.width != img.Width || texture.height != img.Height)
            {
                if (texture != null) Destroy(texture);
                texture = img.CreateTexture();
            }
            Repaint();
        }

        /// <summary>前の荷物・次の荷物（スキャンした順）</summary>
        public void Step(int delta)
        {
            if (machine == null || machine.History.Count == 0) return;
            int i = Current == null ? machine.History.Count - 1 : Mathf.Clamp(IndexOf(Current) + delta, 0, machine.History.Count - 1);
            Select(machine.History[i]);
        }

        public void SetMode(XRayViewMode mode) { Mode = mode; dirty = true; }

        public void ZoomBy(float factor, Vector2? focusUv = null)
        {
            float z = Mathf.Clamp(Zoom * factor, 1f, maxZoom);
            if (focusUv.HasValue && z != Zoom)
            {
                // 指した場所を中心に拡大する
                var f = focusUv.Value;
                Center = f + (Center - f) * (Zoom / z);
            }
            Zoom = z;
            ClampCenter();
            Changed?.Invoke();
        }

        public void PanBy(Vector2 deltaUv) { Center += deltaUv; ClampCenter(); Changed?.Invoke(); }

        public void ResetView() { Zoom = 1f; Center = new Vector2(0.5f, 0.5f); Changed?.Invoke(); }

        void ClampCenter()
        {
            float h = 0.5f / Zoom;
            Center = new Vector2(Mathf.Clamp(Center.x, h, 1f - h), Mathf.Clamp(Center.y, h, 1f - h));
        }

        /// <summary>
        /// 表示する範囲（RawImage.uvRect）。進行方向の先頭が左に来るように向きをそろえる。
        /// </summary>
        public Rect UvRect
        {
            get
            {
                float s = 1f / Zoom;
                var r = new Rect(Center.x - s / 2f, Center.y - s / 2f, s, s);
                if (Current != null && Current.FrontIsPositive) { r.x += r.width; r.width = -r.width; }
                return r;
            }
        }

        /// <summary>表示枠の中の位置（0〜1）を画像の座標（0〜1）に変える</summary>
        public Vector2 ViewToImage(Vector2 view)
        {
            var r = UvRect;
            return new Vector2(r.x + view.x * r.width, r.y + view.y * r.height);
        }

        public Vector2 ImageToView(Vector2 uv)
        {
            var r = UvRect;
            return new Vector2((uv.x - r.x) / r.width, (uv.y - r.y) / r.height);
        }

        public void AddMark(Vector2 imageUv)
        {
            if (Current == null || Current.Scan == ScanState.NotScanned) return;
            Current.Marks.Add(imageUv);
            AudioManager.Play(Sfx.Button, 0.6f);
            Changed?.Invoke();
        }

        public void ClearMarks()
        {
            if (Current == null) return;
            Current.Marks.Clear();
            Changed?.Invoke();
        }

        public void Repaint()
        {
            dirty = false;
            if (Current == null || texture == null || Config == null) return;
            Current.GetImage(Config).Paint(texture, Config, Mode, Current.Revealed, Current.FrontIsPositive, Current.Id.GetHashCode());
            Changed?.Invoke();
        }

        public static string ModeName(XRayViewMode m) => m switch
        {
            XRayViewMode.Color => "カラー",
            XRayViewMode.Grayscale => "白黒",
            XRayViewMode.OrganicOnly => "有機物",
            XRayViewMode.InorganicMetal => "無機物・金属",
            XRayViewMode.Inverted => "反転",
            XRayViewMode.HighPenetration => "高透過",
            _ => m.ToString(),
        };
    }
}
