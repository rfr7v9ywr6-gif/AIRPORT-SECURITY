using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity
{
    /// <summary>
    /// 「次にやること」の案内。勤務の状況から、いまやるべきことを1つだけ選んで出す（設定で消せる）。
    /// 研修ガイドを表示している間は出さない。
    /// </summary>
    public static class GuideHint
    {
        /// <summary>ガイドの表示（0＝詳しく、1＝1行、2＝表示しない）</summary>
        public static int Mode => !GameSettings.Data.showGuide ? 2 : Mathf.Clamp(GameSettings.Data.guideMode, 0, 1);

        /// <summary>G キー：詳しく → 1行 → 表示しない → 詳しく</summary>
        public static void CycleMode()
        {
            int next = (Mode + 1) % 3;
            GameSettings.Data.showGuide = next != 2;
            GameSettings.Data.guideMode = next == 2 ? 0 : next;
            GameSettings.Save();
            GameManager.Instance?.Notify(next == 0 ? "ガイド：詳しく表示（できることの一覧）" : next == 1 ? "ガイド：おすすめを1行だけ表示" : $"ガイド：非表示（{GameSettings.KeyName("guide")} でまた表示できます）");
        }

        /// <summary>
        /// 今の状況で「できること」の一覧（順番は自由。どれを選んでもよい）。ガイドを詳しく表示しているときに出す
        /// </summary>
        public static List<string> Options()
        {
            var list = new List<string>();
            var gm = GameManager.Instance; var sm = ShiftManager.Instance; var pm = PassengerManager.Instance;
            if (gm == null || sm == null || Mode != 0) return list;
            if (TutorialManager.Instance != null && TutorialManager.Instance.Active) return list;
            string k(string a) => GameSettings.KeyName(a);
            if (!sm.OnDuty)
            {
                list.Add("業務端末（西の壁ぎわ）でミッションを選んで勤務を始める");
                list.Add($"{k("manual")}：検査マニュアルで基準を読む");
                list.Add("検査場を歩いて設備を見て回る");
                return list;
            }
            if (sm.Mission.isCargo || pm == null) return list;
            var waiting = pm.Passengers.FirstOrDefault(p => p != null && p.State == PassengerState.Waiting && p.Data.Result == null);
            var sec = pm.Passengers.FirstOrDefault(p => p != null && p.State == PassengerState.SecondaryWaiting && p.Data.Result == null);
            var iv = pm.Passengers.FirstOrDefault(p => p != null && p.State == PassengerState.InInterview && p.Data.Result == null);
            if (sec != null)
            {
                list.Add("二次検査室の検査台で荷物を開け、中身を手に取って回す・拡大する");
                list.Add("X線モニターの画像と、実際の中身を見比べる");
                list.Add($"立ち会っている {sec.Data.Name} さんに話しかけて質問・最終判断");
            }
            else if (iv != null)
            {
                list.Add($"別室の {iv.Data.Name} さんに話しかけて問診する（書類・渡航目的）");
                list.Add($"{k("casefile")}：CASE FILE で証拠や警察からの情報を見直す");
            }
            else if (waiting != null)
            {
                if (waiting.Data.Bag.Scan == ScanState.Complete) list.Add("X線モニターを見て、不審な影がないか探す");
                list.Add($"{waiting.Data.Name} さんに話しかけて、質問・申告書や旅券の確認をする");
                list.Add("気になる点があれば、話しかけて「二次検査（荷物を開ける）」や「別室で問診」を選ぶ");
                list.Add("問題がなければ、そのまま判定する（通す・没収・関係機関へ など）");
            }
            else if (pm.Passengers.Any(p => p != null && p.State < PassengerState.Waiting && p.State != PassengerState.Lane2))
            {
                list.Add("荷物が X 線装置を通る間に、モニターで画像を確認する");
                list.Add("列で待っている乗客の様子を観察する");
            }
            if (pm.QueueCount > 0 && (waiting != null || sec != null || iv != null)) list.Add($"列では {pm.QueueCount} 人が順番を待っています（今の乗客が終わると次の人が進みます）");
            list.Add($"{k("manual")}：検査マニュアル　{k("guide")}：ガイドの表示切り替え");
            return list;
        }
        public static string Current()
        {
            var gm = GameManager.Instance;
            var sm = ShiftManager.Instance;
            if (gm == null || sm == null) return "";
            if (Mode == 2) return "";
            if (SecondaryPractice.Active) return "二次検査の練習中：検査台の荷物を調べると、二次検査の画面に戻ります";
            if (TutorialManager.Instance != null && TutorialManager.Instance.Active) return "";
            var carry = gm.Interaction != null ? gm.Interaction.Carry : null;
            if (!sm.OnDuty) return "業務端末（西の壁ぎわのパソコン）でミッションを選び、勤務を始めましょう";
            var ev = EventManager.Instance;
            if (ev != null && ev.Active.HasValue) return "";
            if (sm.Mission.isCargo)
            {
                var cm = CargoManager.Instance;
                if (cm == null) return "";
                if (!cm.Machine.IsOn) return "大型貨物検査エリアの操作卓で、大型X線ゲートの電源を入れましょう";
                if (!cm.Belt.Running && cm.Crates.Any(c => c.owner.Bag.Scan != ScanState.Complete)) return "コンベア操作ボタンで貨物を流しましょう";
                int ready = cm.Crates.Count(c => c.owner.Result == null && c.owner.Bag.Scan == ScanState.Complete);
                if (ready > 0) return $"スキャン済みの貨物 {ready} 件：モニターで画像を確認し、貨物検査端末で判断しましょう";
                return "次の貨物を待っています";
            }
            if (gm.XRay.Broken) return "X線装置が故障中です。装置の手前の点検パネルで再起動しましょう";
            if (!gm.XRay.IsOn) return "操作卓の電源スイッチで、X線検査装置を起動しましょう";
            var pm = PassengerManager.Instance;
            if (pm == null) return "";
            if (!gm.Belt.Running && pm.Passengers.Any(p => p != null && p.State < PassengerState.Waiting)) return "ベルト操作ボタンでベルトを動かしましょう（乗客が荷物を置けません）";
            if (carry != null && carry.IsHolding)
            {
                var owner = carry.Held.Data != null ? carry.Held.Data.Passenger : null;
                if (owner != null && carry.Held.Data.SecondaryRequested && !carry.Held.Data.SecondaryDone) return "二次検査室（北東）の検査台に荷物を置き、開けて調べましょう";
                return "荷物を置く場所を見て E で置きましょう";
            }
            var sec = pm.Passengers.FirstOrDefault(p => p != null && p.State >= PassengerState.ToSecondary && p.State <= PassengerState.SecondaryWaiting && !p.Data.Bag.SecondaryDone);
            if (sec != null) return sec.BagObject != null && sec.BagObject.OnInspectionTable
                ? $"二次検査室（北東）に入り、検査台の {sec.Data.Name} さんの荷物を開けて調べましょう（本人が立ち会っています）"
                : $"{sec.Data.Name} さんが二次検査室へ向かっています。荷物は係員が検査台へ運びます";
            var done = pm.Passengers.FirstOrDefault(p => p != null && p.State == PassengerState.SecondaryWaiting && p.Data.Bag.SecondaryDone && p.Data.Result == null);
            if (done != null) return $"二次検査が済みました。二次検査室の中の {done.Data.Name} さんに話しかけて最終判断をしましょう";
            var iv = pm.Passengers.FirstOrDefault(p => p != null && p.State == PassengerState.InInterview && p.Data.Result == null);
            if (iv != null) return $"別室（二次検査室の北）で {iv.Data.Name} さんが座って待っています。話しかけて問診しましょう";
            int waiting = pm.Passengers.Count(p => p != null && p.State == PassengerState.Waiting && p.Data.Result == null && p.Data.Bag.Scan == ScanState.Complete);
            if (waiting > 0) return $"判定待ちの乗客 {waiting} 人：X線画像を確認し、話しかけて判断しましょう";
            int trays = Object.FindObjectsByType<Baggage>().Count(b => b.IsTray && !b.IsHeld && b.transform.position.z > L.BeltEndZ - 0.1f);
            if (trays >= 3) return "出口のトレイを回収カートへ戻すと、出口の台が空きます";
            if (pm.Passengers.Any(p => p != null && p.State < PassengerState.Waiting)) return "荷物がX線装置を通るのを待ちましょう（モニターで確認できます）";
            return "乗客の到着を待っています";
        }
    }
}
