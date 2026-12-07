using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// ゲーム中の画面表示（仕様書 3-2・16）：照準、見ている対象の名前と操作、お知らせ、勤務時間、操作のヒント。
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [SerializeField] GameManager game;

        GameObject root;
        Image dot, ring;
        Text targetName, targetAction, toast, clock, keys, centerHint, eventText, guide, story;
        Image storyBg;
        Image guideBg, optionsBg;
        Text options;
        float guideTimer;
        Image promptBg, toastBg;
        float toastTimer, toastSlide;
        Image keysBg, topLeftBg;
        Text brand;

        public string PromptName => targetName.text;
        public string PromptAction => targetAction.text;
        public string LastToast { get; private set; }

        void Awake()
        {
            Instance = this;
            var canvas = UIFactory.Canvas(transform, "HUDCanvas", 0).transform;
            // 警告時に画面の縁を赤く光らせる（root とは別。対応画面中でも見える）
            flash = UIFactory.Stretch(canvas, "AlertFlash").gameObject.AddComponent<Image>();
            flash.sprite = EdgeSprite(); flash.raycastTarget = false; flash.color = new Color(1f, 0.2f, 0.15f, 0f);
            root = UIFactory.Stretch(canvas, "HUD").gameObject;
            var c = new Vector2(0.5f, 0.5f);

            dot = UIFactory.Box(root.transform, "Dot", c, Vector2.zero, new Vector2(6, 6), new Color(1, 1, 1, 0.9f));
            ring = UIFactory.Box(root.transform, "Ring", c, Vector2.zero, new Vector2(26, 26), new Color(1f, 0.9f, 0.5f, 0.0f));
            ring.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.9f, 0.5f, 0.9f);

            promptBg = UIFactory.Round(UIFactory.Box(root.transform, "PromptBg", c, new Vector2(0, -88), new Vector2(560, 92), UIFactory.HudPanel));
            targetName = UIFactory.Label(promptBg.transform, "Name", "", 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(540, 40), c);
            targetAction = UIFactory.Label(promptBg.transform, "Action", "", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(540, 40), c);

            toastBg = UIFactory.HudBox(root.transform, "ToastBg", new Vector2(0.5f, 0f), new Vector2(0, 290), new Vector2(900, 60), null, UIFactory.Gold); // ガイドの枠（左下）と重ならない高さ
            toast = UIFactory.Label(toastBg.transform, "Toast", "", 27, TextAnchor.MiddleCenter, c, Vector2.zero, new Vector2(1500, 60));

            var tl = new Vector2(0f, 1f);
            topLeftBg = UIFactory.HudBox(root.transform, "TopLeftBg", tl, new Vector2(20, -20), new Vector2(640, 104), tl);
            brand = UIFactory.Label(root.transform, "Brand", "<b>AIRPORT SECURITY</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(38, -30), new Vector2(500, 34), tl);
            brand.color = UIFactory.Accent;
            clock = UIFactory.Label(root.transform, "Clock", "", 24, TextAnchor.UpperLeft, tl, new Vector2(38, -66), new Vector2(500, 60), tl);

            // ストーリー：いまの章と次の目標
            storyBg = UIFactory.HudBox(root.transform, "StoryBg", tl, new Vector2(20, -132), new Vector2(640, 78), tl, new Color(0.85f, 0.69f, 0.38f));
            story = UIFactory.Label(storyBg.transform, "Story", "", 19, TextAnchor.UpperLeft, tl, new Vector2(16, -8), new Vector2(612, 66), tl);
            story.horizontalOverflow = HorizontalWrapMode.Wrap;

            var tr = new Vector2(1f, 1f);
            keysBg = UIFactory.Round(UIFactory.Box(root.transform, "KeysBg", tr, new Vector2(-20, -20), new Vector2(820, 44), UIFactory.HudPanel, tr));
            keys = UIFactory.Label(keysBg.transform, "Keys", "Tab：勤務情報　H：検査マニュアル　Esc：メニュー", 20, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-18, 0), new Vector2(800, 40), new Vector2(1f, 0.5f));
            keys.color = new Color(0.78f, 0.86f, 0.94f);

            guideBg = UIFactory.HudBox(root.transform, "GuideBg", new Vector2(0f, 0f), new Vector2(24, 24), new Vector2(760, 48), new Vector2(0f, 0f), UIFactory.Good);
            guide = UIFactory.Label(guideBg.transform, "Guide", "", 21, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(16, 0), new Vector2(740, 44), new Vector2(0f, 0.5f));
            guide.color = new Color(0.85f, 0.92f, 1f);
            // ガイド：今できること（順番は自由）
            optionsBg = UIFactory.HudBox(root.transform, "GuideOptionsBg", new Vector2(0f, 0f), new Vector2(24, 80), new Vector2(760, 150), new Vector2(0f, 0f), new Color(0.55f, 0.75f, 0.95f));
            options = UIFactory.Label(optionsBg.transform, "GuideOptions", "", 19, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(16, -10), new Vector2(740, 140), new Vector2(0f, 1f));
            options.color = new Color(0.82f, 0.88f, 0.95f);
            options.horizontalOverflow = HorizontalWrapMode.Wrap;
            optionsBg.gameObject.SetActive(false);
            eventText = UIFactory.Label(root.transform, "Event", "", 26, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(1100, 40), new Vector2(0.5f, 1f));
            eventText.color = UIFactory.Gold;
            centerHint = UIFactory.Label(root.transform, "CenterHint", "", 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(1200, 40));
            Show(null, null, false);
        }

        void OnEnable()
        {
            game.Notified += OnNotify;
            game.Interaction.Refused += OnNotify;
        }

        void OnDisable()
        {
            game.Notified -= OnNotify;
            if (game.Interaction != null) game.Interaction.Refused -= OnNotify;
        }

        Image flash;
        float flashT;
        Color flashColor = new Color(1f, 0.2f, 0.15f);
        public static HUDController Instance { get; private set; }

        /// <summary>画面の縁を一瞬光らせる（警告は赤、発見は金色など）</summary>
        public static void Flash(Color c) { if (Instance == null) return; Instance.flashColor = c; Instance.flashT = 1f; }

        static Sprite edge;
        static Sprite EdgeSprite()
        {
            if (edge != null) return edge;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - n / 2f) / (n / 2f), dy = Mathf.Abs(y + 0.5f - n / 2f) / (n / 2f);
                    float d = Mathf.Max(dx, dy);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01((d - 0.7f) / 0.3f), 1.6f)));
                }
            tex.Apply();
            return edge = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>重要な警告（金属探知・探知犬・違反の発見など）</summary>
        static bool IsAlert(string m) => m.StartsWith("⚠") || m.Contains("探知犬が") || m.Contains("警報") || m.Contains("ゲートが反応") || m.Contains("発見");

        void OnNotify(string msg)
        {
            LastToast = msg;
            bool alert = !string.IsNullOrEmpty(msg) && IsAlert(msg);
            if (alert) { flashColor = new Color(1f, 0.2f, 0.15f); flashT = 1f; }
            var acc = toastBg.transform.Find("Accent");
            if (acc != null) acc.GetComponent<Image>().color = alert ? new Color(1f, 0.35f, 0.3f) : UIFactory.Gold;
            toast.text = msg;
            toastTimer = 3.5f;
            toastSlide = 1f;
            AudioManager.Play(Sfx.Notify, 0.6f);
        }

        void Update()
        {
            flashT = Mathf.MoveTowards(flashT, 0f, Time.unscaledDeltaTime * 0.9f);
            flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, 0.55f * flashT * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 18f)));
            var s = game.State;
            // 対応・二次検査・端末の画面を開いている間は隠す
            bool visible = s == GameState.Playing || s == GameState.Focus || s == GameState.Paused;
            root.SetActive(visible);
            if (!visible) return;

            toastTimer -= Time.unscaledDeltaTime;
            float a = Mathf.Clamp01(toastTimer / 0.4f);
            toastBg.gameObject.SetActive(a > 0f && !string.IsNullOrEmpty(toast.text));
            // 文字の長さに合わせて帯の幅を変える
            toastBg.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(toast.preferredWidth + 60f, 400f, 1560f), 60f);
            toastBg.color = new Color(UIFactory.HudPanel.r, UIFactory.HudPanel.g, UIFactory.HudPanel.b, 0.9f * a);
            toastSlide = Mathf.MoveTowards(toastSlide, 0f, Time.unscaledDeltaTime * 6f);
            toastBg.rectTransform.anchoredPosition = new Vector2(0, 150 - 24f * toastSlide * toastSlide);
            toast.color = new Color(1, 1, 1, a);

            var sm = ShiftManager.Instance;
            var pg = ProgressManager.Instance;
            string money = pg != null ? $"　<color=#FFD34D>{pg.Money:N0} 円</color>　{pg.RankName}" : "";
            if (sm != null && sm.OnDuty)
            {
                string left = sm.TimeLeft >= 0f ? $"　残り {ShiftManager.FormatTime(sm.TimeLeft)}" : "";
                clock.text = $"<color=#80F29A>勤務中</color>　{sm.Mission.title}\n<color=#9FB0C0>対応 {sm.Handled}/{sm.Target}{(sm.Mission.isCargo ? " 件" : " 人")}{left}</color>{money}";
            }
            else clock.text = $"<color=#FFB060>勤務前</color>　{game.FacilityName}\n<color=#9FB0C0>業務端末で勤務を開始</color>{money}";

            eventText.text = EventManager.Instance != null ? EventManager.Instance.StatusText : "";
            // 次にやること（0.5秒ごとに更新）
            guideTimer -= Time.unscaledDeltaTime;
            if (guideTimer <= 0f)
            {
                guideTimer = 0.5f;
                string g = s == GameState.Playing ? GuideHint.Current() : "";
                guide.text = string.IsNullOrEmpty(g) ? "" : "<color=#9FE6B0>おすすめ</color>　" + g;
                guideBg.gameObject.SetActive(!string.IsNullOrEmpty(g));
                if (!string.IsNullOrEmpty(g)) guideBg.rectTransform.sizeDelta = new Vector2(Mathf.Min(1100f, guide.preferredWidth + 40f), 48f);
                var opts = s == GameState.Playing ? GuideHint.Options() : null;
                bool showOpts = opts != null && opts.Count > 0;
                optionsBg.gameObject.SetActive(showOpts);
                if (showOpts)
                {
                    options.text = "<color=#BFD8F0>できること（順番は自由）</color>\n" + string.Join("\n", opts.Select(o => "・" + o));
                    float oh = 20f + options.preferredHeight;
                    optionsBg.rectTransform.sizeDelta = new Vector2(Mathf.Min(1000f, Mathf.Max(560f, options.preferredWidth + 40f)), oh);
                    options.rectTransform.sizeDelta = new Vector2(optionsBg.rectTransform.sizeDelta.x - 30f, oh);
                    optionsBg.rectTransform.anchoredPosition = new Vector2(24, guideBg.gameObject.activeSelf ? 80 : 24);
                }
            }
            var mc = MessageCenter.Instance; var ev = EvidenceManager.Instance;
            int unread = (mc != null ? mc.Unread : 0) + (ev != null ? ev.NewCount : 0);
            keysBg.rectTransform.sizeDelta = new Vector2(keys.preferredWidth + 40f, 44f);
            keys.text = $"{GameSettings.KeyName("info")}：勤務情報　{GameSettings.KeyName("manual")}：検査マニュアル　{GameSettings.KeyName("casefile")}：CASE FILE{(unread > 0 ? $"<color=#FFD34D>（新着 {unread}）</color>" : "")}　{GameSettings.KeyName("guide")}：ガイド　Esc：メニュー";
            var st = StoryManager.Instance;
            if (st != null && pg != null)
            {
                var ch = st.ChapterInfo;
                story.text = st.Completed ? $"<color=#D8B060>{StoryCatalog.OperationName}</color>　完結\n<color=#C8D8E8>{st.Objective}</color>"
                                          : $"<color=#D8B060>第{st.Chapter}章　{ch.Title}</color>　<color=#9FB0C0>{ch.Code}</color>\n<color=#C8D8E8>▶ {st.Objective}</color>";
            }
            // モニターを見ている間は画面の上に情報を重ねない
            bool full = s != GameState.Focus;
            topLeftBg.gameObject.SetActive(full); brand.gameObject.SetActive(full); clock.gameObject.SetActive(full); keysBg.gameObject.SetActive(full);
            storyBg.gameObject.SetActive(full && st != null && !string.IsNullOrEmpty(story.text));
            bool playing = s == GameState.Playing;
            dot.gameObject.SetActive(playing);
            ring.gameObject.SetActive(playing && game.Interaction.Target != null);
            if (playing && game.Interaction.Describe(out var n, out var h, out var can)) Show(n, h, can);
            else Show(null, null, false);

            if (s == GameState.Focus) centerHint.text = "";
            else if (playing && !game.IsCursorCaptured) centerHint.text = "画面をクリックすると操作できます";
            else centerHint.text = "";
        }

        void Show(string name, string hint, bool can)
        {
            bool has = name != null;
            promptBg.gameObject.SetActive(has);
            if (!has) { targetName.text = targetAction.text = ""; return; }
            targetName.text = name;
            targetAction.text = can ? $"<color=#66D1FF>[{GameSettings.KeyName("interact")}]</color> {hint}" : hint;
            targetAction.color = can ? Color.white : UIFactory.Warn;
        }
    }
}
