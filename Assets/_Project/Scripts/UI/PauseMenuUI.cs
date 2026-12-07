using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>一時停止メニュー（仕様書 16-13）：再開・操作方法・タイトルへ戻る・終了。設定画面は Phase 7 で追加する。</summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        GameObject panel, controls;
        Text controlsText;
        public bool IsOpen => panel != null && panel.activeSelf;

        void Update()
        {
            // キー配置を変えたら操作方法の表示も変える
            if (panel.activeSelf && controlsText != null) controlsText.text = UIFactory.ControlsText;
        }

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "PauseCanvas", 20).transform;
            var bg = UIFactory.Box(canvas, "Pause", Vector2.zero, Vector2.zero, Vector2.zero, new Color(0, 0.02f, 0.05f, 0.75f), null, true);
            var rt = bg.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            panel = bg.gameObject;
            var c = new Vector2(0.5f, 0.5f);
            var win = UIFactory.Window(panel.transform, "Menu", "一時停止", c, new Vector2(-260, 0), new Vector2(480, 470));
            UIFactory.Button(win.transform, "Resume", "再開（Esc）", c, new Vector2(0, 110), new Vector2(400, 70), () => { AudioManager.Play(Sfx.UiClick); game.SetState(GameState.Playing); });
            UIFactory.Button(win.transform, "Controls", "操作方法", c, new Vector2(0, 25), new Vector2(195, 70), () => { AudioManager.Play(Sfx.UiClick); controls.SetActive(!controls.activeSelf); }).GetComponent<RectTransform>().anchoredPosition = new Vector2(-102, 25);
            UIFactory.Button(win.transform, "Manual", "マニュアル", c, new Vector2(102, 25), new Vector2(195, 70), () => { AudioManager.Play(Sfx.UiClick); game.OpenManual(); });
            UIFactory.Button(win.transform, "Title", "タイトルに戻る", c, new Vector2(0, -60), new Vector2(400, 70), () => game.ReturnToTitle());
            UIFactory.Button(win.transform, "Quit", "ゲームを終了", c, new Vector2(0, -145), new Vector2(400, 70), () => game.QuitGame());

            UIFactory.Button(panel.transform, "Settings", "設定（操作・音量・画質・キー配置）", c, new Vector2(-260, -290), new Vector2(480, 64), () => { AudioManager.Play(Sfx.UiClick); SettingsUI.OpenStatic(); });
            var cw = UIFactory.Window(panel.transform, "ControlsWindow", "操作方法", c, new Vector2(330, 0), new Vector2(620, 470));
            var t = controlsText = UIFactory.Label(cw.transform, "Text", UIFactory.ControlsText, 26, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(30, -90), new Vector2(560, 360), new Vector2(0f, 1f));
            t.lineSpacing = 1.3f;
            controls = cw.gameObject;
            controls.SetActive(true);
            panel.SetActive(false);
        }

        void OnEnable() => game.StateChanged += OnState;
        void OnDisable() => game.StateChanged -= OnState;
        void OnState(GameState s) => panel.SetActive(s == GameState.Paused);
    }
}
