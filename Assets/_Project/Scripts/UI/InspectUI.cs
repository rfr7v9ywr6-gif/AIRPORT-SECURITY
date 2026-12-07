using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 二次検査画面（仕様書 6・16-5）。荷物を開け（時間がかかる）、中のアイテムを1つずつ選んで確認し、
    /// 申告内容と照合して、違反品として記録する。「検査を完了」で結果を確定する。
    /// </summary>
    public class InspectUI : MonoBehaviour
    {
        [SerializeField] GameManager game;

        GameObject panel, listRoot, openingRoot;
        Text header, detail, summary, openingText;
        Image openingBar;
        readonly List<(Button button, Text label, int index)> rows = new List<(Button, Text, int)>();
        int selected = -1;
        float openProgress;
        Baggage shown;
        GameObject pickUpButton;
        InspectStage stage;
        RawImage view;
        Text viewHint, detailButtonText, advice;
        Image actionBar;
        GameObject actionRoot;
        Text actionText;
        float actionTimer, actionDuration;
        System.Action actionDone;
        // 工程の結果：3D表示の上のカード（最新の結果）と、右側の「検査の記録」
        GameObject resultCard;
        Text resultText, logText;
        Image resultAccent;
        float resultTimer;

        public InspectStage Stage => stage;

        public bool IsOpen => panel.activeSelf;
        public bool IsOpening => openingRoot.activeSelf;
        public int RowCount => rows.Count;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "InspectCanvas", 16).transform;
            var bg = UIFactory.Stretch(canvas, "Inspect").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.7f);
            panel = bg.gameObject;
            var c = new Vector2(0.5f, 0.5f);
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", "二次検査", c, Vector2.zero, new Vector2(1840, 1000));
            var w = win.transform;
            header = UIFactory.Label(w, "Header", "", 24, TextAnchor.UpperLeft, tl, new Vector2(30, -74), new Vector2(1780, 70), tl);
            header.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 3D表示（荷物を開けて中身を目で見る）
            stage = InspectStage.Create(transform);
            var viewFrame = UIFactory.Box(w, "ViewFrame", tl, new Vector2(28, -158), new Vector2(904, 560), new Color(0.3f, 0.45f, 0.6f, 0.6f), tl);
            view = new GameObject("View", typeof(RectTransform)).AddComponent<RawImage>();
            view.transform.SetParent(viewFrame.transform, false);
            var vr = view.rectTransform; vr.anchorMin = vr.anchorMax = vr.pivot = tl; vr.anchoredPosition = new Vector2(2, -2); vr.sizeDelta = new Vector2(900, 556);
            view.texture = stage.Texture;
            var vin = view.gameObject.AddComponent<ViewInput>();
            vin.Clicked = uv => { int i = stage.Pick(uv); if (i >= 0) { AudioManager.Play(Sfx.UiClick); selected = i; } };
            vin.Dragged = d => stage.Drag(d);
            vin.Scrolled = z => stage.Zoom(z);
            viewHint = UIFactory.Label(w, "ViewHint", "", 19, TextAnchor.UpperLeft, tl, new Vector2(30, -724), new Vector2(900, 30), tl);
            viewHint.color = UIFactory.Muted;
            var db = UIFactory.Button(viewFrame.transform, "DetailView", "詳しく見る", new Vector2(1f, 0f), new Vector2(-14, 14), new Vector2(230, 54), () => { AudioManager.Play(Sfx.UiClick); ToggleDetail(); });
            db.GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            detailButtonText = db.GetComponentInChildren<Text>(); detailButtonText.fontSize = 22;

            listRoot = UIFactory.Rect(w, "List", tl, new Vector2(960, -160), new Vector2(430, 620), tl).gameObject;
            UIFactory.Label(listRoot.transform, "Head", "<b>荷物の中身</b>（選んで確認）", 22, TextAnchor.UpperLeft, tl, Vector2.zero, new Vector2(430, 34), tl).color = UIFactory.Accent;

            detail = UIFactory.Label(w, "Detail", "", 18, TextAnchor.UpperLeft, tl, new Vector2(1410, -160), new Vector2(400, 340), tl);
            detail.verticalOverflow = VerticalWrapMode.Truncate;
            // 検査の記録（行った工程と結果。画面の後ろに隠れず、あとから見返せる）
            UIFactory.Box(w, "LogBg", tl, new Vector2(1400, -506), new Vector2(420, 206), new Color(0.03f, 0.07f, 0.12f, 0.9f), tl);
            logText = UIFactory.Label(w, "Log", "", 16, TextAnchor.UpperLeft, tl, new Vector2(1410, -512), new Vector2(400, 196), tl);
            logText.horizontalOverflow = HorizontalWrapMode.Wrap; logText.verticalOverflow = VerticalWrapMode.Truncate;
            advice = UIFactory.Label(w, "Advice", "", 16, TextAnchor.UpperLeft, tl, new Vector2(1410, -720), new Vector2(410, 110), tl);
            advice.verticalOverflow = VerticalWrapMode.Truncate;
            advice.horizontalOverflow = HorizontalWrapMode.Wrap;
            detail.horizontalOverflow = HorizontalWrapMode.Wrap;
            detail.lineSpacing = 1.05f;
            summary = UIFactory.Label(w, "Summary", "", 19, TextAnchor.UpperLeft, tl, new Vector2(960, -786), new Vector2(430, 100), tl); // 右の「機器からの通知」と重ならない幅
            summary.horizontalOverflow = HorizontalWrapMode.Wrap;

            var bl = new Vector2(0f, 0f);
            void Btn(string name, string label, float x, float width, System.Action a)
            {
                var b = UIFactory.Button(w, name, label, bl, new Vector2(x, 30), new Vector2(width, 64), () => { AudioManager.Play(Sfx.UiClick); a(); });
                b.GetComponent<RectTransform>().pivot = bl;
                b.GetComponentInChildren<Text>().fontSize = 26;
            }
            Btn("Flag", "違反品として記録／取り消し", 960, 430, ToggleFlag);
            Btn("Complete", "検査を完了", 1410, 400, Complete);
            // 開披検査の操作（3D表示の下）
            // 実際の開披検査の流れ：①荷物全体（外装・重さ・密度・拭き取り）→ ②中の物（開ける・量る）→ ③構造（内張り・本体の分解）
            void Act(string name, string label, float x, float y, System.Action a)
            {
                var b = UIFactory.Button(w, name, label, tl, new Vector2(x, y), new Vector2(220, 54), () => { AudioManager.Play(Sfx.UiClick); a(); });
                b.GetComponent<RectTransform>().pivot = tl;
                var t = b.GetComponentInChildren<Text>(); t.fontSize = 18;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 13; t.resizeTextMaxSize = 18; t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.rectTransform.sizeDelta = new Vector2(208, 50);
            }
            Act("Exterior", "外装を確認する", 30, -758, ExamineExterior);
            Act("WeighBag", "荷物全体を量る", 257, -758, WeighBag);
            Act("Density", "密度計で測る", 484, -758, DensityScan);
            Act("Swab", "拭き取り検査", 711, -758, Swab);
            Act("Probe", "選んだ物を開けて確認", 30, -818, Probe);
            Act("Weigh", "選んだ物の重さを量る", 257, -818, Weigh);
            Act("Lining", "内張り・底を調べる", 484, -818, CheckLining);
            Act("Shell", "本体を分解する", 711, -818, DisassembleShell);
            actionRoot = UIFactory.Rect(w, "Action", tl, new Vector2(180, -520), new Vector2(600, 90), tl).gameObject;
            UIFactory.Box(actionRoot.transform, "Bg", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 90), new Color(0.02f, 0.05f, 0.09f, 0.85f));
            actionText = UIFactory.Label(actionRoot.transform, "Text", "", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(580, 36));
            actionBar = UIFactory.Bar(actionRoot.transform, "Bar", new Vector2(0.5f, 0f), new Vector2(0, 18), new Vector2(520, 18), UIFactory.Accent);
            actionRoot.SetActive(false);
            // 最新の結果（3D表示の上端。次の工程を始めるか、しばらくたつと消える）
            resultCard = UIFactory.Box(viewFrame.transform, "ResultCard", tl, new Vector2(12, -12), new Vector2(876, 96), new Color(0.02f, 0.05f, 0.09f, 0.9f), tl).gameObject;
            resultAccent = UIFactory.Box(resultCard.transform, "Accent", tl, Vector2.zero, new Vector2(8, 96), UIFactory.Accent, tl);
            resultText = UIFactory.Label(resultCard.transform, "Text", "", 21, TextAnchor.MiddleLeft, tl, new Vector2(24, -6), new Vector2(842, 84), tl);
            resultText.horizontalOverflow = HorizontalWrapMode.Wrap; resultText.verticalOverflow = VerticalWrapMode.Truncate;
            resultText.resizeTextForBestFit = true; resultText.resizeTextMinSize = 15; resultText.resizeTextMaxSize = 21;
            resultCard.SetActive(false);
            Btn("PickUp", "荷物を持つ", 30, 280, PickUp);
            pickUpButton = w.Find("PickUp").gameObject;
            Btn("Close", "閉じる（Esc）", 330, 280, () => game.CloseOverlay());
            Btn("Manual", "マニュアルで見る", 630, 300, () =>
            {
                var d = game.InspectTarget != null ? game.InspectTarget.Data : null;
                if (d != null && d.SecondaryOpened && selected >= 0 && selected < d.Items.Count) ManualUI.OpenFor(d.Items[selected].item);
                else game.OpenManual();
            });

            openingRoot = UIFactory.Rect(w, "Opening", tl, new Vector2(80, -560), new Vector2(800, 140), tl).gameObject;
            openingText = UIFactory.Label(openingRoot.transform, "Text", "荷物を開けています…", 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(800, 50));
            openingBar = UIFactory.Bar(openingRoot.transform, "Bar", new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(700, 26), UIFactory.Accent);
            panel.SetActive(false);
        }

        void Update()
        {
            bool show = game.State == GameState.Inspect && game.InspectTarget != null;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (!show) { if (shown != null) stage.Hide(); shown = null; return; }
            var bag = game.InspectTarget;
            if (bag != shown) Begin(bag);
            var data = bag.Data;
            // 大型貨物（木箱）は手で持てないので「荷物を持つ」は出さない
            if (pickUpButton != null) pickUpButton.SetActive(data.BagType != BagType.Crate);
            if (!data.SecondaryOpened)
            {
                openProgress += Time.deltaTime;
                float dur = JudgmentManager.Instance != null ? JudgmentManager.Instance.Config.openDuration : 2.5f;
                UIFactory.SetBar(openingBar, openProgress / dur);
                stage.SetOpenAmount(openProgress / dur);
                if (openProgress >= dur) { data.SecondaryOpened = true; AudioManager.Play(Sfx.BagPickup); BuildRows(data); }
            }
            else if (data.SecondaryDone && stage.Openness > 0f && stage.Detail == false && closeAfterDone) stage.SetOpen(false);
            stage.Select(selected);
            if (actionDone != null)
            {
                actionTimer += Time.unscaledDeltaTime; // 画面の操作なので、処理が重いときも実際の秒数で進める
                UIFactory.SetBar(actionBar, actionTimer / actionDuration);
                if (actionTimer >= actionDuration) { var a = actionDone; actionDone = null; a(); }
            }
            actionRoot.SetActive(actionDone != null);
            if (resultTimer > 0f) { resultTimer -= Time.unscaledDeltaTime; if (resultTimer <= 0f || actionDone != null) { resultTimer = 0f; resultCard.SetActive(false); } }
            detailButtonText.text = stage.Detail ? "荷物に戻す" : "詳しく見る";
            detailButtonText.transform.parent.gameObject.SetActive(data.SecondaryOpened && !(data.SecondaryDone && closeAfterDone));
            viewHint.text = !data.SecondaryOpened ? "荷物を開けています…"
                : stage.Detail ? "ドラッグ：アイテムを回す　ホイール：拡大・縮小"
                : "クリック：アイテムを選ぶ　ドラッグ：視点を回す　ホイール：拡大・縮小";
            openingRoot.SetActive(!data.SecondaryOpened);
            listRoot.SetActive(data.SecondaryOpened);
            Refresh(data);
        }

        bool closeAfterDone;

        void Begin(Baggage bag)
        {
            shown = bag;
            selected = -1;
            openProgress = 0f;
            closeAfterDone = false;
            actionDone = null;
            resultTimer = 0f; resultCard.SetActive(false);
            Material body = null;
            foreach (var r in bag.GetComponentsInChildren<Renderer>()) if (r.name == "Body") { body = r.sharedMaterial; break; }
            stage.Show(bag.Data, body, bag.Data.SecondaryOpened);
            stage.SnapCamera();
            BuildRows(bag.Data);
        }

        void BuildRows(BaggageInstance data)
        {
            foreach (var r in rows) Destroy(r.button.gameObject);
            rows.Clear();
            if (!data.SecondaryOpened) return;
            var tl = new Vector2(0f, 1f);
            int row = 0;
            for (int i = 0; i < data.Items.Count; i++)
            {
                // 隠されていて、まだ見つけていない物は一覧に出ない
                if (!data.IsVisible(i)) continue;
                int idx = i;
                float y = -44f - row++ * 50f;
                var b = UIFactory.Button(listRoot.transform, "Item" + i, "", tl, new Vector2(0, y), new Vector2(430, 44), () => { AudioManager.Play(Sfx.UiClick); selected = idx; });
                b.GetComponent<RectTransform>().pivot = tl;
                var t = b.GetComponentInChildren<Text>();
                t.fontSize = 19; t.alignment = TextAnchor.MiddleLeft;
                t.rectTransform.anchoredPosition = new Vector2(16, 0);
                rows.Add((b, t, idx));
            }
            if ((selected < 0 || !data.IsVisible(selected)) && rows.Count > 0) selected = rows[0].index;
        }

        void Refresh(BaggageInstance data)
        {
            var p = data.Passenger;
            header.text = $"{data.Label}　持ち主：{data.Owner}　　申告内容：「{(p != null ? p.Form.Contents : data.Declaration)}」　重さ：{data.WeightKg:0.0} kg" + (string.IsNullOrEmpty(data.TagMark) ? "" : $"　荷物タグ：{data.TagMark}") + "\n" +
                          (p != null ? $"申告書　食品・動植物：{YesNo(p.Form.FoodAnimalPlant)}　現金・高額品：{YesNo(p.Form.CashValuables)}　禁止品：{YesNo(p.Form.Prohibited)}" : "研修用の荷物（申告書なし）");
            logText.text = "<color=#66D1FF><b>検査の記録</b></color>" + (data.InspectionLog.Count == 0 ? "\n<color=#7F8C99>まだ何も調べていません。外装の確認から始めましょう</color>" : "\n" + string.Join("\n", data.InspectionLog.AsEnumerable().Reverse().Take(6).Select(l => "・" + l)));
            var adv = p != null ? Advisor.ForPassenger(p) : Advisor.ForXRay(data);
            advice.text = adv.Count > 0 ? "<color=#66D1FF><b>機器からの通知</b></color>\n" + Advisor.Format(adv.OrderByDescending(a => a.Warning).ToList(), 3) : "";
            if (!data.SecondaryOpened) { detail.text = ""; summary.text = ""; return; }
            foreach (var r in rows)
            {
                var item = data.Items[r.index].item;
                bool flag = data.SecondaryFlags.Contains(r.index);
                bool mismatch = EquipmentManager.Instance != null && EquipmentManager.Instance.HasAutoMatch && p != null && item.IsViolation && !p.IsDeclared(item);
                r.label.text = $"{(flag ? "<color=#FF6050>■ 記録</color>　" : "")}{(data.Probed.Contains(r.index) ? "<color=#80F29A>[開封済]</color> " : "")}{item.displayName}　<color=#9FB0C0>{ItemData.CategoryName(item.category)}</color>{(mismatch ? "　<color=#FFB060>⚠ 申告と不一致</color>" : "")}";
                r.button.GetComponent<Image>().color = r.index == selected ? new Color(0.15f, 0.42f, 0.65f) : UIFactory.ButtonColor;
            }
            if (selected >= 0 && selected < data.Items.Count)
            {
                var item = data.Items[selected].item;
                string decl = p == null || item.Group == DeclareGroup.None ? "—" : p.IsDeclared(item) ? "<color=#80F29A>申告あり</color>" : "<color=#FFB060>申告なし</color>";
                string rule = item.defaultRule switch
                {
                    ItemRule.Allowed => "<color=#80F29A>持ち込みに問題なし</color>",
                    ItemRule.DeclareRequired => "<color=#FFD060>申告が必要</color>",
                    _ => "<color=#FF7060>持ち込み禁止・制限</color>",
                };
                string label = string.IsNullOrEmpty(item.labelText) ? "" : $"<color=#66D1FF>ラベル</color>　{(string.IsNullOrEmpty(item.brand) ? "" : item.brand + "　")}{item.labelText.Replace("\n", "　")}\n";
                string checks = (data.Probed.Contains(selected) ? "<color=#80F29A>中身を確認済み</color>\n" : "") + (data.IsConcealed(selected) ? $"<color=#FF7060>隠されていた物（{Concealer.MethodName(data.Items[selected].conceal)}）</color>\n" : "");
                detail.text = $"<size=32><b>{item.displayName}</b></size>\n<color=#9FB0C0>{ItemData.CategoryName(item.category)}</color>\n{checks}\n{item.description}\n\n{label}" +
                              $"<color=#66D1FF>持ち込みの扱い</color>　{rule}\n<color=#66D1FF>申告書との照合</color>　{decl}\n" +
                              (item.value > 0 ? $"<color=#66D1FF>価格の目安</color>　{item.value:N0} 円\n" : "") +
                              (EquipmentManager.Instance != null && EquipmentManager.Instance.HasTestKit ? $"<color=#66D1FF>成分検査キット</color>　{TestKit(item)}\n" : "");
            }
            summary.text = data.SecondaryDone
                ? $"<color=#80F29A>検査完了</color>　違反品として記録：{data.SecondaryFlags.Count}件。\n乗客に話しかけて最終判断をしてください。"
                : $"違反品として記録：{data.SecondaryFlags.Count}件。\n確認後に「検査を完了」を押してください。";
        }

        static string YesNo(bool b) => b ? "はい" : "いいえ";

        /// <summary>成分検査キット（二次検査室 Lv3〜）：薬物・爆発物・引火性液体の成分を調べる</summary>
        static string TestKit(ItemData item) => item.id switch
        {
            "drugs" => "<color=#FF7060>陽性（規制薬物の成分）</color>",
            "ied" => "<color=#FF7060>陽性（爆発物の成分）</color>",
            "lighterfluid" => "<color=#FFB060>陽性（引火性の液体）</color>",
            _ => "<color=#80F29A>陰性</color>",
        };

        public void Select(int index) => selected = index;

        // ---------- 開披検査の操作 ----------

        bool Busy => actionDone != null;

        void StartAction(string text, float seconds, System.Action done)
        {
            actionText.text = text;
            actionTimer = 0f;
            actionDuration = Mathf.Max(0.05f, seconds);
            actionDone = done;
        }

        BaggageInstance Target => game.InspectTarget != null ? game.InspectTarget.Data : null;

        /// <summary>工程の結果を画面に出し（3D表示の上のカード）、検査の記録に残す。alert=見つかった・異常あり</summary>
        void Report(BaggageInstance data, string message, bool alert = false)
        {
            data.InspectionLog.Add(alert ? $"<color=#FFB060>{message}</color>" : message);
            resultText.text = message;
            resultAccent.color = alert ? new Color(1f, 0.7f, 0.25f) : UIFactory.Accent;
            resultCard.SetActive(true);
            resultTimer = 9f;
            game.Notify(message);
        }

        // ---------- ① 荷物全体を調べる ----------

        bool AnyHidden(BaggageInstance d, Concealment c) => d.Items.Any(x => x.conceal == c);

        /// <summary>外装の確認：縫い目・ファスナー・ネジ・車輪・キャリーバーを目で見て、側面と底を押したり叩いたりする（改造の跡を探す）</summary>
        public void ExamineExterior()
        {
            var data = Target;
            if (data == null || Busy) return;
            StartAction("外装・縫い目・ファスナー・車輪を確認し、側面と底を押して叩いています…", 2.0f, () =>
            {
                data.ExteriorChecked = true;
                var notes = new List<string>();
                bool shell = AnyHidden(data, Concealment.Shell), lining = AnyHidden(data, Concealment.Lining);
                if (shell) notes.Add("キャリーバーの付け根のネジに新しい工具の跡。叩くと持ち手の部分だけ音が鈍い");
                if (lining) notes.Add("内張りの縫い目の一部が新しい糸で縫い直されている。底を押すと一部だけ硬い");
                if (data.ReinforcedBottom) notes.Add("底全体が硬い（縫い目は工場の縫製のまま。製品の補強板と思われる）");
                if (data.BagType == BagType.Box && notes.Count == 0) notes.Add("箱のテープの貼り直しや、二重の底板はない");
                if (notes.Count == 0) notes.Add("縫い目・ファスナー・車輪に改造の跡はなく、叩いた音も均一");
                Report(data, "外装の確認：" + string.Join("／", notes), shell || lining);
            });
        }

        /// <summary>荷物全体を量る：空の荷物の重さ＋見えている中身（見つけた物を含む）と比べる。差があれば、まだ見つけていない物がある</summary>
        public void WeighBag()
        {
            var data = Target;
            if (data == null || Busy) return;
            StartAction("荷物全体をはかりに載せています…", 1.2f, () =>
            {
                data.BagWeighed = true;
                float m = data.WeightKg, calc = data.KnownWeightKg, diff = m - calc;
                bool odd = diff > 0.4f;
                Report(data, $"荷物全体の重さ：{m:0.0} kg。空の荷物（約 {BaggageInstance.Tare(data.BagType):0.0} kg）と中身から計算すると {calc:0.0} kg。" +
                             (odd ? $"{diff:0.0} kg 重い（まだ見つけていない物か、補強板などがある）" : "ほぼ一致"), odd);
            });
        }

        /// <summary>密度計（壁面に当てて中の詰まり具合を測る機器）で、側面・底・持ち手と、選んだ容器を測る</summary>
        public void DensityScan()
        {
            var data = Target;
            if (data == null || Busy) return;
            StartAction("密度計を壁面に当てて、側面・底・持ち手を測っています…", 2.2f, () =>
            {
                data.DensityChecked = true;
                int seed = Mathf.Abs((data.Id ?? "").GetHashCode());
                int side = 18 + seed % 6;
                int bottom = AnyHidden(data, Concealment.Lining) ? 70 + seed % 15 : data.ReinforcedBottom ? 42 + seed % 6 : 20 + seed % 6;
                int handle = AnyHidden(data, Concealment.Shell) ? 78 + seed % 12 : 22 + seed % 5;
                string Lv(int v) => v >= 60 ? $"<b>{v}（高い）</b>" : v >= 40 ? $"{v}（やや高い）" : $"{v}";
                string msg = $"密度計：側面 {Lv(side)}・底 {Lv(bottom)}" + (Concealer.ShellOk(data.BagType) ? $"・持ち手 {Lv(handle)}" : "");
                bool odd = bottom >= 60 || (Concealer.ShellOk(data.BagType) && handle >= 60);
                // 選んだ物が容器なら、それも測る（缶詰・ボトルなど。中身が均一でなければ値がばらつく）
                if (data.SecondaryOpened && selected >= 0 && selected < data.Items.Count && data.Items[selected].item != null && data.Items[selected].item.container)
                {
                    bool inside = data.Items.Any(x => x.conceal == Concealment.Container && x.host == selected);
                    msg += $"。「{data.Items[selected].item.displayName}」：" + (inside ? "中心部だけ値が高い（中身が均一でない）" : "中身は均一");
                    odd |= inside;
                }
                Report(data, msg + (odd ? "。数値の高い所に何か入っている可能性" : "。異常な値はない"), odd);
            });
        }

        /// <summary>拭き取り検査：持ち手・ファスナー・内側を布で拭き、微量の薬物・爆発物を検知器で調べる（どこにあるかまではわからない）</summary>
        public void Swab()
        {
            var data = Target;
            if (data == null || Busy) return;
            StartAction("持ち手・ファスナー・内側を拭き取り、検知器にかけています…", 1.8f, () =>
            {
                data.Swabbed = true;
                var hits = new List<string>();
                if (data.Items.Any(x => x.item != null && x.item.id == "drugs")) hits.Add("規制薬物");
                if (data.Items.Any(x => x.item != null && x.item.id == "ied")) hits.Add("爆発物");
                if (data.Items.Any(x => x.item != null && x.item.id == "lighterfluid")) hits.Add("引火性物質");
                Report(data, hits.Count > 0 ? $"拭き取り検査：{string.Join("・", hits)}の反応あり（どこにあるかは、開けて調べる必要がある）" : "拭き取り検査：反応なし", hits.Count > 0);
            });
        }

        // ---------- ② 中の物を調べる ----------

        /// <summary>物ごとの開け方（実際の検査では、持ち主の立ち会いのもとで開ける）</summary>
        static string OpenMethod(ItemData item) => item.id switch
        {
            "canned_food" => "持ち主の立ち会いのもと、缶切りで缶を開けて中身をトレーに出しています…",
            "drink" or "waterbottle" or "shampoo" or "cosmetics" or "coffee" => "ふたを開けて中身を別の容器に移し、底まで確認しています…",
            "camera" or "laptop" or "headphones" => "電池ぶた・裏ぶたを外して、内部を確認しています…",
            "book" or "magazine" => "ページをめくり、表紙と背表紙の内側を確認しています…",
            "shoes" => "中敷きを外して、靴底とかかとを確認しています…",
            _ => $"{item.displayName}を開けて、中身を全部取り出しています…",
        };

        /// <summary>選んだ物を開けて中を確認する（缶詰・ボトル・電子機器・本・靴など）</summary>
        public void Probe()
        {
            var data = Target;
            if (data == null || !data.SecondaryOpened || selected < 0 || Busy) return;
            var item = data.Items[selected].item;
            if (item == null || !item.container) { Report(data, $"{item?.displayName}は、これ以上開けて調べられません"); AudioManager.Play(Sfx.Deny); return; }
            int target = selected;
            StartAction(OpenMethod(item), item.id == "canned_food" ? 2.2f : 1.6f, () => FinishProbe(data, target));
        }

        void FinishProbe(BaggageInstance data, int host)
        {
            data.Probed.Add(host);
            var found = new List<string>();
            for (int k = 0; k < data.Items.Count; k++)
                if (data.Items[k].conceal == Concealment.Container && data.Items[k].host == host && data.Found.Add(k)) found.Add(data.Items[k].item.displayName);
            var name = data.Items[host].item.displayName;
            if (found.Count > 0) Revealed(data, $"{name}の中から「{string.Join("・", found)}」が見つかりました");
            else { AudioManager.Play(Sfx.UiClick); Report(data, $"{name}を開けて確認：中身は表示どおり（異常なし）"); }
        }

        /// <summary>選んだ物をはかりに載せ、同じ商品の標準の重さと比べる</summary>
        public void Weigh()
        {
            var data = Target;
            if (data == null || !data.SecondaryOpened || selected < 0 || Busy) return;
            var item = data.Items[selected].item;
            int measured = data.MeasuredGrams(selected), label = item.Grams;
            int diff = measured - label;
            AudioManager.Play(Sfx.Button);
            bool odd = Mathf.Abs(diff) > Mathf.Max(40, label / 8);
            Report(data, odd
                ? $"{item.displayName}の重さ：{measured:N0} g（同じ商品は約 {label:N0} g）。{diff:+#;-#} g の差がある"
                : $"{item.displayName}の重さ：{measured:N0} g（同じ商品は約 {label:N0} g）。差はほとんどない", odd);
        }

        // ---------- ③ 荷物の構造を調べる ----------

        /// <summary>荷物の構造（底・内張り）を調べる：内張りをはがし、底板を外す</summary>
        public void CheckLining()
        {
            var data = Target;
            if (data == null || !data.SecondaryOpened || Busy) return;
            if (!Concealer.LiningOk(data.BagType)) { Report(data, "この荷物には内張り・二重底がありません"); AudioManager.Play(Sfx.Deny); return; }
            StartAction("内張りをはがし、底板を外しています…", 2.4f, () =>
            {
                data.LiningChecked = true;
                var found = new List<string>();
                for (int k = 0; k < data.Items.Count; k++)
                    if (data.Items[k].conceal == Concealment.Lining && data.Found.Add(k)) found.Add(data.Items[k].item.displayName);
                if (found.Count > 0) Revealed(data, $"内張りの下から「{string.Join("・", found)}」が見つかりました");
                else Report(data, data.ReinforcedBottom ? "内張り・底：底に補強板が入っている。板の中は空で、異常なし" : "内張り・底：異常なし");
            });
        }

        /// <summary>キャリーバッグ本体（キャリーバーの収納部・外装の内側）を分解して調べる</summary>
        public void DisassembleShell()
        {
            var data = Target;
            if (data == null || !data.SecondaryOpened || Busy) return;
            if (!Concealer.ShellOk(data.BagType)) { Report(data, "この荷物には分解できる本体（キャリーバー）がありません"); AudioManager.Play(Sfx.Deny); return; }
            StartAction("ネジを外して、キャリーバーの収納部と本体を分解しています…", 3.2f, () =>
            {
                data.ShellChecked = true;
                var found = new List<string>();
                for (int k = 0; k < data.Items.Count; k++)
                    if (data.Items[k].conceal == Concealment.Shell && data.Found.Add(k)) found.Add(data.Items[k].item.displayName);
                if (found.Count > 0) Revealed(data, $"本体の中（キャリーバーの収納部）から「{string.Join("・", found)}」が見つかりました");
                else Report(data, "本体の分解：改造の跡はない");
            });
        }

        void Revealed(BaggageInstance data, string message)
        {
            AudioManager.Play(Sfx.Notify, 0.9f);
            Report(data, message, true);
            HUDController.Flash(new Color(1f, 0.78f, 0.25f));
            BuildRows(data);
            stage.Rebuild();
            if (data.Passenger != null) StoryManager.Instance?.OnDiscovered(data.Passenger);
        }

        /// <summary>選んだアイテムを取り出して詳しく見る／荷物に戻す</summary>
        public void ToggleDetail()
        {
            var data = game.InspectTarget != null ? game.InspectTarget.Data : null;
            if (data == null || !data.SecondaryOpened) return;
            if (selected < 0 && data.Items.Count > 0) selected = 0;
            stage.Select(selected);
            stage.ShowDetail(!stage.Detail);
        }

        public void ToggleFlag()
        {
            var data = game.InspectTarget != null ? game.InspectTarget.Data : null;
            if (data == null || !data.SecondaryOpened || selected < 0) return;
            if (!data.SecondaryFlags.Remove(selected)) data.SecondaryFlags.Add(selected);
        }

        public void Complete()
        {
            var data = game.InspectTarget != null ? game.InspectTarget.Data : null;
            if (data == null || !data.SecondaryOpened) return;
            data.SecondaryDone = true;
            // 検査が済んだら蓋を閉じる
            if (stage.Detail) stage.ShowDetail(false);
            closeAfterDone = true;
            game.Notify(data.Passenger != null ? $"二次検査を完了しました。{data.Passenger.Name} さんに話しかけて最終判断をしてください" : "二次検査を完了しました");
        }

        /// <summary>開ける時間を待たずに開く（自動テスト用）</summary>
        public void FinishOpening() => openProgress = 999f;

        void PickUp()
        {
            var bag = game.InspectTarget;
            game.CloseOverlay();
            game.Interaction.Carry.Pickup(bag);
        }
    }
}
