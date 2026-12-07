using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 初めての勤務（研修）のチュートリアル。マニュアルを使いながら、果物の検査を1件こなすまでを案内する。
    /// 最初の乗客は果物を持った乗客にする（簡単な食品・植物の検査から始める）。
    /// </summary>
    public class TutorialManager : MonoBehaviour
    {
        public static TutorialManager Instance { get; private set; }
        public const string TutorialMission = "m01_training";

        static readonly string[] Steps =
        {
            "Hキーで「税関検査マニュアル」を開いてみましょう。検査の基準がまとめてあります。",
            "左の「食品・農産物」を選び、「生の果物」を開いて、何が問題なのか・検査のポイントを読みましょう。",
            "マニュアルを閉じ（EscかH）、操作卓の電源スイッチで X線装置を起動し、ベルト操作ボタンでベルトを動かしましょう。",
            "乗客が荷物をベルトに置きます。荷物がX線を通ったら、X線モニターをEで見て画像を確認しましょう（丸い橙色の影に注目）。",
            "モニターから離れ、判定待ちの乗客にEで話しかけて、申告書を確認しましょう。困ったら H でマニュアルを開けます。",
            "マニュアルの「持ち込みの判定」と「発見した場合の対応」を参考に、最終判断をしましょう。",
            "よくできました！ マニュアルはいつでも Hキーで開けます。残りの乗客も検査しましょう。",
        };

        int judgedAtStart;
        float doneTimer;

        public bool Active { get; private set; }
        public int Step { get; private set; }
        public int StepCount => Steps.Length;
        public string Text => Active ? Steps[Step] : "";

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var sm = ShiftManager.Instance;
            if (sm != null)
            {
                sm.ShiftStarted += m => { if (m != null && m.id == TutorialMission && ProgressManager.Instance != null && !ProgressManager.Instance.Data.tutorialDone) Begin(); };
                sm.ShiftEnded += r => { if (Active) Finish(); };
            }
        }

        public void Begin()
        {
            Active = true;
            Step = 0;
            judgedAtStart = JudgmentManager.Instance != null ? JudgmentManager.Instance.PlayerCount : 0;
            // 最初の乗客は、申告していない果物を持った乗客
            var pm = PassengerManager.Instance;
            if (pm != null) pm.NextOverride = () => pm.CreateFromTemplate(PassengerType.Unaware, "fruit");
        }

        void Finish()
        {
            Active = false;
            if (ProgressManager.Instance != null) { ProgressManager.Instance.Data.tutorialDone = true; ProgressManager.Instance.Save(); }
        }

        void Update()
        {
            if (!Active) return;
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (Step >= 6)
            {
                doneTimer += Time.unscaledDeltaTime;
                if (doneTimer > 10f) Finish();
                return;
            }
            // 手順を飛ばして先に進んだ場合も、済んだところまで進める（いちばん先の済んだ手順の次へ）
            // ただしマニュアルを読む・装置を動かす（0〜2）は順番どおり
            for (int i = 5; i >= Step; i--)
            {
                if (i != Step && i <= 2) continue;
                if (!Done(i, gm)) continue;
                Step = i + 1;
                doneTimer = 0f;
                AudioManager.Play(Sfx.ScanComplete, 0.6f);
                break;
            }
        }

        bool Done(int step, GameManager gm)
        {
            switch (step)
            {
                case 0: return gm.State == GameState.Manual;
                case 1: return ManualManager.Instance != null && ManualManager.Instance.LastViewed == "fruit";
                case 2: return gm.State != GameState.Manual && gm.XRay != null && gm.XRay.IsOn && gm.Belt != null && gm.Belt.Running;
                case 3:
                    {
                        var mon = gm.FocusOwner as XRayMonitor;
                        var cur = mon != null ? mon.Display.Current : null;
                        return gm.State == GameState.Focus && cur != null && cur.Passenger != null && cur.Scan == ScanState.Complete;
                    }
                case 4: return gm.State == GameState.Talk;
                case 5: return JudgmentManager.Instance != null && JudgmentManager.Instance.PlayerCount > judgedAtStart;
            }
            return false;
        }
    }
}
