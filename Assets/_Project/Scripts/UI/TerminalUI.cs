using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 業務端末の画面。タブで「勤務・ミッション」（ミッション選択と勤務開始）、「職員情報」（ランク・評価・所持金）、
    /// 「設備管理」（設備の状態と遠隔操作）を切り替える。設備購入・人員管理・施設管理は Phase 5 でタブを追加する。
    /// </summary>
    public class TerminalUI : MonoBehaviour
    {
        public enum Tab { Missions, Profile, Upgrade, Staff, Facility, Equipment }

        [SerializeField] GameManager game;
        GameObject panel;
        readonly Dictionary<Tab, GameObject> pages = new Dictionary<Tab, GameObject>();
        readonly Dictionary<Tab, Image> tabButtons = new Dictionary<Tab, Image>();

        struct Row { public Text state; public Text buttonLabel; public Func<bool> isOn; public string onText, offText, onAction, offAction; }
        readonly List<Row> rows = new List<Row>();
        readonly List<(Button button, Text label, MissionData mission)> missionRows = new List<(Button, Text, MissionData)>();
        Text missionDetail, profileText, startLabel;
        Button startButton;
        MissionData selected;

        public bool IsOpen => panel.activeSelf;
        public Tab Current { get; private set; } = Tab.Missions;
        public MissionData Selected => selected;
        Button storyRow;
        Text storyLabel;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "TerminalCanvas", 15).transform;
            var bg = UIFactory.Stretch(canvas, "Terminal").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.6f);
            panel = bg.gameObject;
            var c = new Vector2(0.5f, 0.5f);
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", "SECURITY TERMINAL ― 業務端末", c, Vector2.zero, new Vector2(1500, 880));
            var w = win.transform;
            float tx = 30f;
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                var tt = t;
                string label = t switch { Tab.Missions => "勤務・ミッション", Tab.Profile => "職員情報", Tab.Upgrade => "設備強化", Tab.Staff => "人員管理", Tab.Facility => "施設管理", _ => "設備操作" };
                var b = UIFactory.Button(w, "Tab" + t, label, tl, new Vector2(tx, -72), new Vector2(232, 54), () => { AudioManager.Play(Sfx.UiClick); Show(tt); });
                b.GetComponent<RectTransform>().pivot = tl;
                b.GetComponentInChildren<Text>().fontSize = 24;
                tabButtons[t] = b.GetComponent<Image>();
                var page = UIFactory.Rect(w, "Page" + t, tl, new Vector2(0, -140), new Vector2(1500, 640), tl).gameObject;
                pages[t] = page;
                tx += 240f;
            }
            BuildMissions(pages[Tab.Missions].transform);
            BuildProfile(pages[Tab.Profile].transform);
            BuildEquipment(pages[Tab.Equipment].transform);
            BuildUpgrades(pages[Tab.Upgrade].transform);
            BuildStaff(pages[Tab.Staff].transform);
            BuildFacilities(pages[Tab.Facility].transform);
            UIFactory.Button(w, "Close", "閉じる（Esc）", new Vector2(1f, 0f), new Vector2(-36, 30), new Vector2(300, 62), () => { AudioManager.Play(Sfx.UiClick); game.CloseTerminal(); }).GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            Show(Tab.Missions);
            panel.SetActive(false);
        }

        public void Show(Tab t)
        {
            Current = t;
            foreach (var kv in pages) kv.Value.SetActive(kv.Key == t);
            foreach (var kv in tabButtons) kv.Value.color = kv.Key == t ? new Color(0.15f, 0.45f, 0.7f) : UIFactory.ButtonColor;
        }

        // ---------- 勤務・ミッション ----------

        void BuildMissions(Transform page)
        {
            var tl = new Vector2(0f, 1f);
            UIFactory.Label(page, "Head", "<b>ミッションを選ぶ</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(30, 0), new Vector2(700, 36), tl).color = UIFactory.Accent;
            var pg = ProgressManager.Instance != null ? ProgressManager.Instance : FindAnyObjectByType<ProgressManager>();
            float y = -44f;
            // メインストーリー：いま担当できるストーリーの勤務（1行）
            storyRow = UIFactory.Button(page, "Mission_Story", "", tl, new Vector2(30, y), new Vector2(700, 44), () =>
            {
                AudioManager.Play(Sfx.UiClick);
                var sm = StoryManager.Instance;
                if (sm != null && sm.CurrentMission != null) selected = sm.CurrentMission;
            });
            storyRow.GetComponent<RectTransform>().pivot = tl;
            storyLabel = storyRow.GetComponentInChildren<Text>();
            storyLabel.fontSize = 20; storyLabel.alignment = TextAnchor.MiddleLeft; storyLabel.rectTransform.anchoredPosition = new Vector2(16, 0);
            y -= 50f;
            if (pg != null)
                foreach (var m in pg.Config.missions)
                {
                    if (m == null || m.IsStory) continue;
                    var mm = m;
                    var b = UIFactory.Button(page, "Mission_" + m.id, "", tl, new Vector2(30, y), new Vector2(700, 34), () => { AudioManager.Play(Sfx.UiClick); selected = mm; });
                    b.GetComponent<RectTransform>().pivot = tl;
                    var t = b.GetComponentInChildren<Text>();
                    t.fontSize = 19; t.alignment = TextAnchor.MiddleLeft; t.rectTransform.anchoredPosition = new Vector2(16, 0);
                    missionRows.Add((b, t, m));
                    y -= 37f;
                }
            UIFactory.Box(page, "Div", tl, new Vector2(760, 0), new Vector2(2, 620), new Color(0.3f, 0.45f, 0.6f, 0.5f), tl);
            missionDetail = UIFactory.Label(page, "Detail", "", 23, TextAnchor.UpperLeft, tl, new Vector2(790, 0), new Vector2(680, 520), tl);
            missionDetail.horizontalOverflow = HorizontalWrapMode.Wrap;
            missionDetail.lineSpacing = 1.2f;
            startButton = UIFactory.Button(page, "StartShift", "この勤務を始める", tl, new Vector2(790, -540), new Vector2(420, 70), () => StartSelected());
            startButton.GetComponent<RectTransform>().pivot = tl;
            startLabel = startButton.GetComponentInChildren<Text>();
        }

        public bool StartSelected()
        {
            var sm = ShiftManager.Instance;
            if (sm == null || selected == null) return false;
            if (!sm.CanStart(selected, out var reason)) { AudioManager.Play(Sfx.Deny); game.Notify(reason); return false; }
            game.CloseTerminal();
            return sm.StartShift(selected);
        }

        public void Select(MissionData m) => selected = m;

        void RefreshMissions()
        {
            var pg = ProgressManager.Instance;
            var sm = ShiftManager.Instance;
            if (pg == null) return;
            if (selected == null)
            {
                selected = pg.FindMission(pg.Data.lastMissionId);
                if (selected == null || !pg.IsUnlocked(selected)) selected = missionRows.Find(r => pg.IsUnlocked(r.mission) && !pg.IsCleared(r.mission)).mission ?? missionRows[0].mission;
            }
            var story = StoryManager.Instance;
            // 終えたストーリーの勤務を選んだままなら、次のストーリーの勤務に切り替える
            if (selected != null && selected.IsStory && !pg.IsUnlocked(selected)) selected = story != null && story.CurrentMission != null ? story.CurrentMission : missionRows[0].mission;
            if (story != null)
            {
                var cur = story.CurrentMission;
                storyLabel.text = story.Completed ? $"<color=#D8B060>ストーリー</color>　{StoryCatalog.OperationName}　<color=#80F29A>完結（{StoryManager.EndingName(pg.Data.ending)}）</color>"
                    : cur == null ? "<color=#D8B060>ストーリー</color>　―"
                    : $"<color=#D8B060>ストーリー</color>　{cur.title}　{(pg.IsUnlocked(cur) ? (story.Retrying ? "<color=#FFB060>再調査</color>" : "<color=#FFD060>担当できる</color>") : "<color=#7F8C99>研修を担当すると始まる</color>")}";
                storyRow.GetComponent<Image>().color = cur != null && cur == selected ? new Color(0.45f, 0.32f, 0.1f) : new Color(0.28f, 0.2f, 0.08f);
            }
            foreach (var r in missionRows)
            {
                bool unlocked = pg.IsUnlocked(r.mission), cleared = pg.IsCleared(r.mission);
                var rec = pg.Data.Record(r.mission.id);
                string status = !unlocked ? "<color=#7F8C99>未解放</color>" : cleared ? $"<color=#80F29A>達成 {rec?.bestGrade}</color>" : "<color=#FFD060>挑戦できる</color>";
                r.label.text = $"<color=#9FB0C0>{MissionData.TierName(r.mission.tier)}</color>　{(unlocked ? r.mission.title : "？？？")}　　{status}";
                r.button.GetComponent<Image>().color = r.mission == selected ? new Color(0.15f, 0.42f, 0.65f) : UIFactory.ButtonColor;
            }
            var m = selected;
            bool open = pg.IsUnlocked(m);
            var sb = new System.Text.StringBuilder();
            sb.Append($"<size=30><b>{(open ? m.title : "未解放のミッション")}</b></size>\n<color=#9FB0C0>{MissionData.TierName(m.tier)}{(m.repeatable ? "（くり返し遊べる）" : "")}</color>\n\n");
            if (open) sb.Append(m.description + "\n\n");
            if (m.IsStory) sb.Append($"<color=#D8B060>第{m.storyChapter}章「{StoryCatalog.Chapter(m.storyChapter).Title}」　ストーリーの勤務 {m.storyIndex}/{StoryCatalog.Missions.Length}</color>\n");
            if (!string.IsNullOrEmpty(m.airportName)) sb.Append($"<color=#66D1FF>勤務地</color>　{m.airportName}（規則：{(m.ruleSet != null ? m.ruleSet.countryName : "日本")}）\n");
            sb.Append($"<color=#66D1FF>{(m.isCargo ? "貨物" : "乗客")}</color>　{m.passengerCount} {(m.isCargo ? "件" : "人")}　　<color=#66D1FF>制限時間</color>　{(m.timeLimit > 0 ? ShiftManager.FormatTime(m.timeLimit) : "なし")}　　<color=#66D1FF>イベント</color>　{(m.eventRate <= 0 && m.forcedEvents.Count == 0 ? "なし" : m.eventRate >= 0.8f ? "多い" : "あり")}\n");
            if (m.useObjective) sb.Append($"<color=#FFD34D>特別な検査目標：{ItemData.CategoryName(m.objectiveCategory)}を {m.objectiveCount} 件以上正しく処理</color>\n");
            sb.Append($"<color=#66D1FF>荷物の難しさ</color>　{new string('★', m.maxDifficulty)}{new string('☆', 5 - m.maxDifficulty)}\n");
            sb.Append($"<color=#66D1FF>達成条件</color>　正答率 {m.requiredAccuracy * 100f:0}% 以上・見逃し {m.maxMissed} 件以下\n");
            sb.Append($"<color=#66D1FF>報酬</color>　勤務報酬 {m.salary:N0} 円＋正しい判断 1件 {pg.Config.rewardPerCorrect} 円＋達成報酬 {m.clearReward:N0} 円\n");
            if (!open)
            {
                sb.Append("\n<color=#FFB060>解放条件：");
                if (m.requiredRank > pg.Rank) sb.Append($"ランク「{pg.Config.RankName(m.requiredRank)}」以上　");
                foreach (var p in m.prerequisites) if (p != null && !pg.IsCleared(p)) sb.Append($"「{p.title}」を達成　");
                if (!string.IsNullOrEmpty(m.requiredStaff) && pg.Data.Staff(m.requiredStaff) == null) sb.Append("警察犬とハンドラーを雇用　");
                if (!string.IsNullOrEmpty(m.requiredFacility) && !pg.Data.HasFacility(m.requiredFacility)) sb.Append($"施設「{(FacilityManager.Instance != null ? FacilityManager.Instance.Catalog.FindFacility(m.requiredFacility)?.name : m.requiredFacility)}」を建設　");
                sb.Append("</color>");
            }
            missionDetail.text = sb.ToString();
            bool onDuty = sm != null && sm.OnDuty;
            startLabel.text = onDuty ? "勤務中" : open ? "この勤務を始める" : "未解放";
            startButton.GetComponent<Image>().color = !onDuty && open ? new Color(0.15f, 0.5f, 0.3f) : new Color(0.1f, 0.12f, 0.15f);
        }

        // ---------- 職員情報 ----------

        void BuildProfile(Transform page)
        {
            var tl = new Vector2(0f, 1f);
            profileText = UIFactory.Label(page, "Profile", "", 26, TextAnchor.UpperLeft, tl, new Vector2(40, 0), new Vector2(1400, 600), tl);
            profileText.lineSpacing = 1.3f;
        }

        void RefreshProfile()
        {
            var pg = ProgressManager.Instance;
            if (pg == null) return;
            var d = pg.Data;
            int next = pg.PointsToNextRank();
            var sb = new System.Text.StringBuilder();
            sb.Append($"<color=#66D1FF><b>ランク</b></color>　<size=34><b>{pg.RankName}</b></size>" + (next >= 0 ? $"　（次のランク「{pg.Config.RankName(pg.Rank + 1)}」まで {next} pt）" : "　（最高ランク）") + "\n");
            sb.Append($"<color=#66D1FF><b>累計評価ポイント</b></color>　{d.evaluation} pt\n");
            sb.Append($"<color=#66D1FF><b>所持金</b></color>　<color=#FFD34D>{d.money:N0} 円</color>\n");
            sb.Append($"<color=#66D1FF><b>経験</b></color>　正しく対応した乗客 {d.experience} 人\n\n");
            sb.Append($"勤務回数　{d.shiftsPlayed} 回　　検査した乗客　{d.totalInspected} 人　　正答率　{pg.Accuracy * 100f:0}%\n");
            sb.Append($"発見した違反　{d.totalViolationsFound} 件　　見逃し　{d.totalMissed} 件\n");
            sb.Append($"達成したミッション　{pg.ClearedCount} / {pg.Config.missions.Count}\n\n");
            sb.Append("<color=#66D1FF><b>ランク一覧</b></color>\n");
            for (int i = 0; i < pg.Config.ranks.Count; i++)
            {
                var r = pg.Config.ranks[i];
                sb.Append(i == pg.Rank ? $"<color=#FFD34D>▶ {r.name}（{r.requiredEvaluation} pt〜）</color>　" : $"{r.name}（{r.requiredEvaluation} pt〜）　");
            }
            sb.Append($"\n\n<size=20><color=#7F8C99>最後のセーブ：{d.savedAt}</color></size>");
            profileText.text = sb.ToString();
        }

        // ---------- 設備管理 ----------

        void BuildEquipment(Transform page)
        {
            var tl = new Vector2(0f, 1f);
            UIFactory.Label(page, "Head", "<b>設備の状態と遠隔操作</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(30, 0), new Vector2(700, 36), tl).color = UIFactory.Accent;
            float y = -60f;
            AddRow(page, ref y, "X線検査装置", () => game.XRay != null && game.XRay.IsOn, "電源ON", "電源OFF", "電源を切る", "電源を入れる",
                () => { if (game.XRay != null) game.XRay.SetPower(!game.XRay.IsOn); });
            AddRow(page, ref y, "手荷物ベルト", () => game.Belt != null && game.Belt.Running, "稼働中", "停止", "止める", "動かす",
                () =>
                {
                    if (game.Belt == null) return;
                    if (!game.Belt.SetRunning(!game.Belt.Running)) { AudioManager.Play(Sfx.Deny); game.Notify("X線装置の電源が入っていないため、ベルトを動かせません"); }
                });
            AddRow(page, ref y, "金属探知ゲート", () => game.Gate != null && game.Gate.IsOn, "電源ON", "電源OFF", "電源を切る", "電源を入れる",
                () => { if (game.Gate != null) game.Gate.SetPower(!game.Gate.IsOn); });
            AddRow(page, ref y, "二次検査室のドア", () => game.SecondaryDoor != null && game.SecondaryDoor.IsOpen, "開", "閉", "閉める", "開ける",
                () => { if (game.SecondaryDoor != null) game.SecondaryDoor.SetOpen(!game.SecondaryDoor.IsOpen); });
            UIFactory.Label(page, "Note", "<color=#7F8C99>設備の購入・強化は「設備強化」タブで行います。</color>", 22, TextAnchor.UpperLeft, tl, new Vector2(30, y - 20), new Vector2(900, 34), tl);
        }

        void AddRow(Transform w, ref float y, string label, Func<bool> isOn, string onText, string offText, string onAction, string offAction, Action toggle)
        {
            var tl = new Vector2(0f, 1f);
            UIFactory.Box(w, label + "Bg", tl, new Vector2(30, y + 8), new Vector2(820, 76), new Color(0.06f, 0.11f, 0.17f, 1f), tl);
            UIFactory.Label(w, label, label, 26, TextAnchor.MiddleLeft, tl, new Vector2(50, y - 30), new Vector2(300, 40), new Vector2(0f, 0.5f));
            var state = UIFactory.Label(w, label + "State", "", 26, TextAnchor.MiddleLeft, tl, new Vector2(360, y - 30), new Vector2(200, 40), new Vector2(0f, 0.5f));
            var b = UIFactory.Button(w, label + "Button", "", tl, new Vector2(640, y - 2), new Vector2(190, 56), () => { AudioManager.Play(Sfx.Button); toggle(); });
            b.GetComponent<RectTransform>().pivot = tl;
            rows.Add(new Row { state = state, buttonLabel = b.GetComponentInChildren<Text>(), isOn = isOn, onText = onText, offText = offText, onAction = onAction, offAction = offAction });
            y -= 96f;
        }

        // ---------- 設備強化・人員管理・施設管理（共通の行） ----------

        class ShopRow { public Text info; public Text buttonLabel; public Image buttonImage; public Func<string> getInfo; public Func<(string label, bool enabled)> getButton; public Text extraLabel; public Func<string> getExtra; }
        readonly List<ShopRow> shopRows = new List<ShopRow>();
        readonly Dictionary<Tab, Text> moneyLabels = new Dictionary<Tab, Text>();

        ShopRow AddShopRow(Transform page, string name, ref float y, float height, Func<string> info, Func<(string, bool)> button, Action click, Func<string> extra = null, Action extraClick = null)
        {
            var tl = new Vector2(0f, 1f);
            UIFactory.Box(page, name + "Bg", tl, new Vector2(30, y), new Vector2(1440, height - 8), new Color(0.06f, 0.11f, 0.17f, 1f), tl);
            var t = UIFactory.Label(page, name + "Info", "", 21, TextAnchor.UpperLeft, tl, new Vector2(48, y - 8), new Vector2(1060, height - 20), tl);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.lineSpacing = 1.1f;
            var b = UIFactory.Button(page, name + "Button", "", tl, new Vector2(1180, y - (height - 8) / 2f + 28), new Vector2(270, 56), () => { click(); });
            b.GetComponent<RectTransform>().pivot = tl;
            var lbl = b.GetComponentInChildren<Text>(); lbl.fontSize = 22;
            // 長い理由（「所持金が足りません（12,000 円）」など）も枠内に収める：折り返して文字を小さくする
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap; lbl.verticalOverflow = VerticalWrapMode.Truncate;
            lbl.resizeTextForBestFit = true; lbl.resizeTextMinSize = 14; lbl.resizeTextMaxSize = 22;
            lbl.rectTransform.sizeDelta = new Vector2(270 - 16, 56 - 4);
            var row = new ShopRow { info = t, buttonLabel = lbl, buttonImage = b.GetComponent<Image>(), getInfo = info, getButton = button, getExtra = extra };
            if (extra != null)
            {
                t.rectTransform.sizeDelta = new Vector2(840, height - 20);
                var e = UIFactory.Button(page, name + "Extra", "", tl, new Vector2(900, y - (height - 8) / 2f + 28), new Vector2(260, 56), () => extraClick?.Invoke());
                e.GetComponent<RectTransform>().pivot = tl;
                row.extraLabel = e.GetComponentInChildren<Text>(); row.extraLabel.fontSize = 20;
            }
            shopRows.Add(row);
            y -= height;
            return row;
        }

        /// <summary>ページの上端から、閉じるボタンの上までの高さ（窓 880 − ページ開始 140 − 閉じるボタンの分 100）</summary>
        const float ShopAreaBottom = 880f - 140f - 100f;

        void MoneyLabel(Transform page, Tab tab, string head)
        {
            var tl = new Vector2(0f, 1f);
            UIFactory.Label(page, "Head", $"<b>{head}</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(30, 0), new Vector2(700, 36), tl).color = UIFactory.Accent;
            moneyLabels[tab] = UIFactory.Label(page, "Money", "", 26, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-40, 0), new Vector2(700, 36), new Vector2(1f, 1f));
        }

        static string Stars(int lv) => new string('■', lv) + new string('□', 5 - lv);

        void BuildUpgrades(Transform page)
        {
            MoneyLabel(page, Tab.Upgrade, "設備の購入・強化（レベル1〜5）");
            var em = FindAnyObjectByType<EquipmentManager>();
            if (em == null) return;
            float y = -46f;
            foreach (var e in em.Catalog.equipment)
            {
                var id = e.id;
                AddShopRow(page, "Eq_" + id, ref y, 142f,
                    () =>
                    {
                        var m = EquipmentManager.Instance; int lv = m.Level(id);
                        string next = lv < 5 ? $"\n<color=#9FB0C0>次のレベル：{e.levelEffects[lv]}</color>" : "\n<color=#80F29A>最高レベルです</color>";
                        return $"<size=26><b>{e.name}</b></size>　<color=#FFD34D>{Stars(lv)}</color> Lv{lv}　<color=#9FB0C0>{e.description}</color>\n現在：{e.levelEffects[lv - 1]}{next}";
                    },
                    () =>
                    {
                        var m = EquipmentManager.Instance; int lv = m.Level(id);
                        if (lv >= 5) return ("最高レベル", false);
                        bool ok = m.CanUpgrade(id, out var reason);
                        return (ok ? $"強化（{m.NextCost(id):N0} 円）" : reason, ok);
                    },
                    () => { if (EquipmentManager.Instance.Upgrade(id)) AudioManager.Play(Sfx.UiClick); else AudioManager.Play(Sfx.Deny); });
            }
        }

        void BuildStaff(Transform page)
        {
            MoneyLabel(page, Tab.Staff, "人員の雇用・育成");
            var sm = FindAnyObjectByType<StaffManager>();
            if (sm == null) return;
            float y = -46f;
            foreach (var s in sm.Catalog.staff)
            {
                var id = s.id;
                Func<string> extra = null; Action extraClick = null;
                if (s.kind == StaffKind.Specialist) { extra = () => StaffManager.Instance.IsHired(id) ? $"専門：{ItemData.CategoryName(StaffManager.Instance.Entry(id).specialty)}" : ""; extraClick = () => StaffManager.Instance.CycleSpecialty(); }
                if (s.kind == StaffKind.Dog) { extra = () => StaffManager.Instance.IsHired(id) ? (StaffManager.Instance.Entry(id).resting ? "勤務させる" : "休憩させる") : ""; extraClick = () => { var e2 = StaffManager.Instance.Entry(id); if (e2 != null) StaffManager.Instance.SetResting(id, !e2.resting); }; }
                AddShopRow(page, "St_" + id, ref y, 112f,
                    () =>
                    {
                        var m = StaffManager.Instance; var e = m.Entry(id);
                        string state = e == null ? "<color=#7F8C99>未雇用</color>" : $"<color=#80F29A>雇用中</color> Lv{e.level}（勤務 {e.shifts} 回）";
                        string dog = s.kind == StaffKind.Dog && e != null ? $"　体力 {e.stamina:0}%{(e.resting ? "（休憩中）" : "")}" : "";
                        return $"<size=25><b>{s.name}</b></size>　{state}{dog}　<color=#9FB0C0>給料：勤務1回 {s.wage:N0} 円</color>\n<color=#9FB0C0>{s.description}</color>";
                    },
                    () =>
                    {
                        var m = StaffManager.Instance;
                        if (m.IsHired(id)) return ("解雇する", true);
                        bool ok = m.CanHire(id, out var reason);
                        return (ok ? $"雇用（{s.hireCost:N0} 円）" : reason, ok);
                    },
                    () =>
                    {
                        var m = StaffManager.Instance;
                        if (m.IsHired(id)) m.Dismiss(id);
                        else if (!m.Hire(id)) AudioManager.Play(Sfx.Deny);
                    }, extra, extraClick);
            }
        }

        void BuildFacilities(Transform page)
        {
            MoneyLabel(page, Tab.Facility, "施設の拡張");
            var fm = FindAnyObjectByType<FacilityManager>();
            if (fm == null) return;
            float y = -46f;
            // 閉じるボタン（窓の下端から 92px）より上に全部の行が収まる高さにする（施設が増えても重ならない）
            float rowH = Mathf.Min(108f, (ShopAreaBottom - 46f) / Mathf.Max(1, fm.Catalog.facilities.Count));
            foreach (var f in fm.Catalog.facilities)
            {
                var id = f.id;
                AddShopRow(page, "Fa_" + id, ref y, rowH,
                    () =>
                    {
                        bool built = FacilityManager.Instance.IsBuilt(id);
                        return $"<size=25><b>{f.name}</b></size>　{(built ? "<color=#80F29A>建設済み</color>" : "<color=#7F8C99>未建設</color>")}\n<color=#9FB0C0>{f.description}</color>";
                    },
                    () =>
                    {
                        var m = FacilityManager.Instance;
                        if (m.IsBuilt(id)) return ("建設済み", false);
                        bool ok = m.CanBuild(id, out var reason);
                        return (ok ? $"建設（{f.cost:N0} 円）" : reason, ok);
                    },
                    () => { if (!FacilityManager.Instance.Build(id)) AudioManager.Play(Sfx.Deny); });
            }
        }

        void RefreshShop()
        {
            var pg = ProgressManager.Instance;
            foreach (var kv in moneyLabels) kv.Value.text = pg != null ? $"所持金 <color=#FFD34D>{pg.Money:N0} 円</color>　ランク {pg.RankName}" : "";
            foreach (var r in shopRows)
            {
                if (!r.info.gameObject.activeInHierarchy) continue;
                r.info.text = r.getInfo();
                var (label, enabled) = r.getButton();
                r.buttonLabel.text = label;
                r.buttonImage.color = enabled ? new Color(0.15f, 0.5f, 0.3f) : new Color(0.1f, 0.12f, 0.15f);
                if (r.extraLabel != null)
                {
                    string ex = r.getExtra();
                    r.extraLabel.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(ex));
                    r.extraLabel.text = ex;
                }
            }
        }

        void OnEnable() => game.StateChanged += OnState;
        void OnDisable() => game.StateChanged -= OnState;
        void OnState(GameState s) => panel.SetActive(s == GameState.Terminal);

        void Update()
        {
            if (!panel.activeSelf) return;
            if (Current == Tab.Missions && missionRows.Count > 0) RefreshMissions();
            if (Current == Tab.Profile) RefreshProfile();
            if (Current == Tab.Upgrade || Current == Tab.Staff || Current == Tab.Facility) RefreshShop();
            foreach (var r in rows)
            {
                bool on = r.isOn();
                r.state.text = on ? $"<color=#80F29A>{r.onText}</color>" : $"<color=#FFB060>{r.offText}</color>";
                r.buttonLabel.text = on ? r.onAction : r.offAction;
            }
        }
    }
}
