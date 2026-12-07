using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>検査機器・データベースからの通知（判断材料。答えそのものではなく、誤検知もある）</summary>
    public struct Advice
    {
        public string Source, Text;
        /// <summary>注意を促す通知（false は参考情報）</summary>
        public bool Warning;
        public override string ToString() => $"［{Source}］{Text}";
    }

    /// <summary>
    /// 検査機器の補助（仕様書 5）。序盤はほとんど何も教えず、機器のレベル・ランク（昇進）が上がると、
    /// 気づきにくい異常や追加で確認すべきことを知らせる。正常な荷物への注意喚起（誤検知）もある。
    /// X線：Lv2 濃度・陰影分析／Lv3 厚み異常検知／Lv4 AI異常領域マーキング／Lv5 高度画像解析。
    /// 書類確認システム（検査員〜）・身体検査機器と検査データベース（主任検査員〜）・顔照合（検査官〜）・重量測定器（二次検査室 Lv2〜 または 検査員〜）。
    /// </summary>
    public static class Advisor
    {
        public static int XRayLevel => EquipmentManager.Instance != null ? EquipmentManager.Instance.Level(EquipmentManager.XRay) : 1;
        static int SecondaryLevel => EquipmentManager.Instance != null ? EquipmentManager.Instance.Level(EquipmentManager.Secondary) : 1;
        public static int Rank => ProgressManager.Instance != null ? ProgressManager.Instance.Rank : 0;
        public static bool HasDocSystem => Rank >= 1;
        public static bool HasDatabase => Rank >= 2;
        public static bool HasBodyScanner => Rank >= 2 || XRayLevel >= 3;
        public static bool HasFaceMatch => Rank >= 3;
        public static bool HasScale => SecondaryLevel >= 2 || Rank >= 1;

        static uint H(string s, int salt) { unchecked { uint h = 2166136261; foreach (char c in s ?? "") h = (h ^ c) * 16777619; return h ^ (uint)(salt * 2654435761); } }

        /// <summary>昇進で解放される機能</summary>
        public static string RankUnlocks(int rank) => rank switch
        {
            1 => "書類確認システム（氏名・期限・出発地の照合）・重量測定器",
            2 => "身体検査機器の通知・検査データベース（過去の事件との照合）",
            3 => "顔照合（旅券の写真と本人）・高度な検査業務",
            4 => "すべての補助機能・作戦の指揮",
            _ => "",
        };

        /// <summary>機能の一覧（端末・CASE FILE に表示）</summary>
        public static string Features()
        {
            var sb = new System.Text.StringBuilder();
            int x = XRayLevel;
            sb.Append($"X線 Lv{x}：{(x >= 2 ? "濃度・陰影分析" : "基本X線検査")}{(x >= 3 ? "／厚み異常検知" : "")}{(x >= 4 ? "／AI異常領域マーキング" : "")}{(x >= 5 ? "／高度画像解析" : "")}\n");
            sb.Append($"書類確認システム：{(HasDocSystem ? "使用可" : "検査員に昇進で解放")}　顔照合：{(HasFaceMatch ? "使用可" : "検査官で解放")}\n");
            sb.Append($"身体検査機器の通知：{(HasBodyScanner ? "使用可" : "主任検査員 または X線Lv3 で解放")}　検査データベース：{(HasDatabase ? "使用可" : "主任検査員で解放")}\n");
            sb.Append($"重量測定器：{(HasScale ? "使用可" : "二次検査室Lv2 または 検査員で解放")}");
            return sb.ToString();
        }

        /// <summary>X線画像の分析（スキャンが済んだ荷物）</summary>
        public static List<Advice> ForXRay(BaggageInstance bag)
        {
            var list = new List<Advice>();
            if (bag == null || bag.Scan != ScanState.Complete) return list;
            int lv = XRayLevel;
            if (lv >= 2)
            {
                for (int i = 0; i < bag.Items.Count; i++)
                {
                    var it = bag.Items[i];
                    if (it.conceal == Concealment.Container && it.host >= 0 && it.host < bag.Items.Count && H(bag.Id, i) % 100 < 85)
                        list.Add(new Advice { Source = "X線・濃度分析", Text = $"{bag.Items[it.host].item.displayName}の内部に、周囲と異なる濃い陰影があります。別角度からの確認・中身の確認を推奨します。", Warning = true });
                    else if (it.conceal == Concealment.None && it.item != null && it.item.container && H(bag.Id, i + 31) % 100 < 12)
                        list.Add(new Advice { Source = "X線・濃度分析", Text = $"{it.item.displayName}に濃い陰影があります（缶詰・電池など、正常な物でも濃く写ることがあります）。", Warning = false });
                }
            }
            if (lv >= 3)
            {
                bool lining = bag.Items.Any(x => x.conceal == Concealment.Lining);
                if ((lining && H(bag.Id, 7) % 100 < 85) || (bag.ReinforcedBottom && H(bag.Id, 9) % 100 < 70))
                    list.Add(new Advice { Source = "X線・厚み検知", Text = "荷物の底面に不自然な厚みがあります。内張り・底の確認を推奨します（補強板などの場合もあります）。", Warning = true });
            }
            if (lv >= 4 && EquipmentManager.Instance != null)
            {
                int n = EquipmentManager.Instance.AnalysisMarks(bag).Count;
                if (n > 0) list.Add(new Advice { Source = "AI異常領域マーキング", Text = $"要注意の領域を {n} か所マーキングしました（X線画面の黄色の枠）。", Warning = true });
            }
            if (lv >= 5)
            {
                bool multi = bag.HasConcealed && (bag.WeightKg - bag.VisibleWeightKg > 0.5f || bag.Passenger != null && bag.Passenger.DocIssue != DocIssue.None);
                list.Add(multi
                    ? new Advice { Source = "高度画像解析", Text = "X線の陰影・重さ・書類の複数の異常が重なっています。追加検査の必要性が高いと判断されます。", Warning = true }
                    : new Advice { Source = "高度画像解析", Text = "大きな異常は見つかりません（見落としの可能性はあります。最後は自分の目で確かめてください）。", Warning = false });
            }
            return list;
        }

        /// <summary>乗客についての通知（書類・身体・データベース・重さ・X線）</summary>
        public static List<Advice> ForPassenger(PassengerData p)
        {
            var list = new List<Advice>();
            if (p == null) return list;
            var pp = p.Passport;
            if (HasDocSystem && pp != null)
            {
                if (p.Boarding != null && p.Boarding.Name != pp.Name)
                    list.Add(new Advice { Source = "書類確認システム", Text = $"旅券と搭乗券の氏名が一致しません（搭乗券：{p.Boarding.Name}）。" + (string.IsNullOrEmpty(pp.FormerName) ? "" : "旅券に旧姓の記載があります。"), Warning = string.IsNullOrEmpty(pp.FormerName) });
                if (Documents.IsExpired(pp)) list.Add(new Advice { Source = "書類確認システム", Text = "旅券の有効期限が切れています。", Warning = true });
                else if ((pp.Expiry - Documents.Today).TotalDays < 90) list.Add(new Advice { Source = "書類確認システム", Text = "旅券の有効期限まで残りわずかです（入国には問題ありません）。", Warning = false });
                if (p.Boarding != null && p.Boarding.From != p.Origin) list.Add(new Advice { Source = "書類確認システム", Text = $"搭乗券の出発地（{p.Boarding.From}）が、申告された出発地（{p.Origin}）と異なります。", Warning = true });
                if (!string.IsNullOrEmpty(p.Transit)) list.Add(new Advice { Source = "書類確認システム", Text = $"{p.Transit}経由の便です（経由便は珍しくありません）。", Warning = false });
                // 申告書と X線の写りの照合（スキャン後。見落とすこともある）
                if (p.Bag != null && p.Bag.Scan == ScanState.Complete && H(p.Id, 5) % 100 < 70)
                    foreach (var g in new[] { DeclareGroup.FoodAnimalPlant, DeclareGroup.CashValuables, DeclareGroup.Prohibited })
                        if (!p.Form.Declared(g) && p.Bag.Items.Any(x => x.item != null && x.conceal == Concealment.None && x.item.Group == g && x.item.IsViolation))
                        { list.Add(new Advice { Source = "書類確認システム", Text = $"申告書の「{DeclarationForm.Question(g)}」は「いいえ」ですが、X線に該当しそうな物が写っています。", Warning = true }); break; }
            }
            if (HasFaceMatch && pp != null && pp.PhotoSeed != p.AppearanceSeed)
                list.Add(new Advice { Source = "顔照合", Text = $"旅券の写真と本人の一致率が低い値です（{35 + H(p.Id, 3) % 20}%）。本人確認を推奨します。", Warning = true });
            if (HasBodyScanner)
            {
                if (p.BodyItems.Count > 0) { p.BodyAlert = true; list.Add(new Advice { Source = "身体検査機器", Text = "身体の一部に通常と異なる影があります。別室で専門職員による確認を推奨します。", Warning = true }); }
                else if (H(p.Id, 11) % 100 < 4) { p.BodyAlert = true; list.Add(new Advice { Source = "身体検査機器", Text = "腹部に反応があります（医療器具・ベルトの金具などによる誤検知のことがあります）。", Warning = true }); }
            }
            if (HasDatabase) list.AddRange(Database(p));
            var bag = p.Bag;
            if (bag != null && HasScale && bag.Scan == ScanState.Complete)
            {
                float diff = bag.WeightKg - bag.VisibleWeightKg;
                if (diff > 0.6f) list.Add(new Advice { Source = "重量測定器", Text = $"荷物の重量（{bag.WeightKg:0.0}kg）が、X線に写った中身からの推定（{bag.VisibleWeightKg:0.0}kg）より {diff:0.0}kg 重くなっています。内容物を再確認してください。", Warning = true });
            }
            if (bag != null) list.AddRange(ForXRay(bag));
            return list;
        }

        /// <summary>検査データベース：過去の事件・押収記録との照合（同じ特徴があるだけでは関与を示さない）</summary>
        public static List<Advice> Database(PassengerData p)
        {
            var list = new List<Advice>();
            var ev = EvidenceManager.Instance;
            if (ev == null) return list;
            bool similar = false;
            if (p.FlightNo == StoryCatalog.NetworkFlight && ev.Has("EV03")) { similar = true; list.Add(new Advice { Source = "検査データベース", Text = $"同じ便（{StoryCatalog.NetworkFlight}）で過去に押収記録があります。便が同じだけでは関与を示しません。", Warning = false }); }
            if (p.Bag != null && p.Bag.TagMark == StoryCatalog.Mark && ev.Has("EV02")) { similar = true; list.Add(new Advice { Source = "検査データベース", Text = $"過去の押収品と同じ印（{StoryCatalog.Mark}）が荷物タグにあります。", Warning = true }); }
            if (p.Transit == StoryCatalog.NetworkHub && ev.Has("EV08")) similar = true;
            if (!string.IsNullOrEmpty(p.Hotel) && p.Hotel.Contains("グランカナル") && ev.Has("EV12")) { similar = true; list.Add(new Advice { Source = "検査データベース", Text = "滞在先が、過去の事件の関係者と同じホテルです。", Warning = false }); }
            if (similar) list.Add(new Advice { Source = "検査データベース", Text = "過去に発生した事件と似た特徴が確認されました。関連情報を確認してください（CASE FILE：C キー）。", Warning = true });
            return list;
        }

        public static string Format(List<Advice> list, int max = 8)
        {
            if (list == null || list.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var a in list.Take(max)) sb.Append($"<color={(a.Warning ? "#FFD060" : "#9FE0FF")}>・［{a.Source}］{a.Text}</color>\n");
            return sb.ToString();
        }
    }
}
