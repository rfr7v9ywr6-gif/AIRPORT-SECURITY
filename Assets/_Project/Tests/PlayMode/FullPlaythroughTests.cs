using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// 全体の通し動作確認（デバッグ用）。ゲームを最初から実際の流れで自動プレイし、
    /// エラー・警告・異常（荷物の落下・乗客の立ち往生・勤務が終わらない等）をすべて集めて報告する。
    /// </summary>
    public class FullPlaythroughTests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static ProgressManager PG => ProgressManager.Instance;
        static ShiftManager SM => ShiftManager.Instance;
        static EventManager EV => EventManager.Instance;
        static JudgmentManager JM => JudgmentManager.Instance;

        readonly List<string> problems = new List<string>();
        readonly HashSet<string> seen = new HashSet<string>();

        void Problem(string s) { if (seen.Add(s)) { problems.Add(s); Debug.Log("[PLAYTHROUGH] 問題: " + s); } }

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                Problem($"{type}: {message}\n{stack.Split('\n').FirstOrDefault()}");
            else if (type == LogType.Warning && !message.StartsWith("[PLAYTHROUGH]"))
                Problem($"Warning: {message}");
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Application.logMessageReceived -= OnLog;
            Time.timeScale = 1f;
            PassengerManager.SuppressAutoSpawn = true;
            var s = SceneManager.GetSceneByName("Checkpoint");
            if (s.isLoaded)
            {
                var empty = SceneManager.CreateScene("Empty_" + Time.frameCount);
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        IEnumerator LoadScene(bool continueGame, bool keepSave)
        {
            SaveManager.UseInMemory = true;
            if (!keepSave) SaveManager.Delete();
            PassengerManager.SuppressAutoSpawn = false;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            Assert.AreEqual(GameState.Title, GM.State);
            GM.BeginDuty(continueGame);
            yield return null;
        }

        static Decision CorrectDecision(PassengerData p) => JM.Expected(p) switch
        {
            Disposition.Security => Decision.Security,
            Disposition.Agency => Decision.Agency,
            Disposition.Confiscate => Decision.Confiscate,
            _ => Decision.Pass,
        };

        IEnumerator CloseAll()
        {
            for (int i = 0; i < 4; i++)
            {
                switch (GM.State)
                {
                    case GameState.Manual: GM.CloseManual(); break;
                    case GameState.Talk:
                        var t = Object.FindAnyObjectByType<TalkUI>();
                        if (t.ResultShown) t.CloseResult(); else GM.CloseOverlay();
                        break;
                    case GameState.Inspect:
                    case GameState.Cargo: GM.CloseOverlay(); break;
                    case GameState.Focus: GM.ExitFocus(); break;
                    case GameState.Terminal: GM.CloseTerminal(); break;
                    case GameState.Paused: GM.TogglePause(); break;
                }
                yield return null;
            }
        }

        /// <summary>操作できなかったときの状況（画面・視線の先・当たった物）</summary>
        string Diag()
        {
            var cam = GM.Player.View.transform;
            var hits = Physics.RaycastAll(cam.position, cam.forward, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).Take(4)
                .Select(h => $"{h.collider.name}({h.distance:0.00})");
            return $"状態={GM.State} 視線の戻り={GM.Player.View.FocusBlend:0.00} 対象={GM.Interaction.Target?.DisplayName ?? "なし"} 持っている={DevActions.Carry.Held?.DisplayName ?? "なし"} 位置={GM.Player.transform.position} 当たった物={string.Join(",", hits)}";
        }

        // ---------- 異常の見張り ----------

        readonly Dictionary<Passenger, (PassengerState state, Vector3 pos, float since)> watch = new Dictionary<Passenger, (PassengerState, Vector3, float)>();

        void CheckInvariants(string phase)
        {
            if (GM.Player.transform.position.y < -1f) Problem($"{phase}: プレイヤーが床の下に落ちた {GM.Player.transform.position}");
            foreach (var b in Object.FindObjectsByType<Baggage>())
            {
                if (b.IsHeld) continue;
                var p = b.transform.position;
                if (p.y < -0.3f) Problem($"{phase}: 荷物が床の下に落ちた {b.DisplayName} {p}");
                if (Mathf.Abs(p.x) > L.HallHalfX + 0.5f || Mathf.Abs(p.z) > L.HallHalfZ + 0.5f) Problem($"{phase}: 荷物が建物の外へ出た {b.DisplayName} {p}");
            }
            float now = SM.OnDuty ? SM.Elapsed : Time.time;
            foreach (var p in PM.Passengers.ToList())
            {
                if (p == null) continue;
                var st = p.State;
                // 1人ずつ検査：列の乗客は、前の乗客の対応が終わるまで待つのが正しい
                bool idleOk = st == PassengerState.Waiting || st == PassengerState.SecondaryWaiting || (st == PassengerState.Queue && (PM.QueueIndex(p) > 0 || PM.InspectingCount > 0));
                if (idleOk || !watch.TryGetValue(p, out var w) || w.state != st || Vector3.Distance(w.pos, p.transform.position) > 0.05f) // 待つのが正しい間は数えない
                    watch[p] = (st, p.transform.position, now);
                else if (now - w.since > 60f)
                {
                    string drop = st == PassengerState.Queue ? $" 置き場所={string.Join(",", Physics.OverlapBox(new Vector3(L.Lane1X, L.BeltTop + 0.15f, L.BagDropZ), new Vector3(0.24f, 0.12f, p.Data.Bag.SizeCm.x / 200f + 0.05f), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Select(c => c.name + c.transform.position.ToString("F2")))} 検査中={PM.InspectingCount} 列番号={PM.QueueIndex(p)} 置けない理由={PM.DropBlocker(p) ?? "なし"} 乗客の状態={p.State}/{(p.transform.position - PM.QueuePosition(0)).magnitude:F3} ゲーム={GM.State} 主人公={GM.Player.transform.position:F2} 状態={string.Join(",", PM.Passengers.Where(x => x != null).Select(x => x.Data.Name + ":" + x.State))}" : "";
                    if (st != PassengerState.Queue)
                    {
                        var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                        string F(string n) => typeof(Passenger).GetField(n, f)?.GetValue(p)?.ToString() ?? "-";
                        drop = $" 主人公={GM.Player.transform.position:F2} ゲーム={GM.State} detour={F("detour")} blocked={F("blockedTime")} crowd={F("crowdTime")} squeeze={F("squeeze")} slot={F("waitingSlot")} 他={string.Join(",", PM.Passengers.Where(x => x != null && x != p).Select(x => x.Data.Name + ":" + x.State + x.transform.position.ToString("F2")))}";
                    }
                    Problem($"{phase}: 乗客が {st} のまま60秒以上動かない {p.Data.Name} {p.transform.position}（ベルト稼働 {GM.Belt.Running}）{drop}");
                }
            }
        }

        // ---------- 自動プレイ（レーン1の乗客） ----------

        int handled, secondaryDone, manualOpens, wrongOnPurpose;

        IEnumerator HandleEvents()
        {
            if (EV == null || !EV.Active.HasValue) yield break;
            switch (EV.Active.Value)
            {
                case EventType.Malfunction:
                    var panel = Object.FindAnyObjectByType<RepairPanel>();
                    yield return DevActions.Use(panel);
                    if (!panel.Repairing) Problem("故障イベント：点検パネルで点検を始められない");
                    panel.FinishNow();
                    yield return null;
                    break;
                case EventType.Trouble:
                    if (EV.Troubled != null) { yield return DevActions.Talk(EV.Troubled); yield return null; yield return CloseAll(); }
                    break;
                case EventType.Suspicious:
                    var sus = EV.Suspicious;
                    if (sus != null) { yield return DevActions.Use(sus); if (sus != null && !sus.Reported && EV.Active == EventType.Suspicious) Problem($"不審物：通報できない（手が届かない・見えない）{Diag()}"); }
                    break;
            }
        }

        IEnumerator ReturnTraysAtExit()
        {
            foreach (var t in Object.FindObjectsByType<Baggage>().Where(b => b.IsTray && b.transform.position.z > L.BeltEndZ - 0.1f).ToList())
            {
                yield return DevActions.PickUp(t);
                if (!DevActions.Carry.IsHolding) { Problem($"出口のトレイを持てない {t.transform.position} / {Diag()}"); continue; }
                yield return DevActions.Use(DevActions.ReturnCart);
                if (DevActions.Carry.IsHolding) { Problem("トレイを回収カートに戻せない"); DevActions.Carry.TryPlace(out _); }
            }
        }

        IEnumerator Secondary(Passenger p)
        {
            var ui = Object.FindAnyObjectByType<TalkUI>();
            yield return DevActions.Talk(p);
            if (GM.State != GameState.Talk) { Problem($"乗客に話しかけられない（{p.State}）"); yield break; }
            ui.RequestDecision(Decision.AdditionalInspection);
            ui.Confirm();
            yield return CloseAll();
            var bag = p.BagObject;
            if (bag == null) { Problem("追加検査の対象の荷物が無い"); yield break; }
            // 荷物がX線装置から出てくるまで待つ（装置の中の荷物は手が届かない）
            float w = 0f;
            while (w < 30f && bag != null && bag.transform.position.z < L.XRayHalfLength + 0.45f) { w += Time.deltaTime; yield return null; }
            if (bag == null || bag.transform.position.z < L.XRayHalfLength + 0.45f) { Problem($"荷物がX線装置から出てこない {bag?.transform.position}"); yield break; }
            yield return DevActions.PickUp(bag);
            if (!DevActions.Carry.IsHolding) { Problem($"追加検査の荷物を持てない（位置 {bag.transform.position}）"); yield break; }
            GM.SecondaryDoor.SetOpen(true);
            yield return DevActions.PlaceOnInspectionTable();
            if (DevActions.Carry.IsHolding) { Problem("荷物を検査台に置けない"); DevActions.Carry.TryPlace(out _); yield break; }
            yield return new WaitForSeconds(0.2f);
            if (!bag.OnInspectionTable) Problem("検査台に置いた荷物が検査台の上と判定されない");
            yield return DevActions.OpenBagOnTable(bag);
            if (GM.State != GameState.Inspect) { Problem("二次検査画面が開かない"); yield break; }
            var insp = Object.FindAnyObjectByType<InspectUI>();
            insp.FinishOpening();
            yield return null; yield return null;
            for (int i = 0; i < bag.Data.Items.Count; i++)
                if (bag.Data.Items[i].item.IsViolation) { insp.Select(i); insp.ToggleFlag(); }
            // 二次検査画面からマニュアルを開いて閉じる
            GM.OpenManual();
            yield return null;
            if (GM.State != GameState.Manual) Problem("二次検査画面からマニュアルを開けない");
            GM.CloseManual();
            if (GM.State != GameState.Inspect) Problem($"マニュアルを閉じても二次検査画面に戻らない（{GM.State}）");
            insp.Complete();
            yield return CloseAll();
            // 二次検査室の前まで歩いてくるのを待つ
            float t = 0f;
            while (t < 40f && p != null && p.State == PassengerState.ToSecondary) { t += Time.deltaTime; yield return null; }
            if (p != null && p.State != PassengerState.SecondaryWaiting) Problem($"追加検査の乗客が二次検査室の前に着かない（{p.State}）");
            secondaryDone++;
        }

        IEnumerator Judge(Passenger p, bool wrong)
        {
            var ui = Object.FindAnyObjectByType<TalkUI>();
            yield return DevActions.Talk(p);
            if (GM.State != GameState.Talk) { Problem($"判断のために話しかけられない（{p.Data.Name} {p.State} {p.transform.position}）/ {Diag()}"); yield break; }
            ui.Ask(Question.Contents);
            ui.Ask(Question.Food);
            if (manualOpens++ % 4 == 0)
            {
                GM.OpenManual();
                yield return null;
                GM.CloseManual();
                if (GM.State != GameState.Talk) Problem("乗客対応中にマニュアルを開いて閉じると元に戻らない");
            }
            var d = CorrectDecision(p.Data);
            if (wrong) { d = d == Decision.Pass ? Decision.Confiscate : Decision.Pass; wrongOnPurpose++; }
            ui.RequestDecision(d);
            var r = ui.Confirm();
            if (r == null) Problem("最終判断の結果が出ない");
            else if (!wrong && !r.Correct) Problem($"正しいはずの判断が不正解になった：{p.Data.Name} {d} 期待 {r.Expected} / {r.Summary}");
            yield return CloseAll();
            handled++;
        }

        IEnumerator AutoPlayShift(string phase, float timeoutReal, bool doSecondary, bool someWrong)
        {
            float start = Time.realtimeSinceStartup;
            int count = 0;
            watch.Clear();
            while (SM.OnDuty && Time.realtimeSinceStartup - start < timeoutReal)
            {
                CheckInvariants(phase);
                yield return CloseAll();
                yield return HandleEvents();
                if (!SM.Mission.isCargo)
                {
                    if (!GM.XRay.Broken && !GM.XRay.IsOn) GM.XRay.SetPower(true);
                    if (GM.XRay.IsOn && !GM.Belt.Running) GM.Belt.SetRunning(true);
                    if (!GM.Gate.IsOn) GM.Gate.SetPower(true);
                    var target = PM.Passengers.FirstOrDefault(p => p != null && p.Data.Result == null &&
                        ((p.State == PassengerState.Waiting && p.Data.Bag.Scan == ScanState.Complete) || (p.State == PassengerState.SecondaryWaiting && p.Data.Bag.SecondaryDone)));
                    if (target != null)
                    {
                        count++;
                        bool violation = JM.Expected(target.Data) != Disposition.Pass;
                        if (doSecondary && violation && target.State == PassengerState.Waiting && secondaryDone < 2) yield return Secondary(target);
                        else yield return Judge(target, someWrong && count % 5 == 0);
                    }
                    if (count % 3 == 2) yield return ReturnTraysAtExit();
                }
                else yield return CargoStep();
                yield return null;
            }
            if (SM.OnDuty)
            {
                var diag = string.Join(" / ", PM.Passengers.Where(p => p != null).Select(p => $"{p.Data.Name}:{p.State}:{p.Data.Bag.Scan}:{p.transform.position}"));
                Problem($"{phase}: 勤務が {timeoutReal} 秒で終わらない（X線 on={GM.XRay.IsOn} 故障={GM.XRay.Broken} ベルト={GM.Belt.Running} ゲート={GM.Gate.IsOn} ゲーム={GM.State} timeScale={Time.timeScale} 対応 {SM.Handled}/{SM.Target}、{PM.DebugState}、プレイヤー {GM.Player.transform.position}、乗客 {diag}、荷物 {string.Join(",", Object.FindObjectsByType<Baggage>().Select(b => b.DisplayName + b.transform.position))}）");
                SM.EndShift(true);
            }
            yield return null;
            if (GM.State != GameState.Result) Problem($"{phase}: 勤務が終わっても結果画面が出ない（{GM.State}）");
            GM.CloseShiftResult();
            yield return null;
        }

        // ---------- 自動プレイ（大型貨物） ----------

        int cargoOpened;

        IEnumerator CargoStep()
        {
            var cm = CargoManager.Instance;
            if (!cm.Machine.IsOn) cm.Machine.SetPower(true);
            if (!cm.Belt.Running) cm.Belt.SetRunning(true);
            var c = cm.Crates.FirstOrDefault(x => x.owner.Result == null && x.owner.Bag.Scan == ScanState.Complete);
            if (c.owner == null) yield break;
            yield return DevActions.Use(Object.FindAnyObjectByType<CargoTerminal>());
            if (GM.State != GameState.Cargo) { Problem("貨物検査端末が開かない"); yield break; }
            var ui = Object.FindAnyObjectByType<CargoUI>();
            yield return null;
            ui.SelectData(c.owner);
            if (cargoOpened == 0)
            {
                cargoOpened++;
                ui.Decide(Decision.AdditionalInspection);
                if (GM.State != GameState.Inspect) { Problem("開披検査が開かない"); yield break; }
                var insp = Object.FindAnyObjectByType<InspectUI>();
                insp.FinishOpening();
                yield return null; yield return null;
                insp.Complete();
                GM.CloseOverlay();
                yield return DevActions.Use(Object.FindAnyObjectByType<CargoTerminal>());
                yield return null;
                ui.SelectData(c.owner);
            }
            var r = ui.Decide(CorrectDecision(c.owner));
            if (r == null || !r.Correct) Problem($"貨物の正しい判断が不正解：{r?.Summary}");
            GM.CloseOverlay();
            handled++;
        }

        // ================= メインストーリーの通し =================

        /// <summary>事件の乗客：隠された物を開披検査で見つける（中身を調べる・内張り）</summary>
        IEnumerator DiscoverInBag(Passenger p)
        {
            var ui = Object.FindAnyObjectByType<TalkUI>();
            yield return DevActions.Talk(p);
            if (GM.State != GameState.Talk) { Problem($"ストーリー：話しかけられない {p.Data.Name}"); yield break; }
            ui.RequestDecision(Decision.AdditionalInspection);
            ui.Confirm();
            yield return CloseAll();
            var bag = p.BagObject;
            float w = 0f;
            while (w < 30f && bag != null && bag.transform.position.z < L.XRayHalfLength + 0.45f) { w += Time.deltaTime; yield return null; }
            if (bag == null) { Problem("ストーリー：荷物が無い"); yield break; }
            yield return DevActions.PickUp(bag);
            if (!DevActions.Carry.IsHolding) { Problem($"ストーリー：荷物を持てない {Diag()}"); yield break; }
            GM.SecondaryDoor.SetOpen(true);
            yield return DevActions.PlaceOnInspectionTable();
            yield return new WaitForSeconds(0.2f);
            yield return DevActions.OpenBagOnTable(bag);
            if (GM.State != GameState.Inspect) { Problem("ストーリー：二次検査画面が開かない"); yield break; }
            var insp = Object.FindAnyObjectByType<InspectUI>();
            insp.FinishOpening();
            yield return null; yield return null;
            var data = bag.Data;
            for (int i = 0; i < data.Items.Count; i++)
                if (data.IsVisible(i) && data.Items[i].item.container)
                {
                    insp.Select(i); insp.Probe();
                    float t = 0f; while (!data.Probed.Contains(i) && t < 6f) { t += Time.deltaTime; yield return null; }
                }
            if (Concealer.LiningOk(data.BagType))
            {
                insp.CheckLining();
                float t = 0f; while (!data.LiningChecked && t < 8f) { t += Time.deltaTime; yield return null; }
            }
            if (Concealer.ShellOk(data.BagType))
            {
                insp.DisassembleShell();
                float t = 0f; while (!data.ShellChecked && t < 8f) { t += Time.deltaTime; yield return null; }
            }
            for (int i = 0; i < data.Items.Count; i++) if (data.IsConcealed(i) && !data.Found.Contains(i)) Problem($"ストーリー：{p.Data.Case?.Id} の隠された物が見つからない（{data.Items[i].item.id}）");
            for (int i = 0; i < data.Items.Count; i++) if (data.IsVisible(i) && data.Items[i].item.IsViolation) { insp.Select(i); insp.ToggleFlag(); }
            insp.Complete();
            yield return CloseAll();
            float wt = 0f;
            while (wt < 40f && p != null && p.State == PassengerState.ToSecondary) { wt += Time.deltaTime; yield return null; }
        }

        /// <summary>事件の乗客：別室で問診し、専門職員に身体検査を依頼してから判断する</summary>
        IEnumerator InterviewAndJudge(Passenger p)
        {
            var ui = Object.FindAnyObjectByType<TalkUI>();
            yield return DevActions.Talk(p);
            if (GM.State != GameState.Talk) { Problem($"ストーリー：話しかけられない {p.Data.Name}"); yield break; }
            ui.RequestDecision(Decision.Interview);
            ui.Confirm();
            yield return CloseAll();
            float t = 0f;
            while (t < 60f && p != null && p.State != PassengerState.InInterview) { t += Time.deltaTime; yield return null; }
            if (p == null || p.State != PassengerState.InInterview) { Problem($"ストーリー：別室に着かない（{p?.State}）"); yield break; }
            yield return DevActions.Talk(p);
            if (GM.State != GameState.Talk || !ui.InterviewMode) { Problem($"ストーリー：別室で話しかけられない {Diag()}"); yield break; }
            ui.AskInterview(InterviewQuestion.Stay);
            ui.AskInterview(InterviewQuestion.Documents);
            if (p.Data.BodyItems.Count > 0) ui.RequestBodyCheck();
            ui.RequestDecision(CorrectDecision(p.Data));
            var r = ui.Confirm();
            if (r == null || !r.Correct) Problem($"ストーリー：別室での判断が不正解 {p.Data.Name} {r?.Summary}");
            yield return CloseAll();
            handled++;
        }

        IEnumerator AutoPlayStoryShift(string phase, float timeoutReal)
        {
            float start = Time.realtimeSinceStartup;
            watch.Clear();
            var done = new HashSet<Passenger>();
            while (SM.OnDuty && Time.realtimeSinceStartup - start < timeoutReal)
            {
                CheckInvariants(phase);
                yield return CloseAll();
                yield return HandleEvents();
                if (!GM.XRay.Broken && !GM.XRay.IsOn) GM.XRay.SetPower(true);
                if (GM.XRay.IsOn && !GM.Belt.Running) GM.Belt.SetRunning(true);
                if (!GM.Gate.IsOn) GM.Gate.SetPower(true);
                var target = PM.Passengers.FirstOrDefault(p => p != null && p.Data.Result == null &&
                    ((p.State == PassengerState.Waiting && p.Data.Bag.Scan == ScanState.Complete) || (p.State == PassengerState.SecondaryWaiting && p.Data.Bag.SecondaryDone)));
                if (target != null)
                {
                    var d = target.Data;
                    if (d.BodyItems.Count > 0 || (d.Case != null && d.DocIssue == DocIssue.Impersonation && target.State == PassengerState.Waiting && !d.Bag.HasConcealed)) yield return InterviewAndJudge(target);
                    else if (d.Bag.HasConcealed && target.State == PassengerState.Waiting && !done.Contains(target)) { done.Add(target); yield return DiscoverInBag(target); }
                    else yield return Judge(target, false);
                }
                yield return ReturnTraysAtExit();
                yield return null;
            }
            if (SM.OnDuty)
            {
                Problem($"{phase}: 勤務が {timeoutReal} 秒で終わらない（対応 {SM.Handled}/{SM.Target}、{PM.DebugState}）");
                SM.EndShift(true);
            }
            yield return null;
            if (GM.State != GameState.Result) Problem($"{phase}: 結果画面が出ない（{GM.State}）");
            GM.CloseShiftResult();
            yield return null;
        }

        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator Story_FullPlaythrough_AllChaptersToEnding()
        {
            Application.logMessageReceived += OnLog;
            LogAssert.ignoreFailingMessages = true;
            yield return LoadScene(false, false);
            PG.Data.tutorialDone = true;
            PG.Data.Record(StoryManager.TrainingMission, true).plays = 1;
            PM.FirstDelay = 0.5f;
            Time.timeScale = 3f;
            var st = StoryManager.Instance;
            var ev = EvidenceManager.Instance;
            int guard = 0;
            while (!st.Completed && guard++ < 20)
            {
                var asset = st.CurrentMission;
                if (asset == null) { Problem("ストーリー：次の勤務が無い"); break; }
                int chapter = st.Chapter;
                // CASE-008：取引メモと関係する証拠を照合する
                if (asset.id == "s4_3") foreach (var (a, b) in StoryCatalog.Case008Links) ev.Verify(a, b);
                if (!PG.IsUnlocked(asset)) { Problem($"ストーリー：{asset.id} が解放されない"); break; }
                var m = Object.Instantiate(asset);
                m.passengerCount = StoryCatalog.CasesFor(asset.id).Count() + 2;
                m.eventRate = 0f;
                SM.StartShift(m);
                if (!SM.OnDuty) { Problem($"ストーリー：{asset.id} を始められない"); break; }
                yield return AutoPlayStoryShift($"ストーリー {asset.id}", 420f);
                foreach (var c in StoryCatalog.CasesFor(asset.id))
                    if (PG.Data.Case(c.Id)?.state != 1) Problem($"ストーリー：{c.Id} を正しく処理できなかった");
                if (st.Chapter < chapter) Problem("ストーリー：章が戻った");
                yield return null;
                if (GM.State == GameState.Ending)
                {
                    var end = Object.FindAnyObjectByType<EndingUI>();
                    end.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "EndingContinue").onClick.Invoke();
                }
                yield return CloseAll();
            }
            Time.timeScale = 1f;
            if (!st.Completed) Problem($"ストーリーが完結しない（章 {st.Chapter}、進行 {PG.Data.storyProgress}）");
            if (PG.Data.ending != "COMPLETE") Problem($"すべて正しく処理したのに完全摘発にならない（{PG.Data.ending}、重要な証拠 {ev.KeyCollected}/{StoryCatalog.KeyEvidenceCount}）");
            if (MessageCenter.Instance.All.Count(x => x.tier > 0) < 6) Problem($"警察からの連絡が少ない（{MessageCenter.Instance.All.Count}）");
            Debug.Log($"[STORY] 勤務 {PG.Data.storyProgress}、重要な証拠 {ev.KeyCollected}/{StoryCatalog.KeyEvidenceCount}、連絡 {MessageCenter.Instance.All.Count}、結末 {PG.Data.ending}、ランク {PG.RankName}");
            Debug.Log("[STORY] 結果：" + (problems.Count == 0 ? "問題なし" : $"{problems.Count} 件の問題\n" + string.Join("\n", problems)));
            LogAssert.ignoreFailingMessages = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // ================= 通し =================

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator FullGame_AllFeatures()
        {
            Application.logMessageReceived += OnLog;
            LogAssert.ignoreFailingMessages = true;
            yield return LoadScene(false, false);
            PM.FirstDelay = 1f;

            // 1. 画面：勤務情報・一時停止・業務端末の全タブ・マニュアル
            GM.ToggleInfo(); yield return null; GM.ToggleInfo();
            GM.TogglePause(); yield return null; if (Time.timeScale != 0f) Problem("一時停止で時間が止まらない"); GM.TogglePause();
            yield return DevActions.Use(DevActions.Terminal);
            if (GM.State != GameState.Terminal) Problem("業務端末が開かない");
            var term = Object.FindAnyObjectByType<TerminalUI>();
            foreach (TerminalUI.Tab tab in System.Enum.GetValues(typeof(TerminalUI.Tab))) { term.Show(tab); yield return null; yield return null; }
            GM.OpenManual(); yield return null; GM.CloseManual();
            if (GM.State != GameState.Terminal) Problem("業務端末からマニュアルを開いて閉じると戻らない");
            term.Show(TerminalUI.Tab.Missions);
            yield return null;

            // 2. 研修（チュートリアル）を実際の手順で
            term.Select(PG.FindMission("m01_training"));
            if (!term.StartSelected()) Problem("研修を始められない");
            var tut = TutorialManager.Instance;
            if (!tut.Active) Problem("チュートリアルが始まらない");
            Time.timeScale = 3f;
            GM.OpenManual(); yield return null;
            Object.FindAnyObjectByType<ManualUI>().Select(ManualManager.Instance.Catalog.Find("fruit")); yield return null;
            GM.CloseManual(); yield return null;
            yield return DevActions.Use(DevActions.SwitchFor(GM.XRay));
            yield return DevActions.Use(DevActions.DeskBeltButton);
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 60f && !PM.Passengers.Any(p => p != null && p.Data.Bag.Scan == ScanState.Complete)) { CheckInvariants("研修"); yield return null; }
            var firstP = PM.Passengers.FirstOrDefault(p => p != null);
            if (firstP == null || !firstP.Data.Bag.Items.Any(x => x.item.category == ItemCategory.Quarantine)) Problem("研修の最初の乗客が果物を持っていない");
            yield return DevActions.Use(DevActions.Monitor);
            yield return new WaitForSeconds(1.2f);
            yield return CloseAll();
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 40f && firstP != null && firstP.State != PassengerState.Waiting) yield return null;
            if (firstP != null) yield return Judge(firstP, false);
            yield return null;
            if (tut.Active && tut.Step < 6) Problem($"チュートリアルが最後まで進まない（ステップ {tut.Step + 1}）");
            yield return AutoPlayShift("研修", 240f, false, false);
            if (!PG.IsCleared(PG.FindMission("m01_training"))) Problem("研修を全問正解しても達成にならない");
            if (!PG.Data.tutorialDone) Problem("チュートリアルが完了として保存されない");

            // 3. 通常の勤務（二次検査・わざと誤判定・マニュアル）
            var m02 = PG.FindMission("m02_food");
            if (!PG.IsUnlocked(m02)) Problem("研修のあと食品のミッションが解放されない");
            SM.StartShift(m02);
            yield return AutoPlayShift("食品の持ち込み確認", 400f, true, true);
            if (secondaryDone == 0) Problem("二次検査を一度も通せなかった");

            // 4. 成長：すべて買う
            PG.Data.money = 2000000; PG.Data.rank = 4; PG.Data.evaluation = 9000;
            foreach (var f in FacilityManager.Instance.Catalog.facilities) if (!FacilityManager.Instance.Build(f.id)) Problem($"施設を建てられない：{f.id}");
            foreach (var e in EquipmentManager.Instance.Catalog.equipment) for (int i = 0; i < 4; i++) if (!EquipmentManager.Instance.Upgrade(e.id)) Problem($"設備を強化できない：{e.id} Lv{EquipmentManager.Instance.Level(e.id)}");
            foreach (var s in StaffManager.Instance.Catalog.staff) if (!StaffManager.Instance.Hire(s.id)) Problem($"人員を雇えない：{s.id}");
            yield return null;
            foreach (var id in new[] { "m01_training", "m02_food", "m03_declaration", "m04_counterfeit", "m05_wildlife", "m06_drugs", "m07_dangerous" }) PG.Data.Record(id, true).cleared = true;
            PG.ApplyShift(new ShiftResult { Mission = PG.FindMission("m03_declaration"), Cleared = true, Grade = "A" });

            // 5. イベントの多い勤務（第2レーン・警察犬・監査・故障など）
            var busy = Object.Instantiate(PG.FindMission("m09_regular"));
            busy.eventRate = 3f; busy.passengerCount = 10; busy.prerequisites.Clear();
            EV.Config.firstDelay = 5f; EV.Config.minGap = 12f;
            SM.StartShift(busy);
            yield return AutoPlayShift("イベントの多い勤務", 500f, false, false);
            var lastBusy = SM.LastResult;
            if (lastBusy.Events == 0) Problem("イベントの多い勤務でイベントが起きない");

            // 6. 続けて別の勤務（複数の違反が関係するケース）
            var multi = Object.Instantiate(PG.FindMission("m12_multi")); multi.passengerCount = 5; multi.timeLimit = 0f; multi.prerequisites.Clear();
            SM.StartShift(multi);
            if (ManualManager.Instance.CurrentCountry.code != "JP") Problem("マニュアルの規則が日本にならない");
            yield return AutoPlayShift("複数の違反が関係するケース", 300f, false, false);

            // 7. 大型貨物検査
            var cargo = Object.Instantiate(PG.FindMission("m30_cargo")); cargo.passengerCount = 3; cargo.timeLimit = 0f;
            if (!PG.IsUnlocked(PG.FindMission("m30_cargo"))) Problem("大型貨物検査が解放されない");
            SM.StartShift(cargo);
            yield return AutoPlayShift("大型貨物検査", 300f, false, false);
            Time.timeScale = 1f;

            // 8. セーブ → 起動し直して続きから
            int money = PG.Money, eval = PG.Evaluation, shifts = PG.Data.shiftsPlayed;
            var manualCount = PG.Data.manualUnlocked.Count;
            Application.logMessageReceived -= OnLog;
            yield return Unload();
            Application.logMessageReceived += OnLog;
            yield return LoadScene(true, true);
            if (PG.Money != money) Problem($"続きから：所持金が違う {PG.Money} / {money}");
            if (PG.Evaluation != eval) Problem("続きから：評価が違う");
            if (PG.Data.shiftsPlayed != shifts) Problem("続きから：勤務回数が違う");
            if (!FacilityManager.Instance.IsBuilt("cargo_area")) Problem("続きから：施設が残っていない");
            if (EquipmentManager.Instance.Level(EquipmentManager.XRay) != 5) Problem("続きから：設備レベルが残っていない");
            if (!StaffManager.Instance.IsHired(StaffManager.Dog)) Problem("続きから：人員が残っていない");
            if (PG.Data.manualUnlocked.Count != manualCount) Problem("続きから：マニュアルの解放が残っていない");
            if (!PG.Data.tutorialDone) Problem("続きから：チュートリアル完了が残っていない");
            yield return null;
            if (GameObject.Find("Staff_guard") == null) Problem("続きから：雇った人員が検査場に立っていない");
            if (!Object.FindAnyObjectByType<DogUnit>().Active) Problem("続きから：警察犬がいない");

            // 9. 勤務中にタイトルへ戻る → もう一度始める
            SM.StartShift(PG.FindMission("m09_regular"));
            yield return new WaitForSeconds(2f);
            GM.TogglePause();
            GM.ReturnToTitle();
            yield return null; yield return null;
            if (GM.State != GameState.Title) Problem("タイトルに戻らない");
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty(true);
            yield return null;
            if (SM.OnDuty) Problem("タイトルに戻ったあとも勤務中のまま");

            Debug.Log($"[PLAYTHROUGH] 対応 {handled} 件、二次検査 {secondaryDone} 回、わざと誤判定 {wrongOnPurpose} 件、マニュアル {manualOpens} 回、勤務 {PG.Data.shiftsPlayed} 回、所持金 {PG.Money}");
            Debug.Log("[PLAYTHROUGH] 結果：" + (problems.Count == 0 ? "問題なし" : $"{problems.Count} 件の問題\n" + string.Join("\n", problems)));
            LogAssert.ignoreFailingMessages = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// 耐久テスト（Phase 7）：イベントありの勤務を続けて行い、乗客が最後まで出てくるか（勤務が終わるか）を確かめる。
        /// 以前に一度だけ「残りの乗客が出てこない」ことがあったため、その再現を狙う。
        /// </summary>
        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator Endurance_ConsecutiveShifts()
        {
            Application.logMessageReceived += OnLog;
            LogAssert.ignoreFailingMessages = true;
            yield return LoadScene(false, false);
            PG.Data.tutorialDone = true;
            PG.Data.money = 5000000; PG.Data.rank = 4;
            PM.FirstDelay = 0.5f;
            Time.timeScale = 3f;
            int shifts = 0;
            var ids = PG.Missions.Where(m => !m.isCargo && !m.IsStory && m.id != "m01_training").Select(m => m.id).ToList();
            for (int round = 0; round < 1; round++)
                foreach (var id in ids)
                {
                    var m = Object.Instantiate(PG.FindMission(id));
                    m.passengerCount = 6; m.timeLimit = 0f; m.prerequisites.Clear(); m.requiredRank = 0;
                    m.requiredFacility = null; m.requiredStaff = null;
                    m.eventRate = Mathf.Max(m.eventRate, 0.35f);
                    SM.StartShift(m);
                    if (!SM.OnDuty) { Problem($"耐久：{id} を始められない"); continue; }
                    yield return AutoPlayShift($"耐久 {id}", 240f, false, shifts % 2 == 1);
                    if (SM.OnDuty) { SM.EndShift(false); yield return null; }
                    yield return CloseAll();
                    shifts++;
                }
            Time.timeScale = 1f;
            Debug.Log($"[ENDURANCE] 勤務 {shifts} 回、対応 {handled} 件");
            Debug.Log("[ENDURANCE] 結果：" + (problems.Count == 0 ? "問題なし" : $"{problems.Count} 件の問題\n" + string.Join("\n", problems)));
            LogAssert.ignoreFailingMessages = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
