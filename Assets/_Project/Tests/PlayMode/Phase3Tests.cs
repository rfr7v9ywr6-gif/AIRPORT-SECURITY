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
    /// Phase 3（乗客・判断）の完成条件：乗客を検査して、正しい判断をすると結果が反映される。
    /// </summary>
    public class Phase3Tests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static JudgmentManager JM => JudgmentManager.Instance;
        static BaggageManager BM => BaggageManager.Instance;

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

        static IEnumerator Load(bool autoSpawn = false)
        {
            PassengerManager.SuppressAutoSpawn = !autoSpawn;
            SaveManager.UseInMemory = true; // 本物のセーブデータに書かない
            SaveManager.Delete();
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            yield return null;
        }

        static IEnumerator WaitUntil(System.Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (t < timeout && !cond()) { t += Time.deltaTime; yield return null; }
        }

        static void RemoveTrays()
        {
            foreach (var b in Object.FindObjectsByType<Baggage>()) if (b.IsTray) Object.Destroy(b.gameObject);
        }

        /// <summary>タイプと検査データを指定して乗客を作る</summary>
        static PassengerData Make(PassengerType type, string templateId, int seed = 1)
        {
            var def = PM.Catalog.Find(type);
            return PassengerGenerator.Create(PM.Catalog, def, BM.Catalog.FindTemplate(templateId), new System.Random(seed));
        }

        static PassengerData Scanned(PassengerData p) { p.Bag.Revealed = 1f; return p; }

        // ================= 乗客のデータ =================

        [UnityTest]
        public IEnumerator Generator_DeclarationsFollowPassengerType()
        {
            yield return Load();
            var rng = new System.Random(42);
            int violations = 0;
            var originsByType = PM.Catalog.types.ToDictionary(t => t.type, t => new System.Collections.Generic.HashSet<string>());
            for (int i = 0; i < 400; i++)
            {
                var p = PassengerGenerator.Generate(PM.Catalog, rng);
                Assert.IsNotNull(p.Bag);
                Assert.AreSame(p, p.Bag.Passenger);
                Assert.AreEqual(p.Name, p.Bag.Owner);
                originsByType[p.Type].Add(p.Origin);
                if (p.HasViolation) violations++;
                bool food = p.Has(DeclareGroup.FoodAnimalPlant), cash = p.Has(DeclareGroup.CashValuables), ng = p.Has(DeclareGroup.Prohibited);
                switch (p.Honesty)
                {
                    case Honesty.Honest:
                        Assert.AreEqual(food, p.Form.FoodAnimalPlant); Assert.AreEqual(cash, p.Form.CashValuables); Assert.AreEqual(ng, p.Form.Prohibited);
                        break;
                    case Honesty.Smuggler:
                        Assert.IsFalse(p.Form.FoodAnimalPlant || p.Form.CashValuables || p.Form.Prohibited, "違反品を持ち込もうとする乗客は申告しない");
                        Assert.IsTrue(p.HasViolation);
                        break;
                    case Honesty.Unaware:
                        Assert.IsFalse(p.Form.FoodAnimalPlant || p.Form.Prohibited, "規則を知らない乗客は食品・禁止品を申告しない");
                        break;
                    case Honesty.Forgetful:
                        if (food || cash || ng) Assert.IsTrue((food && !p.Form.FoodAnimalPlant) || (cash && !p.Form.CashValuables) || (ng && !p.Form.Prohibited), "1つ申告し忘れる");
                        break;
                }
            }
            float ratio = violations / 400f;
            Assert.That(ratio, Is.InRange(0.2f, 0.75f), "違反のある乗客と無い乗客が混ざる");
            foreach (var kv in originsByType) Assert.GreaterOrEqual(kv.Value.Count, 5, $"{kv.Key} の出発地はタイプと関係なく決まる");
        }

        [UnityTest]
        public IEnumerator Dialogue_AnswersDependOnTypeAndContents()
        {
            yield return Load();
            var rng = new System.Random(3);
            var honest = Make(PassengerType.Tourist, "fruit");
            StringAssert.Contains("申告書", Dialogue.Answer(honest, Question.Food, rng), "正直な乗客は果物を認める");
            var unaware = Make(PassengerType.Unaware, "fruit");
            StringAssert.Contains("いけないんですか", Dialogue.Answer(unaware, Question.Food, rng), "規則を知らない乗客");
            var smuggler = Make(PassengerType.Smuggler, "drugs");
            var a = Dialogue.Answer(smuggler, Question.Prohibited, rng);
            Assert.IsTrue(a.Contains("入っていません"), "違反品があっても否定することがある");
            var innocent = Make(PassengerType.Business, "business");
            StringAssert.DoesNotContain("はい", Dialogue.Answer(innocent, Question.Food, rng), "違反の無い乗客は食品を持っていると言わない");
            foreach (var q in Dialogue.All) Assert.IsNotEmpty(Dialogue.Answer(innocent, q, rng));
        }

        // ================= 正誤判定 =================

        [UnityTest]
        public IEnumerator Judgment_ExpectedDispositionFollowsRules()
        {
            yield return Load();
            Assert.AreEqual(Disposition.Pass, JM.Expected(Make(PassengerType.Tourist, "tourist")), "違反なし → 通過");
            Assert.AreEqual(Disposition.Confiscate, JM.Expected(Make(PassengerType.Unaware, "knife")), "刃物 → 没収");
            Assert.AreEqual(Disposition.Confiscate, JM.Expected(Make(PassengerType.Unaware, "fruit")), "未申告の果物 → 没収");
            Assert.AreEqual(Disposition.Agency, JM.Expected(Make(PassengerType.Tourist, "fruit")), "申告した果物 → 検疫所へ");
            Assert.AreEqual(Disposition.Pass, JM.Expected(Make(PassengerType.Business, "cash")), "申告した現金 → 通過");
            Assert.AreEqual(Disposition.Agency, JM.Expected(Make(PassengerType.Smuggler, "cash")), "未申告の現金 → 専門機関");
            Assert.AreEqual(Disposition.Security, JM.Expected(Make(PassengerType.Smuggler, "drugs")), "薬物 → 警備");
            Assert.AreEqual(Disposition.Security, JM.Expected(Make(PassengerType.Smuggler, "gun")), "銃器 → 警備");
            Assert.AreEqual(Disposition.Agency, JM.Expected(Make(PassengerType.Smuggler, "turtle")), "生きた動物 → 専門機関");
            // 名前や出発地が違っても、同じ荷物・同じ申告なら同じ判定
            var a = Make(PassengerType.Smuggler, "knife", 1); var b = Make(PassengerType.Smuggler, "knife", 99);
            a.Name = "佐藤 健"; a.Origin = "ソウル（韓国）"; b.Name = "John Smith"; b.Origin = "ロンドン（イギリス）";
            Assert.AreEqual(JM.Expected(a), JM.Expected(b));
        }

        [UnityTest]
        public IEnumerator Judgment_ScoresCorrectAndWrongDecisions()
        {
            yield return Load();
            var c = JM.Config;
            var r1 = JM.Judge(Scanned(Make(PassengerType.Tourist, "tourist")), Decision.Pass);
            Assert.IsTrue(r1.Correct); Assert.AreEqual(c.correctPass, r1.Points);
            var r2 = JM.Judge(Scanned(Make(PassengerType.Tourist, "tourist", 2)), Decision.Security);
            Assert.IsFalse(r2.Correct); Assert.IsTrue(r2.Wrongful, "違反の無い乗客を止めると減点"); Assert.AreEqual(c.wrongfulStop, r2.Points);
            var r3 = JM.Judge(Scanned(Make(PassengerType.Unaware, "knife")), Decision.Pass);
            Assert.IsTrue(r3.Missed, "見逃し"); Assert.AreEqual(c.missedViolation, r3.Points);
            var r4 = JM.Judge(Scanned(Make(PassengerType.Unaware, "knife", 3)), Decision.Confiscate);
            Assert.IsTrue(r4.Correct); Assert.AreEqual(c.correctViolation, r4.Points);
            var r5 = JM.Judge(Scanned(Make(PassengerType.Smuggler, "drugs")), Decision.Confiscate);
            Assert.IsFalse(r5.Correct); Assert.AreEqual(c.tooLenient, r5.Points, "処理が軽すぎる");
            var r6 = JM.Judge(Make(PassengerType.Tourist, "tourist", 4), Decision.Pass);
            Assert.AreEqual(c.correctPass + c.notInspected, r6.Points, "検査せずに判定すると減点");
            Assert.AreEqual(6, JM.Log.Count);
            Assert.AreEqual(3, JM.CorrectCount, "正しい判断は3件（減点があっても判断自体は正しい）");
            Assert.AreEqual(1, JM.MissedCount);
            Assert.AreEqual(1, JM.WrongfulCount);
            Assert.AreEqual(r1.Points + r2.Points + r3.Points + r4.Points + r5.Points + r6.Points, JM.Points);
            // 全員止めても良い点にはならない
            int stopAll = 0;
            for (int i = 0; i < 20; i++) stopAll += JM.Judge(Scanned(Make(PassengerType.Business, "business", 100 + i)), Decision.Security).Points;
            Assert.Less(stopAll, 0);
        }

        // ================= 乗客の流れ =================

        [UnityTest]
        public IEnumerator Flow_PassengerQueuesDropsBagPassesGateAndWaits()
        {
            yield return Load();
            RemoveTrays();
            GM.Gate.SetPower(true);
            var d1 = Make(PassengerType.Business, "business", 5);
            d1.MetalOnBody = true;
            var p1 = PM.Spawn(d1);
            var p2 = PM.Spawn(Make(PassengerType.Tourist, "tourist", 6));
            Time.timeScale = 4f;
            yield return WaitUntil(() => p1.HasDroppedBag, 40f);
            Assert.IsTrue(p1.HasDroppedBag, "列の先頭で荷物をベルトに置く");
            Assert.IsNotNull(p1.BagObject);
            Assert.AreSame(d1.Bag, p1.BagObject.Data);
            Assert.AreEqual(L.Lane1X, p1.BagObject.transform.position.x, 0.05f);
            Assert.AreEqual(L.BagDropZ, p1.BagObject.transform.position.z, 0.1f);
            Assert.AreEqual(PassengerState.Queue, p2.State, "2人目は荷物の置き場所が空くまで待つ");
            yield return WaitUntil(() => p1.State == PassengerState.Waiting, 40f);
            Assert.AreEqual(PassengerState.Waiting, p1.State, "ゲートを通って判定待ちの場所へ");
            Assert.GreaterOrEqual(GM.Gate.PassCount, 1, "金属探知ゲートを通る");
            Assert.AreEqual(1, GM.Gate.AlarmCount, "身に着けた金属でゲートが反応する");
            // 荷物を流し、1人目の判定が終わると2人目が進む（1人ずつ検査）
            GM.XRay.SetPower(true);
            GM.Belt.SetRunning(true);
            yield return WaitUntil(() => d1.Bag.Scan == ScanState.Complete, 40f);
            Assert.AreEqual(PassengerState.Queue, p2.State, "1人目の対応が終わるまで、2人目は列で待つ");
            PM.Resolve(p1, Decision.Pass);
            yield return WaitUntil(() => p2.HasDroppedBag, 40f);
            Assert.IsTrue(p2.HasDroppedBag, "1人目の対応が終わると2人目が荷物を置く");
            Assert.AreEqual(ScanState.Complete, d1.Bag.Scan, "1人目の荷物はX線を通った");
        }

        [UnityTest]
        public IEnumerator Talk_AskQuestionsAndJudge()
        {
            yield return Load();
            var d = Scanned(Make(PassengerType.Tourist, "tourist", 7));
            var p = PM.Spawn(d);
            yield return null;
            p.WarpToWaiting();
            yield return null;
            var bag = p.BagObject;
            yield return DevActions.Talk(p);
            Assert.AreEqual(GameState.Talk, GM.State, "話しかけると乗客対応画面が開く");
            var ui = Object.FindAnyObjectByType<TalkUI>();
            yield return null;
            Assert.IsTrue(ui.IsOpen);
            StringAssert.Contains(d.Name, ui.InfoText);
            StringAssert.Contains("申告書", ui.InfoText);
            int before = d.Conversation.Count;
            ui.Ask(Question.Contents);
            yield return null;
            Assert.AreEqual(before + 2, d.Conversation.Count, "質問と回答が記録される");
            StringAssert.Contains(d.Bag.Declaration, ui.LogText);

            // 画面に収まらないほど質問しても、新しい質問と回答が記録・表示される
            for (int i = 0; i < 30; i++) ui.Ask(Dialogue.All[i % Dialogue.All.Length]);
            yield return null;
            yield return null;
            Assert.AreEqual(before + 2 + 60, d.Conversation.Count, "質問は何回でも記録される");
            Assert.IsTrue(ui.LogOverflows, "長い会話はスクロールできる");
            StringAssert.EndsWith(d.Conversation[d.Conversation.Count - 1], ui.LogText, "最新の回答がログに入っている");
            Assert.Less(ui.LogScrollPosition, 0.01f, "自動でいちばん下（最新）を表示する");
            ui.Ask(Question.Purpose);
            yield return null;
            yield return null;
            StringAssert.Contains(d.Purpose, d.Conversation[d.Conversation.Count - 1]);
            StringAssert.EndsWith(d.Conversation[d.Conversation.Count - 1], ui.LogText, "さらに質問しても反映される");
            Assert.Less(ui.LogScrollPosition, 0.01f);

            ui.RequestDecision(Decision.Pass);
            var result = ui.Confirm();
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Correct, "違反の無い乗客を通すのは正しい");
            Assert.IsTrue(ui.ResultShown, "結果を表示する");
            Assert.AreEqual(1, JM.Log.Count, "結果が記録される");
            Assert.AreEqual(PassengerState.Leaving, p.State);
            yield return null;
            Assert.IsTrue(bag == null, "荷物は片付けられる");
            ui.CloseResult();
            Assert.AreEqual(GameState.Playing, GM.State);
            Time.timeScale = 4f;
            yield return WaitUntil(() => p == null, 30f);
            Assert.IsTrue(p == null, "乗客は出口へ去る");
        }

        [UnityTest]
        public IEnumerator Secondary_InspectBagThenConfiscate()
        {
            yield return Load();
            var d = Make(PassengerType.Unaware, "knife", 8);
            var p = PM.Spawn(d);
            yield return null;
            p.WarpToWaiting();
            yield return null;
            var bag = p.BagObject;

            // 追加検査を指示する
            yield return DevActions.Talk(p);
            var ui = Object.FindAnyObjectByType<TalkUI>();
            ui.RequestDecision(Decision.AdditionalInspection);
            Assert.IsNull(ui.Confirm(), "追加検査は最終判断ではない");
            Assert.AreEqual(GameState.Playing, GM.State);
            Assert.IsTrue(d.Bag.SecondaryRequested);
            Time.timeScale = 4f;
            yield return WaitUntil(() => p.State == PassengerState.SecondaryWaiting, 30f);
            Time.timeScale = 1f;
            Assert.AreEqual(PassengerState.SecondaryWaiting, p.State, "乗客は二次検査室の前で待つ");

            // 荷物を検査台に運んで開ける（乗客が部屋に着くと係員が運ぶ。まだなら自分で運ぶ）
            yield return new WaitForSeconds(1.2f);
            if (!bag.OnInspectionTable)
            {
                yield return DevActions.PickUp(bag);
                Assert.IsTrue(DevActions.Carry.IsHolding);
                yield return DevActions.PlaceOnInspectionTable();
                Assert.IsFalse(DevActions.Carry.IsHolding, "検査台に置いた");
            }
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(bag.OnInspectionTable);
            yield return DevActions.OpenBagOnTable(bag);
            Assert.AreEqual(GameState.Inspect, GM.State, "二次検査画面が開く");
            var insp = Object.FindAnyObjectByType<InspectUI>();
            yield return null;
            Assert.IsTrue(insp.IsOpening, "開けるのに時間がかかる");
            insp.FinishOpening();
            yield return null;
            yield return null;
            Assert.IsTrue(d.Bag.SecondaryOpened);
            Assert.AreEqual(d.Bag.Items.Count, insp.RowCount, "中身がすべて表示される");
            int knife = d.Bag.Items.FindIndex(x => x.item.id == "knife");
            insp.Select(knife);
            insp.ToggleFlag();
            insp.Complete();
            Assert.IsTrue(d.Bag.SecondaryDone);
            Assert.IsTrue(d.Bag.SecondaryFlags.Contains(knife), "違反品として記録");
            GM.CloseOverlay();

            // 最終判断
            yield return DevActions.Talk(p);
            ui.RequestDecision(Decision.Confiscate);
            var r = ui.Confirm();
            Assert.IsTrue(r.Correct);
            int speed = r.Duration <= JM.Config.fastThreshold ? JM.Config.fastBonus : r.Duration > JM.Config.slowThreshold ? JM.Config.slowPenalty : 0;
            Assert.AreEqual(JM.Config.correctViolation + JM.Config.secondaryFoundBonus + speed, r.Points, "二次検査で特定したボーナス（X線を通していなくても減点しない）");
            ui.CloseResult();
        }

        [UnityTest]
        public IEnumerator AutoSpawn_PassengersArriveAfterDutyStarts()
        {
            yield return Load(autoSpawn: true);
            Assert.AreEqual(0, PM.ActiveCount, "勤務を始めるまで乗客は来ない");
            ShiftManager.Instance.StartShift(ProgressManager.Instance.Missions[0]);
            Time.timeScale = 4f;
            yield return WaitUntil(() => PM.ActiveCount > 0, 30f);
            Assert.Greater(PM.ActiveCount, 0, "勤務を始めると乗客が来る");
            Assert.LessOrEqual(PM.ActiveCount, PM.MaxPassengers);
        }
    }
}
