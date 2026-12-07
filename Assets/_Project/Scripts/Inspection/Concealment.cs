using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 隠し方（ゲーム用に抽象化した仕掛け。現実の手口の再現ではない）。
    /// Lining＝荷物の構造（底・内張り）、Container＝所持品の中（缶詰・ボトル・電子機器・靴など）、Body＝身体（専門職員の確認が必要）。
    /// </summary>
    public enum Concealment { None, Lining, Container, Body, Shell }

    /// <summary>
    /// 密輸を試みる乗客の違反品を隠す。勤務の難しさに応じて隠す割合を変える。
    /// 正常な乗客にも、判断が難しい特徴（補強板・経由便・緊張・旧姓など）を付ける。
    /// </summary>
    public static class Concealer
    {
        /// <summary>隠せる物（小さく平たい物）</summary>
        static readonly HashSet<string> Payloads = new HashSet<string> { "drugs", "cash", "goldbar", "fakepassport", "seeds", "luxurywatch", "usb_drive", "ledger" };
        public static bool CanHide(ItemData i) => i != null && Payloads.Contains(i.id);
        /// <summary>本体（キャリーバーの収納部・外装の内側）を改造して隠せる荷物</summary>
        public static bool ShellOk(BagType t) => t == BagType.Suitcase || t == BagType.CarryOn;
        public static bool LiningOk(BagType t) => t == BagType.Suitcase || t == BagType.CarryOn || t == BagType.Duffel || t == BagType.Backpack;

        public static string MethodName(Concealment c) => c switch
        {
            Concealment.Lining => "荷物の底・内張り",
            Concealment.Container => "所持品の中",
            Concealment.Body => "身体",
            Concealment.Shell => "キャリーバッグ本体（改造）",
            _ => "そのまま",
        };

        /// <summary>i 番のアイテムを隠す（Container は host 番の中）</summary>
        public static void Hide(BaggageInstance bag, int i, Concealment c, int host = -1)
        {
            var p = bag.Items[i];
            p.conceal = c;
            p.host = host;
            if (c == Concealment.Container && host >= 0) { p.position = bag.Items[host].position; p.rotation = bag.Items[host].rotation; }
            if (c == Concealment.Lining) { var s = bag.SizeCm; p.position = new Vector2(0f, -s.y * 0.08f); p.rotation = 0f; }
            if (c == Concealment.Shell) { var s = bag.SizeCm; p.position = new Vector2(0f, s.y / 2f - 8f); p.rotation = 0f; }
            bag.Items[i] = p;
            bag.InvalidateImage();
        }

        /// <summary>荷物から身体へ移す（荷物には入っていない）</summary>
        public static void MoveToBody(PassengerData pd, int i)
        {
            var bag = pd.Bag;
            pd.BodyItems.Add(bag.Items[i].item);
            bag.Items.RemoveAt(i);
            for (int k = 0; k < bag.Items.Count; k++)
            {
                var q = bag.Items[k];
                if (q.conceal == Concealment.Container && q.host > i) { q.host--; bag.Items[k] = q; }
            }
            bag.InvalidateImage();
        }

        /// <summary>隠せる入れ物（payload より大きい物）を探す</summary>
        public static int FindHost(BaggageInstance bag, int payload, System.Random rng)
        {
            var fp = bag.Items[payload].item.Footprint;
            var options = new List<int>();
            for (int k = 0; k < bag.Items.Count; k++)
            {
                if (k == payload) continue;
                var it = bag.Items[k];
                if (it.item == null || !it.item.container || it.conceal != Concealment.None) continue;
                var hf = it.item.Footprint;
                if (hf.x * hf.y < fp.x * fp.y * 0.25f) continue;
                options.Add(k);
            }
            return options.Count == 0 ? -1 : options[rng.Next(options.Count)];
        }

        static readonly string[] Stickers = { "赤い丸のシール", "青い星のシール", "黒い四角のシール", "黄色いハートのシール", "緑の葉のシール", "白い羽のシール" };
        static readonly string[] Hubs = { "シンガポール", "ドバイ", "香港", "ヘルシンキ", "イスタンブール" };

        /// <summary>
        /// 勤務で来る乗客に、隠匿・書類・渡航情報の特徴を付ける（テストで直接作る乗客には付けない）。
        /// conceal：隠す割合、docs：書類の問題の起きやすさ（0〜1）
        /// </summary>
        public static void Enrich(PassengerData p, System.Random rng, float conceal, float docs, int chapter)
        {
            var bag = p.Bag;
            if (bag == null || p.IsCargo) return;
            // 正常な乗客の判断が難しい特徴
            if (bag.BagType == BagType.Suitcase && rng.NextDouble() < 0.1) bag.ReinforcedBottom = true;
            if (rng.NextDouble() < 0.22) bag.TagMark = Stickers[rng.Next(Stickers.Length)];
            if (string.IsNullOrEmpty(p.Transit) && rng.NextDouble() < 0.18) { p.Transit = Hubs[rng.Next(Hubs.Length)]; if (p.Boarding != null) p.Boarding.Transit = p.Transit; }
            // 物語が進むと、組織と同じ便・経由地を使う「無関係な」乗客も混ざる
            if (chapter >= 2 && rng.NextDouble() < 0.12) Documents.SetFlight(p, StoryCatalog.NetworkFlight, StoryCatalog.NetworkHub);
            if (p.Honesty != Honesty.Smuggler && rng.NextDouble() < 0.12) p.Nervous = true;
            if (p.Honesty != Honesty.Smuggler && rng.NextDouble() < docs * 0.25) Documents.MakeMaidenName(p);

            if (p.Honesty == Honesty.Smuggler)
            {
                p.Nervous = rng.NextDouble() < 0.55;
                if (rng.NextDouble() < 0.45) p.TicketStayDays = Mathf.Max(1, p.StayDays - 3 - rng.Next(5));
                if (rng.NextDouble() < 0.4) p.PackedByOther = true;
                if (rng.NextDouble() < docs * 0.3) Documents.MakeImpersonation(p, rng);
                // 違反品を隠す
                var body = new List<int>();
                for (int i = 0; i < bag.Items.Count; i++)
                {
                    var it = bag.Items[i];
                    if (!CanHide(it.item) || it.conceal != Concealment.None || rng.NextDouble() >= conceal) continue;
                    double r = rng.NextDouble();
                    int host = FindHost(bag, i, rng);
                    if (it.item.id == "drugs" && chapter >= 3 && r < 0.15 && body.Count == 0) body.Add(i);
                    else if (host >= 0 && r < 0.5) Hide(bag, i, Concealment.Container, host);
                    else if (ShellOk(bag.BagType) && r < 0.7 && chapter != 1) Hide(bag, i, Concealment.Shell);
                    else if (LiningOk(bag.BagType)) Hide(bag, i, Concealment.Lining);
                }
                for (int k = body.Count - 1; k >= 0; k--) MoveToBody(p, body[k]);
            }
            else if (p.Honesty == Honesty.Unaware && rng.NextDouble() < docs * 0.1) p.DocIssue = DocIssue.Expired;
            if (p.Honesty != Honesty.Smuggler && rng.NextDouble() < 0.1) { p.PackedByOther = true; p.AdmitsPackedByOther = true; }
        }
    }
}
