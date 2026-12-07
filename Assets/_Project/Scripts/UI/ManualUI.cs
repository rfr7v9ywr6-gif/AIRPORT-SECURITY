using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 税関検査マニュアル（検査員ハンドブック）の画面。業務端末のような見た目で、
    /// 上に国・地域のタブ、左にカテゴリーと検索、中央に項目の一覧、右に詳細ページ（イラスト・X線像・問題点・確認ポイント・判定・対応・類似品・各国の扱い）。
    /// </summary>
    public class ManualUI : MonoBehaviour
    {
        [SerializeField] GameManager game;

        static ManualUI instance;
        /// <summary>検索欄に入力中か（H キーで閉じないようにする）</summary>
        public static bool IsTyping => instance != null && instance.search != null && instance.search.isFocused;

        GameObject panel;
        InputField search;
        Text footer, detailHead, detailBody, statusBadge, countLabel, emptyText;
        RawImage illust, xray;
        Text illustCaption, xrayCaption;
        readonly List<(Button b, Text t, ManualCategory? cat)> catButtons = new List<(Button, Text, ManualCategory?)>();
        readonly List<(Button b, Text t, RuleSet country)> countryButtons = new List<(Button, Text, RuleSet)>();
        readonly List<(Button b, Text t)> entryButtons = new List<(Button, Text)>();
        Button discoveredToggle;
        List<ManualCatalog.Entry> shownEntries = new List<ManualCatalog.Entry>();
        ManualCategory? category;
        bool discoveredOnly;
        RuleSet country;
        ManualCatalog.Entry selected;
        string lastQuery = "";
        readonly Dictionary<ItemData, Texture2D> xrayCache = new Dictionary<ItemData, Texture2D>();

        public bool IsOpen => panel.activeSelf;
        public ManualCatalog.Entry Selected => selected;
        public RuleSet Country => country;
        public int ShownCount => shownEntries.Count;
        public string DetailText => detailHead.text + "\n" + statusBadge.text + "\n" + detailBody.text;
        public string FooterText => footer.text;

        void Awake()
        {
            instance = this;
            var canvas = UIFactory.Canvas(transform, "ManualCanvas", 40).transform;
            var bg = UIFactory.Stretch(canvas, "Manual").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.88f);
            panel = bg.gameObject;
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", "検査員ハンドブック ― 税関検査マニュアル", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1860, 1030));
            var w = win.transform;
            // 見出しの右端の「JAPAN CUSTOMS · CHECKPOINT SYSTEM」と重ならないよう、その表記は閉じる案内の左へずらす
            var sys = w.Find("Header/System") as RectTransform;
            if (sys != null) sys.anchoredPosition = new Vector2(-250f, 0f);
            UIFactory.Label(w.Find("Header"), "Close", "H / Esc：閉じる", 22, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-24, 0), new Vector2(400, 50), new Vector2(1f, 0.5f)).color = UIFactory.Muted;

            // 国・地域のタブ
            UIFactory.Label(w, "CountryHead", "適用規則", 22, TextAnchor.MiddleLeft, tl, new Vector2(30, -88), new Vector2(120, 40), new Vector2(0f, 0.5f)).color = UIFactory.Accent;
            var mm = FindAnyObjectByType<ManualManager>();
            float cx = 140f;
            if (mm != null)
                foreach (var c in mm.Catalog.countries)
                {
                    if (c == null) continue;
                    var cc = c;
                    var b = UIFactory.Button(w, "Country_" + c.code, c.countryName, tl, new Vector2(cx, -64), new Vector2(200, 48), () => { AudioManager.Play(Sfx.UiClick); country = cc; });
                    b.GetComponent<RectTransform>().pivot = tl;
                    var t = b.GetComponentInChildren<Text>(); t.fontSize = 22;
                    countryButtons.Add((b, t, c));
                    cx += 208f;
                }

            // 左：検索・カテゴリー
            search = CreateInput(w, new Vector2(30, -128), new Vector2(340, 54));
            void Cat(string label, ManualCategory? c, float y)
            {
                var b = UIFactory.Button(w, "Cat_" + (c.HasValue ? c.Value.ToString() : "All"), label, tl, new Vector2(30, y), new Vector2(340, 58), () => { AudioManager.Play(Sfx.UiClick); category = c; });
                b.GetComponent<RectTransform>().pivot = tl;
                var t = b.GetComponentInChildren<Text>(); t.fontSize = 22; t.alignment = TextAnchor.MiddleLeft; t.rectTransform.anchoredPosition = new Vector2(16, 0);
                catButtons.Add((b, t, c));
            }
            Cat("すべて", null, -196);
            float cy = -262;
            foreach (ManualCategory c in System.Enum.GetValues(typeof(ManualCategory))) { Cat(ManualCatalog.CategoryName(c), c, cy); cy -= 66; }
            discoveredToggle = UIFactory.Button(w, "Discovered", "", tl, new Vector2(30, cy - 14), new Vector2(340, 54), () => { AudioManager.Play(Sfx.UiClick); discoveredOnly = !discoveredOnly; });
            discoveredToggle.GetComponent<RectTransform>().pivot = tl;
            discoveredToggle.GetComponentInChildren<Text>().fontSize = 21;
            countLabel = UIFactory.Label(w, "Count", "", 20, TextAnchor.UpperLeft, tl, new Vector2(34, cy - 84), new Vector2(340, 120), tl);
            countLabel.color = UIFactory.Muted;
            countLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 中央：項目の一覧
            UIFactory.Box(w, "ListBg", tl, new Vector2(390, -128), new Vector2(450, 780), new Color(0.05f, 0.09f, 0.14f, 1f), tl);
            for (int i = 0; i < 22; i++)
            {
                int idx = i;
                var b = UIFactory.Button(w, "Entry" + i, "", tl, new Vector2(398, -136 - i * 35), new Vector2(434, 33), () => SelectIndex(idx));
                b.GetComponent<RectTransform>().pivot = tl;
                var t = b.GetComponentInChildren<Text>(); t.fontSize = 19; t.alignment = TextAnchor.MiddleLeft; t.rectTransform.anchoredPosition = new Vector2(12, 0);
                entryButtons.Add((b, t));
            }
            emptyText = UIFactory.Label(w, "Empty", "", 22, TextAnchor.UpperCenter, tl, new Vector2(400, -160), new Vector2(430, 200), tl);
            emptyText.color = UIFactory.Muted;
            emptyText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 右：詳細ページ
            float dx = 862f;
            detailHead = UIFactory.Label(w, "DetailHead", "", 30, TextAnchor.UpperLeft, tl, new Vector2(dx, -126), new Vector2(970, 80), tl);
            detailHead.horizontalOverflow = HorizontalWrapMode.Wrap;
            var ib = UIFactory.Box(w, "IllustBg", tl, new Vector2(dx, -206), new Vector2(240, 170), new Color(0.95f, 0.95f, 0.93f), tl);
            illust = Raw(ib.transform);
            illustCaption = UIFactory.Label(w, "IllustCap", "イラスト", 17, TextAnchor.UpperCenter, tl, new Vector2(dx, -378), new Vector2(240, 22), tl);
            var xb = UIFactory.Box(w, "XRayBg", tl, new Vector2(dx + 252, -206), new Vector2(240, 170), Color.white, tl);
            xray = Raw(xb.transform);
            xrayCaption = UIFactory.Label(w, "XRayCap", "X線での見え方", 17, TextAnchor.UpperCenter, tl, new Vector2(dx + 252, -378), new Vector2(240, 22), tl);
            illustCaption.color = xrayCaption.color = UIFactory.Muted;
            statusBadge = UIFactory.Label(w, "Status", "", 20, TextAnchor.UpperLeft, tl, new Vector2(dx + 510, -204), new Vector2(460, 200), tl);
            statusBadge.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusBadge.lineSpacing = 1.08f;
            detailBody = UIFactory.Label(w, "DetailBody", "", 19, TextAnchor.UpperLeft, tl, new Vector2(dx, -408), new Vector2(970, 495), tl);
            detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailBody.verticalOverflow = VerticalWrapMode.Truncate;
            detailBody.lineSpacing = 1.05f;

            // 下：出典と注意書き
            UIFactory.Box(w, "FooterLine", new Vector2(0.5f, 0f), new Vector2(0, 112), new Vector2(1800, 2), new Color(0.3f, 0.45f, 0.6f, 0.5f));
            footer = UIFactory.Label(w, "Footer", "", 16, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(30, 104), new Vector2(1800, 96), new Vector2(0f, 1f));
            footer.verticalOverflow = VerticalWrapMode.Truncate;
            footer.horizontalOverflow = HorizontalWrapMode.Wrap;
            footer.color = UIFactory.Muted;
            panel.SetActive(false);
        }

        static RawImage Raw(Transform parent)
        {
            var r = new GameObject("Image", typeof(RectTransform)).AddComponent<RawImage>();
            r.rectTransform.SetParent(parent, false);
            r.raycastTarget = false;
            return r;
        }

        InputField CreateInput(Transform parent, Vector2 pos, Vector2 size)
        {
            var tl = new Vector2(0f, 1f);
            var box = UIFactory.Box(parent, "Search", tl, pos, size, new Color(0.92f, 0.94f, 0.96f), tl, true);
            var field = box.gameObject.AddComponent<InputField>();
            var text = UIFactory.Label(box.transform, "Text", "", 24, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(6, 0), size - new Vector2(28, 10));
            text.color = new Color(0.1f, 0.12f, 0.15f);
            text.supportRichText = false;
            Destroy(text.GetComponent<Shadow>());
            var ph = UIFactory.Label(box.transform, "Placeholder", "検索（例：りんご・knife）", 21, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(6, 0), size - new Vector2(28, 10));
            ph.color = new Color(0.45f, 0.5f, 0.55f);
            Destroy(ph.GetComponent<Shadow>());
            field.textComponent = text;
            field.placeholder = ph;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        void OnEnable() { game.StateChanged += OnState; game.ManualRequested += OnRequested; }
        void OnDisable() { game.StateChanged -= OnState; game.ManualRequested -= OnRequested; }

        void OnState(GameState s)
        {
            bool open = s == GameState.Manual;
            if (panel.activeSelf == open) return;
            panel.SetActive(open);
            if (open)
            {
                var mm = ManualManager.Instance;
                country = mm != null ? mm.CurrentCountry : null;
                AudioManager.Play(Sfx.UiClick);
            }
        }

        void OnRequested(string entryId)
        {
            var mm = ManualManager.Instance;
            if (mm == null || string.IsNullOrEmpty(entryId)) return;
            var e = mm.Catalog.Find(entryId);
            if (e == null || !mm.IsUnlocked(e)) return;
            category = e.category; discoveredOnly = false; search.text = "";
            Select(e);
        }

        /// <summary>アイテムの項目を開く（二次検査画面などから）</summary>
        public static void OpenFor(ItemData item)
        {
            var mm = ManualManager.Instance;
            var e = mm != null ? mm.Catalog.ForItem(item) : null;
            if (e != null && !mm.IsUnlocked(e)) { GameManager.Instance?.Notify("この項目はまだマニュアルに載っていません（判断すると追加されます）"); e = null; }
            GameManager.Instance?.OpenManual(e?.id);
        }

        public void SetQuery(string q) { search.text = q; }
        public void SetCategory(ManualCategory? c) => category = c;
        public void SetCountry(RuleSet c) => country = c;
        public void SetDiscoveredOnly(bool on) => discoveredOnly = on;

        void SelectIndex(int i)
        {
            if (i < 0 || i >= shownEntries.Count) return;
            var e = shownEntries[i];
            if (!ManualManager.Instance.IsUnlocked(e)) { AudioManager.Play(Sfx.Deny); return; }
            AudioManager.Play(Sfx.UiClick);
            Select(e);
        }

        public void Select(ManualCatalog.Entry e)
        {
            selected = e;
            ManualManager.Instance?.MarkSeen(e);
        }

        void Update()
        {
            if (!panel.activeSelf) return;
            var mm = ManualManager.Instance;
            if (mm == null) return;
            if (country == null) country = mm.CurrentCountry;
            shownEntries = mm.Search(search.text, category, discoveredOnly);
            if (search.text != lastQuery) { lastQuery = search.text; var first = shownEntries.FirstOrDefault(mm.IsUnlocked); if (first != null && !string.IsNullOrEmpty(lastQuery)) Select(first); }
            if (selected == null) { var first = shownEntries.FirstOrDefault(mm.IsUnlocked); if (first != null) Select(first); }
            RefreshLists(mm);
            RefreshDetail(mm);
        }

        void RefreshLists(ManualManager mm)
        {
            var current = mm.CurrentCountry;
            foreach (var (b, t, c) in countryButtons)
            {
                b.GetComponent<Image>().color = c == country ? new Color(0.15f, 0.45f, 0.7f) : UIFactory.ButtonColor;
                t.text = c.countryName + (c == current ? "<size=16><color=#FFD34D> 担当</color></size>" : "");
            }
            foreach (var (b, t, c) in catButtons)
            {
                var all = mm.Catalog.entries.Where(e => !c.HasValue || e.category == c.Value).ToList();
                int unlocked = all.Count(mm.IsUnlocked), fresh = all.Count(mm.IsNew);
                t.text = $"{(c.HasValue ? ManualCatalog.CategoryName(c.Value) : "すべて")}　<color=#9FB0C0>{unlocked}/{all.Count}</color>" + (fresh > 0 ? $"　<color=#FFD34D>NEW {fresh}</color>" : "");
                b.GetComponent<Image>().color = Equals(c, category) ? new Color(0.15f, 0.45f, 0.7f) : UIFactory.ButtonColor;
            }
            discoveredToggle.GetComponentInChildren<Text>().text = discoveredOnly ? "✔ 勤務中に発見したもの" : "□ 勤務中に発見したもの";
            discoveredToggle.GetComponent<Image>().color = discoveredOnly ? new Color(0.15f, 0.45f, 0.7f) : UIFactory.ButtonColor;
            int total = mm.Catalog.entries.Count, have = mm.Catalog.entries.Count(mm.IsUnlocked);
            countLabel.text = $"掲載 {have}/{total} 項目。新しい検査対象が登場すると自動で追加されます。";
            for (int i = 0; i < entryButtons.Count; i++)
            {
                var (b, t) = entryButtons[i];
                bool on = i < shownEntries.Count;
                b.gameObject.SetActive(on);
                if (!on) continue;
                var e = shownEntries[i];
                bool open = mm.IsUnlocked(e);
                if (open)
                {
                    var st = mm.Status(e, country);
                    int found = mm.Discoveries(e);
                    string name = Short(e.title) == e.subcategory ? e.subcategory : $"{e.subcategory}：{Short(e.title)}";
                    t.text = $"<color={ManualCatalog.StatusColor(st)}>■</color> {name}" + (mm.IsNew(e) ? " <color=#FFD34D>NEW</color>" : "") + (found > 0 ? $" <color=#9FB0C0>発見{found}</color>" : "");
                }
                else t.text = $"<color=#5A6470>■ {e.subcategory}：？？？（未掲載）</color>";
                b.GetComponent<Image>().color = e == selected ? new Color(0.15f, 0.42f, 0.65f) : open ? UIFactory.ButtonColor : new Color(0.07f, 0.09f, 0.12f);
            }
            emptyText.text = shownEntries.Count == 0 ? (discoveredOnly ? "まだ勤務中に発見したものはありません。" : "見つかりませんでした。別の言葉で検索してください。") : "";
        }

        static string Abbrev(ManualStatus s) => s switch { ManualStatus.Allowed => "○可", ManualStatus.Conditional => "△条件", _ => "×禁止" };

        static string Short(string s)
        {
            int i = s.IndexOf('（');
            return i > 0 ? s.Substring(0, i) : s;
        }

        void RefreshDetail(ManualManager mm)
        {
            var e = selected;
            if (e == null || !mm.IsUnlocked(e))
            {
                detailHead.text = "項目を選んでください";
                detailBody.text = statusBadge.text = "";
                illust.enabled = xray.enabled = false;
                footer.text = CountryFooter(country);
                return;
            }
            var item = e.items.FirstOrDefault(i => i != null);
            detailHead.text = $"<b>{e.title}</b>\n<size=20><color=#9FB0C0>{ManualCatalog.CategoryName(e.category)} ＞ {e.subcategory}</color></size>";
            var it = IllustrationRenderer.Render(item, e.colors);
            Fit(illust, it, new Vector2(232, 162));
            if (item != null && !xrayCache.TryGetValue(item, out var xt)) { xt = IllustrationRenderer.RenderXRay(item, BaggageManager.Instance != null ? BaggageManager.Instance.XRayConfig : null); xrayCache[item] = xt; }
            Fit(xray, item != null ? xrayCache[item] : null, new Vector2(232, 162));

            var st = mm.Status(e, country);
            string note = mm.Note(e, country, out bool gameOnly);
            statusBadge.text =
                $"<color=#66D1FF>持ち込みの判定（{country?.countryName}）</color>　{(gameOnly ? "<color=#FFB060>［ゲーム独自のルール］</color>" : "<color=#9FB0C0>［参考：実際の制度を簡略化］</color>")}\n" +
                $"<size=32><b><color={ManualCatalog.StatusColor(st)}>{ManualCatalog.StatusName(st)}</color></b></size>\n{note}" +
                (mm.Catalog.countries.Count(c => c != null) > 1
                    ? "\n<size=17><color=#9FB0C0>各国：</color>" + string.Join("　", mm.Catalog.countries.Where(c => c != null).Select(c => { var s2 = mm.Status(e, c); return $"{c.countryName}<color={ManualCatalog.StatusColor(s2)}>{Abbrev(s2)}</color>"; })) + "</size>"
                    : "");

            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#66D1FF><b>どのような問題があるのか</b></color>\n").Append(e.problem).Append("\n\n");
            sb.Append("<color=#66D1FF><b>検査時に確認するポイント</b></color>\n");
            foreach (var c in e.checkpoints) sb.Append("・").Append(c).Append('\n');
            sb.Append("\n<color=#66D1FF><b>発見した場合の対応</b></color>\n").Append(e.response).Append("\n\n");
            sb.Append("<color=#66D1FF><b>間違えやすい類似アイテム</b></color>\n").Append(string.Join("／", e.similar)).Append("\n");
            int found = mm.Discoveries(e);
            sb.Append($"\n<color=#9FB0C0>勤務中の発見：{found} 回　該当するアイテム：{string.Join("・", e.items.Where(i => i != null).Select(i => i.displayName))}</color>");
            detailBody.text = sb.ToString();
            footer.text = CountryFooter(country);
        }

        static string CountryFooter(RuleSet c)
        {
            if (c == null) return "";
            return $"【{c.countryName}の規則について】{c.summary}\n出典（参考にした公的機関）：{c.sources}　／　{c.referenceNote}\n<color=#FFB060>注意：</color>{c.disclaimer}";
        }

        static void Fit(RawImage img, Texture tex, Vector2 box)
        {
            img.enabled = tex != null;
            if (tex == null) return;
            img.texture = tex;
            float a = (float)tex.width / tex.height;
            img.rectTransform.sizeDelta = box.x / box.y > a ? new Vector2(box.y * a, box.y) : new Vector2(box.x, box.x / a);
        }
    }
}
