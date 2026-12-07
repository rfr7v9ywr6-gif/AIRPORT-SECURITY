using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// タイトル画面（仕様書 16-1）。勤務を始める・操作方法・終了。
    /// セーブデータの「続きから」と新規ゲームの区別は、セーブ機能（Phase 4）を入れるときに追加する。
    /// </summary>
    public class TitleScreenUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        GameObject panel, controls, confirm;
        Button continueButton;
        Text saveInfo;

        public bool IsOpen => panel.activeSelf;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "TitleCanvas", 30).transform;
            var bg = UIFactory.Box(canvas, "Title", Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.01f, 0.03f, 0.06f, 0.55f), null, true);
            var rt = bg.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            panel = bg.gameObject;
            var left = new Vector2(0f, 0.5f);
            UIFactory.Box(panel.transform, "Side", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(760, 2000), new Color(0.02f, 0.05f, 0.1f, 0.85f), left);
            UIFactory.Box(panel.transform, "SideLine", new Vector2(0f, 0.5f), new Vector2(760, 0), new Vector2(4, 2000), UIFactory.Accent, left);
            UIFactory.Label(panel.transform, "Logo", "<b>AIRPORT\nSECURITY</b>", 96, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(90, -120), new Vector2(660, 240), new Vector2(0f, 1f));
            UIFactory.Label(panel.transform, "Sub", "空港 保安検査・税関シミュレーション", 30, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(94, -370), new Vector2(660, 40), new Vector2(0f, 1f)).color = UIFactory.Accent;
            UIFactory.Label(panel.transform, "Terminal", "TERMINAL 1  ·  INTERNATIONAL ARRIVALS  ·  CUSTOMS", 17, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(96, -420), new Vector2(660, 30), new Vector2(0f, 1f)).color = new Color(0.55f, 0.66f, 0.78f, 0.8f);
            var bl = new Vector2(0f, 0.5f);
            continueButton = UIFactory.Button(panel.transform, "Continue", "続きから", bl, new Vector2(94, 60), new Vector2(470, 74), () => { AudioManager.Play(Sfx.UiClick); game.BeginDuty(true); });
            UIFactory.Button(panel.transform, "Start", "はじめから", bl, new Vector2(94, -26), new Vector2(470, 74), () => { AudioManager.Play(Sfx.UiClick); NewGame(); });
            UIFactory.Button(panel.transform, "Practice", "二次検査の練習", bl, new Vector2(94, -112), new Vector2(470, 74), () => { AudioManager.Play(Sfx.UiClick); SecondaryPractice.Begin(game); }); // セーブデータを使わない
            UIFactory.Button(panel.transform, "Controls", "操作方法", bl, new Vector2(94, -198), new Vector2(230, 70), () => { AudioManager.Play(Sfx.UiClick); controls.SetActive(!controls.activeSelf); });
            UIFactory.Button(panel.transform, "Settings", "設定", bl, new Vector2(334, -198), new Vector2(230, 70), () => { AudioManager.Play(Sfx.UiClick); SettingsUI.OpenStatic(); });
            UIFactory.Button(panel.transform, "Quit", "終了", bl, new Vector2(94, -282), new Vector2(470, 70), () => game.QuitGame());
            saveInfo = UIFactory.Label(panel.transform, "SaveInfo", "", 22, TextAnchor.UpperLeft, bl, new Vector2(94, -336), new Vector2(620, 80), new Vector2(0f, 1f));
            saveInfo.color = UIFactory.Muted;
            confirm = UIFactory.Window(panel.transform, "Confirm", "はじめから", new Vector2(0.5f, 0.5f), new Vector2(380, -40), new Vector2(620, 300)).gameObject;
            UIFactory.Label(confirm.transform, "Text", "今のセーブデータを消して、はじめから始めますか？", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(580, 80));
            UIFactory.Button(confirm.transform, "Yes", "はじめから", new Vector2(0.5f, 0f), new Vector2(-150, 50), new Vector2(260, 64), () => { confirm.SetActive(false); game.BeginDuty(false); });
            UIFactory.Button(confirm.transform, "No", "やめる", new Vector2(0.5f, 0f), new Vector2(150, 50), new Vector2(260, 64), () => confirm.SetActive(false));
            confirm.SetActive(false);
            UIFactory.Label(panel.transform, "Version", "Ver.1.1", 22, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(94, 50), new Vector2(600, 30), new Vector2(0f, 0f)).color = UIFactory.Muted;

            var cw = UIFactory.Window(panel.transform, "ControlsWindow", "操作方法", new Vector2(0.5f, 0.5f), new Vector2(380, -40), new Vector2(620, 420));
            var t = UIFactory.Label(cw.transform, "Text", UIFactory.ControlsText, 26, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(30, -90), new Vector2(560, 320), new Vector2(0f, 1f));
            t.lineSpacing = 1.3f;
            controls = cw.gameObject;
            controls.SetActive(false);
        }

        void OnEnable() => game.StateChanged += OnState;
        void OnDisable() => game.StateChanged -= OnState;
        void OnState(GameState s)
        {
            panel.SetActive(s == GameState.Title);
            if (s == GameState.Title) RefreshSave();
        }

        void RefreshSave()
        {
            bool exists = SaveManager.Exists;
            continueButton.interactable = exists;
            continueButton.GetComponent<Image>().color = exists ? UIFactory.ButtonColor : new Color(0.1f, 0.12f, 0.15f);
            var d = exists ? SaveManager.Load() : null;
            saveInfo.text = d == null ? (exists ? SaveManager.LastMessage : "セーブデータはありません") :
                $"セーブ：{d.savedAt}　勤務 {d.shiftsPlayed} 回\n所持金 {d.money:N0} 円　累計評価 {d.evaluation} pt";
        }

        void NewGame()
        {
            if (SaveManager.Exists) confirm.SetActive(true);
            else game.BeginDuty(false);
        }
    }
}
