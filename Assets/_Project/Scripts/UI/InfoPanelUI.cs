using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 勤務情報（Tab、仕様書 3-1）。担当者・勤務場所・勤務時間・設備の状態・操作方法を表示する。
    /// 検査した乗客数や評価などの勤務実績は Phase 4（勤務システム）で追加する。
    /// </summary>
    public class InfoPanelUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        GameObject panel;
        Text body;

        public bool IsOpen => panel.activeSelf;
        public string BodyText => body.text;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "InfoCanvas", 5).transform;
            var win = UIFactory.Window(canvas, "InfoPanel", "勤務情報", new Vector2(1f, 0.5f), new Vector2(-30, 0), new Vector2(580, 980));
            win.rectTransform.pivot = new Vector2(1f, 0.5f);
            win.raycastTarget = false;
            panel = win.gameObject;
            body = UIFactory.Label(panel.transform, "Body", "", 22, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(26, -74), new Vector2(530, 890), new Vector2(0f, 1f));
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.15f;
            panel.SetActive(false);
        }

        void Update()
        {
            bool show = game.InfoVisible && (game.State == GameState.Playing || game.State == GameState.Focus);
            if (panel.activeSelf != show) panel.SetActive(show);
            if (show) body.text = Build(game);
        }

        static string OnOff(bool on, string onText = "稼働中", string offText = "停止") => on ? $"<color=#80F29A>{onText}</color>" : $"<color=#FFB060>{offText}</color>";

        public static string Build(GameManager g)
        {
            int t = Mathf.FloorToInt(g.ElapsedOnDuty);
            var sb = new System.Text.StringBuilder();
            var pg = ProgressManager.Instance;
            var sm = ShiftManager.Instance;
            sb.Append("<color=#66D1FF><b>担当者</b></color>\n");
            if (pg != null) sb.Append($"ランク：{pg.RankName}　累計評価 {pg.Evaluation} pt　所持金 {pg.Money:N0} 円\n");
            sb.Append($"勤務場所：{g.FacilityName}\n");
            if (sm != null && sm.OnDuty)
                sb.Append($"勤務中：{sm.Mission.title}（対応 {sm.Handled}/{sm.Target}" + (sm.TimeLeft >= 0f ? $"・残り {ShiftManager.FormatTime(sm.TimeLeft)}" : "") + "）\n");
            else sb.Append("勤務前：業務端末でミッションを選んで勤務を開始\n");
            sb.Append("<color=#66D1FF><b>設備の状態</b></color>\n");
            if (g.XRay != null) sb.Append($"X線検査装置：{OnOff(g.XRay.IsOn, "電源ON", "電源OFF")}\n");
            if (g.Belt != null) sb.Append($"手荷物ベルト：{OnOff(g.Belt.Running)}\n");
            if (g.Gate != null) sb.Append($"金属探知ゲート：{OnOff(g.Gate.IsOn, "電源ON", "電源OFF")}（通過 {g.Gate.PassCount} 回）\n");
            if (g.SecondaryDoor != null) sb.Append($"二次検査室のドア：{(g.SecondaryDoor.IsOpen ? "開" : "閉")}\n");
            var jm = JudgmentManager.Instance;
            if (jm != null)
            {
                sb.Append("\n<color=#66D1FF><b>検査記録（起動してから）</b></color>\n");
                sb.Append($"対応した乗客：{jm.Log.Count} 人　正しい判断：{jm.CorrectCount} 人\n");
                sb.Append($"違反の発見：{jm.ViolationsFound} 件　見逃し：<color=#FF7060>{jm.MissedCount}</color>　不当な足止め：<color=#FFB060>{jm.WrongfulCount}</color>\n");
                sb.Append($"評価ポイント：<b>{jm.Points:+#;-#;0}</b>\n");
                var pm = PassengerManager.Instance;
                if (pm != null) sb.Append($"検査場にいる乗客：{pm.ActiveCount} 人\n");
            }
            var em = EquipmentManager.Instance;
            if (em != null)
                sb.Append($"\n設備：X線 Lv{em.Level(EquipmentManager.XRay)}　モニター Lv{em.Level(EquipmentManager.Monitor)}　二次検査室 Lv{em.Level(EquipmentManager.Secondary)}　レーン Lv{em.Level(EquipmentManager.Lane)}\n");
            if (pg != null && pg.Data.staff.Count > 0) sb.Append($"人員：{pg.Data.staff.Count} 人（警察犬を含む）\n");
            var bm = BaggageManager.Instance;
            if (bm != null)
            {
                sb.Append("\n<color=#66D1FF><b>荷物</b></color>\n");
                sb.Append($"検査場にある荷物：{bm.Active.Count} 個（上限 {bm.MaxActiveBags}）\n");
                if (g.XRay != null) sb.Append($"X線でスキャンした荷物：{g.XRay.History.Count} 個\n");
                sb.Append($"回収した荷物：{bm.ReturnedCount} 個\n");
                if (g.Interaction != null && g.Interaction.Carry != null && g.Interaction.Carry.IsHolding) sb.Append($"手に持っている物：{g.Interaction.Carry.Held.DisplayName}\n");
            }
            sb.Append("\n<size=19><color=#7F8C99>操作方法は Esc →「操作方法」で確認できます。</color></size>");
            sb.Append("\n<size=19><color=#7F8C99>設備・人員・施設は業務端末で強化できます</color></size>");
            return sb.ToString();
        }
    }
}
