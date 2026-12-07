using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>貨物検査端末の画面：左に貨物の一覧、右に荷主・貨物の申告・検査状況と最終判断。</summary>
    public class CargoUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        GameObject panel;
        Text info, result;
        readonly List<(Button b, Text t)> rows = new List<(Button, Text)>();
        PassengerData selected;

        public bool IsOpen => panel.activeSelf;
        public PassengerData Selected => selected;
        public string InfoText => info.text;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "CargoCanvas", 16).transform;
            var bg = UIFactory.Stretch(canvas, "Cargo").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.7f);
            panel = bg.gameObject;
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", "貨物検査端末 ― 大型貨物検査エリア", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1640, 900));
            var w = win.transform;
            UIFactory.Label(w, "ListHead", "<b>検査待ちの貨物</b>", 26, TextAnchor.UpperLeft, tl, new Vector2(30, -76), new Vector2(500, 36), tl).color = UIFactory.Accent;
            for (int i = 0; i < 8; i++)
            {
                int idx = i;
                var b = UIFactory.Button(w, "Crate" + i, "", tl, new Vector2(30, -122 - i * 64), new Vector2(520, 58), () => Select(idx));
                b.GetComponent<RectTransform>().pivot = tl;
                var t = b.GetComponentInChildren<Text>(); t.fontSize = 21; t.alignment = TextAnchor.MiddleLeft; t.rectTransform.anchoredPosition = new Vector2(14, 0);
                rows.Add((b, t));
            }
            info = UIFactory.Label(w, "Info", "", 23, TextAnchor.UpperLeft, tl, new Vector2(590, -76), new Vector2(620, 700), tl);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.lineSpacing = 1.15f;
            float y = -96f;
            foreach (var d in new[] { Decision.Pass, Decision.AdditionalInspection, Decision.Confiscate, Decision.Security, Decision.Agency })
            {
                var dd = d;
                string label = d == Decision.AdditionalInspection ? "開披検査（中を開けて確認）" : JudgmentManager.Name(d);
                var b = UIFactory.Button(w, "D" + d, label, tl, new Vector2(1240, y), new Vector2(370, 62), () => Decide(dd));
                b.GetComponent<RectTransform>().pivot = tl;
                b.GetComponentInChildren<Text>().fontSize = 23;
                y -= 76f;
            }
            result = UIFactory.Label(w, "Result", "", 21, TextAnchor.UpperLeft, tl, new Vector2(1240, y - 10), new Vector2(370, 300), tl);
            result.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIFactory.Button(w, "Manual", "検査マニュアル（H）", new Vector2(1f, 0f), new Vector2(-350, 26), new Vector2(300, 60), () => game.OpenManual()).GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            UIFactory.Button(w, "Close", "閉じる（Esc）", new Vector2(1f, 0f), new Vector2(-30, 26), new Vector2(300, 60), () => game.CloseOverlay()).GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            panel.SetActive(false);
        }

        List<PassengerData> Waiting => CargoManager.Instance == null ? new List<PassengerData>() : CargoManager.Instance.Crates.Where(c => c.owner.Result == null).Select(c => c.owner).ToList();

        void Select(int i) { var list = Waiting; if (i < list.Count) { selected = list[i]; AudioManager.Play(Sfx.UiClick); } }

        public JudgmentResult Decide(Decision d)
        {
            if (selected == null || CargoManager.Instance == null) return null;
            AudioManager.Play(Sfx.UiClick);
            var r = CargoManager.Instance.Resolve(selected, d);
            if (r != null)
            {
                result.text = $"{(r.Correct ? "<color=#80F29A>正しい判断</color>" : "<color=#FF7060>誤った判断</color>")}（{r.Points:+#;-#;0} pt）\n正しい処理：{RuleSet.Name(r.Expected)}\n<size=19>{r.Summary}</size>";
                selected = null;
            }
            return r;
        }

        public void SelectData(PassengerData p) => selected = p;

        void Update()
        {
            bool show = game.State == GameState.Cargo;
            if (panel.activeSelf != show) { panel.SetActive(show); if (show) result.text = ""; }
            if (!show) return;
            var list = Waiting;
            if (selected == null || !list.Contains(selected)) selected = list.FirstOrDefault();
            for (int i = 0; i < rows.Count; i++)
            {
                var (b, t) = rows[i];
                bool on = i < list.Count;
                b.gameObject.SetActive(on);
                if (!on) continue;
                var p = list[i];
                string scan = p.Bag.Scan == ScanState.Complete ? "<color=#80F29A>スキャン済み</color>" : p.Bag.Scan == ScanState.Partial ? "<color=#FFB060>スキャン中</color>" : "<color=#9FB0C0>未検査</color>";
                t.text = $"{p.Bag.Id}　{p.Name}　{scan}" + (p.Bag.SecondaryDone ? "　開披済み" : "");
                b.GetComponent<Image>().color = p == selected ? new Color(0.15f, 0.42f, 0.65f) : UIFactory.ButtonColor;
            }
            if (selected == null) { info.text = "<color=#7F8C99>検査待ちの貨物はありません。\n大型X線ゲートの電源を入れ、コンベアを動かすと貨物が流れてきます。</color>"; return; }
            var d = selected;
            var sb = new System.Text.StringBuilder();
            sb.Append($"<color=#66D1FF>貨物番号</color>　{d.Bag.Id}（{d.Bag.TypeName}）\n<color=#66D1FF>荷主</color>　{d.Name}\n<color=#66D1FF>積み出し地</color>　{d.Origin}\n<color=#66D1FF>仕向け地</color>　{d.Destination}\n\n");
            sb.Append("<color=#66D1FF><b>貨物の申告</b></color>\n");
            sb.Append($"品名：「{d.Form.Contents}」\n");
            foreach (var g in new[] { DeclareGroup.FoodAnimalPlant, DeclareGroup.CashValuables, DeclareGroup.Prohibited })
                sb.Append($"・{DeclarationForm.Question(g)}：<b>{(d.Form.Declared(g) ? "<color=#FFD060>はい</color>" : "いいえ")}</b>\n");
            sb.Append($"\n<color=#66D1FF>X線検査</color>　{BaggageInstance.ScanName(d.Bag.Scan)}　<color=#66D1FF>開披検査</color>　{(d.Bag.SecondaryDone ? $"完了（記録 {d.Bag.SecondaryFlags.Count} 件）" : "なし")}\n");
            foreach (var a in d.Bag.Advice) sb.Append($"<color=#9FE0FF>・{a}</color>\n");
            sb.Append("\n<size=20><color=#7F8C99>X線画像は隣のモニター（E）で確認できます。</color></size>");
            info.text = sb.ToString();
        }
    }
}
