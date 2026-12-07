using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// Phase 4（報酬・ミッション）の完成条件：勤務を繰り返して報酬を獲得し、次のミッションを解放できる。
    /// </summary>
    public class Phase4Tests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static JudgmentManager JM => JudgmentManager.Instance;
        static ProgressManager PG => ProgressManager.Instance;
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
            PassengerManager.SuppressAutoSpawn = false;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty(continueGame);
            PM.FirstDelay = 0.2f;
            yield return null;
        }

        static IEnumerator WaitUntil(System.Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (t < timeout && !cond()) { t += Time.unscaledDeltaTime; yield return null; }
        }

        /// <summary>ミッションの複製（id は同じまま、人数などを短くする）</summary>
        static MissionData Quick(string id, int count, float timeLimit = 0f)
        {
            var m = Object.Instantiate(PG.FindMission(id));
            m.passengerCount = count;
            m.timeLimit = timeLimit;
            m.spawnInterval = new Vector2(0.3f, 0.5f);
            m.maxConcurrent = 6;
            return m;
        }

        static Decision Correct(PassengerData p) => JM.Expected(p) switch
        {
            Disposition.Security => Decision.Security,
            Disposition.Agency => Decision.Agency,
            Disposition.Confiscate => Decision.Confiscate,
            _ => Decision.Pass,
        };

        /// <summary>来た乗客を順に判定待ちの位置へ移し、判断する（correct=false なら違反の無い乗客も止める）</summary>
        static IEnumerator PlayShift(bool correct = true)
        {
            float t = 0f;
            while (SM.OnDuty && t < 60f)
            {
                foreach (var p in PM.Passengers.ToList())
                {
                    if (p == null || p.Data.Result != null || p.State >= PassengerState.Leaving) continue;
                    p.WarpToWaiting();
                    p.Data.Bag.Revealed = 1f;
                    var d = correct ? Correct(p.Data) : (Correct(p.Data) == Decision.Pass ? Decision.Security : Decision.Pass);
                    PM.Resolve(p, d);
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        // ================= セーブ =================

        [UnityTest]
        public IEnumerator Save_RoundTripAndRecoversFromCorruption()
        {
            yield return Load();
            var d = PG.Data;
            d.money = 12345; d.evaluation = 678; d.rank = 1; d.Record("m01_training", true).cleared = true; d.mouseSensitivity = 0.2f;
            d.equipment.Add(new SaveData.LevelEntry { id = "xray", level = 2 });
            SaveManager.Save(d);
            var l = SaveManager.Load();
            Assert.AreEqual(12345, l.money);
            Assert.AreEqual(678, l.evaluation);
            Assert.AreEqual(1, l.rank);
            Assert.IsTrue(l.IsCleared("m01_training"));
            Assert.AreEqual(0.2f, l.mouseSensitivity, 1e-4f, "設定も保存される");
            Assert.AreEqual(2, l.equipment[0].level);

            // 2回目のセーブの後、最新のデータが壊れたらバックアップ（1つ前）から戻す
            d.money = 20000;
            SaveManager.Save(d);
            SaveManager.CorruptForTest("{ this is broken");
            var r = SaveManager.Load();
            Assert.IsNotNull(r, "バックアップから復元する");
            Assert.AreEqual(12345, r.money);
            StringAssert.Contains("復元", SaveManager.LastMessage);

            // 書き換え（改ざん）を見つける
            SaveManager.Save(d);
            var json = JsonUtility.ToJson(SaveManager.Load()).Replace("\"money\":20000", "\"money\":99999999");
            SaveManager.CorruptForTest(json);
            var t = SaveManager.Load();
            Assert.AreNotEqual(99999999, t != null ? t.money : 0, "チェックサムが合わないデータは使わない");
        }

        [UnityTest]
        public IEnumerator Continue_RestoresProgressAfterRestart()
        {
            yield return Load();
            PG.AddMoney(4321);
            PG.Data.evaluation = 250;
            PG.Save();
            int money = PG.Money;
            // ゲームを起動し直す
            yield return Unload();
            yield return Load(continueGame: true, keepSave: true);
            Assert.AreEqual(money, PG.Money, "所持金が残る");
            Assert.AreEqual(250, PG.Evaluation, "評価ポイントが残る");
            // はじめからを選ぶと初期状態
            yield return Unload();
            yield return Load(continueGame: false, keepSave: true);
            Assert.AreEqual(PG.Config.startingMoney, PG.Money);
        }

        // ================= ミッション =================

        [UnityTest]
        public IEnumerator Missions_UnlockInOrder()
        {
            yield return Load();
            var ms = PG.Missions;
            Assert.GreaterOrEqual(ms.Count, 8, "ミッションの数");
            foreach (MissionTier tier in System.Enum.GetValues(typeof(MissionTier))) Assert.IsTrue(ms.Any(m => m.tier == tier), $"{MissionData.TierName(tier)} がある");
            Assert.IsTrue(PG.IsUnlocked(PG.FindMission("m01_training")), "最初のミッションは解放済み");
            Assert.IsFalse(PG.IsUnlocked(PG.FindMission("m02_food")), "前のミッションを達成するまで解放されない");
            Assert.IsFalse(SM.CanStart(PG.FindMission("m02_food"), out var reason));
            Assert.IsNotNull(reason);
            Assert.IsFalse(PG.IsUnlocked(PG.FindMission("m04_counterfeit")), "中級はランクも必要");
        }

        [UnityTest]
        public IEnumerator Generator_RespectsMissionTypesAndDifficulty()
        {
            yield return Load();
            var rng = new System.Random(5);
            var weights = new System.Collections.Generic.List<MissionData.TypeWeight> { new MissionData.TypeWeight { type = PassengerType.Unaware, weight = 1f }, new MissionData.TypeWeight { type = PassengerType.Tourist, weight = 1f } };
            for (int i = 0; i < 150; i++)
            {
                var p = PassengerGenerator.Generate(PM.Catalog, rng, null, weights, 1);
                Assert.IsTrue(p.Type == PassengerType.Unaware || p.Type == PassengerType.Tourist, "ミッションで指定したタイプの乗客");
                Assert.LessOrEqual(p.Bag.Template.difficulty, 1, "難易度の上限を守る");
            }
        }

        // ================= 勤務 =================

        [UnityTest]
        public IEnumerator Shift_CompleteEarnsRewardsAndUnlocksNext()
        {
            yield return Load();
            int money0 = PG.Money;
            var m = Quick("m01_training", 3);
            Assert.IsTrue(SM.StartShift(m));
            Assert.IsTrue(SM.OnDuty);
            Time.timeScale = 3f;
            yield return PlayShift(true);
            Time.timeScale = 1f;
            Assert.IsFalse(SM.OnDuty, "全員に対応すると勤務が終わる");
            Assert.AreEqual(GameState.Result, GM.State, "勤務結果画面を出す");
            var ui = Object.FindAnyObjectByType<ShiftResultUI>();
            yield return null;
            Assert.IsTrue(ui.IsOpen);
            var r = SM.LastResult;
            Assert.AreEqual(3, r.Inspected);
            Assert.AreEqual(3, r.Correct);
            Assert.AreEqual(0, r.Missed);
            Assert.IsTrue(r.Cleared, "ミッション達成");
            Assert.IsTrue(r.FirstClear);
            Assert.AreEqual(m.salary + 3 * PG.Config.rewardPerCorrect + m.clearReward + r.PromotionReward, r.TotalMoney);
            Assert.AreEqual(money0 + r.TotalMoney, PG.Money, "報酬がお金に入る");
            Assert.AreEqual(r.Points, PG.Evaluation, "評価ポイントが累計に入る");
            Assert.IsTrue(PG.IsCleared(PG.FindMission("m01_training")));
            Assert.IsTrue(PG.IsUnlocked(PG.FindMission("m02_food")), "次のミッションが解放される");
            Assert.IsTrue(r.Unlocked.Any(x => x.id == "m02_food"));
            StringAssert.Contains("報酬", ui.Text);
            Assert.IsTrue(SaveManager.Exists, "自動でセーブされる");
            Assert.AreEqual(PG.Money, SaveManager.Load().money);
            GM.CloseShiftResult();
            Assert.AreEqual(GameState.Playing, GM.State);

            // もう一度同じミッション（くり返しの報酬は減る）
            int money1 = PG.Money;
            Assert.IsTrue(SM.StartShift(Quick("m01_training", 2)));
            Time.timeScale = 3f;
            yield return PlayShift(true);
            Time.timeScale = 1f;
            var r2 = SM.LastResult;
            Assert.IsFalse(r2.FirstClear);
            Assert.AreEqual(Mathf.RoundToInt(m.clearReward * PG.Config.repeatClearRate), r2.MissionReward);
            Assert.Greater(PG.Money, money1, "勤務を繰り返して報酬を得る");
            Assert.AreEqual(2, PG.Data.shiftsPlayed);
        }

        [UnityTest]
        public IEnumerator Shift_FailsWithMistakesAndTimeLimit()
        {
            yield return Load();
            // 誤った判断ばかり → 未達成
            Assert.IsTrue(SM.StartShift(Quick("m01_training", 3)));
            Time.timeScale = 3f;
            yield return PlayShift(false);
            Time.timeScale = 1f;
            var r = SM.LastResult;
            Assert.IsFalse(r.Cleared, "誤判定が多いと未達成");
            Assert.AreEqual(0, r.MissionReward);
            Assert.AreEqual("D", r.Grade);
            Assert.IsFalse(PG.IsCleared(PG.FindMission("m01_training")));
            Assert.AreEqual(0, PG.Evaluation, "累計評価はマイナスにならない");
            GM.CloseShiftResult();

            // 時間切れ：対応できなかった乗客は未対応として減点
            var m = Quick("m01_training", 3, 2f);
            m.spawnInterval = new Vector2(100f, 100f);
            Assert.IsTrue(SM.StartShift(m));
            yield return WaitUntil(() => !SM.OnDuty, 10f);
            var t = SM.LastResult;
            Assert.IsTrue(t.TimeUp, "制限時間で勤務が終わる");
            Assert.AreEqual(3, t.Unhandled);
            Assert.AreEqual(3 * PG.Config.unhandledPenalty, t.Points);
            Assert.IsFalse(t.Cleared);
        }

        [UnityTest]
        public IEnumerator Promotion_RaisesRankAndPaysReward()
        {
            yield return Load();
            int need = PG.Config.ranks[1].requiredEvaluation;
            PG.Data.evaluation = need - 10;
            int money0 = PG.Money;
            Assert.AreEqual(0, PG.Rank);
            Assert.IsTrue(SM.StartShift(Quick("m01_training", 2)));
            Time.timeScale = 3f;
            yield return PlayShift(true);
            Time.timeScale = 1f;
            var r = SM.LastResult;
            Assert.Greater(r.Points, 10);
            Assert.AreEqual(1, PG.Rank, "昇進する");
            Assert.AreEqual(PG.Config.ranks[1].promotionReward, r.PromotionReward, "昇進報酬");
            Assert.AreEqual(money0 + r.TotalMoney, PG.Money);
            Assert.AreEqual(PG.Config.ranks[1].name, PG.RankName);
        }

        [UnityTest]
        public IEnumerator Terminal_SelectAndStartMission()
        {
            yield return Load();
            yield return DevActions.Use(DevActions.Terminal);
            var ui = Object.FindAnyObjectByType<TerminalUI>();
            Assert.IsTrue(ui.IsOpen);
            Assert.AreEqual(TerminalUI.Tab.Missions, ui.Current);
            yield return null;
            Assert.AreEqual("m01_training", ui.Selected.id, "挑戦できるミッションを最初に選ぶ");
            ui.Select(PG.FindMission("m02_food"));
            Assert.IsFalse(ui.StartSelected(), "未解放のミッションは始められない");
            ui.Select(PG.FindMission("m01_training"));
            Assert.IsTrue(ui.StartSelected());
            Assert.IsTrue(SM.OnDuty);
            Assert.AreEqual(GameState.Playing, GM.State, "端末を閉じて勤務を始める");
            Time.timeScale = 4f;
            yield return WaitUntil(() => PM.ActiveCount > 0, 10f);
            Assert.Greater(PM.ActiveCount, 0, "勤務を始めると乗客が来る");
        }
    }
}
