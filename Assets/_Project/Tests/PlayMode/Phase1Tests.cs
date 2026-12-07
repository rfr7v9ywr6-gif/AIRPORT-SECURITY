using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// Phase 1（基本環境）の完成条件：プレイヤーが検査所を自由に移動し、設備を操作できる。
    /// エラーログが出るとテストは失敗する。
    /// </summary>
    public class Phase1Tests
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
        }

        static IEnumerator Load(bool begin = true)
        {
            PassengerManager.SuppressAutoSpawn = true; // 乗客が来ると Phase 1・2 の確認の邪魔になる
            SaveManager.UseInMemory = true; // 本物のセーブデータに書かない
            SaveManager.Delete();
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            // テストから直接操作するため、実際のキー入力は止める
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            if (begin) GM.BeginDuty();
            yield return null;
        }

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.deltaTime; yield return null; }
        }

        // ================= 構成 =================

        [UnityTest]
        public IEnumerator Scene_HasCheckpointEquipment()
        {
            yield return Load();
            Assert.IsNotNull(GM.XRay, "X線装置");
            Assert.IsNotNull(GM.Belt, "ベルト");
            Assert.IsNotNull(GM.Gate, "金属探知ゲート");
            Assert.IsNotNull(GM.SecondaryDoor, "二次検査室のドア");
            Assert.IsNotNull(DevActions.Monitor, "X線モニター");
            Assert.IsNotNull(DevActions.Terminal, "業務端末");
            Assert.IsNotNull(DevActions.SwitchFor(GM.XRay), "X線装置の電源スイッチ");
            Assert.IsNotNull(DevActions.SwitchFor(GM.Gate), "ゲートの電源スイッチ");
            Assert.AreEqual(2, Object.FindObjectsByType<ConveyorButton>().Length, "ベルト操作ボタンは操作卓と荷物置き場の2か所");
            Assert.IsNotNull(AudioManager.Instance, "サウンド");
            int trays = 0;
            foreach (var b in Object.FindObjectsByType<Baggage>()) if (b.IsTray) trays++;
            Assert.AreEqual(L.TrayStartZ.Length, trays, "トレイ");
        }

        [UnityTest]
        public IEnumerator Title_ThenBeginDuty()
        {
            yield return Load(begin: false);
            Assert.AreEqual(GameState.Title, GM.State);
            Assert.IsTrue(Object.FindAnyObjectByType<TitleScreenUI>().IsOpen);
            GM.Player.SetMove(Vector2.up);
            var start = GM.Player.transform.position;
            yield return Wait(0.3f);
            Assert.Less(Vector3.Distance(start, GM.Player.transform.position), 0.05f, "タイトル中は動かない");
            GM.Player.SetMove(Vector2.zero);
            GM.BeginDuty();
            yield return null;
            Assert.AreEqual(GameState.Playing, GM.State);
            Assert.IsFalse(Object.FindAnyObjectByType<TitleScreenUI>().IsOpen);
        }

        // ================= 移動 =================

        [UnityTest]
        public IEnumerator Player_WalksAndLooks()
        {
            yield return Load();
            var start = GM.Player.transform.position;
            GM.Player.View.SetLook(90f, 0f);
            GM.Player.SetMove(Vector2.up);
            yield return Wait(1f);
            GM.Player.SetMove(Vector2.zero);
            var moved = GM.Player.transform.position - start;
            Assert.Greater(moved.x, 1.5f, "向いている方向（東）へ歩く");
            Assert.Less(Mathf.Abs(moved.z), 0.3f);
            Assert.AreEqual(90f, GM.Player.transform.eulerAngles.y, 0.5f, "左右の視点で体が回る");
        }

        [UnityTest]
        public IEnumerator Player_IsBlockedByWallsAndEquipment()
        {
            yield return Load();
            GM.Player.Teleport(new Vector3(-10.5f, 0.05f, -1.0f));
            GM.Player.View.SetLook(-90f, 0f);
            GM.Player.SetMove(Vector2.up);
            yield return Wait(2f);
            Assert.Greater(GM.Player.transform.position.x, -L.HallHalfX, "壁を通り抜けない");
            // X線装置の横から装置へ向かって歩いても通り抜けない
            GM.Player.Teleport(new Vector3(-2.9f, 0.05f, -1.6f));
            GM.Player.View.SetLook(90f, 0f);
            yield return Wait(2f);
            GM.Player.SetMove(Vector2.zero);
            Assert.Less(GM.Player.transform.position.x, L.Lane1X - 0.3f, "ベルト・装置を通り抜けない");
        }

        // ================= インタラクト =================

        [UnityTest]
        public IEnumerator Interaction_ShowsTargetNameAndAction()
        {
            yield return Load();
            yield return DevActions.Face(DevActions.StandFor(GM.SecondaryDoor), GM.SecondaryDoor);
            Assert.AreSame(GM.SecondaryDoor, GM.Interaction.Target as SwingDoor);
            Assert.IsTrue(GM.SecondaryDoor.IsHighlighted, "照準が合うと強調表示");
            yield return null;
            var hud = Object.FindAnyObjectByType<HUDController>();
            Assert.AreEqual("二次検査室のドア", hud.PromptName);
            StringAssert.Contains("開ける", hud.PromptAction);
            // 視線を外すと消える
            GM.Player.View.SetLook(-90f, 0f);
            GM.Interaction.UpdateTarget();
            yield return null;
            Assert.IsNull(GM.Interaction.Target);
            Assert.IsFalse(GM.SecondaryDoor.IsHighlighted);
            Assert.AreEqual("", hud.PromptName);
        }

        [UnityTest]
        public IEnumerator Interaction_DoesNotReachThroughWalls()
        {
            yield return Load();
            // 二次検査室の外（南の壁の外側）から、室内の方向を見ても何も選ばれない
            GM.Player.Teleport(new Vector3(9f, 0.05f, L.RoomZ0 - 0.8f));
            GM.Player.View.LookAt(new Vector3(9f, 1.0f, L.RoomZ0 + 1.0f));
            Physics.SyncTransforms();
            GM.Interaction.UpdateTarget();
            Assert.IsNull(GM.Interaction.Target);
        }

        [UnityTest]
        public IEnumerator Door_OpensAndCloses()
        {
            yield return Load();
            Assert.IsFalse(GM.SecondaryDoor.IsOpen);
            yield return DevActions.Use(GM.SecondaryDoor);
            Assert.IsTrue(GM.SecondaryDoor.IsOpen);
            yield return Wait(1f);
            Assert.Greater(GM.SecondaryDoor.Angle, 80f, "ドアが開く");
            yield return Wait(0.3f);
            GM.Interaction.UpdateTarget();
            yield return DevActions.Use(GM.SecondaryDoor);
            yield return Wait(1f);
            Assert.IsFalse(GM.SecondaryDoor.IsOpen);
            Assert.Less(GM.SecondaryDoor.Angle, 1f, "ドアが閉まる");
        }

        // ================= X線装置・ベルト =================

        [UnityTest]
        public IEnumerator XRayPower_TogglesAndMonitorShowsState()
        {
            yield return Load();
            var monitor = DevActions.Monitor;
            Assert.IsFalse(GM.XRay.IsOn);
            monitor.Refresh();
            StringAssert.Contains("NO SIGNAL", monitor.ScreenText);
            yield return DevActions.Use(DevActions.SwitchFor(GM.XRay));
            Assert.IsTrue(GM.XRay.IsOn, "スイッチで電源が入る");
            monitor.Refresh();
            StringAssert.Contains("READY", monitor.ScreenText);
            yield return Wait(0.3f);
            yield return DevActions.Use(DevActions.SwitchFor(GM.XRay));
            Assert.IsFalse(GM.XRay.IsOn, "もう一度押すと切れる");
        }

        [UnityTest]
        public IEnumerator Belt_NeedsXRayPower()
        {
            yield return Load();
            string refused = null;
            GM.Interaction.Refused += r => refused = r;
            var button = DevActions.DeskBeltButton;
            yield return DevActions.Face(L.OperatorStand, button);
            Assert.AreSame(button, GM.Interaction.Target as ConveyorButton);
            Assert.IsFalse(button.CanInteract(GM.Interaction));
            GM.Interaction.Interact();
            Assert.IsFalse(GM.Belt.Running, "電源が無いとベルトは動かない");
            StringAssert.Contains("電源", refused);
            Assert.IsFalse(GM.Belt.SetRunning(true));

            GM.XRay.SetPower(true);
            yield return Wait(0.3f);
            yield return DevActions.Use(button);
            Assert.IsTrue(GM.Belt.Running);
            GM.XRay.SetPower(false);
            Assert.IsFalse(GM.Belt.Running, "X線装置の電源を切るとベルトも止まる");
        }

        [UnityTest]
        public IEnumerator Belt_CarriesTraysThroughXRayTunnel()
        {
            yield return Load();
            var tray = GameObject.Find("Tray_2").GetComponent<Rigidbody>();
            float z0 = tray.position.z;
            GM.XRay.SetPower(true);
            Assert.IsTrue(GM.Belt.SetRunning(true));
            Time.timeScale = 4f;
            float t = 0f;
            while (t < 20f && GM.XRay.ObjectsInTunnel.Count == 0) { t += Time.deltaTime; yield return null; }
            Assert.Greater(GM.XRay.ObjectsInTunnel.Count, 0, $"トレイがトンネルに入って検出される（トレイの位置 {tray.position}）");
            Assert.IsTrue(GM.XRay.IsScanning);
            Assert.Greater(tray.position.z, z0 + 1f, "トレイが運ばれる");
            Assert.AreEqual(L.Lane1X, tray.position.x, 0.1f, "トレイはベルトから落ちない");
            Assert.Greater(tray.position.y, L.BeltTop - 0.05f);

            // 出口まで運ばれ、台の上で止まる
            t = 0f;
            while (t < 40f && tray.position.z < L.BeltEndZ + 0.2f) { t += Time.deltaTime; yield return null; }
            Assert.Greater(tray.position.z, L.BeltEndZ, "出口の台まで運ばれる");
            Assert.Less(tray.position.z, L.ExitEndZ, "台の端で止まる");
            Assert.Greater(tray.position.y, L.BeltTop - 0.05f, "台から落ちない");

            // 止めると運ばれなくなる
            GM.Belt.SetRunning(false);
            yield return Wait(4f);
            var any = GameObject.Find("Tray_0").GetComponent<Rigidbody>();
            float z1 = any.position.z;
            yield return Wait(4f);
            Assert.AreEqual(z1, any.position.z, 0.02f, "ベルトを止めるとトレイも止まる");
        }

        // ================= ゲート・モニター・端末 =================

        [UnityTest]
        public IEnumerator Gate_DetectsPassageOnlyWhenPowered()
        {
            yield return Load();
            yield return DevActions.WalkThroughGate();
            Assert.AreEqual(0, GM.Gate.PassCount, "電源OFFでは反応しない");
            yield return DevActions.Use(DevActions.SwitchFor(GM.Gate));
            Assert.IsTrue(GM.Gate.IsOn);
            yield return DevActions.WalkThroughGate();
            Assert.Greater(GM.Player.transform.position.z, 0.6f, "ゲートを通り抜けられる");
            Assert.AreEqual(1, GM.Gate.PassCount, "通過を1回検知する");
        }

        [UnityTest]
        public IEnumerator Monitor_FocusMovesCameraAndReturns()
        {
            yield return Load();
            var monitor = DevActions.Monitor;
            var cam = GM.Player.View.transform;
            yield return DevActions.Use(monitor);
            Assert.AreEqual(GameState.Focus, GM.State);
            yield return Wait(1f);
            Assert.Less(Vector3.Distance(cam.position, monitor.ViewPoint.position), 0.02f, "カメラがモニターの前へ移動する");
            GM.Player.SetMove(Vector2.up);
            var p = GM.Player.transform.position;
            yield return Wait(0.3f);
            Assert.Less(Vector3.Distance(p, GM.Player.transform.position), 0.02f, "モニターを見ている間は歩かない");
            GM.Player.SetMove(Vector2.zero);
            GM.ExitFocus();
            Assert.AreEqual(GameState.Playing, GM.State);
            yield return Wait(1f);
            Assert.Less(Vector3.Distance(cam.position, GM.Player.transform.position + Vector3.up * GM.Player.Config.eyeHeight), 0.05f, "元の視点に戻る");
        }

        [UnityTest]
        public IEnumerator Terminal_OpensAndControlsEquipment()
        {
            yield return Load();
            yield return DevActions.Use(DevActions.Terminal);
            Assert.AreEqual(GameState.Terminal, GM.State);
            var ui = Object.FindAnyObjectByType<TerminalUI>();
            Assert.IsTrue(ui.IsOpen);
            // 端末のボタン（設備管理）から操作できる
            ui.Show(TerminalUI.Tab.Equipment);
            var buttons = ui.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            UnityEngine.UI.Button Find(string n) { foreach (var b in buttons) if (b.name == n) return b; return null; }
            Find("手荷物ベルトButton").onClick.Invoke();
            Assert.IsFalse(GM.Belt.Running, "電源が無いと動かない");
            Find("X線検査装置Button").onClick.Invoke();
            Assert.IsTrue(GM.XRay.IsOn);
            Find("手荷物ベルトButton").onClick.Invoke();
            Assert.IsTrue(GM.Belt.Running);
            Find("二次検査室のドアButton").onClick.Invoke();
            Assert.IsTrue(GM.SecondaryDoor.IsOpen);
            Find("Close").onClick.Invoke();
            Assert.AreEqual(GameState.Playing, GM.State);
            Assert.IsFalse(ui.IsOpen);
        }

        // ================= 画面 =================

        [UnityTest]
        public IEnumerator PauseAndInfoPanel()
        {
            yield return Load();
            GM.TogglePause();
            Assert.AreEqual(GameState.Paused, GM.State);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(Object.FindAnyObjectByType<PauseMenuUI>().IsOpen);
            GM.TogglePause();
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(Object.FindAnyObjectByType<PauseMenuUI>().IsOpen);

            GM.ToggleInfo();
            yield return null;
            var info = Object.FindAnyObjectByType<InfoPanelUI>();
            Assert.IsTrue(info.IsOpen);
            StringAssert.Contains("X線検査装置", info.BodyText);
            StringAssert.Contains("操作方法", info.BodyText);
            GM.ToggleInfo();
            yield return null;
            Assert.IsFalse(info.IsOpen);
        }

        [UnityTest]
        public IEnumerator ReturnToTitle_ReloadsCleanly()
        {
            yield return Load();
            GM.XRay.SetPower(true);
            GM.ReturnToTitle();
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.Title, GM.State);
            Assert.IsFalse(GM.XRay.IsOn, "最初の状態に戻る");
        }
    }
}
