using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// コードで UI を組み立てる共通部品。
    /// 空港の業務端末をイメージした配色（紺・水色）。フォントは OS の日本語フォント。
    /// </summary>
    public static class UIFactory
    {
        static readonly string[] FontCandidates = { "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Yu Gothic UI", "Meiryo", "Noto Sans CJK JP", "Arial" };
        static Font font;
        public static Font Font => font != null ? font : (font = Font.CreateDynamicFontFromOSFont(FontCandidates, 48));

        public static readonly Color Accent = new Color(0.4f, 0.82f, 1f);
        public static readonly Color Good = new Color(0.5f, 0.95f, 0.6f);
        public static readonly Color Gold = new Color(1f, 0.85f, 0.4f);
        public static readonly Color Warn = new Color(1f, 0.62f, 0.3f);
        public static readonly Color Muted = new Color(0.62f, 0.68f, 0.75f);
        public static readonly Color PanelColor = new Color(0.035f, 0.06f, 0.1f, 0.98f);
        public static readonly Color HeaderColor = new Color(0.08f, 0.2f, 0.34f, 1f);
        public static readonly Color ButtonColor = new Color(0.13f, 0.24f, 0.36f);
        public static readonly Color HudPanel = new Color(0.012f, 0.03f, 0.055f, 0.9f);
        public static readonly Color Border = new Color(0.4f, 0.82f, 1f, 0.22f);

        static Sprite rounded, roundedGrad;
        /// <summary>角丸（9スライス）。パネル・帯に使う</summary>
        public static Sprite Rounded => rounded != null ? rounded : (rounded = MakeRounded(48, 10, false));
        /// <summary>角丸＋上が明るい縦グラデーション。ボタンに使う</summary>
        public static Sprite RoundedGrad => roundedGrad != null ? roundedGrad : (roundedGrad = MakeRounded(48, 10, true));

        static Sprite MakeRounded(int n, int r, bool grad)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "UIRounded" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    float v = grad ? Mathf.Lerp(0.82f, 1f, y / (float)(n - 1)) : 1f;
                    // 上端に細いハイライト
                    if (grad && y >= n - 2 && a > 0.5f) v = 1f;
                    byte b = (byte)(v * 255f);
                    px[y * n + x] = new Color32(b, b, b, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        /// <summary>画像を角丸にする（細い線には使わない）</summary>
        public static Image Round(Image img, bool grad = false)
        {
            var sz = img.rectTransform.sizeDelta;
            if (sz.x > 0f && sz.y > 0f && Mathf.Min(sz.x, sz.y) < 20f) return img;
            img.sprite = grad ? RoundedGrad : Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.4f;
            return img;
        }

        /// <summary>長い文字をボタンや枠の中に収める（はみ出すときだけ文字を小さくする）</summary>
        public static Text Fit(Text t, int max, float pad = 24f)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Min(14, max); t.resizeTextMaxSize = max; t.fontSize = max;
            var rt = t.rectTransform; rt.sizeDelta = new Vector2(rt.sizeDelta.x - pad, rt.sizeDelta.y);
            return t;
        }

        /// <summary>HUD 用の半透明パネル（角丸・左にアクセント線）</summary>
        public static Image HudBox(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null, Color? accent = null)
        {
            var img = Round(Box(parent, name, anchor, pos, size, HudPanel, pivot));
            var line = Box(img.transform, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(4f, 0f), accent ?? Accent, new Vector2(0f, 0.5f));
            line.rectTransform.anchorMin = new Vector2(0f, 0f); line.rectTransform.anchorMax = new Vector2(0f, 1f);
            line.rectTransform.offsetMin = new Vector2(0f, 8f); line.rectTransform.offsetMax = new Vector2(4f, -8f);
            return img;
        }

        /// <summary>操作説明（タイトル・一時停止・勤務情報で共通）</summary>
        public static string ControlsText
        {
            get
            {
                string K(string a) => GameSettings.KeyName(a);
                return $"{K("forward")}{K("left")}{K("back")}{K("right")}：移動　　{K("dash")}：小走り　　マウス：視点\n" +
                       $"{K("interact")}／左クリック：操作・荷物を持つ／置く・話しかける\n" +
                       $"{K("info")}：勤務情報の表示・非表示　{K("manual")}：税関検査マニュアル\n" +
                       "Esc：メニュー（モニター・端末からは戻る）\n" +
                       "X線画面：ホイールで拡大、ドラッグで移動、クリックで印\n" +
                       "　1〜6：表示モード　← →：前後の荷物　R：表示を戻す\n" +
                       "右クリック：モニターから離れる";
            }
        }

        /// <summary>見出し帯つきの窓。戻り値は窓本体</summary>
        public static Image Window(Transform parent, string name, string title, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var win = Round(Box(parent, name, anchor, pos, size, PanelColor, null, true));
            win.gameObject.AddComponent<UIFade>();
            var edge = win.gameObject.AddComponent<Outline>();
            edge.effectColor = Border; edge.effectDistance = new Vector2(1.5f, -1.5f);
            var head = Box(win.transform, "Header", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, 56f), HeaderColor, new Vector2(0.5f, 1f));
            Box(head.transform, "Line", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size.x, 3f), Accent, new Vector2(0.5f, 0f));
            Box(head.transform, "Tag", new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(6f, 26f), Gold, new Vector2(0f, 0.5f));
            Label(head.transform, "Title", "<b>" + title + "</b>", 28, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(size.x - 72f, 56f), new Vector2(0f, 0.5f));
            if (size.x >= 900f)
                Label(head.transform, "System", "JAPAN CUSTOMS  ·  CHECKPOINT SYSTEM", 15, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(420f, 56f), new Vector2(1f, 0.5f)).color = new Color(0.55f, 0.7f, 0.85f, 0.7f);
            return win;
        }

        public static Canvas Canvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            // 16:10 など横幅が狭い画面でも 1920x1080 の範囲がすべて収まるようにする（MacBook で右端が切れない）
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Vector2? pivot = null, bool raycast = false)
        {
            var img = Rect(parent, name, anchor, pos, size, pivot).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Vector2? pivot = null)
        {
            var t = Rect(parent, name, anchor, pos, box, pivot).gameObject.AddComponent<Text>();
            t.font = Font; t.fontSize = size; t.alignment = align; t.text = text; t.color = Color.white;
            t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.85f);
            sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        /// <summary>横長のゲージ。戻り値の fill を SetBar で 0〜1 にする</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color fillColor, Vector2? pivot = null)
        {
            var bg = Box(parent, name, anchor, pos, size, new Color(0, 0, 0, 0.6f), pivot);
            var f = Box(bg.transform, "Fill", Vector2.zero, Vector2.zero, Vector2.zero, fillColor);
            var rt = f.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 0.5f); rt.offsetMin = rt.offsetMax = Vector2.zero;
            return f;
        }

        public static void SetBar(Image fill, float v) => fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);

        public static Button Button(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick)
        {
            var img = Round(Box(parent, name, anchor, pos, size, ButtonColor, null, true), true);
            var edge = img.gameObject.AddComponent<Outline>();
            edge.effectColor = Border; edge.effectDistance = new Vector2(1f, -1f);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.45f, 1.5f, 1.6f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.8f, 0.85f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            b.onClick.AddListener(() => onClick?.Invoke());
            img.gameObject.AddComponent<ButtonFeel>();
            Label(img.transform, "Text", text, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return b;
        }
    }
}
