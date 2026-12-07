using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// Phase 6（コンテンツ拡張）の完成条件：複数のミッションを遊べて、検査内容に変化がある。
    /// </summary>
    public class Phase6Tests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static ProgressManager PG => ProgressManager.Instance;
        static ShiftManager SM => ShiftManager.Instance;
        static EventManager EV => EventManager.Instance;
        static JudgmentManager JM => JudgmentManager.Instance;

        [UnityTearDown]
        public IEnumerator Unload()
        {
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

        static IEnumerator Load()
        {
            SaveManager.UseInMemory = true;
            SaveManager.Delete();
            PassengerManager.SuppressAutoSpawn = true;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            PG.Data.tutorialDone = true;
            yield return null;
        }

        static IEnumerator WaitUntil(System.Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (t < timeout && !cond()) { t += Time.unscaledDeltaTime; yield return null; }
        }

        static void Rich() { PG.Data.money = 1000000; PG.Data.rank = 4; PG.Data.evaluation = 9000; }

        static PassengerData Make(PassengerType type, string templateId, int seed = 1) =>
            PassengerGenerator.Create(PM.Catalog, PM.Catalog.Find(type), BaggageManager.Instance.Catalog.FindTemplate(templateId), new System.Random(seed));

        static MissionData Quick(string id, int count = 3)
        {
            var m = Object.Instantiate(PG.FindMission(id));
            m.passengerCount = count; m.eventRate = 0f; m.forcedEvents.Clear(); m.spawnInterval = new Vector2(0.3f, 0.5f);
            // テストでは解放条件（前のミッション・ランク）を外す（施設の条件は残す）
            m.prerequisites.Clear(); m.requiredRank = 0;
            return m;
        }

        // ================= 新しい検査対象・乗客 =================

        [UnityTest]
        public IEnumerator Content_NewItemsPassengersAndMultiViolationBags()
        {
            yield return Load();
            var bc = BaggageManager.Instance.Catalog;
            foreach (var id in new[] { "drone", "honey", "medicine_bulk" }) Assert.IsNotNull(bc.FindItem(id), id);
            Assert.IsFalse(bc.FindItem("drone").IsViolation, "ドローンは問題のない物（爆発物と見間違えやすい）");
            Assert.IsNotNull(PM.Catalog.Find(PassengerType.Student));
            Assert.IsNotNull(PM.Catalog.Find(PassengerType.Courier));
            var courier = Make(PassengerType.Courier, "multi_smuggle");
            Assert.GreaterOrEqual(courier.Bag.ViolationItems.Distinct().Count(), 2, "複数の違反が入った荷物");
            Assert.AreEqual(Disposition.Security, JM.Expected(courier), "いちばん重い対応が正解");
            Assert.IsNotNull(ManualManager.Instance.Catalog.Find("honey"), "新しい検査対象はマニュアルにも載る");
            Assert.IsNotNull(ManualManager.Instance.Catalog.Find("medicine"));
        }

        [UnityTest]
        public IEnumerator Content_HoneyAllowedAndJapanOnly()
        {
            yield return Load();
            var honey = Make(PassengerType.Tourist, "honey");
            honey.Bag.Revealed = 1f;
            Assert.IsTrue(honey.Form.FoodAnimalPlant, "正直な乗客は食品を申告する");
            Assert.AreEqual(Disposition.Pass, JM.Expected(honey), "はちみつは持ち込める（見間違えて止めない）");
            Assert.IsTrue(PG.Missions.All(m => string.IsNullOrEmpty(m.airportName)), "海外派遣は無い（日本の検査場だけ）");
            Assert.IsTrue(PG.Missions.All(m => m.ruleSet == null), "すべて日本の規則");
        }

        // ================= イベント =================

        [UnityTest]
        public IEnumerator Event_MalfunctionAndRepair()
        {
            yield return Load();
            Assert.IsTrue(SM.StartShift(Quick("m09_regular", 5)));
            GM.XRay.SetPower(true);
            GM.Belt.SetRunning(true);
            Assert.IsTrue(EV.Trigger(EventType.Malfunction));
            Assert.IsTrue(GM.XRay.Broken);
            Assert.IsFalse(GM.XRay.IsOn, "故障すると止まる");
            Assert.IsFalse(GM.Belt.Running, "ベルトも止まる");
            GM.XRay.SetPower(true);
            Assert.IsFalse(GM.XRay.IsOn, "故障中は電源が入らない");
            var panel = Object.FindAnyObjectByType<RepairPanel>();
            yield return DevActions.Use(panel);
            Assert.IsTrue(panel.Repairing, "点検パネルで点検する");
            yield return new WaitForSeconds(EV.Config.repairTime + 0.3f);
            Assert.IsFalse(GM.XRay.Broken, "直る");
            Assert.IsTrue(GM.XRay.IsOn);
            yield return null;
            Assert.IsNull(EV.Active);
            SM.EndShift(true);
        }

        [UnityTest]
        public IEnumerator Event_CongestionTroubleSuspicious()
        {
            yield return Load();
            Assert.IsTrue(SM.StartShift(Quick("m09_regular", 3)));
            // 混雑：人数が増える
            Assert.IsTrue(EV.Trigger(EventType.Congestion));
            Assert.AreEqual(3 + EV.Config.congestionPassengers, SM.Target, "混雑で人数が増える");
            Assert.AreEqual(3 + EV.Config.congestionPassengers, PM.Quota);

            // トラブル：話しかけると収まる
            var p = PM.Spawn(Make(PassengerType.Tourist, "tourist"));
            yield return null;
            p.WarpToWaiting();
            Assert.IsTrue(EV.Trigger(EventType.Trouble));
            Assert.IsTrue(p.Data.Trouble);
            yield return DevActions.Talk(p);
            yield return null;
            Assert.IsNull(EV.Active, "仲裁すると収まる");
            Assert.IsFalse(p.Data.Trouble);
            GM.CloseOverlay();

            // 不審物：見つけて通報する
            Assert.IsTrue(EV.Trigger(EventType.Suspicious));
            var bag = EV.Suspicious;
            Assert.IsNotNull(bag);
            yield return DevActions.Use(bag);
            Assert.IsTrue(bag.Reported);
            yield return null;
            Assert.IsNull(EV.Active);
            var r = SM.EndShift(true);
            Assert.AreEqual(EV.Config.troubleResolved + EV.Config.suspiciousReported, r.EventPoints, "イベントの対応が評価される");
            Assert.AreEqual(3, r.Events);
        }

        [UnityTest]
        public IEnumerator Event_TimeoutPenaltyAuditAndIntel()
        {
            yield return Load();
            Assert.IsTrue(SM.StartShift(Quick("m09_regular", 4)));
            // 不審物を放っておくと減点
            EV.Config.suspiciousLimit = 0.5f;
            Assert.IsTrue(EV.Trigger(EventType.Suspicious));
            yield return new WaitForSeconds(0.8f);
            Assert.IsNull(EV.Active);
            // 監査：判断が監査される
            Assert.IsTrue(EV.Trigger(EventType.Audit));
            Assert.AreEqual(EV.Config.auditCount, EV.AuditLeft);
            var a = Make(PassengerType.Tourist, "tourist"); a.Bag.Revealed = 1f;
            var ra = JM.Judge(a, Decision.Pass);
            Assert.AreEqual(EV.Config.auditBonus + JM.Config.correctPass, ra.Points, "監査中の正しい判断は加点");
            var b = Make(PassengerType.Tourist, "tourist", 2); b.Bag.Revealed = 1f;
            var rb = JM.Judge(b, Decision.Security);
            Assert.AreEqual(EV.Config.auditPenalty + JM.Config.wrongfulStop, rb.Points, "誤れば減点");
            // 特別検査の要請：次の乗客が対象になる
            Assert.IsTrue(EV.Trigger(EventType.Intel));
            var next = PM.NextOverride();
            Assert.IsTrue(next.Intel);
            Assert.IsTrue(next.Hints.Any(h => h.Contains("特別検査の要請")));
            next.Bag.Revealed = 1f;
            var exp = JM.Expected(next);
            var d = exp == Disposition.Security ? Decision.Security : exp == Disposition.Agency ? Decision.Agency : exp == Disposition.Confiscate ? Decision.Confiscate : Decision.Pass;
            var rn = JM.Judge(next, d);
            StringAssert.Contains("特別検査", rn.Summary);
            var r = SM.EndShift(true);
            Assert.AreEqual(EV.Config.suspiciousPenalty, r.EventPoints, "放置した不審物は減点");
        }

        [UnityTest]
        public IEnumerator Event_SchedulerRespectsMissionRate()
        {
            yield return Load();
            EV.Config.firstDelay = 0.5f;
            EV.Config.minGap = 1f;
            var calm = Quick("m01_training", 30);
            Assert.IsTrue(SM.StartShift(calm));
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(0, EV.EventsThisShift, "頻度0のミッションではイベントが起きない（研修など）");
            SM.EndShift(true);
            GM.CloseShiftResult();
            var busy = Quick("m09_regular", 30);
            busy.eventRate = 60f;
            Assert.IsTrue(SM.StartShift(busy));
            yield return WaitUntil(() => EV.EventsThisShift > 0, 5f);
            Assert.Greater(EV.EventsThisShift, 0, "頻度に応じてイベントが起きる");
            Assert.IsTrue(EV.Active == null || EV.EventsThisShift >= 1);
            SM.EndShift(true);
        }

        // ================= 特別ミッション =================

        [UnityTest]
        public IEnumerator SpecialMissions_ObjectiveAndUnlocks()
        {
            yield return Load();
            Assert.IsTrue(PG.Missions.Count(m => m.tier == MissionTier.Special) >= 5, "特別任務が増えた");
            var q = PG.FindMission("m13_quarantine");
            Assert.IsTrue(q.useObjective);
            Assert.AreEqual(ItemCategory.Quarantine, q.objectiveCategory);
            Assert.Contains(EventType.Intel, PG.FindMission("m11_incident").forcedEvents, "重大事件の対応では特別検査の要請が必ず起きる");
            // 目標を達成しないと未達成
            var m = Quick("m13_quarantine", 2);
            m.objectiveCount = 2;
            Assert.IsTrue(SM.StartShift(m));
            var t1 = Make(PassengerType.Tourist, "tourist"); t1.Bag.Revealed = 1f;
            JM.Judge(t1, Decision.Pass);
            var f = Make(PassengerType.Unaware, "fruit"); f.Bag.Revealed = 1f;
            JM.Judge(f, Decision.Confiscate);
            var r = SM.EndShift(false);
            Assert.AreEqual(1, r.ObjectiveFound);
            Assert.IsFalse(r.ObjectiveMet);
            Assert.IsFalse(r.Cleared, "特別な検査目標を達成しないとクリアにならない");
            // 貨物検査は施設が必要
            Assert.IsFalse(PG.IsUnlocked(PG.FindMission("m30_cargo")));
        }

        // ================= 大型貨物検査 =================

        [UnityTest]
        public IEnumerator Cargo_ScanAndJudgeCrates()
        {
            yield return Load();
            Rich();
            PG.Data.Record("m07_dangerous", true).cleared = true;
            Assert.IsNull(GameObject.Find("CargoXRay"), "建てるまで大型貨物検査エリアは無い");
            Assert.IsTrue(FacilityManager.Instance.Build("cargo_area"));
            yield return null;
            Assert.IsNotNull(GameObject.Find("CargoXRay"));
            Assert.IsTrue(PG.IsUnlocked(PG.FindMission("m30_cargo")), "施設を建てると貨物検査のミッションが解放される");
            var cm = CargoManager.Instance;
            var m = Quick("m30_cargo", 2);
            m.timeLimit = 0f;
            Assert.IsTrue(SM.StartShift(m));
            Assert.AreEqual(0, PM.Quota, "貨物の勤務では乗客は来ない");
            yield return WaitUntil(() => cm.Crates.Count > 0, 5f);
            Assert.Greater(cm.Crates.Count, 0, "貨物がコンベアに置かれる");
            var first = cm.Crates[0];
            Assert.AreEqual(BagType.Crate, first.owner.Bag.BagType);
            Assert.IsTrue(first.owner.IsCargo);
            Assert.IsNotEmpty(first.owner.Form.Contents, "貨物の申告（品名）がある");
            // 大型X線ゲートを動かして通す
            cm.Machine.SetPower(true);
            cm.Belt.SetRunning(true);
            Time.timeScale = 4f;
            yield return WaitUntil(() => first.owner.Bag.Scan == ScanState.Complete, 40f);
            Time.timeScale = 1f;
            Assert.AreEqual(ScanState.Complete, first.owner.Bag.Scan, "大型X線ゲートで画像が写る");
            var cmon = Object.FindObjectsByType<XRayMonitor>().First(x => x.Display.Machine == cm.Machine);
            Assert.AreSame(first.owner.Bag, cmon.Display.Current, "貨物のモニターに表示される");
            // 貨物検査端末で判断する
            var term = Object.FindAnyObjectByType<CargoTerminal>();
            yield return DevActions.Use(term);
            Assert.AreEqual(GameState.Cargo, GM.State);
            var ui = Object.FindAnyObjectByType<CargoUI>();
            yield return null;
            Assert.IsTrue(ui.IsOpen);
            StringAssert.Contains(first.owner.Name, ui.InfoText);
            ui.SelectData(first.owner);
            var exp = JM.Expected(first.owner);
            var d = exp == Disposition.Security ? Decision.Security : exp == Disposition.Agency ? Decision.Agency : exp == Disposition.Confiscate ? Decision.Confiscate : Decision.Pass;
            var r = ui.Decide(d);
            Assert.IsTrue(r.Correct, "貨物も同じ規則で判定される");
            yield return null;
            Assert.IsTrue(first.crate == null, "判定した貨物は片付けられる");
            // 開披検査（中を開けて確認）
            yield return WaitUntil(() => cm.Crates.Any(c => c.owner.Result == null), 30f);
            var second = cm.Crates.First(c => c.owner.Result == null);
            ui.SelectData(second.owner);
            Assert.IsNull(ui.Decide(Decision.AdditionalInspection));
            Assert.AreEqual(GameState.Inspect, GM.State, "開披検査の画面が開く");
            GM.CloseOverlay();
            SM.EndShift(true);
        }
    }
}
