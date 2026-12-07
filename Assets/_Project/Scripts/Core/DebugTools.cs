using System.Collections;
using System.Linq;
using UnityEngine;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity
{
    /// <summary>
    /// 動作確認用（普段は何もしない）。アプリを次の引数付きで起動したときだけ動く：
    ///  -asshot 保存先.png   … 数秒後の画面を保存して終了
    ///  -asselftest 保存先   … 設備の操作を自動で一通り行い、途中の画面を保存して終了
    /// </summary>
    public static class DebugTools
    {
        /// <summary>-asslot 名前 … 別のセーブファイル（名前.json）を使う。シーンの読み込み前に決める</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InitSlot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-asslot" && System.Text.RegularExpressions.Regex.IsMatch(args[i + 1], "^[A-Za-z0-9_]+$")) SaveManager.SlotName = "save_" + args[i + 1];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-asshot") new GameObject("DebugShot").AddComponent<Runner>().path = args[i + 1];
                if (args[i] == "-asscenario") new GameObject("DebugScenario").AddComponent<Runner>().scenario = args[i + 1];
                if (args[i] == "-asselftest") { var r = new GameObject("DebugSelfTest").AddComponent<Runner>(); r.path = args[i + 1]; r.selfTest = true; }
            }
        }

        class Runner : MonoBehaviour
        {
            static void pgUnlock(string id) { var d = ProgressManager.Instance.Data; if (!d.manualUnlocked.Contains(id)) d.manualUnlocked.Add(id); }

            public string path;
            public bool selfTest;
            public string scenario;

            void Awake() => DontDestroyOnLoad(gameObject);

            IEnumerator Shot(string file)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(file);
                yield return new WaitForSecondsRealtime(0.6f);
            }

            /// <summary>体験用：探知犬が麻薬に反応 → X線 → 追加検査で二次検査室へ、まで進めて操作を渡す（本物のセーブは書き換えない）</summary>
            IEnumerator SecondaryDrugs()
            {
                SaveManager.UseInMemory = true;
                var gm = GameManager.Instance;
                gm.BeginDuty(false);
                yield return new WaitForSecondsRealtime(0.5f);
                var pg = ProgressManager.Instance;
                pg.Data.money = 400000; pg.Data.rank = 2; pg.Data.evaluation = 2000;
                FacilityManager.Instance.Build("kennel");
                StaffManager.Instance.Hire(StaffManager.Dog);
                var m = Object.Instantiate(pg.FindMission("m09_regular"));
                m.passengerCount = 1; m.eventRate = 0f; m.prerequisites.Clear(); m.requiredRank = 0; m.timeLimit = 0f;
                var pm = PassengerManager.Instance;
                pm.NextOverride = () => pm.CreateFromTemplate(PassengerType.Smuggler, "drugs");
                ShiftManager.Instance.StartShift(m);
                gm.XRay.SetPower(true); gm.Gate.SetPower(true); gm.Belt.SetRunning(true);
                Time.timeScale = 4f;
                float t = 0f;
                Passenger p = null;
                while (t < 30f && p == null) { t += Time.unscaledDeltaTime; p = pm.Passengers.FirstOrDefault(x => x != null && x.State < PassengerState.Leaving); yield return null; }
                if (p == null) { Time.timeScale = 1f; gm.Notify("体験シナリオの準備に失敗しました"); yield break; }
                var dog = Object.FindAnyObjectByType<DogUnit>();
                t = 0f; while (t < 15f && !p.Data.DogAlert) { t += Time.unscaledDeltaTime; if (dog != null && t > 2f) dog.ForceReact(p); yield return null; }
                p.WarpToWaiting();
                t = 0f; while (t < 30f && p.Data.Bag.Scan != ScanState.Complete) { t += Time.unscaledDeltaTime; yield return null; }
                pm.Resolve(p, Decision.AdditionalInspection);
                t = 0f; while (t < 30f && p.State != PassengerState.SecondaryWaiting) { t += Time.unscaledDeltaTime; yield return null; }
                t = 0f; while (t < 5f && (p.BagObject == null || Vector3.Distance(p.BagObject.transform.position, L.SecondaryTableTop) > 0.8f)) { t += Time.unscaledDeltaTime; yield return null; }
                Time.timeScale = 1f;
                gm.Player.Teleport(new Vector3(8.2f, 0.05f, 4.0f));
                gm.Player.View.LookAt(new Vector3(9.6f, 1.1f, 4.0f));
                gm.Notify("麻薬の反応があった乗客を二次検査室に連れてきました。検査台の荷物を調べてください");
                Debug.Log($"[AirportSecurity] scenario ready state={p.State} dog={p.Data.DogAlert} scan={p.Data.Bag.Scan} bagOnTable={(p.BagObject != null && Vector3.Distance(p.BagObject.transform.position, L.SecondaryTableTop) < 0.8f)}");
            }

            /// <summary>
            /// 体験用：メインストーリーを第 ch 章の最初から始める。前の章までの事件はすべて正しく処理した扱いにして、
            /// 証拠・連絡・評価をそろえる。セーブは -asslot で決めた別のファイルに保存し、2回目以降はそのまま「続きから」遊べる
            /// </summary>
            IEnumerator StartFromChapter(int ch)
            {
                ch = Mathf.Clamp(ch, 2, 5);
                if (SaveManager.SlotName == "save") SaveManager.UseInMemory = true; // 別のセーブが指定されていなければ、普段のセーブを書き換えない
                else if (SaveManager.Exists) yield break; // 準備済み：タイトルの「続きから」で続ける
                var gm = GameManager.Instance;
                gm.BeginDuty(false);
                yield return new WaitForSecondsRealtime(0.3f);
                var pg = ProgressManager.Instance;
                var d = pg.Data;
                var first = StoryCatalog.Missions.First(m => m.Chapter == ch);
                StoryManager.Instance.DebugSetProgress(first.Index - 1, ch);
                d.tutorialDone = true;
                string now = System.DateTime.Now.ToString("HH:mm");
                var tr = d.Record(StoryManager.TrainingMission, true); tr.cleared = true; tr.plays = Mathf.Max(1, tr.plays); tr.bestGrade = "A";
                void Msg(string id)
                {
                    var m = StoryCatalog.FindMessage(id);
                    if (m == null || d.messages.Exists(x => x.id == id)) return;
                    d.messages.Add(new SaveData.MessageRecord { id = id, sender = m.Sender, title = m.Title, body = m.Body, tier = m.Tier, receivedAt = now, read = true });
                    if (m.Tier >= 2 && !d.evidence.Exists(e => e.id == "PI-" + id))
                        d.evidence.Add(new SaveData.EvidenceRecord { id = "PI-" + id, name = m.Title, description = m.Body, category = EvidenceCategory.Police, importance = m.Tier, caseId = "POLICE", foundAt = now, isNew = false });
                }
                void Ev(string id, PassengerData p)
                {
                    var def = StoryCatalog.FindEvidence(id);
                    if (def == null || d.evidence.Exists(e => e.id == id)) return;
                    d.evidence.Add(new SaveData.EvidenceRecord { id = id, name = def.Name, description = def.Desc, caseId = def.CaseId, category = def.Category, importance = def.Importance, key = def.Key,
                        passengerId = p?.Id ?? "", passengerName = p?.Name ?? "", bagId = p?.Bag?.Id ?? "", flightId = p?.FlightNo ?? "", foundAt = now, isNew = false });
                }
                int shifts = 1;
                foreach (var md in StoryCatalog.Missions.Where(m => m.Chapter < ch).OrderBy(m => m.Index))
                {
                    var rec = d.Record(md.Id, true); rec.cleared = true; rec.plays = Mathf.Max(1, rec.plays); rec.bestGrade = "A";
                    shifts++;
                    Msg(md.StartMessage);
                    if (md.Id == "s4_4") Msg("G5");
                    foreach (var c in StoryCatalog.CasesFor(md.Id))
                    {
                        d.Case(c.Id, true).state = 1;
                        if (c.Innocent) continue;
                        var p = StoryManager.BuildPassenger(c);
                        foreach (var id in c.OnDiscover) Ev(id, p);
                        foreach (var id in c.OnJudge) Ev(id, p);
                        Msg(c.MessageOnJudge);
                    }
                }
                // 第4章で照合する取引メモ（CASE-008）
                if (ch >= 5)
                {
                    foreach (var (a, b) in StoryCatalog.Case008Links) if (EvidenceManager.Instance.FindLink(a, b) == null) { var l = EvidenceManager.Instance.Link(a, b); if (l != null) l.state = 1; }
                    Ev("EV22", null); d.Case("CASE-008", true).state = 1;
                }
                for (int c = 1; c < ch - 1; c++) Msg(c switch { 1 => "M_CH1_END", 2 => "P02", 3 => "P04", _ => null });
                // 前の章までの勤務の評価と給料（章のボーナス込みのおおよその値）
                int[] eval = { 0, 0, 1400, 2900, 4800, 7600 };
                int[] money = { 0, 0, 30000, 55000, 90000, 140000 };
                d.evaluation = Mathf.Max(d.evaluation, eval[ch]);
                d.money = Mathf.Max(d.money, money[ch]);
                d.shiftsPlayed = Mathf.Max(d.shiftsPlayed, shifts);
                for (int i = d.rank + 1; i < 5 && pg.Config.ranks.Count > i && pg.Config.ranks[i].requiredEvaluation <= d.evaluation; i++) d.rank = i;
                pg.RefreshUnlocksNow();
                pg.Save();
                // 新しい章の始まりの連絡は、ふつうに届く（未読）
                MessageCenter.Instance.Send(ch switch { 2 => "M_CH1_END", 3 => "P02", 4 => "P04", _ => "P05" });
                pg.Save();
                StoryManager.Instance.DebugSetProgress(first.Index - 1, ch);
                gm.Notify($"第{ch}章「{StoryCatalog.Chapter(ch).Title}」から始めます。業務端末で「{first.Title}」を担当してください");
                Debug.Log($"[AirportSecurity] chapter start ch={StoryManager.Instance.Chapter} progress={d.storyProgress} evidence={d.evidence.Count} messages={d.messages.Count} rank={d.rank} current={StoryManager.Instance.CurrentMission?.id} unlocked={pg.IsUnlocked(StoryManager.Instance.CurrentMission)}");
            }

            IEnumerator Start()
            {
                yield return new WaitForSecondsRealtime(3f);
                if (!string.IsNullOrEmpty(scenario))
                {
                    if (scenario.StartsWith("chapter") && int.TryParse(scenario.Substring(7), out int ch)) yield return StartFromChapter(ch);
                    else yield return SecondaryDrugs();
                    yield break;
                }
                if (!selfTest) { yield return Shot(path); Application.Quit(); yield break; }

                SaveManager.UseInMemory = true; // 本物のセーブデータを書き換えない
                var gm = GameManager.Instance;
                yield return Shot(path + "_01_title.png");
                gm.BeginDuty(false);
                var input = gm.Player.GetComponent<PlayerInputReader>();
                if (input != null) input.enabled = false;
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_02_offduty.png");

                // 税関検査マニュアル
                var mui = Object.FindAnyObjectByType<ManualUI>();
                var mman = ManualManager.Instance;
                gm.OpenManual("fruit");
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(path + "_m1_manual_fruit.png");
                foreach (var e in mman.Catalog.entries) if (!mman.IsUnlocked(e)) pgUnlock(e.id);
                mui.SetCategory(ManualCategory.FoodAgri);
                mui.Select(mman.Catalog.Find("dairy"));
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_m2_manual_dairy.png");
                mui.SetCountry(mman.DefaultCountry);
                mui.SetCategory(null);
                mui.SetQuery("ナイフ");
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_m3_manual_search.png");
                mui.SetQuery("");
                mui.SetCategory(ManualCategory.Dangerous);
                mui.Select(mman.Catalog.Find("explosives"));
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_m4_manual_explosives.png");
                gm.CloseManual();
                // チュートリアル（研修の最初の勤務）
                ProgressManager.Instance.Data.manualUnlocked.Clear();
                mman.SyncUnlocks(false);
                ShiftManager.Instance.StartShift(ProgressManager.Instance.FindMission("m01_training"));
                gm.Player.Teleport(new Vector3(-5.5f, 0.05f, -3.5f));
                gm.Player.View.SetLook(60f, 5f);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(path + "_m5_tutorial.png");
                gm.OpenManual();
                yield return new WaitForSecondsRealtime(0.4f);
                mui.Select(mman.Catalog.Find("fruit"));
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(path + "_m6_tutorial_manual.png");
                gm.CloseManual();
                ShiftManager.Instance.EndShift(true);
                gm.CloseShiftResult();

                // 成長システム：お金を用意して強化する（自己診断用）
                var pg = ProgressManager.Instance;
                pg.Data.money = 400000; pg.Data.rank = 2; pg.Data.evaluation = 2000;
                yield return DevActions.Use(DevActions.Terminal);
                var term = Object.FindAnyObjectByType<TerminalUI>();
                term.Show(TerminalUI.Tab.Upgrade);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(path + "_03_upgrade_tab.png");
                var fm = FacilityManager.Instance; var em = EquipmentManager.Instance; var st = StaffManager.Instance;
                foreach (var f in new[] { "staffroom", "lane2", "quarantine_room", "kennel", "analysis_room" }) fm.Build(f);
                for (int i = 0; i < 2; i++) { em.Upgrade(EquipmentManager.XRay); em.Upgrade(EquipmentManager.Monitor); em.Upgrade(EquipmentManager.Secondary); }
                foreach (var id in new[] { StaffManager.Inspector, StaffManager.Specialist, StaffManager.Guard, StaffManager.QuarantineOfficer, StaffManager.Dog }) st.Hire(id);
                st.Entry(StaffManager.Dog).level = 4;
                term.Show(TerminalUI.Tab.Staff);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(path + "_04_staff_tab.png");
                term.Show(TerminalUI.Tab.Facility);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(path + "_05_facility_tab.png");
                gm.CloseTerminal();

                // 施設・人員・警察犬が検査場に反映されている
                gm.Player.Teleport(new Vector3(-3.0f, 0.05f, -8.6f));
                gm.Player.View.LookAt(new Vector3(2.5f, 0.8f, -3.0f));
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(path + "_06_lane2_dog.png");
                gm.Player.Teleport(new Vector3(-6.5f, 0.05f, 3.0f));
                gm.Player.View.LookAt(new Vector3(-10.5f, 1.0f, 6.5f));
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(path + "_07_rooms.png");

                // 乗客：探知犬の反応と解析支援
                PassengerManager.SuppressAutoSpawn = true;
                var pm = PassengerManager.Instance;
                foreach (var tray in Object.FindObjectsByType<Baggage>()) if (tray.IsTray) Destroy(tray.gameObject);
                gm.XRay.SetPower(true); gm.Gate.SetPower(true); gm.Belt.SetRunning(true);
                PassengerData data = null;
                for (int i = 0; i < 40 && (data == null || !data.Bag.Items.Exists(x => x.item.category == ItemCategory.Dangerous)); i++) data = pm.Generate(PassengerType.Smuggler);
                var p1 = pm.Spawn(data);
                gm.Player.Teleport(new Vector3(2.2f, 0.05f, -3.2f));
                gm.Player.View.LookAt(new Vector3(0.3f, 0.8f, -6.0f));
                Time.timeScale = 2f;
                float t = 0f;
                while (t < 12f && !p1.Data.DogAlert && p1.State == PassengerState.Queue) { t += Time.unscaledDeltaTime; yield return null; }
                Time.timeScale = 1f;
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_08_dog_alert.png");
                Time.timeScale = 3f;
                t = 0f;
                while (t < 30f && (p1.State != PassengerState.Waiting || p1.Data.Bag.Scan != ScanState.Complete)) { t += Time.unscaledDeltaTime; yield return null; }
                Time.timeScale = 1f;
                yield return DevActions.Use(DevActions.Monitor);
                DevActions.Monitor.Display.Select(p1.Data.Bag);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot(path + "_09_xray_analysis.png");
                gm.ExitFocus();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return DevActions.Talk(p1);
                var talk5 = Object.FindAnyObjectByType<TalkUI>();
                for (int qi = 0; qi < 16; qi++) talk5.Ask(Dialogue.All[qi % Dialogue.All.Length]);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(path + "_10_talk_hints.png");
                gm.CloseOverlay();
                // ---------- 目視検査（3D）・人物・荷物・内装 ----------
                yield return new WaitForSecondsRealtime(0.3f);
                yield return DevActions.TakeTrainingBag();
                var vbag = DevActions.Carry.Held;
                if (vbag != null)
                {
                    yield return DevActions.PlaceOnInspectionTable();
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return DevActions.OpenBagOnTable(vbag);
                    var vin = Object.FindAnyObjectByType<InspectUI>();
                    yield return new WaitForSecondsRealtime(1.0f);
                    yield return Shot(path + "_v1_inspect_opening.png");
                    t = 0f; while (t < 8f && !vbag.Data.SecondaryOpened) { t += Time.unscaledDeltaTime; yield return null; }
                    yield return new WaitForSecondsRealtime(1.5f);
                    vin.Select(Mathf.Max(0, vbag.Data.Items.Count - 1));
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return Shot(path + "_v2_inspect_open.png");
                    vin.ToggleDetail();
                    vin.Stage.Drag(new Vector2(80, 30));
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot(path + "_v3_inspect_detail.png");
                    vin.ToggleDetail();
                    gm.CloseOverlay();
                }
                // 列に並ぶ乗客と荷物
                for (int i = 0; i < 6; i++) pm.Spawn(pm.Generate((PassengerType)(i % 4)));
                gm.Player.Teleport(new Vector3(0.6f, 0.05f, -4.6f));
                gm.Player.View.LookAt(new Vector3(-0.8f, 1.3f, -7.8f));
                yield return new WaitForSecondsRealtime(3.5f);
                yield return Shot(path + "_v4_passengers.png");
                gm.Player.Teleport(new Vector3(L.Lane1X + 1.2f, 0.05f, -3.4f));
                gm.Player.View.LookAt(new Vector3(L.Lane1X, 0.8f, -1.6f));
                yield return new WaitForSecondsRealtime(4f);
                yield return Shot(path + "_v5_bags.png");
                gm.Player.Teleport(new Vector3(-0.4f, 0.05f, -3.0f));
                gm.Player.View.LookAt(new Vector3(-0.4f, 1.6f, -10f));
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(path + "_h1_entrance.png");
                gm.Player.Teleport(new Vector3(3.2f, 0.05f, -9.0f));
                gm.Player.View.LookAt(new Vector3(-0.5f, 3.4f, -3.5f));
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(path + "_h2_sign.png");
                gm.Player.Teleport(new Vector3(-10.5f, 0.05f, -8.8f));
                gm.Player.View.LookAt(new Vector3(4f, 2.2f, 2f));
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(path + "_v6_hall.png");
                foreach (var pp in pm.Passengers.ToArray()) if (pp != null && pp != p1) pm.Remove(pp);
                foreach (var bb in Object.FindObjectsByType<Baggage>()) if (!bb.IsTray && bb.Data != null && bb.Data.Passenger != null && bb.Data.Passenger != p1.Data) Destroy(bb.gameObject);
                // ---------- Phase 6：イベント・海外派遣・大型貨物検査 ----------
                var sm6 = ShiftManager.Instance;
                var ev = EventManager.Instance;
                pg.Data.rank = 4;
                var reg = Object.Instantiate(pg.FindMission("m09_regular"));
                reg.prerequisites.Clear(); reg.eventRate = 0f; reg.passengerCount = 6;
                PassengerManager.SuppressAutoSpawn = true;
                sm6.StartShift(reg);
                gm.XRay.SetPower(true);
                ev.Trigger(EventType.Malfunction);
                yield return DevActions.Face(DevActions.StandFor(Object.FindAnyObjectByType<RepairPanel>()), Object.FindAnyObjectByType<RepairPanel>());
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_p6_1_malfunction.png");
                gm.Interaction.ResetCooldown(); gm.Interaction.Interact();
                yield return new WaitForSecondsRealtime(4f);
                ev.Trigger(EventType.Suspicious);
                var sus = ev.Suspicious;
                yield return DevActions.Face(DevActions.StandFor(sus), sus);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_p6_2_suspicious.png");
                gm.Interaction.ResetCooldown(); gm.Interaction.Interact();
                yield return new WaitForSecondsRealtime(0.6f);
                var tp = pm.Spawn(pm.Generate(PassengerType.Tourist));
                yield return null;
                tp.WarpToWaiting();
                ev.Trigger(EventType.Trouble);
                gm.Player.Teleport(new Vector3(-0.8f, 0.05f, 1.2f));
                gm.Player.View.LookAt(tp.transform.position + Vector3.up * 1.6f);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot(path + "_p6_3_trouble.png");
                sm6.EndShift(true);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(path + "_p6_4_result_events.png");
                gm.CloseShiftResult();

                // 大型貨物検査
                fm.Build("cargo_area");
                pg.Data.Record("m07_dangerous", true).cleared = true;
                var cargo = Object.Instantiate(pg.FindMission("m30_cargo"));
                cargo.eventRate = 0f; cargo.passengerCount = 2;
                sm6.StartShift(cargo);
                var cmgr = CargoManager.Instance;
                cmgr.Machine.SetPower(true);
                cmgr.Belt.SetRunning(true);
                gm.Player.Teleport(new Vector3(6.8f, 0.05f, -6.0f));
                gm.Player.View.LookAt(new Vector3(9.6f, 0.9f, -3.0f));
                Time.timeScale = 3f;
                t = 0f;
                while (t < 20f && (cmgr.Crates.Count == 0 || cmgr.Crates[0].owner.Bag.Revealed < 0.5f)) { t += Time.unscaledDeltaTime; yield return null; }
                Time.timeScale = 1f;
                yield return Shot(path + "_p6_6_cargo_area.png");
                Time.timeScale = 3f;
                t = 0f;
                while (t < 20f && cmgr.Crates[0].owner.Bag.Scan != ScanState.Complete) { t += Time.unscaledDeltaTime; yield return null; }
                Time.timeScale = 1f;
                var cmon = Object.FindObjectsByType<XRayMonitor>().First(x => x.Display.Machine == cmgr.Machine);
                yield return DevActions.Use(cmon);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot(path + "_p6_7_cargo_xray.png");
                gm.ExitFocus();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return DevActions.Use(Object.FindAnyObjectByType<CargoTerminal>());
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(path + "_p6_8_cargo_terminal.png");
                gm.CloseOverlay();
                sm6.EndShift(true);
                gm.CloseShiftResult();

                // ---------- 追加開発：書類・別室・開披検査・CASE FILE・勤務評価・エンディング ----------
                {
                    var sc = StoryCatalog.FindCase("CASE-000");
                    var sd = StoryManager.BuildPassenger(sc);
                    var sp = pm.Spawn(sd);
                    sp.WarpToWaiting();
                    sd.Bag.Revealed = 1f;
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return DevActions.Talk(sp);
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot(path + "_s1_talk_documents.png");
                    var stalk = Object.FindAnyObjectByType<TalkUI>();
                    stalk.RequestDecision(Decision.Interview);
                    stalk.Confirm();
                    Time.timeScale = 4f;
                    t = 0f; while (t < 20f && sp.State != PassengerState.InInterview) { t += Time.unscaledDeltaTime; yield return null; }
                    Time.timeScale = 1f;
                    gm.Player.Teleport(new Vector3(7.4f, 0.05f, 8.0f));
                    gm.Player.View.LookAt(sp.transform.position + Vector3.up * 1.0f);
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Shot(path + "_s2_interview_room.png");
                    yield return DevActions.Talk(sp);
                    foreach (var q in new[] { InterviewQuestion.Purpose, InterviewQuestion.Stay, InterviewQuestion.Contents, InterviewQuestion.History }) stalk.AskInterview(q);
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return Shot(path + "_s3_interview_ui.png");
                    gm.CloseOverlay();
                    // 開披検査：缶詰の中を調べる
                    float rx = (L.RoomX0 + L.RoomX1) / 2f + 0.3f, rz = (L.RoomZ0 + L.RoomZ1) / 2f;
                    var sbag = sp.BagObject != null ? sp.BagObject : BaggageManager.Instance.Spawn(sd.Bag, new Vector3(rx, 0.95f, rz), Quaternion.identity);
                    sbag.transform.SetPositionAndRotation(new Vector3(rx, 0.95f, rz), Quaternion.identity);
                    yield return new WaitForSecondsRealtime(0.5f);
                    gm.OpenInspection(sbag);
                    var sin = Object.FindAnyObjectByType<InspectUI>();
                    yield return null;
                    sin.FinishOpening();
                    yield return new WaitForSecondsRealtime(1.2f);
                    sin.Select(3);
                    sin.Probe();
                    t = 0f; while (t < 5f && !sd.Bag.Found.Contains(7)) { t += Time.unscaledDeltaTime; yield return null; }
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot(path + "_s4_probe_found.png");
                    sin.Select(2);
                    sin.ToggleDetail();
                    sin.Stage.Drag(new Vector2(0, 60));
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot(path + "_s5_can_label.png");
                    sin.ToggleDetail();
                    gm.CloseOverlay();
                    pm.Resolve(sp, Decision.Security);
                    MessageCenter.Instance.Flush();
                    gm.OpenCaseFile();
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Shot(path + "_s6_casefile.png");
                    CaseFileUI.Instance.Show(CaseFileUI.Tab.Evidence);
                    CaseFileUI.Instance.SelectEvidence("EV01");
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Shot(path + "_s7_casefile_evidence.png");
                    CaseFileUI.Instance.Show(CaseFileUI.Tab.Messages);
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Shot(path + "_s8_police.png");
                    gm.CloseCaseFile();
                    // 勤務評価
                    var rm = Object.Instantiate(pg.FindMission("m09_regular"));
                    rm.passengerCount = 1; rm.eventRate = 0f; rm.prerequisites.Clear(); rm.requiredRank = 0;
                    sm6.StartShift(rm);
                    var rp = pm.Spawn(pm.Generate(PassengerType.Tourist));
                    rp.WarpToWaiting();
                    var ex = JudgmentManager.Instance.Expected(rp.Data);
                    pm.Resolve(rp, ex == Disposition.Security ? Decision.Security : ex == Disposition.Agency ? Decision.Agency : ex == Disposition.Confiscate ? Decision.Confiscate : Decision.Pass);
                    sm6.EndShift(false);
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return Shot(path + "_s9_result_ratings.png");
                    gm.CloseShiftResult();
                    Object.FindAnyObjectByType<EndingUI>().Open("COMPLETE");
                    yield return new WaitForSecondsRealtime(2.5f);
                    yield return Shot(path + "_s10_ending.png");
                    Object.FindAnyObjectByType<EndingUI>().Close(false);
                    // 二次検査室：乗客が部屋に入って立ち会い、荷物は検査台に
                    var rp2 = pm.Spawn(pm.CreateFromTemplate(PassengerType.Tourist, "tourist"));
                    rp2.WarpToWaiting();
                    pm.Resolve(rp2, Decision.AdditionalInspection);
                    Time.timeScale = 5f;
                    t = 0f; while (t < 20f && rp2.State != PassengerState.SecondaryWaiting) { t += Time.unscaledDeltaTime; yield return null; }
                    Time.timeScale = 1f;
                    yield return new WaitForSecondsRealtime(1.5f);
                    gm.Player.Teleport(new Vector3(7.4f, 0.05f, 2.4f));
                    gm.Player.View.LookAt(new Vector3(10.0f, 1.0f, 4.4f));
                    yield return new WaitForSecondsRealtime(1.0f);
                    yield return Shot(path + "_r1_secondary_room.png");
                }

                Debug.Log($"[AirportSecurity] selftest money={pg.Money} xray=Lv{em.Level(EquipmentManager.XRay)} staff={pg.Data.staff.Count} facilities={pg.Data.facilities.Count} dogAlert={p1.Data.DogAlert} advice={p1.Data.Bag.Advice.Count} hints={p1.Data.Hints.Count}");
                Application.Quit();
            }
        }
    }
}
