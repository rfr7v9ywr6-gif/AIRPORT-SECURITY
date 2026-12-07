using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>勤務結果画面（仕様書 8-3・16-7）：検査人数・発見・見逃し・誤判定・平均検査時間・評価ポイント・報酬・総合評価。</summary>
    public class ShiftResultUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        GameObject panel;
        Text title, grade, left, right, ratings;

        public bool IsOpen => panel.activeSelf;
        public string Text => left.text + "\n" + ratings.text + "\n" + right.text;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "ResultCanvas", 25).transform;
            var bg = UIFactory.Stretch(canvas, "Result").gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0.02f, 0.05f, 0.85f);
            panel = bg.gameObject;
            var c = new Vector2(0.5f, 0.5f);
            var tl = new Vector2(0f, 1f);
            var win = UIFactory.Window(panel.transform, "Window", "勤務結果", c, Vector2.zero, new Vector2(1440, 920));
            var w = win.transform;
            title = UIFactory.Label(w, "Title", "", 34, TextAnchor.UpperLeft, tl, new Vector2(40, -80), new Vector2(1000, 50), tl);
            grade = UIFactory.Label(w, "Grade", "", 150, TextAnchor.MiddleCenter, new Vector2(1f, 1f), new Vector2(-170, -200), new Vector2(260, 200));
            left = UIFactory.Label(w, "Left", "", 23, TextAnchor.UpperLeft, tl, new Vector2(40, -140), new Vector2(580, 330), tl);
            left.lineSpacing = 1.15f;
            ratings = UIFactory.Label(w, "Ratings", "", 20, TextAnchor.UpperLeft, tl, new Vector2(40, -470), new Vector2(580, 340), tl);
            ratings.horizontalOverflow = HorizontalWrapMode.Wrap; ratings.lineSpacing = 1.08f;
            right = UIFactory.Label(w, "Right", "", 23, TextAnchor.UpperLeft, tl, new Vector2(640, -300), new Vector2(760, 470), tl);
            right.lineSpacing = 1.12f;
            right.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIFactory.Button(w, "Close", "業務を続ける", new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(380, 66), () => { AudioManager.Play(Sfx.UiClick); game.CloseShiftResult(); });
            panel.SetActive(false);
        }

        void OnEnable() => game.StateChanged += OnState;
        void OnDisable() => game.StateChanged -= OnState;

        void OnState(GameState s)
        {
            panel.SetActive(s == GameState.Result);
            if (s == GameState.Result && ShiftManager.Instance != null && ShiftManager.Instance.LastResult != null) Show(ShiftManager.Instance.LastResult);
        }

        void Show(ShiftResult r)
        {
            var pg = ProgressManager.Instance;
            title.text = $"{MissionData.TierName(r.Mission.tier)}　{r.Mission.title}　" + (r.Cleared ? "<color=#80F29A>ミッション達成</color>" : "<color=#FF7060>ミッション未達成</color>") + (r.TimeUp ? "　<color=#FFB060>（時間切れ）</color>" : "");
            string gc = r.Grade switch { "S" => "#FFD34D", "A" => "#80F29A", "B" => "#66D1FF", "C" => "#FFB060", _ => "#FF7060" };
            grade.text = $"<color={gc}><b>{r.Grade}</b></color>";
            left.text =
                $"検査した乗客　<b>{r.Inspected}</b> 人" + (r.Unhandled > 0 ? $"（未対応 <color=#FF7060>{r.Unhandled}</color> 人）" : "") + "\n" +
                $"正しい判断　<b>{r.Correct}</b> 人（正答率 {r.Accuracy * 100f:0}%）\n" +
                $"発見した違反　<b>{r.ViolationsFound}</b> 件\n" +
                $"違反品の見逃し　<b><color={(r.Missed > 0 ? "#FF7060" : "#FFFFFF")}>{r.Missed}</color></b> 件\n" +
                $"誤判定　<b>{r.Mistakes}</b> 件（うち不当な足止め {r.Wrongful} 件）\n" +
                $"平均検査時間　<b>{ShiftManager.FormatTime(r.AverageTime)}</b>\n" +
                $"勤務時間　{ShiftManager.FormatTime(r.Duration)}\n" +
                $"獲得評価ポイント　<b>{r.Points:+#;-#;0}</b> pt" + (r.StoryBonus > 0 ? $"（章の完了 +{r.StoryBonus}）" : "");
            var rs = new System.Text.StringBuilder($"<color=#66D1FF><b>勤務評価</b></color>　総合 <b>{r.OverallScore}</b> 点\n");
            foreach (var (name, score, note) in r.Ratings)
            {
                string col = score >= 80 ? "#80F29A" : score >= 50 ? "#FFD060" : "#FF7060";
                rs.Append($"{name}　<color={col}><b>{score}</b></color>　<size=17><color=#9FB0C0>{note}</color></size>\n");
            }
            ratings.text = rs.ToString();
            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#66D1FF><b>報酬</b></color>\n");
            sb.Append($"勤務報酬　{r.Salary:N0} 円\n正しい判断の報酬　{r.CorrectReward:N0} 円\n");
            if (r.MissionReward > 0) sb.Append($"ミッション報酬　{r.MissionReward:N0} 円{(r.FirstClear ? "（初回達成）" : "")}\n");
            if (r.PromotionReward > 0) sb.Append($"昇進報酬　{r.PromotionReward:N0} 円\n");
            if (r.Wages > 0) sb.Append($"人員の給料　<color=#FF9070>−{r.Wages:N0} 円</color>\n");
            sb.Append($"合計　<b><color=#FFD34D>{r.NetMoney:N0} 円</color></b>\n");
            if (r.Events > 0) sb.Append($"イベント：{r.Events} 件（評価 {r.EventPoints:+#;-#;0} pt）\n");
            if (r.Mission.useObjective) sb.Append($"特別な検査目標：{ItemData.CategoryName(r.Mission.objectiveCategory)}を {r.ObjectiveFound}/{r.Mission.objectiveCount} 件発見　{(r.ObjectiveMet ? "<color=#80F29A>達成</color>" : "<color=#FF7060>未達成</color>")}\n");
            if (r.StaffHandled > 0) sb.Append($"第2レーン（一般検査員）：{r.StaffHandled} 人を担当、正しい判断 {r.StaffCorrect} 人\n");
            sb.Append("\n");
            foreach (var n in r.StoryNotes) sb.Append(n + "\n");
            if (pg != null)
            {
                if (r.NewRank > r.OldRank)
                {
                    sb.Append($"<color=#FFD34D>昇進しました！　{pg.Config.RankName(r.OldRank)} → <b>{pg.Config.RankName(r.NewRank)}</b></color>\n");
                    for (int i = r.OldRank + 1; i <= r.NewRank; i++) { var u = Advisor.RankUnlocks(i); if (!string.IsNullOrEmpty(u)) sb.Append($"<color=#80F29A>解放：{u}</color>\n"); }
                }
                foreach (var m in r.Unlocked) sb.Append($"<color=#80F29A>新しいミッションが解放されました：{m.title}</color>\n");
                int next = pg.PointsToNextRank();
                sb.Append($"所持金 {pg.Money:N0} 円　累計評価 {pg.Evaluation} pt\nランク：{pg.RankName}" + (next >= 0 ? $"（次のランクまで {next} pt）" : ""));
            }
            if (!r.Cleared) sb.Append($"\n\n<size=22><color=#9FB0C0>達成条件：正答率 {r.Mission.requiredAccuracy * 100f:0}% 以上・見逃し {r.Mission.maxMissed} 件以下</color></size>");
            sb.Append("\n<size=22><color=#7F8C99>進行状況は自動でセーブしました。</color></size>");
            right.text = sb.ToString();
        }
    }
}
