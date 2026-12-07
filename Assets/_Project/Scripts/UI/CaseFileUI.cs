using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// CASE FILE（仕様書 8）。C キーでいつでも開ける。
    /// 「事件の概要」：章・事件の概要・捜査の進行・関連する人物/荷物/航空便・次の目標。
    /// 「証拠」：集めた証拠と未収集の証拠の一覧と詳細。第2章から、2つの証拠を関連付けて警察に照合を依頼できる
    /// （確認できなかった関連は「関連の可能性」のまま。推測だけで確定情報にはならない）。
    /// 「連絡」：警察・上司からの連絡。
    /// 後で証拠を線でつなぐ捜査ボードを足せるよう、表示は SaveData の evidence / links だけから作る。
    /// </summary>
    public class CaseFileUI : MonoBehaviour
    {
        public enum Tab { Overview, Evidence, Messages }

        [SerializeField] GameManager game;
        GameObject panel;
        readonly Dictionary<Tab, GameObject> pages = new Dictionary<Tab, GameObject>();
        readonly Dictionary<Tab, Image> tabButtons = new Dictionary<Tab, Image>();
        Text overview, overviewRight, evDetail, msgDetail, linkStatus;
        RectTransform evContent, msgContent;
        readonly List<(Button b, Text t, string id)> evRows = new List<(Button, Text, string)>();
        readonly List<(Button b, Text t, string id)> msgRows = new List<(Button, Text, string)>();
        string selectedEvidence, linkFrom, selectedMessage;
        int shownEvidenceCount = -1, shownMessageCount = -1;
        GameObject linkButtons;

        public static CaseFileUI Instance { get; private set; }
        public bool IsOpen => panel.activeSelf;
        public Tab Current { get; private set; }
        public string OverviewText => overview.text + overviewRight.text;
        public string EvidenceDetail => evDetail.text;
        public int EvidenceRows => evRows.Count;

        void Awake()
        {
            Instance = this;
            var canvas = UIFactory.Canvas(transform, "CaseFileCanvas", 22).transform;
            var bg = UIFactory.Stretch(canvas, "CaseFile").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.75f);
            panel = bg.gameObject;
            var c = new Vector2(0.5f, 0.5f);
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", $"CASE FILE ― {StoryCatalog.OperationName}", c, Vector2.zero, new Vector2(1760, 980));
            var w = win.transform;
            float tx = 30f;
            foreach (Tab t in System.Enum.GetValues(typeof(Tab)))
            {
                var tt = t;
                string label = t switch { Tab.Overview => "事件の概要", Tab.Evidence => "証拠", _ => "警察・上司からの連絡" };
                var b = UIFactory.Button(w, "Tab" + t, label, tl, new Vector2(tx, -72), new Vector2(300, 54), () => { AudioManager.Play(Sfx.UiClick); Show(tt); });
                b.GetComponent<RectTransform>().pivot = tl;
                b.GetComponentInChildren<Text>().fontSize = 24;
                tabButtons[t] = b.GetComponent<Image>();
                pages[t] = UIFactory.Rect(w, "Page" + t, tl, new Vector2(0, -140), new Vector2(1760, 740), tl).gameObject;
                tx += 310f;
            }
            BuildOverview(pages[Tab.Overview].transform);
            BuildEvidence(pages[Tab.Evidence].transform);
            BuildMessages(pages[Tab.Messages].transform);
            UIFactory.Button(w, "CaseFileClose", "閉じる（C / Esc）", new Vector2(1f, 0f), new Vector2(-36, 26), new Vector2(320, 60), () => { AudioManager.Play(Sfx.UiClick); game.CloseCaseFile(); }).GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            Show(Tab.Overview);
            panel.SetActive(false);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Show(Tab t)
        {
            Current = t;
            foreach (var kv in pages) kv.Value.SetActive(kv.Key == t);
            foreach (var kv in tabButtons) kv.Value.color = kv.Key == t ? new Color(0.15f, 0.45f, 0.7f) : UIFactory.ButtonColor;
            shownEvidenceCount = shownMessageCount = -1;
        }

        static RectTransform ScrollList(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var tl = new Vector2(0f, 1f);
            var bg = UIFactory.Box(parent, name, tl, pos, size, new Color(0.05f, 0.09f, 0.14f, 1f), tl, true);
            bg.gameObject.AddComponent<RectMask2D>();
            var content = UIFactory.Rect(bg.transform, "Content", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, 0), new Vector2(0.5f, 1f));
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8); layout.spacing = 6;
            layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = bg.gameObject.AddComponent<ScrollRect>();
            sr.content = content; sr.viewport = bg.rectTransform; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f; sr.inertia = false;
            return content;
        }

        static (Button, Text) Row(RectTransform content, string name, System.Action click)
        {
            var b = UIFactory.Button(content, name, "", new Vector2(0f, 1f), Vector2.zero, new Vector2(500, 50), () => { AudioManager.Play(Sfx.UiClick); click(); });
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = 50;
            var t = b.GetComponentInChildren<Text>();
            t.fontSize = 19; t.alignment = TextAnchor.MiddleLeft; t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.rectTransform.offsetMin = new Vector2(14, 0); t.rectTransform.offsetMax = new Vector2(-10, 0);
            return (b, t);
        }

        // ---------- 事件の概要 ----------

        void BuildOverview(Transform page)
        {
            var tl = new Vector2(0f, 1f);
            overview = UIFactory.Label(page, "Overview", "", 22, TextAnchor.UpperLeft, tl, new Vector2(40, 0), new Vector2(880, 720), tl);
            overview.horizontalOverflow = HorizontalWrapMode.Wrap; overview.lineSpacing = 1.15f;
            UIFactory.Box(page, "Div", tl, new Vector2(950, 0), new Vector2(2, 700), new Color(0.3f, 0.45f, 0.6f, 0.5f), tl);
            overviewRight = UIFactory.Label(page, "OverviewRight", "", 20, TextAnchor.UpperLeft, tl, new Vector2(980, 0), new Vector2(740, 720), tl);
            overviewRight.horizontalOverflow = HorizontalWrapMode.Wrap; overviewRight.lineSpacing = 1.1f;
        }

        void RefreshOverview()
        {
            var pg = ProgressManager.Instance; var st = StoryManager.Instance; var ev = EvidenceManager.Instance;
            if (pg == null || st == null || ev == null) return;
            var d = pg.Data;
            int ch = Mathf.Min(st.Chapter, 5);
            var info = StoryCatalog.Chapter(ch);
            var sb = new System.Text.StringBuilder();
            sb.Append(st.Completed ? $"<size=30><b>{StoryCatalog.OperationName}　完結</b></size>\n<color=#FFD34D>{StoryManager.EndingName(d.ending)}</color>\n\n"
                                   : $"<size=30><b>第{ch}章　{info.Title}</b></size>　<color=#9FB0C0>{info.Code}</color>\n{info.Summary}\n\n");
            sb.Append("<color=#66D1FF><b>捜査の進行</b></color>\n");
            for (int i = 1; i <= 5; i++)
            {
                var c = StoryCatalog.Chapter(i);
                string mark = st.Completed || i < ch ? "<color=#80F29A>■ 完了</color>" : i == ch ? "<color=#FFD34D>▶ 捜査中</color>" : "<color=#7F8C99>□ 未着手</color>";
                sb.Append($"第{i}章　{(i <= ch ? c.Title : "？？？")}　{mark}\n");
            }
            int keys = ev.KeyCollected, total = StoryCatalog.KeyEvidenceCount;
            sb.Append($"\n重要な証拠　<b>{keys} / {total}</b>　（最終作戦の結果に影響します）\n");
            sb.Append($"\n<color=#66D1FF><b>次の目標</b></color>\n<color=#FFD34D>{st.Objective}</color>\n");
            if (!st.Completed) sb.Append($"<color=#9FB0C0>この章の目標：{info.Goal}</color>\n");
            overview.text = sb.ToString();

            var r = new System.Text.StringBuilder();
            r.Append("<color=#66D1FF><b>事件</b></color>\n");
            foreach (var c in StoryCatalog.Cases.Where(c => !c.Innocent && c.Id.StartsWith("CASE")))
            {
                var mis = StoryCatalog.FindMission(c.Mission);
                if (mis == null || mis.Chapter > ch) continue;
                var rec = d.Case(c.Id);
                string state = rec == null || rec.state == 0 ? "<color=#7F8C99>未処理</color>" : rec.state == 1 ? "<color=#80F29A>解決</color>" : "<color=#FF9070>見逃し</color>";
                r.Append($"{c.Id}　{c.Title}　{state}\n");
            }
            if (ch >= 4) r.Append($"CASE-008　複数の事件の再調査　{(ev.Has("EV22") ? "<color=#80F29A>解決</color>" : "<color=#FFD060>証拠の照合が必要</color>")}\n");
            var story = d.evidence.Where(e => e.caseId != "GENERAL" && e.caseId != "POLICE").ToList();
            var people = story.Where(e => !string.IsNullOrEmpty(e.passengerName)).Select(e => e.passengerName).Distinct().ToList();
            var bags = story.Where(e => !string.IsNullOrEmpty(e.bagId)).Select(e => e.bagId).Distinct().ToList();
            var flights = story.Where(e => !string.IsNullOrEmpty(e.flightId)).Select(e => e.flightId).Distinct().ToList();
            r.Append($"\n<color=#66D1FF><b>関連する人物</b></color>\n{(people.Count == 0 ? "まだ無し" : string.Join("、", people))}\n");
            r.Append($"<color=#66D1FF><b>関連する荷物</b></color>\n{(bags.Count == 0 ? "まだ無し" : string.Join("、", bags))}\n");
            r.Append($"<color=#66D1FF><b>関連する航空便</b></color>\n{(flights.Count == 0 ? "まだ無し" : string.Join("、", flights))}\n");
            r.Append($"\n<color=#66D1FF><b>使える検査機器の補助</b></color>\n<size=18>{Advisor.Features()}</size>");
            overviewRight.text = r.ToString();
        }

        // ---------- 証拠 ----------

        void BuildEvidence(Transform page)
        {
            var tl = new Vector2(0f, 1f);
            UIFactory.Label(page, "Head", "<b>証拠の一覧</b>（選んで詳細を見る）", 22, TextAnchor.UpperLeft, tl, new Vector2(30, 0), new Vector2(700, 32), tl).color = UIFactory.Accent;
            evContent = ScrollList(page, "EvidenceList", new Vector2(30, -40), new Vector2(760, 690));
            evDetail = UIFactory.Label(page, "EvidenceDetail", "", 21, TextAnchor.UpperLeft, tl, new Vector2(830, -40), new Vector2(880, 470), tl);
            evDetail.horizontalOverflow = HorizontalWrapMode.Wrap; evDetail.lineSpacing = 1.12f;
            linkButtons = UIFactory.Rect(page, "LinkButtons", tl, new Vector2(830, -520), new Vector2(880, 210), tl).gameObject;
            linkStatus = UIFactory.Label(linkButtons.transform, "LinkStatus", "", 19, TextAnchor.UpperLeft, tl, new Vector2(0, 0), new Vector2(880, 64), tl);
            linkStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            void B(string name, string label, float x, float y, System.Action a)
            {
                var b = UIFactory.Button(linkButtons.transform, name, label, tl, new Vector2(x, y), new Vector2(430, 58), () => { AudioManager.Play(Sfx.UiClick); a(); });
                b.GetComponent<RectTransform>().pivot = tl;
                b.GetComponentInChildren<Text>().fontSize = 21;
            }
            B("LinkFrom", "この証拠を関連付けの起点にする", 0, -72, () => { linkFrom = selectedEvidence; });
            B("LinkTo", "起点の証拠と関連付ける（可能性）", 445, -72, () => LinkSelected());
            B("Verify", "警察に照合を依頼する", 0, -140, () => VerifySelected());
            B("Unlink", "関連付けを外す", 445, -140, () => { if (linkFrom != null && selectedEvidence != null) EvidenceManager.Instance.Unlink(linkFrom, selectedEvidence); });
        }

        public void SelectEvidence(string id) { selectedEvidence = id; EvidenceManager.Instance?.MarkSeen(id); }
        public void SetLinkFrom(string id) => linkFrom = id;

        public SaveData.LinkRecord LinkSelected()
        {
            var ev = EvidenceManager.Instance;
            if (ev == null || linkFrom == null || selectedEvidence == null || linkFrom == selectedEvidence) { game.Notify("関連付ける2つの証拠を選んでください（起点を選んでから、相手を選ぶ）"); return null; }
            var l = ev.Link(linkFrom, selectedEvidence);
            if (l != null) game.Notify("関連の可能性として記録しました。確かめるには警察に照合を依頼します");
            return l;
        }

        public bool VerifySelected()
        {
            var ev = EvidenceManager.Instance;
            if (ev == null || linkFrom == null || selectedEvidence == null || linkFrom == selectedEvidence) { game.Notify("照合する2つの証拠を選んでください"); return false; }
            bool ok = ev.Verify(linkFrom, selectedEvidence);
            AudioManager.Play(ok ? Sfx.Correct : Sfx.Deny);
            game.Notify(ok ? "警察の照合：2つの証拠の関連を確認しました" : "警察の照合：関連は確認できませんでした（関連の可能性として残ります）");
            return ok;
        }

        void RefreshEvidence()
        {
            var pg = ProgressManager.Instance; var st = StoryManager.Instance; var ev = EvidenceManager.Instance;
            if (pg == null || ev == null) return;
            var d = pg.Data;
            int ch = st != null ? Mathf.Min(st.Chapter, 5) : 1;
            // 一覧：集めた証拠（新しい順）＋ 未収集の証拠（いまの章まで）
            var missing = StoryCatalog.Evidence.Where(e => e.Chapter <= ch && !ev.Has(e.Id) && e.Id != "EV22" || (e.Id == "EV22" && ch >= 4 && !ev.Has(e.Id))).ToList();
            int count = d.evidence.Count * 1000 + missing.Count + d.links.Count * 7;
            if (count != shownEvidenceCount)
            {
                shownEvidenceCount = count;
                foreach (var r in evRows) Destroy(r.b.gameObject);
                evRows.Clear();
                foreach (var e in d.evidence.AsEnumerable().Reverse())
                {
                    var id = e.id;
                    var (b, t) = Row(evContent, "Ev_" + id, () => SelectEvidence(id));
                    evRows.Add((b, t, id));
                }
                foreach (var e in missing)
                {
                    var id = "?" + e.Id;
                    var (b, t) = Row(evContent, "Ev_" + id, () => selectedEvidence = id);
                    evRows.Add((b, t, id));
                }
            }
            foreach (var r in evRows)
            {
                if (r.id.StartsWith("?"))
                {
                    var def = StoryCatalog.FindEvidence(r.id.Substring(1));
                    r.t.text = $"<color=#7F8C99>？？？　{StoryCatalog.CategoryName(def.Category)}（{def.CaseId}）{(def.Key ? "　★" : "")}　未収集</color>";
                }
                else
                {
                    var e = d.evidence.Find(x => x.id == r.id);
                    if (e == null) continue;
                    int links = ev.LinksOf(e.id).Count();
                    r.t.text = $"{(e.isNew ? "<color=#FFD34D>NEW</color> " : "")}{(e.key ? "<color=#FFD34D>★</color>" : "")}{e.name}　<color=#9FB0C0>{StoryCatalog.CategoryName(e.category)}</color>{(links > 0 ? $"　<color=#66D1FF>関連 {links}</color>" : "")}";
                }
                r.b.GetComponent<Image>().color = r.id == selectedEvidence ? new Color(0.15f, 0.42f, 0.65f) : r.id == linkFrom ? new Color(0.45f, 0.35f, 0.12f) : UIFactory.ButtonColor;
            }
            // 詳細
            var sb = new System.Text.StringBuilder();
            if (selectedEvidence == null) sb.Append("左の一覧から証拠を選んでください。\n\n<color=#9FB0C0>★ は重要な証拠です。重要な証拠が多いほど、最終作戦がうまくいきます。</color>");
            else if (selectedEvidence.StartsWith("?"))
            {
                var def = StoryCatalog.FindEvidence(selectedEvidence.Substring(1));
                var c = StoryCatalog.FindCase(def.CaseId);
                sb.Append($"<size=28><b>未収集の証拠</b></size>\n分類：{StoryCatalog.CategoryName(def.Category)}\n事件：{def.CaseId}{(c != null ? "　" + c.Title : "")}\n\n");
                sb.Append(def.Id == "EV22" ? "<color=#FFD060>手がかり：過去の証拠どうしを関連付け、警察に照合を依頼すると分かるかもしれません。</color>"
                    : "<color=#FFD060>手がかり：この事件の乗客を正しく処理する・荷物や身体に隠された物を見つけると手に入ります。</color>");
            }
            else
            {
                var e = d.evidence.Find(x => x.id == selectedEvidence);
                if (e != null)
                {
                    sb.Append($"<size=28><b>{e.name}</b></size>\n");
                    sb.Append($"<color=#9FB0C0>{StoryCatalog.CategoryName(e.category)}　重要度 {new string('★', Mathf.Clamp(e.importance, 1, 3))}　証拠ID {e.id}　事件 {e.caseId}</color>\n");
                    sb.Append($"発見：{e.foundAt}\n");
                    if (!string.IsNullOrEmpty(e.passengerId)) sb.Append($"乗客：{e.passengerName}（{e.passengerId}）　荷物：{e.bagId}　便：{e.flightId}\n");
                    sb.Append($"\n{e.description}\n");
                    var links = ev.LinksOf(e.id).ToList();
                    if (links.Count > 0)
                    {
                        sb.Append("\n<color=#66D1FF><b>関連</b></color>\n");
                        foreach (var l in links)
                        {
                            var other = d.evidence.Find(x => x.id == (l.a == e.id ? l.b : l.a));
                            string col = l.state == 1 ? "#80F29A" : l.state == 2 ? "#FF9070" : "#FFD060";
                            sb.Append($"<color={col}>・{other?.name}：{EvidenceManager.LinkStateName(l.state)}</color>\n");
                        }
                    }
                }
            }
            evDetail.text = sb.ToString();
            bool canLink = ch >= 2 || (st != null && st.Completed);
            linkButtons.SetActive(canLink);
            var from = linkFrom != null ? d.evidence.Find(x => x.id == linkFrom) : null;
            linkStatus.text = $"<color=#66D1FF><b>証拠の関連付け</b></color>　起点：{(from != null ? from.name : "未選択")}\n<size=17><color=#9FB0C0>関連付けた組は「関連の可能性」です。警察の照合で確認できたときだけ確定します。</color></size>";
        }

        // ---------- 連絡 ----------

        void BuildMessages(Transform page)
        {
            var tl = new Vector2(0f, 1f);
            msgContent = ScrollList(page, "MessageList", new Vector2(30, 0), new Vector2(640, 730));
            msgDetail = UIFactory.Label(page, "MessageDetail", "", 22, TextAnchor.UpperLeft, tl, new Vector2(710, 0), new Vector2(1010, 730), tl);
            msgDetail.horizontalOverflow = HorizontalWrapMode.Wrap; msgDetail.lineSpacing = 1.2f;
        }

        void RefreshMessages()
        {
            var mc = MessageCenter.Instance;
            if (mc == null) return;
            var all = mc.All;
            if (all.Count != shownMessageCount)
            {
                shownMessageCount = all.Count;
                foreach (var r in msgRows) Destroy(r.b.gameObject);
                msgRows.Clear();
                foreach (var m in all.Reverse())
                {
                    var id = m.id;
                    var (b, t) = Row(msgContent, "Msg_" + id, () => { selectedMessage = id; mc.MarkRead(id); });
                    msgRows.Add((b, t, id));
                }
                if (selectedMessage == null && all.Count > 0) { selectedMessage = all[all.Count - 1].id; mc.MarkRead(selectedMessage); }
            }
            foreach (var r in msgRows)
            {
                var m = all.FirstOrDefault(x => x.id == r.id);
                if (m == null) continue;
                r.t.text = $"{(m.read ? "" : "<color=#FFD34D>未読</color> ")}<color=#9FB0C0>［{MessageCenter.TierName(m.tier)}］</color>{m.title}";
                r.b.GetComponent<Image>().color = r.id == selectedMessage ? new Color(0.15f, 0.42f, 0.65f) : UIFactory.ButtonColor;
            }
            var sel = all.FirstOrDefault(x => x.id == selectedMessage);
            msgDetail.text = sel == null ? "まだ連絡はありません。" :
                $"<size=28><b>{sel.title}</b></size>\n<color=#9FB0C0>{sel.sender}　{MessageCenter.TierName(sel.tier)}　受信 {sel.receivedAt}</color>\n\n{sel.body}";
        }

        void Update()
        {
            bool show = game.State == GameState.CaseFile;
            if (panel.activeSelf != show) { panel.SetActive(show); shownEvidenceCount = shownMessageCount = -1; }
            if (!show) return;
            if (Current == Tab.Overview) RefreshOverview();
            else if (Current == Tab.Evidence) RefreshEvidence();
            else RefreshMessages();
        }
    }
}
