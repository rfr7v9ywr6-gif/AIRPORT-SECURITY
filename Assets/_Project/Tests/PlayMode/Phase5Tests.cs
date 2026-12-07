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
    /// Phase 5（成長システム）の完成条件：獲得したお金を使って検査所を強化できる。
    /// </summary>
    public class Phase5Tests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static ProgressManager PG => ProgressManager.Instance;
        static EquipmentManager EM => EquipmentManager.Instance;
        static StaffManager STF => StaffManager.Instance;
        static FacilityManager FM => FacilityManager.Instance;
        static ShiftManager SM => ShiftManager.Instance;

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

        static IEnumerator Load(bool continueGame = false, bool keepSave = false)
        {
            SaveManager.UseInMemory = true;
            if (!keepSave) SaveManager.Delete();
            PassengerManager.SuppressAutoSpawn = true;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty(continueGame);
            yield return null;
        }

        static void Rich(int money = 1000000, int rank = 4) { PG.Data.money = money; PG.Data.rank = rank; PG.Data.evaluation = 9000; }

        static PassengerData Make(PassengerType type, string templateId, int seed = 1) =>
            PassengerGenerator.Create(PM.Catalog, PM.Catalog.Find(type), BaggageManager.Instance.Catalog.FindTemplate(templateId), new System.Random(seed));

        static IEnumerator WaitUntil(System.Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (t < timeout && !cond()) { t += Time.unscaledDeltaTime; yield return null; }
        }

        // ================= 設備 =================

        [UnityTest]
        public IEnumerator Equipment_UpgradeSpendsMoneyAndImprovesEffects()
        {
            yield return Load();
            Assert.AreEqual(1, EM.Level(EquipmentManager.XRay));
            PG.Data.money = 100;
            Assert.IsFalse(EM.CanUpgrade(EquipmentManager.XRay, out var reason), "お金が足りないと強化できない");
            StringAssert.Contains("所持金", reason);

            Rich();
            int money0 = PG.Money;
            float speed0 = GM.Belt.Speed, noise0 = BaggageManager.Instance.XRayConfig.noise, open0 = JudgmentManager.Instance.Config.openDuration;
            var display = Object.FindAnyObjectByType<XRayDisplay>();
            float zoom0 = display.MaxZoom;
            int cost = EM.NextCost(EquipmentManager.XRay);
            Assert.IsTrue(EM.Upgrade(EquipmentManager.XRay));
            Assert.AreEqual(2, EM.Level(EquipmentManager.XRay));
            Assert.AreEqual(money0 - cost, PG.Money, "お金を使う");
            Assert.Greater(GM.Belt.Speed, speed0, "ベルトが速くなる");
            Assert.Less(BaggageManager.Instance.XRayConfig.noise, noise0, "画像が鮮明になる");
            Assert.IsTrue(EM.Upgrade(EquipmentManager.Monitor));
            Assert.Greater(display.MaxZoom, zoom0, "拡大率が上がる");
            Assert.Greater(EM.AllowedModes, 2, "表示モードが増える");
            Assert.IsTrue(EM.Upgrade(EquipmentManager.Secondary));
            Assert.Less(JudgmentManager.Instance.Config.openDuration, open0, "荷物を開ける時間が短くなる");
            Assert.IsTrue(EM.Upgrade(EquipmentManager.Lane));
            Assert.IsTrue(EM.Upgrade(EquipmentManager.Lane));
            Assert.AreEqual(1, PM.ConcurrentBonus, "同時に対応できる乗客が増える");

            // Lv4 以上には情報分析室が必要
            Assert.IsTrue(EM.Upgrade(EquipmentManager.XRay));
            Assert.AreEqual(3, EM.Level(EquipmentManager.XRay));
            Assert.IsFalse(EM.CanUpgrade(EquipmentManager.XRay, out reason));
            StringAssert.Contains("情報分析室", reason);
            Assert.IsTrue(FM.Build("analysis_room"));
            Assert.IsTrue(EM.Upgrade(EquipmentManager.XRay));
            Assert.IsTrue(EM.Upgrade(EquipmentManager.XRay));
            Assert.AreEqual(5, EM.Level(EquipmentManager.XRay));
            Assert.IsFalse(EM.CanUpgrade(EquipmentManager.XRay, out _), "最高はレベル5");
            Assert.AreEqual(5, SaveManager.Load().EquipmentLevel(EquipmentManager.XRay), "設備レベルはセーブされる");
        }

        [UnityTest]
        public IEnumerator Equipment_AnalysisSupportAndTestKit()
        {
            yield return Load();
            var bag = Make(PassengerType.Unaware, "knife").Bag;
            bag.Revealed = 1f;
            Assert.AreEqual(0, EM.AnalysisMarks(bag).Count, "Lv1 では解析支援が無い");
            Rich();
            EM.Upgrade(EquipmentManager.XRay); EM.Upgrade(EquipmentManager.XRay);
            Assert.AreEqual(1, EM.AnalysisLevel);
            int found = 0;
            for (int s = 0; s < 20; s++)
            {
                var b = Make(PassengerType.Unaware, "knife", s).Bag;
                b.Id = "K" + s;
                var marks = EM.AnalysisMarks(b);
                found += marks.Count;
                foreach (var r in marks) { Assert.That(r.center.x, Is.InRange(0f, 1f)); Assert.That(r.center.y, Is.InRange(0f, 1f)); }
            }
            Assert.That(found, Is.InRange(10, 20), "危険物の多くを示すが、見落とすこともある");
            var innocent = Make(PassengerType.Tourist, "tourist").Bag;
            Assert.AreEqual(0, EM.AnalysisMarks(innocent).Count, "違反の無い荷物には出ない");
            Assert.IsFalse(EM.HasTestKit);
            EM.Upgrade(EquipmentManager.Secondary); EM.Upgrade(EquipmentManager.Secondary);
            Assert.IsTrue(EM.HasTestKit, "二次検査室 Lv3 で成分検査キット");
        }

        // ================= 施設 =================

        [UnityTest]
        public IEnumerator Facility_BuildChangesTheCheckpoint()
        {
            yield return Load();
            var closed = GameObject.Find("Lane2_ClosedDecor");
            Assert.IsNotNull(closed);
            Assert.IsTrue(closed.activeInHierarchy, "最初は第2レーンが閉鎖中");
            Assert.IsNotNull(GameObject.Find("Planned_staffroom"), "拡張予定地が表示されている");
            Assert.IsNull(GameObject.Find("Facility_staffroom"));
            Assert.IsFalse(FM.CanBuild("lane2", out var reason), "ランクが足りない・お金が足りない");
            Rich();
            Assert.IsTrue(FM.Build("lane2"));
            Assert.IsFalse(closed.activeInHierarchy, "閉鎖中の看板とパーティションが消える");
            Assert.IsNotNull(GameObject.Find("Lane2_OpenDecor"), "開放後の看板が出る");
            Assert.IsTrue(FM.Build("staffroom"));
            Assert.IsNotNull(GameObject.Find("Facility_staffroom"), "施設が見た目に反映される");
            Assert.IsNull(GameObject.Find("Planned_staffroom"));
            Assert.IsFalse(FM.CanBuild("staffroom", out _), "同じ施設は1つだけ");
            // 続きから読み込んでも残る
            yield return Unload();
            yield return Load(continueGame: true, keepSave: true);
            Assert.IsTrue(FM.IsBuilt("lane2"));
            Assert.IsNotNull(GameObject.Find("Facility_staffroom"));
        }

        // ================= 人員 =================

        [UnityTest]
        public IEnumerator Staff_HireNeedsFacilityAndGrowsWithShifts()
        {
            yield return Load();
            Rich();
            Assert.IsFalse(STF.CanHire(StaffManager.Guard, out var reason), "スタッフルームが必要");
            StringAssert.Contains("スタッフルーム", reason);
            FM.Build("staffroom");
            int money0 = PG.Money;
            Assert.IsTrue(STF.Hire(StaffManager.Guard));
            Assert.AreEqual(money0 - STF.Catalog.FindStaff(StaffManager.Guard).hireCost, PG.Money, "雇用費を払う");
            Assert.IsNotNull(GameObject.Find("Staff_guard"), "雇った人員が検査場に立つ");
            Assert.AreEqual(1, STF.LevelOf(StaffManager.Guard));
            for (int i = 0; i < 3; i++) STF.OnShiftEnd();
            Assert.AreEqual(2, STF.LevelOf(StaffManager.Guard), "勤務を重ねるとレベルが上がる");
            Assert.AreEqual(STF.Catalog.FindStaff(StaffManager.Guard).wage, STF.OnShiftEnd(), "勤務ごとに給料がかかる");
            STF.Dismiss(StaffManager.Guard);
            Assert.IsFalse(STF.IsHired(StaffManager.Guard));
            yield return null;
            Assert.IsNull(GameObject.Find("Staff_guard"), "解雇すると検査場からいなくなる");
        }

        [UnityTest]
        public IEnumerator Staff_SpecialistAdvisesAfterScan()
        {
            yield return Load();
            Rich();
            FM.Build("staffroom");
            STF.Hire(StaffManager.Specialist, ItemCategory.Dangerous);
            STF.Entry(StaffManager.Specialist).level = 5;
            int advised = 0;
            for (int s = 0; s < 20; s++)
            {
                var bag = Make(PassengerType.Unaware, "knife", s).Bag;
                typeof(StaffManager).GetMethod("OnScanned", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(STF, new object[] { bag });
                if (bag.Advice.Any(a => a.Contains("危険物"))) advised++;
            }
            Assert.That(advised, Is.InRange(12, 20), "専門分野の違反品を高い確率で助言する（万能ではない）");
        }

        [UnityTest]
        public IEnumerator Staff_Lane2InspectorHandlesPassengers()
        {
            yield return Load();
            Rich();
            FM.Build("staffroom"); FM.Build("lane2");
            STF.Hire(StaffManager.Inspector);
            STF.Lane2ShareOverride = 1f;
            PG.Data.tutorialDone = true; // 研修のチュートリアルは最初の乗客を固定するため、ここでは済ませておく
            var m = Object.Instantiate(PG.FindMission("m01_training"));
            m.passengerCount = 2; m.spawnInterval = new Vector2(0.3f, 0.5f);
            PassengerManager.SuppressAutoSpawn = false;
            PM.FirstDelay = 0.1f;
            Assert.IsTrue(SM.StartShift(m));
            yield return WaitUntil(() => PM.Passengers.Any(p => p != null && p.State == PassengerState.Lane2), 10f);
            Assert.IsTrue(PM.Passengers.Any(p => p != null && p.State == PassengerState.Lane2), "第2レーンへ向かう乗客がいる");
            Time.timeScale = 6f;
            yield return WaitUntil(() => !SM.OnDuty, 60f);
            Time.timeScale = 1f;
            var r = SM.LastResult;
            Assert.IsNotNull(r);
            Assert.AreEqual(2, r.StaffHandled, "一般検査員が対応する");
            Assert.AreEqual(0, r.Inspected, "プレイヤーの担当は減る");
            Assert.AreEqual(STF.Catalog.FindStaff(StaffManager.Inspector).wage, r.Wages, "給料が差し引かれる");
            Assert.IsTrue(JudgmentManager.Instance.Log.All(x => x.Staff));
        }

        // ================= 警察犬 =================

        [UnityTest]
        public IEnumerator Dog_DetectsScentsButNeedsRest()
        {
            yield return Load();
            Rich();
            var dog = Object.FindAnyObjectByType<DogUnit>();
            Assert.IsNotNull(dog);
            Assert.IsFalse(dog.Active);
            Assert.IsFalse(STF.CanHire(StaffManager.Dog, out var reason), "犬舎が必要");
            FM.Build("kennel");
            Assert.IsTrue(STF.Hire(StaffManager.Dog));
            yield return null;
            Assert.IsTrue(dog.Active, "警察犬とハンドラーが配置される");
            Assert.IsTrue(PG.IsUnlocked(PG.FindMission("m10_dog")) || PG.FindMission("m10_dog").prerequisites.Count > 0);

            // 薬物を持った乗客を列に並ばせる
            STF.Entry(StaffManager.Dog).level = 5;
            var drug = PM.Spawn(Make(PassengerType.Smuggler, "drugs"));
            drug.transform.position = L.DogPos + new Vector3(-1.2f, 0, 0);
            yield return null;
            yield return null;
            Assert.IsTrue(drug.Data.DogAlert, "においのある物に反応する");
            Assert.IsTrue(drug.Data.Hints.Any(h => h.Contains("探知犬")), "参考情報として記録される");
            float stamina = STF.Entry(StaffManager.Dog).stamina;
            Assert.Less(stamina, 100f, "かぐと体力が減る");

            // 体力が尽きると休み、休憩中は反応しない
            STF.Entry(StaffManager.Dog).stamina = 15f;
            yield return null;
            Assert.IsTrue(STF.Entry(StaffManager.Dog).resting, "疲れると休む");
            var drug2 = PM.Spawn(Make(PassengerType.Smuggler, "drugs", 2));
            drug2.transform.position = L.DogPos + new Vector3(-1.2f, 0, 0.3f);
            yield return null;
            Assert.IsFalse(dog.Sniff(drug2), "休憩中は反応しない");
            // レベルが低いと見逃すことがある
            STF.Entry(StaffManager.Dog).level = 1;
            STF.SetResting(StaffManager.Dog, false);
            Assert.AreEqual(0.6f, dog.DetectChance, 1e-4f, "万能ではない");
        }

        // ================= 端末 =================

        [UnityTest]
        public IEnumerator Terminal_PurchaseTabsWork()
        {
            yield return Load();
            Rich(60000, 0);
            yield return DevActions.Use(DevActions.Terminal);
            var ui = Object.FindAnyObjectByType<TerminalUI>();
            ui.Show(TerminalUI.Tab.Upgrade);
            yield return null;
            var btn = ui.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "Eq_xrayButton");
            btn.onClick.Invoke();
            Assert.AreEqual(2, EM.Level(EquipmentManager.XRay), "端末から設備を強化できる");
            ui.Show(TerminalUI.Tab.Facility);
            yield return null;
            ui.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "Fa_staffroomButton").onClick.Invoke();
            Assert.IsTrue(FM.IsBuilt("staffroom"), "端末から施設を建てられる");
            ui.Show(TerminalUI.Tab.Staff);
            yield return null;
            ui.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "St_guardButton").onClick.Invoke();
            Assert.IsTrue(STF.IsHired(StaffManager.Guard), "端末から人員を雇える");
        }
    }
}
