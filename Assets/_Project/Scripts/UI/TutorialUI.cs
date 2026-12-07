using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>研修ガイド（チュートリアル）の表示。画面の左下に、いまやることを出す。</summary>
    public class TutorialUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        GameObject panel;
        Text head, body;
        int shownStep = -1;
        float flash;

        public string Text => body.text;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "TutorialCanvas", 45).transform;
            var bl = new Vector2(0f, 0f);
            var box = UIFactory.Box(canvas, "Tutorial", bl, new Vector2(24, 24), new Vector2(820, 150), new Color(0.04f, 0.1f, 0.18f, 0.95f), bl);
            box.gameObject.AddComponent<Outline>().effectColor = UIFactory.Gold;
            panel = box.gameObject;
            head = UIFactory.Label(box.transform, "Head", "", 22, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(20, -12), new Vector2(780, 30), new Vector2(0f, 1f));
            head.color = UIFactory.Gold;
            body = UIFactory.Label(box.transform, "Body", "", 23, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(20, -48), new Vector2(780, 96), new Vector2(0f, 1f));
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.15f;
            panel.SetActive(false);
        }

        void Update()
        {
            var t = TutorialManager.Instance;
            var s = game.State;
            bool show = t != null && t.Active && s != GameState.Title && s != GameState.Paused && s != GameState.Result;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (!show) return;
            if (t.Step != shownStep) { shownStep = t.Step; flash = 1f; }
            flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime);
            head.text = $"研修ガイド（{t.Step + 1}/{t.StepCount}）" + (flash > 0f ? "　<color=#FFFFFF>▶ 次のステップ</color>" : "");
            body.text = t.Text;
        }
    }
}
