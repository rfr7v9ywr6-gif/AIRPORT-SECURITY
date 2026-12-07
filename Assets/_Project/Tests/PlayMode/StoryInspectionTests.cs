using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// 追加開発（Version 2.0）：一次検査→二次検査→別室、開披検査と隠匿、X線との連動、検査機器の補助、
    /// 警察からの連絡、CASE FILE、勤務評価・昇進、メインストーリーとエンディング。
    /// </summary>
    public class StoryInspectionTests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static ProgressManager PG => ProgressManager.Instance;
        static BaggageCatalog Cat => BaggageManager.Instance.Catalog;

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

        static IEnumerator WaitUntil(System.Func<bool> cond, float seconds)
        {
            float t = 0f;
            while (!cond() && t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        [UnityTest]
        public IEnumerator Flow_PrimaryToInterviewRoom_BodyCheckBySpecialist()
        {
            yield return Load();
            var d = PM.CreateFromTemplate(PassengerType.Smuggler, "drugs");
            d.StayDays = 9; d.TicketStayDays = 2;
            d.BodyItems.Add(Cat.FindItem("drugs"));
            var p = PM.Spawn(d);
            p.WarpToWaiting();
            yield return null;
            Assert.IsNotNull(d.Passport, "旅券がある");
            Assert.IsNotNull(d.Boarding, "搭乗券がある");
            GM.OpenTalk(p);
            var ui = Object.FindAnyObjectByType<TalkUI>();
            yield return null;
            StringAssert.Contains("搭乗券", ui.InfoText);
            Assert.IsFalse(ui.InterviewMode);
            // 身体検査は別室でなければ依頼できない
            ui.RequestBodyCheck();
            Assert.IsFalse(d.BodyChecked);
            ui.RequestDecision(Decision.Interview);
            Assert.IsNull(ui.Confirm(), "別室での問診は最終判断ではない");
            Assert.AreEqual(GameState.Playing, GM.State);
            Assert.AreEqual(PassengerState.ToInterview, p.State);
            Time.timeScale = 6f;
            yield return WaitUntil(() => p.State == PassengerState.InInterview, 30f);
            Time.timeScale = 1f;
            Assert.AreEqual(PassengerState.InInterview, p.State, "別室に着いて座る");
            Assert.Less(Vector3.Distance(p.transform.position, CheckpointLayout.InterviewSeat), 0.1f);
            GM.OpenTalk(p);
            yield return null;
            yield return null;
            Assert.IsTrue(ui.InterviewMode, "別室では問診の画面になる");
            Assert.IsTrue(ui.transform.GetComponentsInChildren<UnityEngine.UI.Button>().Any(b => b.name == "IQStay"), "問診の質問がある");
            ui.AskInterview(InterviewQuestion.Stay);
            Assert.AreEqual(1, d.Contradictions, "滞在期間の矛盾が見つかる");
            Assert.IsTrue(d.Findings.Any(f => f.StartsWith("矛盾")));
            ui.RequestBodyCheck();
            Assert.IsTrue(d.BodyChecked && d.BodyFound, "専門職員が身体に隠した物を見つける");
            ui.RequestDecision(Decision.Security);
            var r = ui.Confirm();
            Assert.IsNotNull(r);
            Assert.IsTrue(r.Correct, r.Summary);
            Assert.IsTrue(r.Interviewed);
            Assert.GreaterOrEqual(r.ConcealedFound, 1);
            Assert.AreEqual(PassengerState.Leaving, p.State);
            ui.CloseResult();
        }

        [UnityTest]
        public IEnumerator Interview_WithoutReason_IsUnfair_AndInnocentIsNotGuilty()
        {
            yield return Load();
            var d = PM.CreateFromTemplate(PassengerType.Tourist, "tourist");
            var p = PM.Spawn(d);
            p.WarpToWaiting();
            yield return null;
            PM.Resolve(p, Decision.Interview);
            Assert.IsTrue(d.InterviewRequested);
            d.BodyChecked = true;
            var r = JudgmentManager.Instance.Judge(d, Decision.Pass, 10f);
            Assert.IsTrue(r.Correct, "別室に案内されたこと自体は違反ではない");
            Assert.IsTrue(r.UnneededInterview && r.UnneededBodyCheck, "疑う理由の無い問診・身体検査は減点");
        }

        [UnityTest]
        public IEnumerator Concealment_SameDataForXRayAnd3D_ProbeLiningWeigh()
        {
            yield return Load();
            var items = new List<ItemData> { Cat.FindItem("canned_food"), Cat.FindItem("canned_food"), Cat.FindItem("tshirt"), Cat.FindItem("drugs"), Cat.FindItem("cash") };
            var bag = BaggageGenerator.FromItems(BagType.Suitcase, items, "衣類・缶詰", 3);
            var cfg = BaggageManager.Instance.XRayConfig;
            var can = bag.Items[0].position;
            var before = XRayImage.Render(bag, cfg);
            Concealer.Hide(bag, 3, Concealment.Container, 0);
            Concealer.Hide(bag, 4, Concealment.Lining);
            var after = bag.GetImage(cfg);
            int px = Mathf.Clamp(Mathf.RoundToInt(can.x * after.PixelsPerCm + after.Width / 2f), 0, after.Width - 1);
            int py = Mathf.Clamp(Mathf.RoundToInt(can.y * after.PixelsPerCm + after.Height / 2f), 0, after.Height - 1);
            Assert.Greater(after.Thickness(px, py).x, before.Thickness(px, py).x + 1f, "缶の中に隠した物が、X線では缶の中の濃い影として写る");
            Assert.Greater(bag.WeightKg, bag.VisibleWeightKg + 1.5f, "隠した物の分だけ重い");
            Assert.IsFalse(bag.IsVisible(3)); Assert.IsFalse(bag.IsVisible(4));
            // 3D：隠された物は見つけるまで表示しない
            var holders = ItemModels.BuildContents(bag, new GameObject("Bag").transform, 0.01f);
            Assert.AreEqual(5, holders.Count, "中身は X線と同じデータ（5つ）");
            Assert.IsFalse(holders[3].gameObject.activeSelf); Assert.IsFalse(holders[4].gameObject.activeSelf);

            bag.Revealed = 1f;
            var obj = BaggageManager.Instance.Spawn(bag, new Vector3(9f, 0.9f, 3.5f), Quaternion.identity);
            GM.OpenInspection(obj);
            var ui = Object.FindAnyObjectByType<InspectUI>();
            yield return null;
            ui.FinishOpening();
            yield return null;
            yield return null;
            Assert.AreEqual(3, ui.RowCount, "見える物だけが一覧に出る");
            ui.Select(1);
            ui.Probe();
            yield return WaitUntil(() => bag.Probed.Contains(1), 4f);
            Assert.IsFalse(bag.Found.Contains(3), "別の缶には何も無い");
            ui.Select(0);
            ui.Weigh();
            ui.Probe();
            yield return WaitUntil(() => bag.Found.Contains(3), 4f);
            Assert.IsTrue(bag.Found.Contains(3), "缶の中から見つかる");
            Assert.AreEqual(4, ui.RowCount);
            ui.CheckLining();
            yield return WaitUntil(() => bag.Found.Contains(4), 5f);
            Assert.IsTrue(bag.LiningChecked && bag.Found.Contains(4), "内張りの下から見つかる");
            Assert.AreEqual(5, ui.RowCount);
            GM.CloseOverlay();
        }

        [UnityTest]
        public IEnumerator SecondaryProcedures_Exterior_Weigh_Density_Swab_ShowResultsInWindow()
        {
            yield return Load();
            var items = new List<ItemData> { Cat.FindItem("canned_food"), Cat.FindItem("tshirt"), Cat.FindItem("drugs"), Cat.FindItem("cash") };
            var bag = BaggageGenerator.FromItems(BagType.Suitcase, items, "衣類・缶詰", 21);
            Concealer.Hide(bag, 2, Concealment.Container, 0);
            Concealer.Hide(bag, 3, Concealment.Shell);
            bag.Revealed = 1f;
            var obj = BaggageManager.Instance.Spawn(bag, new Vector3(9f, 0.9f, 3.5f), Quaternion.identity);
            GM.OpenInspection(obj);
            var ui = Object.FindAnyObjectByType<InspectUI>();
            yield return null;
            ui.FinishOpening();
            yield return null; yield return null;
            // ① 荷物全体：外装・重さ・密度・拭き取り
            ui.ExamineExterior();
            yield return WaitUntil(() => bag.ExteriorChecked, 10f);
            StringAssert.Contains("キャリーバー", bag.InspectionLog.Last(), "本体の改造の跡が外装に出る");
            ui.WeighBag();
            yield return WaitUntil(() => bag.BagWeighed, 10f);
            StringAssert.Contains("重い", bag.InspectionLog.Last(), "隠した物の分だけ重い");
            ui.Select(0);
            ui.DensityScan();
            yield return WaitUntil(() => bag.DensityChecked, 10f);
            StringAssert.Contains("中心部だけ値が高い", bag.InspectionLog.Last(), "缶の中に隠した物は密度計でわかる");
            ui.Swab();
            yield return WaitUntil(() => bag.Swabbed, 10f);
            StringAssert.Contains("規制薬物の反応", bag.InspectionLog.Last());
            // ② 缶詰を開けて確認 → ③ 本体を分解
            ui.Probe();
            yield return WaitUntil(() => bag.Found.Contains(2), 10f);
            Assert.IsTrue(bag.Probed.Contains(0) && bag.Found.Contains(2), "缶切りで開けると中から見つかる");
            ui.DisassembleShell();
            yield return WaitUntil(() => bag.Found.Contains(3), 10f);
            Assert.IsTrue(bag.Found.Contains(3));
            ui.WeighBag();
            yield return WaitUntil(() => bag.InspectionLog.Count >= 7, 10f);
            StringAssert.Contains("ほぼ一致", bag.InspectionLog.Last(), "全部見つけたら重さが一致する");
            // 結果は二次検査の画面の中（カードと記録）に出る
            var card = ui.transform.GetComponentsInChildren<Transform>(true).First(t => t.name == "ResultCard");
            Assert.IsTrue(card.gameObject.activeInHierarchy, "最新の結果が画面に出る");
            var log = ui.transform.GetComponentsInChildren<UnityEngine.UI.Text>(true).First(t => t.name == "Log");
            StringAssert.Contains("ほぼ一致", log.text, "検査の記録に残る");
            GM.CloseOverlay();
        }

        [UnityTest]
        public IEnumerator Advisor_GrowsWithEquipmentAndRank_WithFalseAlarms()
        {
            yield return Load();
            var items = new List<ItemData> { Cat.FindItem("canned_food"), Cat.FindItem("tshirt"), Cat.FindItem("drugs"), Cat.FindItem("cash") };
            var bag = BaggageGenerator.FromItems(BagType.Suitcase, items, "衣類", 11);
            Concealer.Hide(bag, 2, Concealment.Container, 0);
            Concealer.Hide(bag, 3, Concealment.Lining);
            bag.Revealed = 1f;
            Assert.AreEqual(0, Advisor.ForXRay(bag).Count, "序盤（Lv1）は機器が答えを教えない");
            PG.Data.equipment.Add(new SaveData.LevelEntry { id = "xray", level = 3 });
            var adv = Advisor.ForXRay(bag);
            Assert.IsTrue(adv.Any(a => a.Source.Contains("厚み")) || adv.Any(a => a.Source.Contains("濃度")), "Lv2〜3：陰影・厚みの異常を知らせる");
            // 補強板だけの正常な荷物でも注意が出ることがある（誤検知）
            int falseAlarms = 0;
            for (int s = 0; s < 20; s++)
            {
                var clean = BaggageGenerator.FromItems(BagType.Suitcase, new List<ItemData> { Cat.FindItem("tshirt"), Cat.FindItem("book") }, "衣類", 100 + s);
                clean.ReinforcedBottom = true; clean.Revealed = 1f;
                if (Advisor.ForXRay(clean).Any(a => a.Warning)) falseAlarms++;
            }
            Assert.Greater(falseAlarms, 0, "正常な荷物への注意喚起もある");
            // 昇進で書類確認システム
            var d = PM.CreateFromTemplate(PassengerType.Tourist, "tourist");
            Documents.MakeMaidenName(d);
            Assert.IsFalse(Advisor.ForPassenger(d).Any(a => a.Source == "書類確認システム"));
            PG.Data.rank = 1;
            Assert.IsTrue(Advisor.ForPassenger(d).Any(a => a.Source == "書類確認システム" && !a.Warning), "旧姓は旅券に記載があるため注意にしない");
            Assert.AreEqual(Disposition.Pass, JudgmentManager.Instance.Expected(d), "旧姓での予約は違反ではない");
            Documents.MakeImpersonation(d, new System.Random(1));
            Assert.AreEqual(Disposition.Security, JudgmentManager.Instance.Expected(d), "なりすましは警備へ");
        }

        [UnityTest]
        public IEnumerator StoryCase_EvidencePoliceAndCaseFileLinks()
        {
            yield return Load();
            var ev = EvidenceManager.Instance;
            var c = StoryCatalog.FindCase("CASE-000");
            var d = StoryManager.BuildPassenger(c);
            Assert.AreEqual(c.Items.Length, d.Bag.Items.Count);
            Assert.IsTrue(d.Bag.IsConcealed(7), "缶詰の中に隠している");
            Assert.AreEqual(StoryCatalog.NetworkFlight, d.FlightNo);
            Assert.AreEqual(StoryCatalog.Mark, d.Bag.TagMark);
            Assert.AreEqual(Disposition.Security, JudgmentManager.Instance.Expected(d));
            var p = PM.Spawn(d);
            p.WarpToWaiting();
            yield return null;
            var r = PM.Resolve(p, Decision.Security);
            Assert.IsTrue(r.Correct);
            Assert.IsTrue(ev.Has("EV01") && ev.Has("EV02") && ev.Has("EV03"), "証拠が CASE FILE に登録される");
            Assert.IsTrue(ev.Has("EV05"));
            Assert.IsFalse(PG.Data.evidence.Find(e => e.id == "EV05").key, "見つけていなかった物は重要な証拠にならない");
            MessageCenter.Instance.Flush();
            Assert.IsTrue(MessageCenter.Instance.Has("P01"), "警察から連絡が届く");
            Assert.AreEqual(1, PG.Data.Case("CASE-000").state);

            GM.OpenCaseFile();
            yield return null;
            Assert.AreEqual(GameState.CaseFile, GM.State);
            var cf = CaseFileUI.Instance;
            Assert.IsTrue(cf.IsOpen);
            StringAssert.Contains("第1章", cf.OverviewText);
            cf.Show(CaseFileUI.Tab.Evidence);
            yield return null;
            Assert.GreaterOrEqual(cf.EvidenceRows, 5);
            // 関連付け：推測だけでは確定しない
            ev.AddStory("EV16", null);
            PG.Data.storyChapter = 4;
            cf.SetLinkFrom("EV16"); cf.SelectEvidence("EV04");
            Assert.IsNotNull(cf.LinkSelected());
            Assert.AreEqual(0, ev.FindLink("EV16", "EV04").state, "関連の可能性");
            Assert.IsFalse(cf.VerifySelected());
            Assert.AreEqual(2, ev.FindLink("EV16", "EV04").state, "照合で確認できなければ確定しない");
            cf.SetLinkFrom("EV16"); cf.SelectEvidence("EV02");
            Assert.IsTrue(cf.VerifySelected());
            Assert.IsFalse(ev.Has("EV22"));
            cf.SetLinkFrom("EV16"); cf.SelectEvidence("EV03");
            Assert.IsTrue(cf.VerifySelected());
            Assert.IsTrue(ev.Has("EV22"), "CASE-008：記号の意味が分かる");
            GM.CloseCaseFile();
            Assert.AreEqual(GameState.Playing, GM.State);
        }

        [UnityTest]
        public IEnumerator Story_ChapterProgress_RatingsAndPromotion()
        {
            yield return Load();
            var s11 = PG.FindMission("s1_1");
            Assert.IsNotNull(s11);
            Assert.IsFalse(PG.IsUnlocked(s11), "研修の前は始まらない");
            PG.Data.Record(StoryManager.TrainingMission, true).plays = 1;
            Assert.IsTrue(PG.IsUnlocked(s11));
            Assert.IsFalse(PG.IsUnlocked(PG.FindMission("s2_1")), "順番どおり");
            Assert.IsTrue(ShiftManager.Instance.StartShift(s11));
            var p = PM.Spawn(StoryManager.BuildPassenger(StoryCatalog.FindCase("CASE-000")));
            p.WarpToWaiting();
            yield return null;
            PM.Resolve(p, Decision.Security);
            int evalBefore = PG.Data.evaluation;
            var r = ShiftManager.Instance.EndShift(false);
            Assert.AreEqual(9, r.Ratings.Count, "9項目で評価する（改善指示で対応速度を追加）");
            Assert.AreEqual(1, PG.Data.storyProgress);
            Assert.AreEqual(2, PG.Data.storyChapter, "第2章へ");
            Assert.AreEqual(300, r.StoryBonus);
            Assert.GreaterOrEqual(PG.Data.evaluation, evalBefore + 300);
            Assert.IsTrue(MessageCenter.Instance.Has("M_CH1_END"));
            Assert.AreEqual(GameState.Result, GM.State);
            var ru = Object.FindAnyObjectByType<ShiftResultUI>();
            yield return null;
            StringAssert.Contains("勤務評価", ru.Text);
            StringAssert.Contains("判断の公平性", ru.Text);
            GM.CloseShiftResult();
            Assert.IsTrue(PG.IsUnlocked(PG.FindMission("s2_1")));
        }

        [UnityTest]
        public IEnumerator Story_CasePassengerArrives_MissedKeyCaseCanBeRetriedOnce()
        {
            yield return Load();
            StoryManager.Instance.DebugSetProgress(1, 2);
            var m = PG.FindMission("s2_1");
            Assert.IsTrue(ShiftManager.Instance.StartShift(m));
            PassengerManager.SuppressAutoSpawn = false;
            PM.MaxPassengers = 12;
            Time.timeScale = 12f;
            // 1人ずつ検査：乗客は続けて到着して列で待つが、検査（荷物を置いてから判定まで）は常に1人まで
            int maxActive = 0;
            float tt = 0f;
            while (tt < 60f && !PM.Passengers.Any(x => x != null && x.Data.Case != null && x.Data.Case.Id == "CASE-001"))
            {
                maxActive = Mathf.Max(maxActive, PM.InspectingCount);
                var cur = PM.Passengers.FirstOrDefault(x => x != null && x.Data.Result == null && x.State < PassengerState.Leaving && x.State != PassengerState.Lane2);
                if (cur != null && cur.State == PassengerState.Queue && PM.QueueIndex(cur) == 0) { cur.WarpToWaiting(); PM.Resolve(cur, Decision.Pass); }
                tt += Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.LessOrEqual(maxActive, 1, "検査を受けるのは1人ずつ");
            PassengerManager.SuppressAutoSpawn = true;
            Assert.IsTrue(PM.Passengers.Any(x => x != null && x.Data.Case != null && x.Data.Case.Id == "CASE-001"), "事件の乗客が通常の乗客にまじって来る");
            ShiftManager.Instance.EndShift(false);
            GM.CloseShiftResult();
            Assert.AreEqual(1, PG.Data.storyRetries, "重要な事件を見逃したら再調査");
            Assert.AreEqual(1, PG.Data.storyProgress);
            Assert.IsTrue(ShiftManager.Instance.StartShift(m));
            ShiftManager.Instance.EndShift(false);
            GM.CloseShiftResult();
            Assert.AreEqual(2, PG.Data.storyProgress, "2回目は先へ進む（進行不能にしない）");
            Assert.AreEqual(0, PG.Data.storyRetries);
        }

        [UnityTest]
        public IEnumerator Story_FinalOperation_DecidesEnding()
        {
            yield return Load();
            Assert.AreEqual("FAILURE", StoryManager.ComputeEnding(new SaveData()));
            StoryManager.Instance.DebugSetProgress(13, 5);
            var ev = EvidenceManager.Instance;
            foreach (var e in StoryCatalog.Evidence.Where(x => x.Key)) ev.AddStory(e.Id, null);
            var m = PG.FindMission("s5_3");
            Assert.IsTrue(PG.IsUnlocked(m));
            Assert.IsTrue(ShiftManager.Instance.StartShift(m));
            foreach (var id in new[] { "FINAL-1", "FINAL-2", "FINAL-3", "FINAL-BOSS" }) PG.Data.Case(id, true).state = 1;
            ShiftManager.Instance.EndShift(false);
            Assert.AreEqual("COMPLETE", PG.Data.ending);
            Assert.IsTrue(StoryManager.Instance.Completed);
            GM.CloseShiftResult();
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.Ending, GM.State, "結果画面のあとにエンディング");
            var ui = Object.FindAnyObjectByType<EndingUI>();
            Assert.IsTrue(ui.IsOpen);
            StringAssert.Contains("カラス", ui.Body);
            var cont = ui.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "EndingContinue");
            cont.onClick.Invoke();
            Assert.AreEqual(GameState.Playing, GM.State);
            Assert.IsFalse(PG.IsUnlocked(PG.FindMission("s5_3")), "完結後はストーリーの勤務は終わり");
        }

        [UnityTest]
        public IEnumerator Items_LabeledModels_AndPassportPhoto()
        {
            yield return Load();
            foreach (var id in new[] { "canned_food", "shampoo", "magazine", "pouch", "coffee", "ledger", "usb_drive" })
            {
                var item = Cat.FindItem(id);
                Assert.IsNotNull(item, id);
                Assert.IsTrue(ItemModels.HasLook(id), id);
                Assert.Greater(item.Grams, 0);
            }
            var can = Cat.FindItem("canned_food");
            Assert.IsTrue(can.container, "缶詰は中に物を隠せる");
            var root = new GameObject("Can").transform;
            ItemModels.Build(can, root);
            yield return null;
            var label = root.GetComponentInChildren<WorldLabel>();
            Assert.IsNotNull(label, "ラベルが貼られている");
            StringAssert.Contains("トマト", label.Text);
            // 旅券の写真：なりすましは本人と違う顔
            var d = PM.CreateFromTemplate(PassengerType.Tourist, "tourist");
            Assert.AreEqual(d.AppearanceSeed, d.Passport.PhotoSeed);
            Documents.MakeImpersonation(d, new System.Random(3));
            Assert.AreNotEqual(d.AppearanceSeed, d.Passport.PhotoSeed);
            var p = PM.Spawn(d);
            p.WarpToWaiting();
            yield return null;
            GM.OpenTalk(p);
            yield return null;
            var photo = Object.FindAnyObjectByType<TalkUI>().GetComponentsInChildren<UnityEngine.UI.RawImage>().FirstOrDefault(x => x.name == "Photo");
            Assert.IsNotNull(photo);
            Assert.IsNotNull(photo.texture, "旅券の顔写真が表示される");
        }
    }
}
