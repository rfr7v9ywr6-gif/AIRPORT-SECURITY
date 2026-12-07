using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// X線検査画面（仕様書 16-4）。X線モニターを見ているときに表示する。
    /// ホイールで拡大・縮小、ドラッグで表示位置の移動、クリックで疑わしい箇所に印、1〜6 で表示モード、
    /// ← → で前後の荷物、R で表示を戻す。右側に荷物の情報と申告内容を出す。
    /// </summary>
    public class XRayScreenUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        [SerializeField] XRayMonitor monitor;

        GameObject panel;
        RectTransform viewport, imageRect;
        RawImage image;
        Text info, status, empty;
        readonly List<Image> markers = new List<Image>();
        readonly List<Image> aiMarkers = new List<Image>();
        readonly List<Image> modeButtons = new List<Image>();
        bool dragging;
        Vector2 dragStart, lastMouse;

        public bool IsOpen => panel.activeSelf;
        public string InfoText => info.text;
        /// <summary>見ているモニター（レーンのモニターか、大型貨物検査のモニター）</summary>
        XRayMonitor Current => game.FocusOwner as XRayMonitor ?? monitor;
        XRayDisplay Display => Current != null ? Current.Display : null;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "XRayCanvas", 12).transform;
            var bg = UIFactory.Stretch(canvas, "XRayScreen").gameObject.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.03f, 0.05f, 0.97f);
            panel = bg.gameObject;
            var tl = new Vector2(0f, 1f);

            // 見出し
            var head = UIFactory.Box(panel.transform, "Header", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1920, 64), UIFactory.HeaderColor, new Vector2(0.5f, 1f));
            head.rectTransform.anchorMin = new Vector2(0f, 1f); head.rectTransform.anchorMax = new Vector2(1f, 1f); head.rectTransform.sizeDelta = new Vector2(0f, 64f);
            UIFactory.Label(head.transform, "Title", "<b>X線検査画面</b>　AS-1000 X-RAY SCREENING", 30, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(30, 0), new Vector2(1000, 60), new Vector2(0f, 0.5f));
            UIFactory.Label(head.transform, "Exit", "E / Esc / 右クリック：モニターから離れる", 24, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-30, 0), new Vector2(700, 60), new Vector2(1f, 0.5f)).color = UIFactory.Muted;

            // 画像の表示枠
            var frame = UIFactory.Box(panel.transform, "Frame", tl, new Vector2(30, -90), new Vector2(1320, 790), new Color(0.07f, 0.08f, 0.1f), tl, true);
            viewport = frame.rectTransform;
            frame.gameObject.AddComponent<RectMask2D>();
            image = new GameObject("Image", typeof(RectTransform)).AddComponent<RawImage>();
            imageRect = image.rectTransform;
            imageRect.SetParent(viewport, false);
            image.raycastTarget = false;
            empty = UIFactory.Label(viewport, "Empty", "", 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 200));
            empty.color = UIFactory.Muted;
            status = UIFactory.Label(panel.transform, "Status", "", 24, TextAnchor.UpperLeft, tl, new Vector2(34, -890), new Vector2(1320, 34), tl);
            status.color = UIFactory.Muted;

            // 表示モード・拡大・荷物の切り替え
            float x = 30f;
            var modes = (XRayViewMode[])System.Enum.GetValues(typeof(XRayViewMode));
            for (int i = 0; i < modes.Length; i++)
            {
                var m = modes[i];
                int idx = i;
                var b = UIFactory.Button(panel.transform, "Mode" + m, $"{i + 1} {XRayDisplay.ModeName(m)}", tl, new Vector2(x, -940), new Vector2(190, 56), () =>
                {
                    int allowed = EquipmentManager.Instance != null ? EquipmentManager.Instance.AllowedModes : 6;
                    if (idx >= allowed) { AudioManager.Play(Sfx.Deny); GameManager.Instance?.Notify("この表示モードは検査モニターを強化すると使えます"); return; }
                    AudioManager.Play(Sfx.UiClick); Display?.SetMode(m);
                });
                b.GetComponent<RectTransform>().pivot = tl;
                b.GetComponentInChildren<Text>().fontSize = 24;
                modeButtons.Add(b.GetComponent<Image>());
                x += 198f;
            }
            void Small(string n, string label, float px, float py, float w, System.Action a)
            {
                var b = UIFactory.Button(panel.transform, n, label, tl, new Vector2(px, py), new Vector2(w, 56), () => { AudioManager.Play(Sfx.UiClick); a(); });
                b.GetComponent<RectTransform>().pivot = tl;
                b.GetComponentInChildren<Text>().fontSize = 24;
            }
            Small("ZoomOut", "－ 縮小", 30, -1006, 150, () => Display?.ZoomBy(1f / 1.25f));
            Small("ZoomIn", "＋ 拡大", 188, -1006, 150, () => Display?.ZoomBy(1.25f));
            Small("Reset", "R 表示を戻す", 346, -1006, 200, () => Display?.ResetView());
            Small("Prev", "← 前の荷物", 590, -1006, 200, () => Display?.Step(-1));
            Small("Next", "次の荷物 →", 798, -1006, 200, () => Display?.Step(1));
            Small("ClearMarks", "印を消す", 1040, -1006, 170, () => Display?.ClearMarks());
            Small("Manual", "マニュアル", 1220, -1006, 150, () => game.OpenManual());

            // 右側：荷物の情報
            var side = UIFactory.Window(panel.transform, "Info", "荷物の情報", tl, new Vector2(1380, -90), new Vector2(510, 960));
            side.rectTransform.pivot = tl;
            info = UIFactory.Label(side.transform, "Text", "", 23, TextAnchor.UpperLeft, tl, new Vector2(24, -76), new Vector2(462, 870), tl);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.lineSpacing = 1.1f;
            // 情報が多いときは文字を小さくして窓の中に収める
            info.verticalOverflow = VerticalWrapMode.Truncate;
            info.resizeTextForBestFit = true; info.resizeTextMinSize = 16; info.resizeTextMaxSize = 23;
            panel.SetActive(false);
        }

        void Update()
        {
            bool show = game.State == GameState.Focus && game.FocusOwner is XRayMonitor && game.Player.View.FocusBlend > 0.85f;
            if (panel.activeSelf != show) { panel.SetActive(show); dragging = false; }
            if (Display != null) Display.HoldSelection = show;
            if (!show || Display == null) return;
            HandleInput();
            Refresh();
        }

        void HandleInput()
        {
            var d = Display;
            var kb = Keyboard.current;
            if (kb != null)
            {
                var modes = (XRayViewMode[])System.Enum.GetValues(typeof(XRayViewMode));
                Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
                int allowed = EquipmentManager.Instance != null ? EquipmentManager.Instance.AllowedModes : modes.Length;
                for (int i = 0; i < modes.Length && i < keys.Length; i++)
                    if (kb[keys[i]].wasPressedThisFrame) { if (i < allowed) d.SetMode(modes[i]); else AudioManager.Play(Sfx.Deny); }
                if (kb.rKey.wasPressedThisFrame) d.ResetView();
                if (kb.leftArrowKey.wasPressedThisFrame) d.Step(-1);
                if (kb.rightArrowKey.wasPressedThisFrame) d.Step(1);
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) d.ZoomBy(1.25f);
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) d.ZoomBy(1f / 1.25f);
            }
            var mouse = Mouse.current;
            if (mouse == null || d.Current == null) return;
            Vector2 mp = mouse.position.ReadValue();
            bool inside = ScreenToView(mp, out var view);
            float scroll = mouse.scroll.ReadValue().y;
            if (inside && Mathf.Abs(scroll) > 0.01f) d.ZoomBy(scroll > 0 ? 1.15f : 1f / 1.15f, d.ViewToImage(view));
            if (mouse.leftButton.wasPressedThisFrame && inside) { dragging = true; dragStart = lastMouse = mp; }
            if (dragging && mouse.leftButton.isPressed)
            {
                var delta = mp - lastMouse;
                lastMouse = mp;
                if (delta.sqrMagnitude > 0f && imageRect.rect.width > 0f)
                {
                    var r = d.UvRect;
                    d.PanBy(new Vector2(-delta.x / imageRect.rect.width * r.width * ScaleFactor(), -delta.y / imageRect.rect.height * r.height * ScaleFactor()));
                }
            }
            if (dragging && mouse.leftButton.wasReleasedThisFrame)
            {
                dragging = false;
                // ほとんど動かさずに離したら、その場所に印を付ける
                if ((mp - dragStart).sqrMagnitude < 36f && ScreenToView(mp, out var v)) d.AddMark(d.ViewToImage(v));
            }
        }

        float ScaleFactor()
        {
            var c = GetComponentInChildren<Canvas>();
            return c != null ? 1f / c.scaleFactor : 1f;
        }

        /// <summary>画面上の位置を、画像の表示枠の中の位置（0〜1）に変える</summary>
        public bool ScreenToView(Vector2 screen, out Vector2 view)
        {
            view = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(imageRect, screen, null, out var local)) return false;
            var r = imageRect.rect;
            view = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
            return view.x >= 0f && view.x <= 1f && view.y >= 0f && view.y <= 1f;
        }

        void Refresh()
        {
            var d = Display;
            var bag = d.Current;
            bool power = d.Machine != null && d.Machine.IsOn;
            var tex = d.Texture;
            bool hasImage = power && bag != null && tex != null;
            image.enabled = hasImage;
            empty.text = !power ? "X線装置の電源が入っていません" : bag == null ? "荷物がまだスキャンされていません\nベルトに荷物を置いて、X線装置に通してください" : "";
            if (hasImage)
            {
                image.texture = tex;
                image.uvRect = d.UvRect;
                var full = viewport.rect.size;
                float aspect = (float)tex.width / tex.height;
                imageRect.sizeDelta = full.x / full.y > aspect ? new Vector2(full.y * aspect, full.y) : new Vector2(full.x, full.x / aspect);
            }
            // 印
            int count = hasImage ? bag.Marks.Count : 0;
            while (markers.Count < count)
            {
                var mk = UIFactory.Box(imageRect, "Mark", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46), new Color(1f, 0.15f, 0.1f, 0.08f));
                var o = mk.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(1f, 0.15f, 0.1f, 1f);
                o.effectDistance = new Vector2(3, 3);
                markers.Add(mk);
            }
            for (int i = 0; i < markers.Count; i++)
            {
                bool on = i < count;
                if (on)
                {
                    var v = d.ImageToView(bag.Marks[i]);
                    on = v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
                    if (on)
                    {
                        var rt = markers[i].rectTransform;
                        rt.anchorMin = rt.anchorMax = v;
                        rt.anchoredPosition = Vector2.zero;
                    }
                }
                markers[i].gameObject.SetActive(on);
            }
            // 解析支援（X線検査装置 Lv3〜）：要注意物を黄色の枠で示す
            var em = EquipmentManager.Instance;
            var ai = hasImage && em != null ? em.AnalysisMarks(bag) : new List<Rect>();
            if (hasImage && bag.Scan != ScanState.Complete) ai.Clear();
            while (aiMarkers.Count < ai.Count)
            {
                var mk = UIFactory.Box(imageRect, "AIMark", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60), new Color(1f, 0.85f, 0.1f, 0.06f));
                var o = mk.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(1f, 0.85f, 0.1f, 1f);
                o.effectDistance = new Vector2(3, 3);
                aiMarkers.Add(mk);
            }
            for (int i = 0; i < aiMarkers.Count; i++)
            {
                bool on = i < ai.Count;
                if (on)
                {
                    var a = d.ImageToView(new Vector2(ai[i].xMin, ai[i].yMin));
                    var b2 = d.ImageToView(new Vector2(ai[i].xMax, ai[i].yMax));
                    var rt = aiMarkers[i].rectTransform;
                    rt.anchorMin = Vector2.Min(a, b2); rt.anchorMax = Vector2.Max(a, b2);
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                }
                aiMarkers[i].gameObject.SetActive(on);
            }
            int allowedModes = em != null ? em.AllowedModes : 6;
            for (int i = 0; i < modeButtons.Count; i++)
                modeButtons[i].color = i >= allowedModes ? new Color(0.08f, 0.09f, 0.11f) : (int)d.Mode == i ? new Color(0.15f, 0.45f, 0.7f) : UIFactory.ButtonColor;

            int idx = d.HistoryIndex, total = d.Machine != null ? d.Machine.History.Count : 0;
            string newer = idx >= 0 && idx < total - 1 ? "　<color=#FFD060>新しい荷物あり（→）</color>" : "";
            status.text = bag == null ? "" : $"表示：{XRayDisplay.ModeName(d.Mode)}　倍率：{d.Zoom:0.0}倍　荷物 {idx + 1}/{total}{newer}　　ホイール：拡大縮小　ドラッグ：移動　クリック：印";
            info.text = BuildInfo(bag, ai.Count, d.Config);
        }

        public static string BuildInfo(BaggageInstance bag, int aiCount = 0, XRayConfig cfg = null)
        {
            if (bag == null) return "<color=#7F8C99>表示中の荷物はありません</color>";
            var sb = new System.Text.StringBuilder();
            sb.Append($"<color=#66D1FF><b>荷物ID</b></color>　{bag.Id}\n");
            sb.Append($"<color=#66D1FF><b>種類</b></color>　{bag.TypeName}\n");
            sb.Append($"<color=#66D1FF><b>所有者</b></color>\n{bag.Owner}\n");
            string scan = bag.Scan == ScanState.Complete ? "<color=#80F29A>スキャン済み</color>" : bag.Scan == ScanState.Partial ? $"<color=#FFB060>スキャン途中（{bag.Revealed * 100f:0}%）</color>" : "未検査";
            sb.Append($"<color=#66D1FF><b>検査状況</b></color>　{scan}\n");
            sb.Append($"<color=#66D1FF><b>疑わしい箇所の印</b></color>　{bag.Marks.Count} か所\n\n");
            sb.Append("<color=#66D1FF><b>申告内容</b></color>\n");
            var p = bag.Passenger;
            sb.Append($"「{(p != null ? p.Form.Contents : bag.Declaration)}」\n");
            if (p != null)
                sb.Append($"食品・動植物：{(p.Form.FoodAnimalPlant ? "はい" : "いいえ")}　現金・高額品：{(p.Form.CashValuables ? "はい" : "いいえ")}　禁止品：{(p.Form.Prohibited ? "はい" : "いいえ")}\n");
            sb.Append("\n");
            var em = EquipmentManager.Instance;
            if (em != null && bag.Scan == ScanState.Complete)
            {
                if (em.AnalysisLevel > 0) sb.Append(aiCount > 0 ? $"<color=#FFD34D>解析支援：要注意物を {aiCount} 件検知（黄色の枠）</color>\n" : "解析支援：要注意物は検知されませんでした\n");
                if (em.ShowsItemCount) sb.Append($"写っている物：約 {bag.Items.Count} 点\n");
                if (em.ShowsMaterials && cfg != null)
                {
                    var t = bag.GetImage(cfg).Totals();
                    float o = t.x * cfg.organicAttenuation, i = t.y * cfg.inorganicAttenuation, m = t.z * cfg.metalAttenuation, sum = Mathf.Max(0.001f, o + i + m);
                    sb.Append($"材質の割合：有機物 {o / sum * 100f:0}%・無機物 {i / sum * 100f:0}%・金属 {m / sum * 100f:0}%\n");
                }
            }
            foreach (var a in bag.Advice) sb.Append($"<color=#9FE0FF>{a}</color>\n");
            sb.Append("\n<color=#66D1FF><b>色の見方</b></color>\n");
            sb.Append("<color=#FFA040>■橙</color>：有機物（食品・衣類・紙・植物）\n");
            sb.Append("<color=#58C850>■緑</color>：無機物（ガラス・陶器・土・アルミ）\n");
            sb.Append("<color=#4070F0>■青</color>：金属（鉄・刃物・電池）\n");
            sb.Append("■黒：X線が通らないほど厚い・重い物\n\n");
            sb.Append("<size=20><color=#7F8C99>申告内容と画像を見比べて、疑わしい箇所に印を付けておきましょう。\n判断は乗客に話しかけて行います。中身を確かめたいときは「追加検査」で二次検査室へ。</color></size>");
            return sb.ToString();
        }
    }
}
