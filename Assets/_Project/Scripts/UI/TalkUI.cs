using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 乗客対応画面（仕様書 5-3・7・16-6）。左に乗客情報と申告書、中央に質問と回答、右に最終判断。
    /// 判断を選ぶと確認し、確定すると正誤と評価ポイントを表示する。
    /// </summary>
    public class TalkUI : MonoBehaviour
    {
        [SerializeField] GameManager game;

        GameObject panel, confirmRoot, resultRoot;
        StampFx stamp;

        static (string, Color) StampLabel(Decision d) => d switch
        {
            Decision.Pass => ("許可\nCLEARED", new Color(0.45f, 0.95f, 0.55f)),
            Decision.Confiscate => ("没収\nSEIZED", new Color(1f, 0.7f, 0.3f)),
            Decision.Security => ("警備引継\nDETAINED", new Color(1f, 0.38f, 0.32f)),
            Decision.Agency => ("専門機関\nREFERRED", new Color(0.5f, 0.78f, 1f)),
            _ => ("処理済\nPROCESSED", new Color(0.8f, 0.85f, 0.9f)),
        };
        Text info, log, confirmText, resultTitle, resultBody, scrollHint;
        ScrollRect logScroll;
        RectTransform logContent;
        int shownLines = -1;
        bool scrollToBottom;
        Decision pending;
        /// <summary>複数選べる処理（没収・警備・専門機関）：違反品ごとに処理が違うとき、いくつでも選べる</summary>
        readonly List<Decision> multi = new List<Decision>();
        readonly Dictionary<Decision, Image> decisionButtons = new Dictionary<Decision, Image>();
        public IReadOnlyList<Decision> MultiSelection => multi;
        static bool IsMulti(Decision d) => d == Decision.Confiscate || d == Decision.Security || d == Decision.Agency;
        Passenger shown;
        Text passportText, modeHead;
        RawImage photo;
        PortraitStage portrait;
        readonly List<GameObject> normalQuestions = new List<GameObject>(), interviewQuestions = new List<GameObject>();

        /// <summary>別室で座って問診している</summary>
        public bool InterviewMode => game.TalkTarget != null && game.TalkTarget.State == PassengerState.InInterview;

        public bool IsOpen => panel.activeSelf;
        public bool ResultShown => resultRoot.activeSelf;
        public string InfoText => info.text;
        public string LogText => log.text;
        /// <summary>会話ログの表示位置（0＝いちばん下＝最新、1＝いちばん上）</summary>
        public float LogScrollPosition => logScroll.verticalNormalizedPosition;
        /// <summary>会話ログが枠より長いか（スクロールが必要か）</summary>
        public bool LogOverflows => logContent.rect.height > ((RectTransform)logScroll.transform).rect.height + 1f;
        public JudgmentResult LastResult { get; private set; }

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "TalkCanvas", 16).transform;
            var bg = UIFactory.Stretch(canvas, "Talk").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.65f);
            panel = bg.gameObject;
            var c = new Vector2(0.5f, 0.5f);
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", "乗客対応", c, Vector2.zero, new Vector2(1820, 940));
            var w = win.transform;

            // 左：乗客情報・申告書
            UIFactory.Label(w, "InfoHead", "<b>書類・乗客情報・申告書</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(30, -76), new Vector2(560, 36), tl).color = UIFactory.Accent;
            // 旅券（顔写真つき）：写真と目の前の本人を見比べる
            var card = UIFactory.Box(w, "Passport", tl, new Vector2(30, -116), new Vector2(560, 218), new Color(0.16f, 0.12f, 0.2f, 1f), tl, true);
            portrait = PortraitStage.Create(transform);
            photo = new GameObject("Photo", typeof(RectTransform)).AddComponent<RawImage>();
            photo.transform.SetParent(card.transform, false);
            var pr = photo.rectTransform; pr.anchorMin = pr.anchorMax = pr.pivot = tl; pr.anchoredPosition = new Vector2(12, -12); pr.sizeDelta = new Vector2(155, 194);
            photo.texture = portrait.Texture;
            passportText = UIFactory.Label(card.transform, "PassportText", "", 19, TextAnchor.UpperLeft, tl, new Vector2(182, -12), new Vector2(366, 196), tl);
            passportText.horizontalOverflow = HorizontalWrapMode.Wrap;
            info = UIFactory.Label(w, "Info", "", 17, TextAnchor.UpperLeft, tl, new Vector2(30, -340), new Vector2(565, 580), tl);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.lineSpacing = 1.0f;

            // 中央：会話
            UIFactory.Box(w, "Div1", tl, new Vector2(610, -76), new Vector2(2, 830), new Color(0.3f, 0.45f, 0.6f, 0.5f), tl);
            modeHead = UIFactory.Label(w, "LogHead", "<b>質問する</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(640, -76), new Vector2(580, 36), tl);
            modeHead.color = UIFactory.Accent;
            // 会話ログ：長くなったらスクロールできる（新しい質問をすると自動でいちばん下＝最新を表示）
            var logBg = UIFactory.Box(w, "LogBg", tl, new Vector2(640, -120), new Vector2(580, 330), new Color(0.05f, 0.09f, 0.14f, 1f), tl, true);
            logBg.gameObject.AddComponent<RectMask2D>();
            logContent = UIFactory.Rect(logBg.transform, "LogContent", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(580, 0), new Vector2(0.5f, 1f));
            logContent.anchorMin = new Vector2(0f, 1f); logContent.anchorMax = new Vector2(1f, 1f); logContent.sizeDelta = new Vector2(0f, 0f);
            var layout = logContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 12);
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            logContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            log = UIFactory.Label(logContent, "Log", "", 21, TextAnchor.UpperLeft, tl, Vector2.zero, new Vector2(548, 0), tl);
            log.horizontalOverflow = HorizontalWrapMode.Wrap;
            log.verticalOverflow = VerticalWrapMode.Overflow;
            logScroll = logBg.gameObject.AddComponent<ScrollRect>();
            logScroll.content = logContent;
            logScroll.viewport = logBg.rectTransform;
            logScroll.horizontal = false;
            logScroll.vertical = true;
            logScroll.movementType = ScrollRect.MovementType.Clamped;
            logScroll.scrollSensitivity = 30f;
            logScroll.inertia = false;
            scrollHint = UIFactory.Label(w, "LogHint", "", 18, TextAnchor.UpperRight, tl, new Vector2(640, -452), new Vector2(580, 22), tl);
            scrollHint.color = UIFactory.Muted;
            float y = -478f;
            foreach (var q in Dialogue.All)
            {
                var qq = q;
                var b = UIFactory.Button(w, "Q" + q, Dialogue.Text(q), tl, new Vector2(640, y), new Vector2(580, 46), () => Ask(qq));
                b.GetComponent<RectTransform>().pivot = tl;
                var t = UIFactory.Fit(b.GetComponentInChildren<Text>(), 20);
                normalQuestions.Add(b.gameObject);
                y -= 52f;
            }
            // 別室での問診（座って詳しく聞く）
            y = -478f;
            foreach (var q in Interview.All)
            {
                var qq = q;
                var b = UIFactory.Button(w, "IQ" + q, Interview.Text(q), tl, new Vector2(640, y), new Vector2(580, 40), () => AskInterview(qq));
                b.GetComponent<RectTransform>().pivot = tl;
                UIFactory.Fit(b.GetComponentInChildren<Text>(), 19);
                interviewQuestions.Add(b.gameObject);
                y -= 45f;
            }
            var body = UIFactory.Button(w, "BodyCheck", "専門職員に身体検査を依頼する", tl, new Vector2(640, y), new Vector2(580, 40), () => RequestBodyCheck());
            body.GetComponent<RectTransform>().pivot = tl;
            body.GetComponentInChildren<Text>().fontSize = 19;
            body.GetComponent<Image>().color = new Color(0.35f, 0.2f, 0.15f);
            interviewQuestions.Add(body.gameObject);

            // 右：最終判断
            UIFactory.Box(w, "Div2", tl, new Vector2(1250, -76), new Vector2(2, 830), new Color(0.3f, 0.45f, 0.6f, 0.5f), tl);
            UIFactory.Label(w, "DecHead", "<b>最終判断</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(1280, -76), new Vector2(500, 36), tl).color = UIFactory.Accent;
            var decisions = new (Decision d, string desc)[]
            {
                (Decision.Pass, "問題なし。入国・通過を認める"),
                (Decision.AdditionalInspection, "荷物を二次検査室で開けて調べる"),
                (Decision.Interview, "別室で座って詳しく話を聞く（判断は保留）"),
                (Decision.Confiscate, "持ち込めない物を没収・放棄させる"),
                (Decision.Security, "警備担当者・警察へ引き継ぐ"),
                (Decision.Agency, "検疫所・税関の担当部署へ引き継ぐ"),
            };
            y = -124f;
            foreach (var (d, desc) in decisions)
            {
                var dd = d;
                var b = UIFactory.Button(w, "D" + d, JudgmentManager.Name(d), tl, new Vector2(1280, y), new Vector2(510, 52), () => { AudioManager.Play(Sfx.UiClick); RequestDecision(dd); });
                b.GetComponent<RectTransform>().pivot = tl;
                b.GetComponentInChildren<Text>().fontSize = 25;
                decisionButtons[d] = b.GetComponent<Image>();
                UIFactory.Label(w, "Desc" + d, desc, 18, TextAnchor.UpperLeft, tl, new Vector2(1284, y - 55), new Vector2(510, 24), tl).color = UIFactory.Muted;
                y -= 82f;
            }
            confirmRoot = UIFactory.Box(w, "Confirm", tl, new Vector2(1280, -620), new Vector2(510, 160), new Color(0.12f, 0.16f, 0.22f), tl, true).gameObject;
            confirmText = UIFactory.Label(confirmRoot.transform, "Text", "", 23, TextAnchor.UpperLeft, tl, new Vector2(16, -14), new Vector2(478, 80), tl);
            confirmText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var ok = UIFactory.Button(confirmRoot.transform, "Yes", "確定する", new Vector2(0f, 0f), new Vector2(16, 16), new Vector2(230, 56), () => Confirm());
            ok.GetComponent<RectTransform>().pivot = new Vector2(0f, 0f);
            var ng = UIFactory.Button(confirmRoot.transform, "No", "やめる", new Vector2(1f, 0f), new Vector2(-16, 16), new Vector2(230, 56), () => { confirmRoot.SetActive(false); multi.Clear(); });
            ng.GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            confirmRoot.SetActive(false);

            UIFactory.Button(w, "Close", "閉じる（Esc）", new Vector2(1f, 0f), new Vector2(-30, 26), new Vector2(510, 58), () => game.CloseOverlay()).GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            UIFactory.Button(w, "Manual", "検査マニュアル（H）", new Vector2(1f, 0f), new Vector2(-30, 98), new Vector2(510, 58), () => { AudioManager.Play(Sfx.UiClick); game.OpenManual(); }).GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);

            // 結果
            resultRoot = UIFactory.Round(UIFactory.Box(panel.transform, "Result", c, Vector2.zero, new Vector2(1100, 720), new Color(0.03f, 0.06f, 0.1f, 1f), null, true)).gameObject;
            resultRoot.AddComponent<Outline>().effectColor = UIFactory.Accent;
            resultTitle = UIFactory.Label(resultRoot.transform, "Title", "", 52, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -56), new Vector2(1000, 80));
            resultBody = UIFactory.Label(resultRoot.transform, "Body", "", 24, TextAnchor.UpperLeft, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(1000, 450), new Vector2(0.5f, 1f));
            resultBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            resultBody.lineSpacing = 1.2f;
            UIFactory.Button(resultRoot.transform, "ResultClose", "次の乗客へ", new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(360, 66), () => { resultRoot.SetActive(false); game.CloseOverlay(); });
            stamp = StampFx.Create(resultRoot.transform, new Vector2(1f, 1f), new Vector2(-190, -90));
            resultRoot.SetActive(false);
            panel.SetActive(false);
        }

        void Update()
        {
            bool show = (game.State == GameState.Talk && game.TalkTarget != null) || resultRoot.activeSelf;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (!show) { if (shown != null) portrait.Hide(); shown = null; return; }
            if (game.TalkTarget != null && game.TalkTarget != shown)
            {
                shown = game.TalkTarget;
                shownLines = -1;
                confirmRoot.SetActive(false);
                multi.Clear();
                if (shown.Data.Conversation.Count == 0) shown.Data.Conversation.Add($"<color=#9FB0C0>{NoBreak(shown.Data.Name)}：</color>こんにちは。");
                if (shown.Data.Passport != null) portrait.Show(shown.Data.Passport.PhotoSeed);
            }
            bool iv = InterviewMode;
            foreach (var g in normalQuestions) if (g.activeSelf == iv) g.SetActive(!iv);
            foreach (var g in interviewQuestions) if (g.activeSelf != iv) g.SetActive(iv);
            modeHead.text = iv ? "<b>別室での問診</b>　<size=19><color=#9FB0C0>座って詳しく話を聞く</color></size>" : "<b>質問する</b>";
            if (shown != null) Refresh(shown);
            foreach (var kv in decisionButtons) kv.Value.color = multi.Contains(kv.Key) ? new Color(0.55f, 0.35f, 0.1f) : UIFactory.ButtonColor;
        }

        void Refresh(Passenger p)
        {
            var d = p.Data;
            var bag = d.Bag;
            var pp = d.Passport;
            passportText.text = pp == null ? "" :
                $"<color=#D8B060><b>旅券 PASSPORT</b></color>\n氏名　<b>{pp.Name}</b>" + (string.IsNullOrEmpty(pp.FormerName) ? "" : $"\n<size=17>（旧姓：{pp.FormerName}）</size>") +
                $"\n国籍　{pp.Nationality}\n番号　{pp.Number}\n有効期限　{Documents.Date(pp.Expiry)}" + (Documents.IsExpired(pp) ? "　<color=#FF7060>期限切れ</color>" : "") +
                "\n<size=16><color=#9FB0C0>写真と本人の顔を見比べる</color></size>";
            var sb = new System.Text.StringBuilder();
            if (d.Boarding != null)
                sb.Append($"<color=#66D1FF><b>搭乗券</b></color> {d.Boarding.Name.Replace(' ', '\u00A0')}　{d.Boarding.FlightNo}便　{d.Boarding.From}発" + (string.IsNullOrEmpty(d.Boarding.Transit) ? "（直行）" : $"・{d.Boarding.Transit}経由") + $"　座席 {d.Boarding.Seat}\n");
            sb.Append($"<color=#66D1FF>氏名</color> {d.Name}　<color=#66D1FF>出発地（申告）</color> {d.Origin}　<color=#66D1FF>渡航先</color> {d.Destination}\n");
            sb.Append($"<color=#66D1FF>旅行目的（申告）</color> {d.Purpose}\n");
            sb.Append("<color=#66D1FF><b>申告書</b></color>\n");
            foreach (var g in new[] { DeclareGroup.FoodAnimalPlant, DeclareGroup.CashValuables, DeclareGroup.Prohibited })
                sb.Append($"・{(g == DeclareGroup.FoodAnimalPlant ? "食品・動植物" : g == DeclareGroup.CashValuables ? "現金・高額品（100万円超）" : "禁止・制限品")} → <b>{(d.Form.Declared(g) ? "<color=#FFD060>はい</color>" : "いいえ")}</b>\n");
            sb.Append($"・申告内容：「{d.Form.Contents}」\n");
            sb.Append("<color=#66D1FF><b>荷物</b></color>\n");
            if (bag != null)
            {
                sb.Append($"{bag.Label}\n");
                sb.Append($"X線検査：{(bag.Scan == ScanState.Complete ? "<color=#80F29A>スキャン済み</color>" : bag.Scan == ScanState.Partial ? "<color=#FFB060>途中</color>" : "<color=#FFB060>未検査</color>")}\n");
                sb.Append($"疑わしい箇所の印：{bag.Marks.Count} か所\n");
                sb.Append($"二次検査：{(bag.SecondaryDone ? $"<color=#80F29A>完了（違反として記録 {bag.SecondaryFlags.Count} 件）</color>" : bag.SecondaryRequested ? "指示済み（未完了）" : "なし")}\n");
            }
            if (bag != null && !string.IsNullOrEmpty(bag.TagMark)) sb.Append($"荷物タグ：{bag.TagMark}\n");
            if (d.Nervous) sb.Append("<color=#9FB0C0>様子：落ち着かない様子（緊張だけでは違反と判断しない）</color>\n");
            if (d.Findings.Count > 0)
            {
                sb.Append("<color=#66D1FF><b>問診で分かったこと</b></color>\n");
                foreach (var f in d.Findings) sb.Append($"<color={(f.StartsWith("矛盾") ? "#FFB060" : "#C8D8E8")}>・{f}</color>\n");
            }
            if (d.BodyChecked) sb.Append(d.BodyFound ? $"<color=#FF7060>身体検査（専門職員）：{string.Join("・", d.BodyItems.Select(i => i.displayName))}を発見</color>\n" : "<color=#80F29A>身体検査（専門職員）：異常なし</color>\n");
            var adv = Advisor.ForPassenger(d);
            if (adv.Count > 0) sb.Append("<color=#66D1FF><b>機器からの通知</b></color>\n" + Advisor.Format(adv.OrderByDescending(a => a.Warning).ToList(), 2));
            if (d.Hints.Count > 0 || (bag != null && bag.Advice.Count > 0))
            {
                sb.Append("<color=#66D1FF><b>参考情報</b></color>\n");
                foreach (var h in d.Hints) sb.Append($"<color=#9FE0FF>・{h}</color>\n");
                if (bag != null) foreach (var a in bag.Advice) sb.Append($"<color=#9FE0FF>・{a}</color>\n");
            }
            if (!p.HasDroppedBag) sb.Append("\n<color=#FFB060>まだ荷物を預けていません。判断は荷物を預けた後にできます。</color>");
            info.text = sb.ToString();
            // 会話は全部残し、増えたらいちばん下（最新）までスクロールする
            var lines = d.Conversation;
            if (lines.Count != shownLines)
            {
                shownLines = lines.Count;
                log.text = string.Join("\n", lines);
                scrollToBottom = true;
            }
            if (scrollToBottom)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(logContent);
                logScroll.verticalNormalizedPosition = 0f;
                scrollToBottom = false;
            }
            scrollHint.text = LogOverflows ? (logScroll.verticalNormalizedPosition > 0.02f ? "▼ 最新の会話は下にあります（ホイールでスクロール）" : "▲ ホイールで前の会話を表示") : "";
        }

        public void Ask(Question q)
        {
            var p = game.TalkTarget;
            if (p == null) return;
            var rng = PassengerManager.Instance != null ? PassengerManager.Instance.Rng : new System.Random();
            AudioManager.Play(Sfx.UiClick);
            p.Data.Conversation.Add($"<color=#66D1FF>あなた：</color>{Dialogue.Text(q)}");
            p.Data.Conversation.Add($"<color=#FFD9A0>{NoBreak(p.Data.Name)}：</color>{Dialogue.Answer(p.Data, q, rng)}");
        }

        /// <summary>別室での問診（座って詳しく聞く）</summary>
        public void AskInterview(InterviewQuestion q)
        {
            var p = game.TalkTarget;
            if (p == null || !InterviewMode) return;
            var rng = PassengerManager.Instance != null ? PassengerManager.Instance.Rng : new System.Random();
            AudioManager.Play(Sfx.UiClick);
            if (!p.Data.Interviewed) p.Data.Conversation.Add("<color=#D8B060>―― 別室での問診 ――</color>");
            p.Data.Conversation.Add($"<color=#66D1FF>あなた：</color>{Interview.Text(q)}");
            p.Data.Conversation.Add($"<color=#FFD9A0>{NoBreak(p.Data.Name)}：</color>{Interview.Ask(p.Data, q, rng)}");
        }

        /// <summary>専門職員に身体検査を依頼する（別室のみ。プレイヤー自身は身体検査をしない）</summary>
        public void RequestBodyCheck()
        {
            var p = game.TalkTarget;
            if (p == null) return;
            if (!InterviewMode) { game.Notify("身体の確認は、別室で専門職員に依頼します"); AudioManager.Play(Sfx.Deny); return; }
            var d = p.Data;
            if (d.BodyChecked) { game.Notify("身体検査はすでに行いました"); return; }
            d.BodyChecked = true;
            d.BodyFound = d.BodyItems.Count > 0;
            AudioManager.Play(Sfx.Button);
            d.Conversation.Add($"<color=#D8B060>専門職員：</color>{(d.BodyFound ? $"身体検査の結果、{string.Join("・", d.BodyItems.Select(i => i.displayName))}が見つかりました。" : "身体検査の結果、異常はありませんでした。ご協力ありがとうございました。")}");
            game.Notify(d.BodyFound ? "専門職員が身体検査で隠された物を見つけました" : "専門職員の身体検査：異常なし");
            if (d.BodyFound) StoryManager.Instance?.OnDiscovered(d);
        }

        /// <summary>名前の途中で改行されないようにする</summary>
        static string NoBreak(string s) => s.Replace(' ', '\u00A0');

        public void RequestDecision(Decision d)
        {
            var p = game.TalkTarget;
            if (p == null) return;
            if (!p.HasDroppedBag) { game.Notify("荷物を預ける前に判断はできません"); AudioManager.Play(Sfx.Deny); return; }
            if (d == Decision.AdditionalInspection && (p.State == PassengerState.ToSecondary || p.State == PassengerState.SecondaryWaiting))
            { game.Notify("すでに二次検査を指示しています"); return; }
            if (d == Decision.Interview && (p.State == PassengerState.ToInterview || p.State == PassengerState.InInterview))
            { game.Notify("すでに別室にいます"); return; }
            if (IsMulti(d))
            {
                // 没収・警備・専門機関は複数選べる（もう一度押すと外れる）
                if (!multi.Remove(d)) multi.Add(d);
                if (multi.Count == 0) { confirmRoot.SetActive(false); return; }
                multi.Sort((a, b) => JudgmentManager.ToDisposition(b).CompareTo(JudgmentManager.ToDisposition(a)));
                pending = multi[0];
                confirmText.text = $"<b>{string.Join("＋", multi.Select(JudgmentManager.Name))}</b> で確定しますか？\n<size=18>違反品ごとに処理が違うときは、ほかの処理も押して複数選べます</size>";
                confirmRoot.SetActive(true);
                return;
            }
            multi.Clear();
            pending = d;
            confirmText.text = $"<b>{JudgmentManager.Name(d)}</b> で確定しますか？" + (d == Decision.AdditionalInspection ? "\n（乗客は二次検査室に入って立ち会います）" : d == Decision.Interview ? "\n（乗客は別室で座って待ちます。別室に入って話しかけてください）" : "");
            confirmRoot.SetActive(true);
        }

        public JudgmentResult Confirm()
        {
            confirmRoot.SetActive(false);
            var p = game.TalkTarget;
            if (p == null) return null;
            var extra = IsMulti(pending) ? multi.Where(x => x != pending).ToList() : null;
            multi.Clear();
            var result = PassengerManager.Instance.Resolve(p, pending, extra);
            if (result == null) { game.CloseOverlay(); return null; }
            LastResult = result;
            resultTitle.text = result.Correct ? "<color=#80F29A>正しい判断</color>" : "<color=#FF7060>誤った判断</color>";
            resultBody.text = $"{p.Data.Name} さん　あなたの判断：<b>{result.ChosenName}</b>　正しい処理：<b>{string.Join("＋", (result.ExpectedSet.Count > 0 ? result.ExpectedSet : new List<Disposition> { result.Expected }).Select(RuleSet.Name))}</b>\n" +
                              $"評価ポイント：<b>{result.Points:+#;-#;0}</b>\n\n{result.Summary}";
            resultRoot.SetActive(true);
            var (sl, sc) = StampLabel(pending);
            stamp.Play(sl, sc);
            return result;
        }

        public void CloseResult() { resultRoot.SetActive(false); game.CloseOverlay(); }
    }
}
