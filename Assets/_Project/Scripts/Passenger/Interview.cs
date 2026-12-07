using System.Linq;

namespace AirportSecurity
{
    /// <summary>別室での問診の質問（座って落ち着いて聞く）</summary>
    public enum InterviewQuestion { Purpose, Stay, Owner, Contents, History, Documents, Request, Consistency }

    /// <summary>
    /// 別室での問診（STEP 3）。渡航目的・滞在期間・荷物の所有者と中身・渡航歴・書類について詳しく聞き、
    /// 書類や過去の回答との矛盾を見つける。矛盾・緊張・不自然な回答だけでは違反と決めない（判断材料の一つ）。
    /// </summary>
    public static class Interview
    {
        public static readonly InterviewQuestion[] All = (InterviewQuestion[])System.Enum.GetValues(typeof(InterviewQuestion));

        public static string Text(InterviewQuestion q) => q switch
        {
            InterviewQuestion.Purpose => "渡航の目的を詳しく教えてください。",
            InterviewQuestion.Stay => "滞在期間と滞在先を教えてください。",
            InterviewQuestion.Owner => "この荷物はご自身で詰めましたか？",
            InterviewQuestion.Contents => "荷物の中身を一つずつ説明してください。",
            InterviewQuestion.History => "最近の渡航歴と、経由地を教えてください。",
            InterviewQuestion.Documents => "旅券と搭乗券の内容を確認させてください。",
            InterviewQuestion.Request => "誰かに物を運ぶよう頼まれていませんか？",
            InterviewQuestion.Consistency => "これまでの回答と違う点について説明してください。",
            _ => "",
        };

        static string Pick(System.Random rng, params string[] s) => s[rng.Next(s.Length)];

        static void Note(PassengerData p, string finding, bool contradiction)
        {
            if (string.IsNullOrEmpty(finding) || p.Findings.Contains(finding)) return;
            p.Findings.Add(finding);
            if (contradiction) p.Contradictions++;
        }

        /// <summary>質問への回答。分かったこと（矛盾・説明）は Findings に記録する</summary>
        public static string Ask(PassengerData p, InterviewQuestion q, System.Random rng)
        {
            p.Interviewed = true;
            if (p.Case != null && p.Case.Interview.TryGetValue(q, out var scripted))
            {
                if (!string.IsNullOrEmpty(scripted.finding)) Note(p, scripted.finding, scripted.finding.StartsWith("矛盾"));
                return scripted.answer;
            }
            bool smug = p.Honesty == Honesty.Smuggler;
            switch (q)
            {
                case InterviewQuestion.Purpose:
                    return p.Purpose switch
                    {
                        "出張" or "会議への出席" or "商談" => $"{p.Purpose}です。取引先との打ち合わせがあります。",
                        "留学" or "語学研修" or "研究のための渡航" => $"{p.Purpose}です。学校の書類もあります。",
                        "帰国" or "帰省" => "家に帰るところです。",
                        _ => smug ? Pick(rng, $"{p.Purpose}です。……特に予定は決めていません。", $"{p.Purpose}です。") : $"{p.Purpose}です。{Pick(rng, "いくつか回りたい所があります。", "友人とも会う予定です。", "")}",
                    };
                case InterviewQuestion.Stay:
                    {
                        int diff = System.Math.Abs(p.StayDays - p.TicketStayDays);
                        string ans = $"{p.StayDays}日間です。{p.Hotel}に泊まります。";
                        if (diff >= 3) { Note(p, $"矛盾：滞在期間（回答 {p.StayDays}日／復路の航空券は {p.TicketStayDays}日後）", true); return ans; }
                        if (diff >= 1) { Note(p, "曖昧：滞在期間の回答が航空券と少し違う", false); return $"えーと……{p.StayDays}日、くらいです。{p.Hotel}です。"; }
                        return ans;
                    }
                case InterviewQuestion.Owner:
                    if (!p.PackedByOther) return "はい、自分で詰めました。";
                    if (p.AdmitsPackedByOther) { Note(p, "情報：知人から預かった物がある（本人が説明）", false); return "ほとんど自分で詰めましたが、友人へのお土産を一つ預かっています。"; }
                    return smug ? Pick(rng, "……はい、自分で。", "自分で詰めました。……たぶん全部。") : "はい。";
                case InterviewQuestion.Contents:
                    {
                        var bag = p.Bag;
                        if (bag == null) return "特にありません。";
                        var names = bag.Items.Where(x => x.item != null && x.conceal == Concealment.None).Select(x => x.item.displayName).Distinct().Take(5).ToList();
                        string list = string.Join("、", names);
                        return smug && bag.HasConcealed ? $"{list}……それだけです。中は見てもらって構いません。" : $"{list}です。";
                    }
                case InterviewQuestion.History:
                    {
                        string t = string.IsNullOrEmpty(p.Transit) ? "直行便です。" : $"{p.Transit}で乗り継ぎました。";
                        return $"{p.TravelHistory.Replace("半年以内の渡航：", "最近の渡航は")}。今回は{t}";
                    }
                case InterviewQuestion.Documents:
                    switch (p.DocIssue)
                    {
                        case DocIssue.MaidenName: Note(p, "説明あり：搭乗券の名前は旧姓（旅券に旧姓の記載あり）", false); return $"結婚して姓が変わったんです。航空券は旧姓の「{p.Passport.FormerName}」で予約していました。";
                        case DocIssue.Impersonation: Note(p, "要確認：旅券の写真についての説明があいまい", false); return Pick(rng, "私の旅券ですよ。写真は……昔のものなので。", "……写真が古いだけです。");
                        case DocIssue.Expired: Note(p, "書類：旅券の有効期限が切れている（本人は気づいていなかった）", false); return "えっ、期限が切れていましたか？　全然気づきませんでした……。";
                        case DocIssue.ExpiringSoon: return "そろそろ更新しないといけないですね。";
                        default: return "どうぞ。";
                    }
                case InterviewQuestion.Request:
                    if (p.AdmitsPackedByOther) return "友人へのお土産だけです。中身はお菓子だと聞いています。";
                    if (p.PackedByOther && smug) { Note(p, "曖昧：頼まれた物について言葉を濁した", false); return Pick(rng, "……いいえ。誰にも頼まれていません。", "頼まれた物？　……ないです。"); }
                    return "いいえ。";
                case InterviewQuestion.Consistency:
                    if (p.Contradictions == 0) { Note(p, "回答に大きな矛盾は見られない", false); return p.Nervous ? "すみません、緊張していて……。飛行機も苦手なんです。" : "特にありません。"; }
                    return smug ? Pick(rng, "……言い間違えただけです。早く行かせてください。", "覚え違いです。何も問題はありません。") : "すみません、勘違いしていました。";
            }
            return "……";
        }
    }
}
