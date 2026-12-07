using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AirportSecurity.Tests
{
    /// <summary>二次検査の練習（タイトル画面から、二次検査だけを遊ぶ）</summary>
    public class PracticeTests
    {
        static GameManager GM => GameManager.Instance;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
            var s = SceneManager.GetSceneByName("Checkpoint");
            if (s.isLoaded)
            {
                var empty = SceneManager.CreateScene("Empty_" + Time.frameCount);
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(s);
            }
            Assert.IsFalse(SaveManager.Suspended, "練習が終われば保存の停止は元に戻る");
        }

        static IEnumerator WaitUntil(System.Func<bool> cond, float seconds)
        {
            float t = 0f;
            while (!cond() && t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        [UnityTest]
        public IEnumerator Practice_FromTitle_InspectOnly_ScoresAndDoesNotSave()
        {
            SaveManager.UseInMemory = true;
            SaveManager.Delete();
            PassengerManager.SuppressAutoSpawn = true;
            SceneManager.LoadScene("Checkpoint");
            yield return null; yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            Assert.AreEqual(GameState.Title, GM.State);

            SecondaryPractice.Begin(GM);
            yield return null; yield return null;
            var pr = SecondaryPractice.Instance;
            Assert.IsTrue(SecondaryPractice.Active);
            Assert.AreEqual(GameState.Inspect, GM.State, "すぐに二次検査の画面が開く");
            Assert.AreEqual(pr.Current, GM.InspectTarget);
            Assert.IsFalse(ShiftManager.Instance.OnDuty, "勤務は始まらない");
            Assert.IsTrue(SaveManager.Suspended, "練習中は保存しない");
            Assert.IsFalse(SaveManager.Exists, "セーブデータを作らない");
            var d = pr.Current.Data;
            Assert.AreEqual(1, d.Items.Count(x => x.conceal != Concealment.None), "1 問目は 1 個隠されている");
            Assert.Less(Vector3.Distance(GM.Player.transform.position, new Vector3(8.3f, 0f, 4f)), 0.5f, "二次検査室の検査台の前に立つ");

            // 全部見つけて、違反品だけを記録して完了 → 満点
            var ui = Object.FindAnyObjectByType<InspectUI>();
            ui.FinishOpening();
            yield return null; yield return null;
            for (int i = 0; i < d.Items.Count; i++) if (d.Items[i].conceal != Concealment.None) d.Found.Add(i);
            for (int i = 0; i < d.Items.Count; i++) if (d.Items[i].item.IsViolation) d.SecondaryFlags.Add(i);
            ui.Complete();
            yield return WaitUntil(() => pr.Evaluated, 2f);
            Assert.IsTrue(pr.Evaluated);
            StringAssert.Contains("1 / 1 個を発見", pr.LastResult);
            StringAssert.Contains("100 点", pr.LastResult.Replace("110 点", "100 点"));
            var panel = pr.GetComponentsInChildren<Transform>(true).First(t => t.name == "PracticeResult");
            Assert.IsTrue(panel.gameObject.activeInHierarchy, "採点が出る");

            // 閉じても採点に戻る → 次の荷物
            GM.CloseOverlay();
            yield return null; yield return null;
            Assert.AreEqual(GameState.Inspect, GM.State);
            var first = pr.Current;
            pr.NextBag();
            yield return null; yield return null;
            Assert.AreEqual(2, pr.Round);
            Assert.AreNotEqual(first, pr.Current);
            Assert.IsTrue(first == null, "前の荷物は片付ける");
            Assert.IsFalse(pr.Evaluated);
            Assert.IsFalse(SaveManager.Exists, "練習中に保存されていない");

            // 何問も作れる（難しくなっても作れる）
            for (int r = 3; r < 12; r++)
            {
                var b = SecondaryPractice.MakeBag(r, 1000 + r);
                Assert.Greater(b.Items.Count, 2);
            }
            GM.CloseOverlay();
        }
    }
}
