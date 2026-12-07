using UnityEngine;
using UnityEngine.InputSystem;

namespace AirportSecurity
{
    /// <summary>
    /// キーボード・マウスの入力を、キー配置（InputBindings）に従って各機能へ渡す。
    /// ゲームの状態（タイトル・プレイ中・モニター注視・端末・一時停止）ごとに受け付ける操作を変える。
    /// テストなどで直接操作するときは、このコンポーネントを無効にする。
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] InputBindings bindings;
        [SerializeField] PlayerController controller;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField] PlayerInteraction interaction;

        InputAction move, look, dash, interact, inspect, cancel, info, menu, manual, casefile, guide;

        void Awake()
        {
            if (bindings == null) bindings = ScriptableObject.CreateInstance<InputBindings>();
            GameSettings.SetDefaults(bindings);
            Build();
            GameSettings.Changed += Rebuild;
        }

        /// <summary>キー配置（設定で変えたキーを含む）から操作を作る</summary>
        void Build()
        {
            string P(string a) => GameSettings.PathFor(a);
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", P("forward")).With("Down", P("back")).With("Left", P("left")).With("Right", P("right"));
            look = new InputAction("Look", InputActionType.Value, P("look"));
            dash = new InputAction("Dash", InputActionType.Button, P("dash"));
            interact = new InputAction("Interact", InputActionType.Button, P("interact"));
            inspect = new InputAction("Inspect", InputActionType.Button, P("inspect"));
            cancel = new InputAction("Cancel", InputActionType.Button, P("cancel"));
            info = new InputAction("Info", InputActionType.Button, P("info"));
            menu = new InputAction("Menu", InputActionType.Button, P("menu"));
            manual = new InputAction("Manual", InputActionType.Button, P("manual"));
            casefile = new InputAction("CaseFile", InputActionType.Button, P("casefile"));
            guide = new InputAction("Guide", InputActionType.Button, P("guide"));
        }

        void Rebuild()
        {
            if (move == null) return;
            bool on = enabled;
            foreach (var a in All) { a.Disable(); a.Dispose(); }
            Build();
            if (on) foreach (var a in All) a.Enable();
        }

        InputAction[] All => new[] { move, look, dash, interact, inspect, cancel, info, menu, manual, casefile, guide };
        void OnEnable() { foreach (var a in All) a.Enable(); }
        void OnDisable()
        {
            foreach (var a in All) a.Disable();
            // 入力を止めたとき（テスト・自動操作）は、各機能を直接操作できる状態に戻す
            if (controller != null) controller.InputEnabled = true;
            if (playerCamera != null) playerCamera.InputEnabled = true;
            if (interaction != null) interaction.InputEnabled = true;
        }
        void OnDestroy() { GameSettings.Changed -= Rebuild; foreach (var a in All) a.Dispose(); }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            bool esc = menu.WasPressedThisFrame();
            // 設定画面を開いている間は、設定画面が入力を受け持つ
            if (SettingsUI.IsOpenStatic)
            {
                controller.SetMove(Vector2.zero);
                if (esc && !SettingsUI.IsListening) SettingsUI.CloseStatic();
                return;
            }
            bool use = interact.WasPressedThisFrame() || inspect.WasPressedThisFrame();
            bool playing = gm.State == GameState.Playing;
            controller.InputEnabled = playing;
            playerCamera.InputEnabled = playing;
            interaction.InputEnabled = playing;
            if (!playing) { controller.SetMove(Vector2.zero); interaction.ClearTarget(); }

            // H：税関検査マニュアル（検索欄に入力している間は閉じない）
            if (manual.WasPressedThisFrame())
            {
                if (gm.State == GameState.Manual) { if (!ManualUI.IsTyping) gm.CloseManual(); return; }
                if (gm.State != GameState.Title && gm.State != GameState.Result) { gm.OpenManual(); return; }
            }

            // G：ガイドの表示を切り替える（詳しく → 1行 → 表示しない → 詳しく）
            if (guide.WasPressedThisFrame() && !ManualUI.IsTyping && gm.State == GameState.Playing) GuideHint.CycleMode();

            // C：CASE FILE（証拠・連絡）
            if (casefile.WasPressedThisFrame() && !ManualUI.IsTyping)
            {
                if (gm.State == GameState.CaseFile) { gm.CloseCaseFile(); return; }
                if (gm.State != GameState.Title && gm.State != GameState.Result && gm.State != GameState.Ending && gm.State != GameState.Manual) { gm.OpenCaseFile(); return; }
            }

            switch (gm.State)
            {
                case GameState.CaseFile:
                    if (esc) gm.CloseCaseFile();
                    return;
                case GameState.Ending:
                    return;
                case GameState.Manual:
                    if (esc) gm.CloseManual();
                    return;
                case GameState.Focus:
                    if (esc || interact.WasPressedThisFrame() || cancel.WasPressedThisFrame()) gm.ExitFocus();
                    return;
                case GameState.Terminal:
                    if (esc) gm.CloseTerminal();
                    return;
                case GameState.Result:
                    return;
                case GameState.Talk:
                case GameState.Inspect:
                case GameState.Cargo:
                    if (esc) gm.CloseOverlay();
                    return;
                case GameState.Paused:
                    if (esc) gm.SetState(GameState.Playing);
                    return;
                case GameState.Title:
                    return;
            }

            // ---- プレイ中 ----
            if (esc) { gm.SetState(GameState.Paused); return; }
            if (info.WasPressedThisFrame()) gm.ToggleInfo();
            // マウスがゲーム画面に捕まっていない間は、最初のクリックで捕まえる（そのクリックでは操作しない）
            if (!gm.IsCursorCaptured)
            {
                controller.SetMove(Vector2.zero);
                if (use) gm.CaptureCursor();
                return;
            }
            controller.SetMove(move.ReadValue<Vector2>());
            controller.SetDash(dash.IsPressed());
            playerCamera.AddLook(look.ReadValue<Vector2>());
            if (use) interaction.Interact();
        }
    }
}
