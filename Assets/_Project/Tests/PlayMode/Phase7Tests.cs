using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// Phase 7（品質向上）の完成条件：設定（保存・キー配置）、音・動き・案内が働き、最初から最後まで安定して遊べる。
    /// </summary>
    public class Phase7Tests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static ProgressManager PG => ProgressManager.Instance;
        static ShiftManager SM => ShiftManager.Instance;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
            PassengerManager.SuppressAutoSpawn = true;
            GameSettings.ClearForTest();
            var s = SceneManager.GetSceneByName("Checkpoint");
            if (s.isLoaded)
            {
                var empty = SceneManager.CreateScene("Empty_" + Time.frameCount);
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        static IEnumerator Load(bool begin = true)
        {
            SaveManager.UseInMemory = true;
            SaveManager.Delete();
            GameSettings.ClearForTest();
            PassengerManager.SuppressAutoSpawn = true;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            if (!begin) yield break;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            PG.Data.tutorialDone = true;
            yield return null;
        }

        static bool In(Component c, string canvas) { for (var t = c.transform; t != null; t = t.parent) if (t.name == canvas) return true; return false; }

        static Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsInactive.Include).First(b => b.name == name);

        // ================= 設定 =================

        [UnityTest]
        public IEnumerator Settings_SavedSeparatelyAndRestored()
        {
            yield return Load();
            var s = GameSettings.Data;
            s.mouseSensitivity = 0.3f; s.invertY = true; s.fieldOfView = 85f; s.sfxVolume = 0.4f; s.quality = 0; s.showGuide = false;
            GameSettings.Save();
            SaveManager.Delete();
            GameSettings.Load();
            Assert.AreEqual(0.3f, GameSettings.Data.mouseSensitivity, 1e-4f, "セーブを消しても設定は残る");
            Assert.IsTrue(GameSettings.Data.invertY);
            Assert.AreEqual(85f, GameSettings.Data.fieldOfView, 1e-4f);
            Assert.AreEqual(0, GameSettings.Data.quality);
            Assert.IsFalse(GameSettings.Data.showGuide);
            GameSettings.Data.fieldOfView = 500f; GameSettings.Data.quality = 9; GameSettings.Save();
            Assert.AreEqual(95f, GameSettings.Data.fieldOfView, "範囲外の値は丸める");
            Assert.AreEqual(2, GameSettings.Data.quality);
            GameSettings.ResetToDefault();
            Assert.AreEqual(0.12f, GameSettings.Data.mouseSensitivity, 1e-4f, "初期設定に戻せる");
            Assert.IsFalse(GameSettings.Data.invertY);
        }

        [UnityTest]
        public IEnumerator Settings_MigratedFromOldSave()
        {
            // 以前のセーブ（設定入り）を作ってから、設定ファイルが無い状態で続きから
            yield return Load();
            PG.Data.mouseSensitivity = 0.22f; PG.Data.masterVolume = 0.3f; PG.Data.shiftsPlayed = 1; PG.Save();
            GameSettings.ClearForTest();
            SceneManager.LoadScene("Checkpoint");
            yield return null; yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty(true);
            yield return null;
            Assert.AreEqual(0.22f, GameSettings.Data.mouseSensitivity, 1e-4f, "古いセーブの感度を引き継ぐ");
            Assert.AreEqual(0.3f, GameSettings.Data.masterVolume, 1e-4f);
            Assert.AreEqual(0.3f, AudioListener.volume, 1e-3f, "音量が反映される");
        }

        [UnityTest]
        public IEnumerator Settings_ApplyToCameraAndAudio()
        {
            yield return Load();
            var cam = GM.Player.GetComponentInChildren<Camera>();
            GameSettings.Data.fieldOfView = 90f; GameSettings.Data.masterVolume = 0.5f; GameSettings.Data.quality = 0;
            GameSettings.Save();
            yield return null; yield return null;
            Assert.AreEqual(90f, cam.fieldOfView, 0.5f, "視野角が反映される");
            Assert.AreEqual(0.5f, AudioListener.volume, 1e-3f);
            var sun = GameObject.Find("Sun").GetComponent<Light>();
            Assert.AreEqual(LightShadows.None, sun.shadows, "画質「低」は影を省く");
            GameSettings.Data.quality = 2; GameSettings.Save();
            Assert.AreEqual(LightShadows.Soft, sun.shadows);

            // 上下反転：同じマウスの動きで逆に向く
            var pc = GM.Player.GetComponentInChildren<PlayerCamera>();
            float p0 = pc.Pitch;
            pc.AddLook(new Vector2(0, 10)); float up = pc.Pitch - p0;
            GameSettings.Data.invertY = true; GameSettings.Save();
            float p1 = pc.Pitch;
            pc.AddLook(new Vector2(0, 10)); float inv = pc.Pitch - p1;
            Assert.Less(up * inv, 0f, "上下反転で向きが逆になる");
        }

        [UnityTest]
        public IEnumerator Settings_KeyRebindSwapsConflictsAndUpdatesHints()
        {
            yield return Load();
            Assert.AreEqual("E", GameSettings.KeyName("interact"));
            var ui = Object.FindAnyObjectByType<SettingsUI>();
            ui.ApplyRebind("interact", "<Keyboard>/f");
            Assert.AreEqual("F", GameSettings.KeyName("interact"));
            // 既に使っているキー（Tab＝勤務情報）を選ぶと入れ替える
            string info = GameSettings.PathFor("info");
            ui.ApplyRebind("manual", info);
            Assert.AreEqual(info, GameSettings.PathFor("manual"));
            Assert.AreEqual("<Keyboard>/h", GameSettings.PathFor("info"), "重なった操作には元のキーを入れる");
            StringAssert.Contains("F／左クリック", UIFactory.ControlsText, "操作方法の表示も変わる");
            // 入力の読み取りが新しいキーで作り直される（無効→有効でも例外が出ない）
            var reader = GM.Player.GetComponent<PlayerInputReader>();
            reader.enabled = true; yield return null; reader.enabled = false;
            GameSettings.ResetToDefault();
            Assert.AreEqual("E", GameSettings.KeyName("interact"));
            Assert.AreEqual(0, GameSettings.Data.bindings.Count);
        }

        [UnityTest]
        public IEnumerator Settings_OpenFromTitleAndPause()
        {
            yield return Load(false);
            Assert.AreEqual(GameState.Title, GM.State);
            Object.FindObjectsByType<Button>(FindObjectsInactive.Include).First(b => b.name == "Settings" && !In(b, "PauseCanvas") && !In(b, "SettingsCanvas")).onClick.Invoke();
            Assert.IsTrue(SettingsUI.IsOpenStatic, "タイトルから設定を開ける");
            Find("画質Minus").onClick.Invoke();
            Assert.AreEqual(1, GameSettings.Data.quality);
            Find("上下の視点操作Toggle").onClick.Invoke();
            Assert.IsTrue(GameSettings.Data.invertY);
            Object.FindObjectsByType<Button>(FindObjectsInactive.Include).First(b => b.name == "SettingsClose").onClick.Invoke();
            Assert.IsFalse(SettingsUI.IsOpenStatic);

            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            GM.TogglePause();
            var pauseSettings = Object.FindObjectsByType<Button>(FindObjectsInactive.Include).First(b => b.name == "Settings" && In(b, "PauseCanvas"));
            pauseSettings.onClick.Invoke();
            Assert.IsTrue(SettingsUI.IsOpenStatic, "一時停止メニューから設定を開ける");
            Assert.AreEqual(GameState.Paused, GM.State, "設定中も一時停止のまま");
            SettingsUI.CloseStatic();
            yield return null;
        }

        // ================= 音・動き =================

        [UnityTest]
        public IEnumerator Feel_SoundsAndAnimations()
        {
            yield return Load();
            foreach (Sfx s in new[] { Sfx.Footstep, Sfx.Correct, Sfx.Wrong, Sfx.ShiftEnd, Sfx.Hover, Sfx.Stamp, Sfx.Crowd })
                Assert.IsNotNull(AudioManager.Instance.ClipFor(s), s.ToString());
            Assert.Greater(AudioManager.Instance.ClipFor(Sfx.Correct).length, 0.3f);

            // 話しかけると、乗客がプレイヤーの方を向く
            var p = PM.Spawn(PassengerGenerator.Create(PM.Catalog, PM.Catalog.Find(PassengerType.Tourist), BaggageManager.Instance.Catalog.FindTemplate("tourist"), new System.Random(3)));
            yield return new WaitUntilOrTimeout(() => p.State >= PassengerState.PlacingBag, 20f);
            p.transform.rotation = Quaternion.LookRotation(-(GM.Player.transform.position - p.transform.position).WithY(0));
            GM.OpenTalk(p);
            Assert.AreEqual(GameState.Talk, GM.State);
            { float w = 0f; while (w < 1f) { w += Time.unscaledDeltaTime; yield return null; } }
            var to = (GM.Player.transform.position - p.transform.position).WithY(0).normalized;
            Assert.Greater(Vector3.Dot(p.transform.forward, to), 0.9f, "話しかけた相手の方を向く");
            GM.CloseOverlay();

            // 画面の窓はふわっと現れる
            GM.TogglePause();
            var fade = Object.FindAnyObjectByType<PauseMenuUI>().GetComponentsInChildren<UIFade>().First(f => f.isActiveAndEnabled);
            Assert.Less(fade.GetComponent<CanvasGroup>().alpha, 1f, "開いた直後は透けている");
            float t = 0f; while (t < 0.5f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(1f, fade.GetComponent<CanvasGroup>().alpha, 1e-3f);
            GM.TogglePause();
        }

        // ================= 案内 =================

        [UnityTest]
        public IEnumerator Guide_SuggestsNextStep()
        {
            yield return Load();
            StringAssert.Contains("業務端末", GuideHint.Current(), "勤務前は業務端末へ");
            var m = Object.Instantiate(PG.FindMission("m02_food"));
            m.passengerCount = 2; m.eventRate = 0f; m.forcedEvents.Clear(); m.prerequisites.Clear(); m.requiredRank = 0;
            GM.XRay.SetPower(false); GM.Belt.SetRunning(false);
            SM.StartShift(m);
            StringAssert.Contains("起動", GuideHint.Current(), "装置が止まっていれば起動を案内");
            GM.XRay.SetPower(true);
            PM.Spawn(PassengerGenerator.Create(PM.Catalog, PM.Catalog.Find(PassengerType.Tourist), BaggageManager.Instance.Catalog.FindTemplate("tourist"), new System.Random(3)));
            yield return null;
            StringAssert.Contains("ベルト", GuideHint.Current(), "ベルトが止まっていれば動かすよう案内");
            GM.Belt.SetRunning(true);
            var pass = PM.Passengers.First();
            yield return new WaitUntilOrTimeout(() => pass.Data.Bag.Scan == ScanState.Complete && pass.State == PassengerState.Waiting, 60f);
            StringAssert.Contains("判定待ち", GuideHint.Current());
            GameSettings.Data.showGuide = false; GameSettings.Save();
            Assert.AreEqual("", GuideHint.Current(), "設定で消せる");
        }

        // ================= 描画の負荷 =================

        [UnityTest]
        public IEnumerator Performance_StaticBatchingAndFrameTime()
        {
            yield return Load();
            // 動かない建物はまとめて描画する（エディタのテストでも静的フラグは残る）
            int statics = Object.FindObjectsByType<MeshRenderer>().Count(r => r.gameObject.isStatic);
            Assert.Greater(statics, 100, "建物・備品は静的");
            Assert.IsTrue(Object.FindObjectsByType<Rigidbody>().All(rb => !rb.gameObject.isStatic), "動く物は静的にしない");
            // 乗客が多い状況のフレーム時間（目安：エディタでも 1 フレーム 50ms 未満）
            PassengerManager.SuppressAutoSpawn = false;
            var m = Object.Instantiate(PG.FindMission("m08_rush")); m.passengerCount = 10; m.prerequisites.Clear(); m.requiredRank = 0; m.eventRate = 0f; m.forcedEvents.Clear();
            m.spawnInterval = new Vector2(0.2f, 0.3f);
            SM.StartShift(m);
            float t = 0f; while (t < 6f) { t += Time.unscaledDeltaTime; yield return null; }
            float sum = 0f; int n = 0;
            while (n < 120) { sum += Time.unscaledDeltaTime; n++; yield return null; }
            float ms = sum / n * 1000f;
            Debug.Log($"[AirportSecurity] 平均フレーム時間 {ms:0.0}ms（乗客 {PM.ActiveCount} 人）");
            Assert.Less(ms, 50f);
        }
    }

    static class VecExt { public static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z); }

    class WaitUntilOrTimeout : CustomYieldInstruction
    {
        readonly System.Func<bool> cond; readonly float end;
        public WaitUntilOrTimeout(System.Func<bool> c, float timeout) { cond = c; end = Time.realtimeSinceStartup + timeout; }
        public override bool keepWaiting => !cond() && Time.realtimeSinceStartup < end;
    }
}
