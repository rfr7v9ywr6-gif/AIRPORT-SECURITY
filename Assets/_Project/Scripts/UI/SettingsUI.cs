using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 設定画面（仕様書 16-12）。タイトル画面と一時停止メニューから開く。
    /// 左：マウス・視野角・音量・画質・画面・案内、右：キー配置（「変更」を押してから新しいキーを押す。Esc でやめる）。
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        static SettingsUI instance;
        public static bool IsOpenStatic => instance != null && instance.panel.activeSelf;
        /// <summary>キーの変更で、新しいキーを待っている</summary>
        public static bool IsListening => instance != null && (instance.listening != null || Time.frameCount <= instance.listenEndFrame + 1);
        public static void OpenStatic() { if (instance != null) instance.Open(); }
        public static void CloseStatic() { if (instance != null) instance.Close(); }

        GameObject panel;
        readonly List<(Text value, Func<string> get)> values = new List<(Text, Func<string>)>();
        readonly List<(Text key, Text button, string action)> keyRows = new List<(Text, Text, string)>();
        string listening;
        int listenEndFrame = -10;
        IDisposable listener;
        Text message;

        public bool IsOpen => panel.activeSelf;

        void Awake()
        {
            instance = this;
            var canvas = UIFactory.Canvas(transform, "SettingsCanvas", 50).transform;
            var bg = UIFactory.Stretch(canvas, "Settings").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.8f);
            panel = bg.gameObject;
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", "設定", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1420, 900));
            var w = win.transform;
            float y = -86f;
            void Section(string title, float x) => UIFactory.Label(w, "Head" + title, $"<b>{title}</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(x, y), new Vector2(600, 36), tl).color = UIFactory.Accent;
            void Row(string label, Func<string> get, Action minus, Action plus, string minusText = "－", string plusText = "＋")
            {
                UIFactory.Label(w, label, label, 24, TextAnchor.MiddleLeft, tl, new Vector2(40, y - 26), new Vector2(260, 44), new Vector2(0f, 0.5f));
                var v = UIFactory.Label(w, label + "Value", "", 24, TextAnchor.MiddleCenter, tl, new Vector2(440, y - 26), new Vector2(180, 44), new Vector2(0.5f, 0.5f));
                values.Add((v, get));
                Btn(label + "Minus", minusText, new Vector2(300, y - 4), new Vector2(64, 44), minus);
                Btn(label + "Plus", plusText, new Vector2(536, y - 4), new Vector2(64, 44), plus);
                y -= 58f;
            }
            void Toggle(string label, Func<string> get, Action toggle)
            {
                UIFactory.Label(w, label, label, 24, TextAnchor.MiddleLeft, tl, new Vector2(40, y - 26), new Vector2(260, 44), new Vector2(0f, 0.5f));
                var b = Btn(label + "Toggle", "", new Vector2(300, y - 4), new Vector2(300, 44), toggle);
                values.Add((b.GetComponentInChildren<Text>(), get));
                y -= 58f;
            }
            var s = GameSettings.Data;
            Section("操作", 40); y -= 44f;
            Row("マウス感度", () => $"{GameSettings.Data.mouseSensitivity:0.00}", () => Change(d => d.mouseSensitivity -= 0.02f), () => Change(d => d.mouseSensitivity += 0.02f));
            Toggle("上下の視点操作", () => GameSettings.Data.invertY ? "反転する" : "反転しない", () => Change(d => d.invertY = !d.invertY));
            Row("視野角", () => $"{GameSettings.Data.fieldOfView:0}°", () => Change(d => d.fieldOfView -= 5f), () => Change(d => d.fieldOfView += 5f));
            y -= 10f; Section("音量", 40); y -= 44f;
            Row("全体", () => $"{GameSettings.Data.masterVolume * 100f:0}%", () => Change(d => d.masterVolume = Mathf.Round((d.masterVolume - 0.1f) * 10f) / 10f), () => Change(d => d.masterVolume = Mathf.Round((d.masterVolume + 0.1f) * 10f) / 10f));
            Row("効果音", () => $"{GameSettings.Data.sfxVolume * 100f:0}%", () => Change(d => d.sfxVolume = Mathf.Round((d.sfxVolume - 0.1f) * 10f) / 10f), () => Change(d => d.sfxVolume = Mathf.Round((d.sfxVolume + 0.1f) * 10f) / 10f));
            Row("環境音", () => $"{GameSettings.Data.ambienceVolume * 100f:0}%", () => Change(d => d.ambienceVolume = Mathf.Round((d.ambienceVolume - 0.1f) * 10f) / 10f), () => Change(d => d.ambienceVolume = Mathf.Round((d.ambienceVolume + 0.1f) * 10f) / 10f));
            y -= 10f; Section("画面", 40); y -= 44f;
            Row("画質", () => GameSettings.QualityName(GameSettings.Data.quality), () => Change(d => d.quality--), () => Change(d => d.quality++));
            Toggle("表示", () => GameSettings.Data.fullscreen ? "フルスクリーン" : "ウインドウ", () => Change(d => d.fullscreen = !d.fullscreen));
            Toggle("次にやることの案内", () => GameSettings.Data.showGuide ? "表示する" : "表示しない", () => Change(d => d.showGuide = !d.showGuide));

            // キー配置
            UIFactory.Box(w, "Divider", tl, new Vector2(680, -86), new Vector2(2, 680), new Color(0.3f, 0.45f, 0.6f, 0.5f), tl);
            UIFactory.Label(w, "KeysHead", "<b>キー配置</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(720, -86), new Vector2(600, 36), tl).color = UIFactory.Accent;
            float ky = -140f;
            foreach (var (action, label) in GameSettings.Rebindable)
            {
                var a = action;
                UIFactory.Label(w, "Key_" + a, label, 24, TextAnchor.MiddleLeft, tl, new Vector2(720, ky - 26), new Vector2(280, 44), new Vector2(0f, 0.5f));
                var key = UIFactory.Label(w, "KeyValue_" + a, "", 24, TextAnchor.MiddleCenter, tl, new Vector2(1080, ky - 26), new Vector2(160, 44), new Vector2(0.5f, 0.5f));
                var b = Btn("Rebind_" + a, "変更", new Vector2(1180, ky - 4), new Vector2(180, 44), () => StartRebind(a));
                keyRows.Add((key, b.GetComponentInChildren<Text>(), a));
                ky -= 54f;
            }
            UIFactory.Label(w, "FixedKeys", "固定：マウス＝視点　左クリック＝調べる・操作する　右クリック＝モニターから離れる　Esc＝メニュー・戻る", 19, TextAnchor.UpperLeft, tl, new Vector2(720, ky - 10), new Vector2(660, 60), tl).color = UIFactory.Muted;
            message = UIFactory.Label(w, "Message", "", 22, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(40, 60), new Vector2(760, 40), new Vector2(0f, 0.5f));
            message.color = UIFactory.Gold;
            var reset = Btn("Reset", "初期設定に戻す", new Vector2(0, 0), new Vector2(300, 62), () => { GameSettings.ResetToDefault(); message.text = "初期設定に戻しました"; });
            var rt = reset.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f); rt.anchoredPosition = new Vector2(-350, 30);
            var close = Btn("SettingsClose", "閉じる（Esc）", Vector2.zero, new Vector2(300, 62), Close);
            rt = close.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f); rt.anchoredPosition = new Vector2(-30, 30);
            panel.SetActive(false);
        }

        Button Btn(string name, string label, Vector2 pos, Vector2 size, Action a)
        {
            var b = UIFactory.Button(panel.transform.Find("Window"), name, label, new Vector2(0f, 1f), pos, size, () => { AudioManager.Play(Sfx.UiClick); a(); });
            b.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            b.GetComponentInChildren<Text>().fontSize = 22;
            return b;
        }

        void Change(Action<SettingsData> f)
        {
            f(GameSettings.Data);
            GameSettings.Save();
            message.text = "";
        }

        public void Open() { panel.SetActive(true); message.text = ""; }

        public void Close()
        {
            CancelRebind();
            panel.SetActive(false);
        }

        // ---------- キーの変更 ----------

        public void StartRebind(string action)
        {
            CancelRebind();
            listening = action;
            message.text = "新しいキーを押してください（Esc でやめる）";
            listener = InputSystem.onAnyButtonPress.CallOnce(OnAnyButton);
        }

        void OnAnyButton(InputControl c)
        {
            listener = null;
            if (listening == null) return;
            if (!(c.device is Keyboard)) { message.text = "キーボードのキーを押してください"; StartRebind(listening); return; }
            if (c.path.EndsWith("/escape")) { message.text = "変更をやめました"; listening = null; listenEndFrame = Time.frameCount; return; }
            ApplyRebind(listening, $"<Keyboard>/{c.name}");
        }

        /// <summary>キーを変える（テストからも呼べる）</summary>
        public void ApplyRebind(string action, string path)
        {
            GameSettings.Rebind(action, path);
            message.text = $"「{Label(action)}」を {GameSettings.KeyName(action)} キーにしました";
            listening = null;
        }

        void CancelRebind()
        {
            listener?.Dispose();
            listener = null;
            listening = null;
        }

        static string Label(string action) { foreach (var (a, l) in GameSettings.Rebindable) if (a == action) return l; return action; }

        void Update()
        {
            if (!panel.activeSelf) return;
            foreach (var (v, get) in values) v.text = get();
            foreach (var (key, button, action) in keyRows)
            {
                key.text = listening == action ? "<color=#FFD34D>入力待ち…</color>" : GameSettings.KeyName(action);
                button.text = listening == action ? "やめる" : "変更";
            }
        }

        void OnDestroy() { CancelRebind(); if (instance == this) instance = null; }
    }
}
