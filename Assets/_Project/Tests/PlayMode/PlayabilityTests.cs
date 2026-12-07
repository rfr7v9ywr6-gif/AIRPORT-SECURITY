using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AirportSecurity.Tests
{
    /// <summary>操作性・ゲームテンポ改善（PHASE B・E・F）：移動の速さ、状況に応じたガイド、乗客の様子、対応速度の評価</summary>
    public class PlayabilityTests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;

        [TearDown]
        public void TearDown() { Time.timeScale = 1f; PassengerManager.SuppressAutoSpawn = true; GameSettings.ClearForTest(); }

        static IEnumerator Load()
        {
            SaveManager.UseInMemory = true;
            SaveManager.Delete();
            GameSettings.ClearForTest();
            PassengerManager.SuppressAutoSpawn = true;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            ProgressManager.Instance.Data.tutorialDone = true;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Player_MovesFaster_AndStopsWithoutSliding()
        {
            yield return Load();
            var pc = GM.Player.GetComponent<PlayerController>();
            GM.Player.transform.position = new Vector3(-8.5f, 0.05f, -4.5f);
            GM.Player.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // 東（ひらけた方）へ
            pc.SetMove(Vector2.up);
            yield return new WaitForSeconds(0.5f);
            var a = GM.Player.transform.position;
            yield return new WaitForSeconds(0.5f);
            var b = GM.Player.transform.position;
            float speed = Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z)) / 0.5f;
            Assert.That(speed, Is.EqualTo(4.3f).Within(0.35f), "歩く速さ 4.3 m/秒");
            pc.SetMove(Vector2.zero);
            var stopAt = GM.Player.transform.position;
            yield return new WaitForSeconds(0.4f);
            float slide = Vector3.Distance(stopAt, GM.Player.transform.position);
            Assert.Less(slide, 0.35f, $"止まるときに滑らない（{slide:F2} m）");
        }

        [UnityTest]
        public IEnumerator Guide_ShowsOptionsForWaitingPassenger_CanBeHiddenAndShownAgain()
        {
            yield return Load();
            Assert.IsTrue(ShiftManager.Instance.StartShift(ProgressManager.Instance.FindMission("m01_training")));
            var p = PM.Spawn(PM.Generate());
            p.WarpToWaiting();
            yield return null;
            var opts = GuideHint.Options();
            Assert.That(opts.Count, Is.GreaterThanOrEqualTo(3), "判定待ちの乗客がいるとき、できることを複数示す");
            Assert.IsTrue(opts.Any(o => o.Contains("話しかけて")), string.Join(" / ", opts));
            Assert.IsTrue(opts.Any(o => o.Contains("二次検査")), "荷物を開けて詳しく調べる選択肢");
            Assert.IsNotEmpty(GuideHint.Current());
            GuideHint.CycleMode(); // 1行だけ
            Assert.AreEqual(1, GuideHint.Mode);
            Assert.IsEmpty(GuideHint.Options());
            Assert.IsNotEmpty(GuideHint.Current());
            GuideHint.CycleMode(); // 表示しない
            Assert.AreEqual(2, GuideHint.Mode);
            Assert.IsEmpty(GuideHint.Current());
            // ガイドを消してもゲームは進む（判断できる）
            var r = PM.Resolve(p, Decision.Pass);
            Assert.IsNotNull(r, "ガイドを消しても検査を続けられる");
            GuideHint.CycleMode(); // また詳しく
            Assert.AreEqual(0, GuideHint.Mode);
            Assert.IsTrue(GameSettings.Data.showGuide);
            ShiftManager.Instance.EndShift(false);
        }

        [UnityTest]
        public IEnumerator Passengers_HaveDifferentMoods_AndReactToTheDecision()
        {
            yield return Load();
            var moods = Enumerable.Range(0, 60).Select(i => Passenger.MoodFor(PM.Generate())).Distinct().ToList();
            Assert.GreaterOrEqual(moods.Count, 4, "乗客の様子がいろいろある：" + string.Join(",", moods));
            Assert.IsTrue(ShiftManager.Instance.StartShift(ProgressManager.Instance.FindMission("m01_training")));
            var p = PM.Spawn(PM.Generate());
            p.WarpToWaiting();
            yield return null;
            Assert.AreEqual(Passenger.MoodFor(p.Data), p.Body.Mood);
            PM.Resolve(p, Decision.Pass);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(PassengerState.Leaving, p.State);
            ShiftManager.Instance.EndShift(false);
        }

        [UnityTest]
        public IEnumerator ShiftResult_IncludesResponseSpeed_ThatValuesCarefulCorrectWork()
        {
            yield return Load();
            Assert.IsTrue(ShiftManager.Instance.StartShift(ProgressManager.Instance.FindMission("m01_training")));
            var p = PM.Spawn(PM.Generate());
            p.WarpToWaiting();
            p.Data.ReadyTime = GM.ElapsedOnDuty - 400f; // 時間をかけて慎重に判断した
            var res = PM.Resolve(p, JudgmentManager.Instance.Expected(p.Data) == Disposition.Pass ? Decision.Pass : Decision.Confiscate);
            yield return null;
            var r = ShiftManager.Instance.EndShift(false);
            var speed = r.Ratings.FirstOrDefault(x => x.name == "対応速度");
            Assert.IsNotNull(speed.name, "評価に対応速度がある");
            if (res.Correct) Assert.GreaterOrEqual(speed.score, 70, "正しい判断なら、時間をかけても大きく減点しない");
            Assert.LessOrEqual(speed.score, 100);
            GM.CloseShiftResult();
        }
    }
}
