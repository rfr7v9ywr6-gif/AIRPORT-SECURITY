using System.Linq;

namespace AirportSecurity
{
    public enum Question { Contents, Purpose, Food, CashValuables, Prohibited, Undeclared, Animal }

    /// <summary>
    /// 乗客への質問と回答（仕様書 5-3）。回答は乗客のタイプ・申告の仕方・荷物の中身で変わる。
    /// 回答が事実と一致しないこともある（判断は検査結果・申告内容などの客観的な情報で行う）。
    /// </summary>
    public static class Dialogue
    {
        public static readonly Question[] All = { Question.Contents, Question.Purpose, Question.Food, Question.CashValuables, Question.Prohibited, Question.Undeclared, Question.Animal };

        public static string Text(Question q) => q switch
        {
            Question.Contents => "この荷物の中身は何ですか？",
            Question.Purpose => "渡航の目的は何ですか？",
            Question.Food => "食品や植物を持っていますか？どこで購入しましたか？",
            Question.CashValuables => "多額の現金や高額品は持っていますか？",
            Question.Prohibited => "危険な物や禁止されている物は入っていますか？",
            Question.Undeclared => "申告していない物はありますか？",
            Question.Animal => "動物や動物製品は持っていますか？持ち込みの許可はありますか？",
            _ => "",
        };

        static string First(PassengerData p, DeclareGroup g) => p.ItemsOf(g).Select(i => i.displayName).FirstOrDefault();
        static string Pick(System.Random rng, params string[] lines) => lines[rng.Next(lines.Length)];

        public static string Answer(PassengerData p, Question q, System.Random rng)
        {
            var h = p.Honesty;
            string tail = p.Type == PassengerType.Hurried ? Pick(rng, "　急いでいるので早めにお願いします！", "　乗り継ぎがあるんです。", "") : "";
            switch (q)
            {
                case Question.Contents:
                    {
                        string c = p.Bag.Declaration;
                        string s = p.Type switch
                        {
                            PassengerType.Family => $"{c}です。子どもの物も入っています。",
                            PassengerType.Business => $"{c}です。仕事の物がほとんどです。",
                            PassengerType.Unaware => $"{c}と、ちょっとしたお土産です。",
                            PassengerType.Smuggler => Pick(rng, $"{c}だけですよ。", $"{c}です。普通の荷物です。"),
                            PassengerType.Courier => Pick(rng, $"{c}です。知人に頼まれた物も少し入っています。", $"{c}です。"),
                            PassengerType.Student => $"{c}です。留学の荷物なので多いです。",
                            _ => $"{c}です。",
                        };
                        return s + tail;
                    }
                case Question.Purpose:
                    return $"{p.Purpose}です。{p.Origin}から来ました。" + tail;
                case Question.Food:
                    {
                        var item = First(p, DeclareGroup.FoodAnimalPlant);
                        if (item == null) return Pick(rng, "いいえ、持っていません。", "食べ物は機内で食べてしまいました。");
                        if (p.Form.FoodAnimalPlant) return $"はい、{p.Origin}の市場で買った{item}を持っています。申告書にも書きました。";
                        return h switch
                        {
                            Honesty.Unaware => $"{p.Origin}で買った{item}がありますけど……持ち込んではいけないんですか？",
                            Honesty.Forgetful => $"あっ……そういえば{item}を入れたかもしれません。",
                            _ => Pick(rng, "いいえ、持っていません。", "……いいえ。"),
                        };
                    }
                case Question.CashValuables:
                    {
                        var item = First(p, DeclareGroup.CashValuables);
                        if (item == null) return Pick(rng, "いいえ、持っていません。", "普通の旅費くらいです。");
                        if (p.Form.CashValuables) return $"はい、{item}を持っています。申告済みです。";
                        return h switch
                        {
                            Honesty.Forgetful => $"え、申告が必要だったんですか？　{item}なら持っています。",
                            _ => Pick(rng, "いいえ、持っていません。", "そんな物、持っていませんよ。"),
                        };
                    }
                case Question.Prohibited:
                    {
                        var item = First(p, DeclareGroup.Prohibited);
                        if (item == null) return "いいえ、入っていません。" + tail;
                        if (p.Form.Prohibited) return $"はい、{item}が入っています。申告書にも書きました。";
                        return h switch
                        {
                            Honesty.Unaware => $"{item}なら入っていますけど……だめでしたか？",
                            Honesty.Forgetful => $"あ……{item}を入れたままでした。",
                            _ => Pick(rng, "まさか。入っていません。", "いいえ。……入っていません。"),
                        };
                    }
                case Question.Undeclared:
                    {
                        bool undeclared = p.Bag.Items.Any(x => x.item != null && x.item.IsViolation && !p.IsDeclared(x.item));
                        if (!undeclared) return p.HasViolation ? "いいえ、全部申告しました。" : "いいえ、ありません。";
                        return h switch
                        {
                            Honesty.Unaware => "申告……が必要な物があるんですか？　よく分かりません。",
                            Honesty.Forgetful => "……たぶん無いと思いますが。",
                            _ => Pick(rng, "いいえ、ありません。", "……ないと思います。"),
                        };
                    }
                case Question.Animal:
                    {
                        var animal = p.Bag.Items.Select(x => x.item).FirstOrDefault(i => i != null && (i.id == "turtle" || i.id == "fur" || i.id == "ivory" || i.id == "sausage" || i.id == "jerky" || i.id == "eggs"));
                        if (animal == null) return "いいえ、持っていません。";
                        if (p.IsDeclared(animal)) return $"{animal.displayName}を持っています。申告書に書きました。許可証は……ありません。";
                        return h switch
                        {
                            Honesty.Unaware => $"{animal.displayName}ならありますが、許可が必要なんですか？",
                            Honesty.Forgetful => $"あっ、{animal.displayName}のことを忘れていました。",
                            _ => Pick(rng, "動物？　何のことですか。", "いいえ、持っていません。"),
                        };
                    }
            }
            return "……";
        }
    }
}
