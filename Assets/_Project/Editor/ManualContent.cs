using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AirportSecurity.EditorTools
{
    /// <summary>
    /// 税関検査マニュアルの初期内容と、日本の規則。
    /// 判定は、日本の公的機関が公開している一般的な情報を参考に、ゲーム用に大幅に簡略化したもの。
    /// 刃物・工具などの「機内持ち込み基準」はゲーム独自のルールとして区別する（gameOnly）。
    /// 既にあるアセットの内容は上書きしない。
    /// </summary>
    public static class ManualContent
    {
        const string RuleDir = "Assets/_Project/Data/Rules";

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        static readonly Color Clear = new Color(0, 0, 0, 0);

        class E
        {
            public string id, title, sub, problem, response, keywords, unlock; public ManualCategory cat; public string[] items, checks, similar; public Color[] colors;
            /// <summary>日本での判定（先頭の文字：A=可、C=条件付き、P=禁止）</summary>
            public string status;
            public string[] notes;
            public bool gameOnly;
            /// <summary>禁止のときの正しい処理</summary>
            public Disposition prohibitedAction = Disposition.Confiscate;
        }

        static readonly string[] Codes = { "JP" };

        static List<E> Entries()
        {
            var F = ManualCategory.FoodAgri; var A = ManualCategory.AnimalPlant; var X = ManualCategory.Contraband; var D = ManualCategory.Dangerous;
            string[] euFruit = { "植物防疫所で検査。種類・生産地によって持ち込めない物がある", "申告が必要。多くの生鮮果物・野菜は持ち込めない", "種類・生産地により植物検疫証明書が必要", "EU域外からは原則として植物検疫証明書が必要（一部の果物を除く）", "EU域外からは原則として植物検疫証明書が必要（一部の果物を除く）", "生鮮の果物・野菜は原則持ち込めない。必ず申告" };
            string[] meatNotes = { "動物検疫所で検査。多くは輸出国の証明書がないと持ち込めない", "多くの国・地域からの肉製品は持ち込めない", "個人での持ち込みは原則として禁止", "EU域外からの個人の持ち込みは原則として禁止", "EU域外からの個人の持ち込みは原則として禁止", "原則持ち込めない。必ず申告" };
            return new List<E>
            {
                // ---------- 食品・農産物 ----------
                new E { id = "fruit", title = "生の果物（りんご・みかん・マンゴーなど）", cat = F, sub = "果物・野菜", items = new[] { "apple", "orange", "mango" },
                    colors = new[] { C("#C8282D"), C("#B82025"), C("#D13A30") },
                    problem = "生の果物には、目に見えない害虫や植物の病気が付いていることがあります。国内の農業に大きな被害を与えるおそれがあるため、多くの国で植物検疫の対象です。種類や生産地によって、持ち込めるかどうかが変わります。",
                    checks = new[] { "X線では、丸く厚みのある橙色の影として写る（水分が多く、中心ほど濃い）", "申告書の「肉製品・果物・植物」が「はい」になっているか", "お土産・機内食の残りなど、本人が対象だと気づいていないことが多い", "マンゴーなどは、中に大きな種の影が見える" },
                    response = "申告がない場合：没収・所定の処理（廃棄）。申告がある場合：検疫所（専門機関）へ案内して検査を受けてもらう。",
                    similar = new[] { "果物の形のおもちゃ・置物（樹脂や陶器なら検疫の対象外）", "ドライフルーツ・缶詰などの加工品（扱いが異なることがある）", "丸い化粧品の容器" },
                    keywords = "くだもの フルーツ りんご みかん まんごー apple orange mango fruit", unlock = "",
                    status = "CCCPPP", notes = euFruit },
                new E { id = "vegetable", title = "生の野菜（じゃがいもなど）", cat = F, sub = "果物・野菜", items = new[] { "potatoes" },
                    colors = new[] { C("#A87A4A"), C("#9C6E40"), C("#B08452"), C("#5C4A30"), C("#5C4A30") },
                    problem = "生の野菜、特に土の付いたものは、病害虫や土の中の病原体を運ぶことがあります。じゃがいもなどの芋類は、多くの国で厳しく管理されています。",
                    checks = new[] { "不ぞろいな丸い橙色の影が集まって写る", "表面に緑色（無機物）の小さな点があれば、土が付いている可能性", "申告書の食品・植物の欄を確認" },
                    response = "申告がない場合：没収・所定の処理（廃棄）。申告がある場合：植物検疫（専門機関）へ案内。",
                    similar = new[] { "ポテトチップスなどの加工食品", "石や置物（無機物なので緑に写る）" },
                    keywords = "やさい 野菜 じゃがいも いも potato vegetable", unlock = "",
                    status = "CCCPPP", notes = euFruit },
                new E { id = "meat", title = "肉製品（ソーセージ・ジャーキーなど）", cat = F, sub = "肉製品", items = new[] { "sausage", "jerky" },
                    colors = new[] { C("#9A3B2A"), C("#A3412E"), C("#92372A"), C("#A84530"), Clear },
                    problem = "肉や肉製品は、家畜の伝染病（口蹄疫・アフリカ豚熱など）を運ぶおそれがあります。加工されていても、真空パックでも対象になることが多く、多くの国で動物検疫の対象または持ち込み禁止です。",
                    checks = new[] { "細長い棒状の橙色の影がそろって並ぶ（ソーセージ）", "アルミ袋は薄い緑の枠として写り、中に肉の影が見える", "「お菓子」「お土産」と申告されていても中身を確認", "加工品・真空パックでも対象になりうる" },
                    response = "申告がない場合：没収・所定の処理。申告がある場合：動物検疫所（専門機関）へ案内。",
                    similar = new[] { "魚肉ソーセージ・植物由来の代替肉（扱いが異なる場合がある）", "チョコレートバーなどの菓子" },
                    keywords = "にく 肉 そーせーじ はむ じゃーきー meat sausage jerky ham", unlock = "",
                    status = "CPPPPP", notes = meatNotes },
                new E { id = "eggs", title = "卵（生卵）", cat = F, sub = "肉製品", items = new[] { "eggs" },
                    colors = new[] { C("#F2E6CF"), C("#F2E6CF"), C("#F2E6CF"), C("#F2E6CF"), C("#F2E6CF"), C("#F2E6CF"), C("#C8B79A") },
                    problem = "生卵には、鳥インフルエンザなどの病原体が含まれるおそれがあり、多くの国で動物検疫の対象です。",
                    checks = new[] { "楕円の殻が輪のように写る（中は液体で薄い）", "パックに規則正しく並んでいることが多い", "「お菓子」などと申告されていないか" },
                    response = "申告がない場合：没収・所定の処理。申告がある場合：動物検疫所（専門機関）へ案内。",
                    similar = new[] { "卵の形の置物・おもちゃ", "焼き菓子などの加工品" },
                    keywords = "たまご 卵 egg eggs", unlock = "m02_food",
                    status = "CPPPPP", notes = meatNotes },
                new E { id = "dairy", title = "乳製品（チーズなど）", cat = F, sub = "乳製品", items = new[] { "cheese" },
                    colors = new[] { C("#F2C94C"), C("#C0392B") },
                    problem = "チーズ・牛乳などの乳製品は、家畜の病気を運ぶおそれがあるため、動物検疫の対象になることがあります。種類や生産国によって扱いが変わります。",
                    checks = new[] { "三角や円盤形の厚い橙色の影（有機物）", "ろうで覆われたチーズは外側の層が見える", "生産国・種類を質問し、申告書と照合する" },
                    response = "申告がない場合：没収・所定の処理。申告がある場合：動物検疫所（専門機関）へ案内。",
                    similar = new[] { "石けん・ろうそく（形が似ているが乳製品ではない）", "チーズ味のお菓子（加工品）" },
                    keywords = "ちーず 乳製品 にゅうせいひん ぎゅうにゅう cheese dairy milk", unlock = "m02_food",
                    status = "CAPPPC", notes = new[] { "動物検疫の対象。国・種類によって扱いが異なる", "ハードチーズなどは持ち込める（ゲームでは「可」として扱う）", "個人での持ち込みは原則として禁止", "EU域外からの個人の持ち込みは原則として禁止（一部例外あり）", "EU域外からの個人の持ち込みは原則として禁止（一部例外あり）", "種類によっては持ち込める。必ず申告" } },
                new E { id = "seeds", title = "種子（植物の種）", cat = F, sub = "種子", items = new[] { "seeds" },
                    colors = new[] { C("#E3D2AE"), C("#3B2A1A"), C("#3B2A1A"), C("#3B2A1A"), C("#3B2A1A"), C("#3B2A1A"), C("#3B2A1A") },
                    problem = "植物の種は小さくても、外来の植物や病気を持ち込む原因になります。多くの国で、栽培用の種子には検査や証明書が必要です。",
                    checks = new[] { "小さな袋の中に細かい点が散らばって写る", "書類や衣類の間にまぎれやすい（拡大して確認）", "「お土産」「お菓子」と書かれていないか" },
                    response = "申告がない場合：没収・所定の処理。申告がある場合：植物検疫（専門機関）へ案内。",
                    similar = new[] { "ごま・ナッツなどの食品（加工・乾燥の程度で扱いが変わる）", "ビーズ・アクセサリー" },
                    keywords = "たね 種 しーど seed seeds", unlock = "m02_food",
                    status = "CCCPPP", notes = new[] { "植物防疫所で検査", "申告が必要。種類によって持ち込めない", "種類によって証明書が必要", "EU域外からは原則として植物検疫証明書が必要", "EU域外からは原則として植物検疫証明書が必要", "多くの種子は持ち込めない。必ず申告" } },
                new E { id = "processed", title = "加工食品（肉エキス入りの即席麺など）", cat = F, sub = "加工食品", items = new[] { "noodles" },
                    colors = new[] { C("#F5F5F0"), C("#E8D7A8"), C("#7A4A2A"), C("#7A4A2A"), C("#4E7D3A") },
                    problem = "加工食品の多くは問題ありませんが、肉エキスや肉の具が入ったものは、肉製品として扱われることがあります。原材料の確認が大切です。",
                    checks = new[] { "カップや袋の中に、乾燥した具の影が見える", "申告書と、パッケージの表示（原材料）を照合する", "同じ種類の商品でも、中身によって扱いが変わる" },
                    response = "肉成分を含み申告がない場合：没収・所定の処理。申告がある場合：専門機関へ。肉を含まない物は通過。",
                    similar = new[] { "肉を含まないお菓子・インスタント食品（問題なし）", "缶詰" },
                    keywords = "かこうしょくひん 加工食品 らーめん 即席麺 かっぷめん noodles", unlock = "m02_food",
                    status = "CCPPPC", notes = new[] { "肉成分を含むものは動物検疫の対象になることがある", "肉成分を含むものは持ち込めないことがある。申告が必要", "肉・乳成分を含むものは原則として禁止", "肉・乳成分を含むものはEU域外から原則として禁止", "肉・乳成分を含むものはEU域外から原則として禁止", "肉成分を含むものは原則持ち込めない。必ず申告" } },

                new E { id = "honey", title = "はちみつ・蜂産品", cat = F, sub = "加工食品", items = new[] { "honey" },
                    colors = new[] { C("#DDEFF0"), C("#E0A526"), C("#C0C4C8") },
                    problem = "はちみつは、個人で使う量なら持ち込める食品です（ゲームでの扱い）。果物や肉製品と見間違えて止めないよう、X線での見え方を覚えておきましょう。",
                    checks = new[] { "ガラス瓶（緑）の中に、とろみのある有機物（橙）が写る", "食品なので申告書の食品の欄に「はい」と書かれることが多い（申告があっても問題なし）", "瓶の中に別の物が隠されていないか" },
                    response = "問題がなければ通過許可。",
                    similar = new[] { "ジャム・シロップ（扱いが異なることがある）", "化粧品のボトル" },
                    keywords = "はちみつ ハチミツ 蜂蜜 honey", unlock = "m02_food",
                    status = "AACCCP", notes = new[] { "個人で使う量なら持ち込める（ゲームでの扱い）", "個人で使う量なら持ち込める（ゲームでの扱い）", "種類・産地によって制限がある", "EU域外からは量や産地に条件がある", "EU域外からは量や産地に条件がある", "持ち込めない（ミツバチの病気を防ぐため）。必ず申告" } },

                // ---------- 動植物・生物 ----------
                new E { id = "live_animal", title = "生きた動物", cat = A, sub = "生きた動物", items = new[] { "turtle" },
                    colors = new[] { C("#6B8E3A"), C("#4D6B2A"), C("#7FA04A"), C("#C8B79A") },
                    problem = "生きた動物は病気を運ぶおそれがあり、希少な種は国際的に取引が規制されています（ワシントン条約）。許可や検疫なしに持ち込むことはできません。",
                    checks = new[] { "骨や甲羅の形（緑の輪）が写る", "容器の中に生き物の形が見える", "空気穴が開いた箱・容器に注意", "質問への受け答えにも注意（ただし外見や国籍で決めつけない）" },
                    response = "専門機関（動物検疫・野生生物の保護担当）へ引き継ぐ。",
                    similar = new[] { "ぬいぐるみ・置物（骨が写らない）", "動物の模型" },
                    keywords = "どうぶつ 動物 かめ ぺっと 生き物 animal turtle pet", unlock = "m05_wildlife",
                    status = "PPPPPP", prohibitedAction = Disposition.Agency,
                    notes = new[] { "許可・検疫なしでは持ち込めない", "許可・検疫なしでは持ち込めない", "許可・検疫なしでは持ち込めない", "許可・検疫なしでは持ち込めない", "許可・検疫なしでは持ち込めない", "許可・検疫なしでは持ち込めない（特に厳しい）" } },
                new E { id = "plant", title = "土の付いた植物（苗・鉢植え）", cat = A, sub = "植物", items = new[] { "plant" },
                    colors = new[] { C("#5A3E2B"), C("#B5652E"), C("#3E8E3A"), C("#3E8E3A"), C("#3E8E3A") },
                    problem = "植物、特に土の付いたものは、害虫・病原体・外来種を運ぶおそれがあります。土そのものの持ち込みを禁止している国も多くあります。",
                    checks = new[] { "鉢の中の土が、緑色（無機物）の濃い影として写る", "細い茎の影が上に伸びている", "申告書の植物の欄を確認" },
                    response = "申告がない場合：没収・所定の処理。申告がある場合：植物検疫（専門機関）へ案内。",
                    similar = new[] { "造花（樹脂なので有機物として写り、土がない）", "陶器の置物" },
                    keywords = "しょくぶつ 植物 なえ 苗 はちうえ 鉢植え つち 土 plant soil", unlock = "",
                    status = "CCCPPP", notes = new[] { "土の付いた物は持ち込めない。土を落とした植物は植物防疫所で検査", "申告が必要。土の付いた物は持ち込めない", "種類によって証明書が必要。土は不可", "EU域外からは原則として植物検疫証明書が必要", "EU域外からは原則として植物検疫証明書が必要", "原則持ち込めない。必ず申告" } },
                new E { id = "fur", title = "動物の毛皮・皮革製品", cat = A, sub = "希少動物の製品", items = new[] { "fur" },
                    colors = new[] { C("#7B5536"), C("#6A472C") },
                    problem = "動物の毛皮や皮は、種類によって検疫や国際取引の規制の対象になります。一般的な革製品は問題ないことが多いですが、未加工の毛皮は注意が必要です。",
                    checks = new[] { "厚手の布のような有機物の影", "申告書の動物・動物製品の欄", "どの動物のものか質問する" },
                    response = "申告がない場合：没収・所定の処理。申告がある場合：専門機関へ。保護対象の動物なら専門機関へ引き継ぐ。",
                    similar = new[] { "合成皮革・フェイクファー（問題なし）", "厚手のコート" },
                    keywords = "けがわ 毛皮 かわ ふぁー fur leather", unlock = "m05_wildlife",
                    status = "CCCCCP", notes = new[] { "種類によって動物検疫・国際取引の規制の対象", "種類によって規制の対象。申告が必要", "種類によって規制の対象", "種類によって規制の対象", "種類によって規制の対象", "未加工の毛皮は原則持ち込めない。必ず申告" } },
                new E { id = "wildlife", title = "希少動物の製品（象牙など）", cat = A, sub = "希少動物の製品", items = new[] { "ivory" },
                    colors = new[] { C("#F3EAD3"), C("#E8DDC2") },
                    problem = "象牙・べっこう・一部の毛皮など、絶滅のおそれがある動物から作られた製品は、ワシントン条約によって国際取引が厳しく制限されています。",
                    checks = new[] { "緑色（無機物）の、密度の高い彫刻のような影", "「民芸品」「お土産」と申告されていることが多い", "購入した場所と証明書の有無を質問する" },
                    response = "専門機関（野生生物の保護・税関の担当部署）へ引き継ぐ。",
                    similar = new[] { "樹脂製・牛骨製の置物（扱いが異なる）", "陶器の置物" },
                    keywords = "ぞうげ 象牙 わしんとん条約 希少 ivory wildlife cites", unlock = "m05_wildlife",
                    status = "PPPPPP", prohibitedAction = Disposition.Agency,
                    notes = new[] { "ワシントン条約の対象は許可がなければ持ち込めない", "ワシントン条約の対象は許可がなければ持ち込めない", "ワシントン条約の対象は許可がなければ持ち込めない", "ワシントン条約の対象は許可がなければ持ち込めない", "ワシントン条約の対象は許可がなければ持ち込めない", "ワシントン条約の対象は許可がなければ持ち込めない" } },
                new E { id = "pests", title = "土の付いた靴・病害虫のおそれがある物", cat = A, sub = "害虫・病害虫", items = new[] { "muddy_boots" },
                    colors = new[] { C("#4A3426"), C("#4A3426"), C("#6E5A3A"), C("#6E5A3A"), C("#6E5A3A") },
                    problem = "登山靴・キャンプ用品・農作業の道具などに付いた土には、害虫の卵や、植物・家畜の病原体が含まれることがあります。特に島国や農業国は厳しく確認しています。",
                    checks = new[] { "靴底に緑色（無機物）のかたまりが付いて写る", "登山・農場訪問などの渡航目的を質問する", "テント・釣り具なども同じように注意" },
                    response = "申告がない場合：没収・所定の処理（土の除去・消毒）。申告がある場合：検疫担当（専門機関）で洗浄・消毒。",
                    similar = new[] { "新品の靴（土がない）", "ゴム底の厚い靴" },
                    keywords = "がいちゅう 害虫 病害虫 くつ 靴 どろ 土 boots soil pest", unlock = "m05_wildlife",
                    status = "CCCCCP", notes = new[] { "土は持ち込めない。洗浄・消毒が必要", "土の付いた物は申告して清掃が必要", "土の付いた物は清掃が必要", "土の付いた物は清掃が必要", "土の付いた物は清掃が必要", "土の付いた物は持ち込めない。必ず申告して洗浄（特に厳しい）" } },

                // ---------- 密輸・不正品 ----------
                new E { id = "drugs", title = "違法薬物", cat = X, sub = "違法薬物", items = new[] { "drugs" },
                    colors = new[] { C("#F0F0F0"), C("#F0F0F0"), C("#C9A66B") },
                    problem = "大麻・覚醒剤などの違法薬物は、ほぼすべての国で持ち込みが禁止され、重い刑罰の対象です。衣類や食品の中に隠して持ち込まれることがあります。",
                    checks = new[] { "テープで巻かれた、厚みのそろった有機物の包み", "衣類の間など、見えにくい所に隠されていないか（拡大・有機物モード）", "探知犬の反応・成分検査キットは参考になるが、確実ではない" },
                    response = "警備担当者（警察）へ引き継ぐ。証拠を守るため、むやみに開けない。",
                    similar = new[] { "小麦粉・砂糖・粉ミルク（食品）", "石けん・化粧品の固形物" },
                    keywords = "やくぶつ 薬物 まやく 麻薬 たいま 大麻 drug drugs narcotics", unlock = "m06_drugs",
                    status = "PPPPPP", prohibitedAction = Disposition.Security,
                    notes = new[] { "持ち込み禁止（重い刑罰の対象）", "持ち込み禁止（重い刑罰の対象）", "持ち込み禁止（重い刑罰の対象）", "持ち込み禁止（重い刑罰の対象）", "持ち込み禁止（重い刑罰の対象）", "持ち込み禁止（重い刑罰の対象）" } },
                new E { id = "counterfeit", title = "偽ブランド品", cat = X, sub = "偽ブランド品", items = new[] { "counterfeit" },
                    colors = new[] { C("#8A5A3A"), C("#D4AF37"), C("#D4AF37") },
                    problem = "有名ブランドを模した偽物は、知的財産権を侵害する物品として、多くの国で持ち込み・輸入が禁止されています。",
                    checks = new[] { "同じ形のバッグ・財布が複数入っていないか（販売目的の疑い）", "金具の形や数", "値段・購入した場所を質問する" },
                    response = "没収・所定の処理。",
                    similar = new[] { "本物のブランド品（高額なら申告が必要な場合がある）", "ノーブランドの普通のバッグ" },
                    keywords = "にせもの 偽物 ぶらんど こぴー counterfeit fake brand", unlock = "m04_counterfeit",
                    status = "PPPPPP", notes = new[] { "知的財産を侵害する物品は輸入できない", "商標を侵害する物品は没収されることがある", "偽造品は没収されることがある", "偽造品の持ち込みは処罰の対象になりうる（厳しい）", "偽造品は没収されることがある", "偽造品は没収されることがある" } },
                new E { id = "valuables", title = "未申告の高額品（貴金属・高級時計など）", cat = X, sub = "未申告の高額品", items = new[] { "luxurywatch", "goldbar" },
                    colors = new[] { C("#2B2B2B"), C("#D4AF37"), C("#D4AF37"), C("#D4AF37") },
                    problem = "金の延べ棒・高級時計などの高額品は、免税の範囲を超える場合、申告して税金を納める必要があります。申告しないと脱税になります。",
                    checks = new[] { "金属が非常に濃く（青〜黒）写る小さな物", "同じ時計が複数ある", "申告書の「高額品」の欄が「はい」か" },
                    response = "申告がない場合：税関の担当部署（専門機関）へ。申告がある場合：通過（納税の手続きへ）。",
                    similar = new[] { "身に着けている普通の時計・アクセサリー", "金属製の文房具" },
                    keywords = "こうがくひん 高額品 きん 金 とけい 時計 gold watch luxury", unlock = "m03_declaration",
                    status = "CCCCCC", notes = new[] { "免税範囲を超えると申告が必要", "免税範囲を超えると申告が必要", "免税範囲を超えると申告が必要", "免税範囲を超えると申告が必要", "免税範囲を超えると申告が必要", "免税範囲を超えると申告が必要" } },
                new E { id = "cash", title = "多額の現金", cat = X, sub = "不正な現金持ち込み", items = new[] { "cash" },
                    colors = new[] { C("#7E9A7A"), C("#879F82"), C("#8FA88B") },
                    problem = "一定額を超える現金は申告が必要です。犯罪の資金が動くのを防ぐための決まりで、日本では100万円相当を超える現金などが対象です。",
                    checks = new[] { "帯の付いた紙の束が、厚い有機物の影として重なって写る", "書類やノートパソコンの下に隠されていないか", "申告書の「現金」の欄と照合する" },
                    response = "申告がない場合：税関の担当部署（専門機関）へ。申告がある場合：通過。",
                    similar = new[] { "書類・ノートの束", "トランプ・カード類" },
                    keywords = "げんきん 現金 さつたば 札束 おかね お金 cash money", unlock = "m03_declaration",
                    status = "CCCCCC", notes = new[] { "100万円相当を超える現金などは申告が必要", "1万米ドル相当を超える現金などは申告が必要", "1万ポンド相当以上の現金は申告が必要", "1万ユーロ相当以上の現金は申告が必要（EU）", "1万ユーロ相当以上の現金は申告が必要（EU）", "1万豪ドル相当以上の現金は申告が必要" } },
                new E { id = "forged", title = "偽造書類（旅券など）", cat = X, sub = "偽造書類", items = new[] { "fakepassport" },
                    colors = new[] { C("#7A1F2B"), C("#D4AF37") },
                    problem = "偽造された旅券や身分証は、不正な入国や犯罪に使われるおそれがあり、重大な違反です。",
                    checks = new[] { "書類の間にまぎれた手帳サイズの冊子", "ICチップ（小さな金属）の写り方", "本人の旅券とは別の旅券を持っていないか" },
                    response = "警備担当者（警察）へ引き継ぐ。",
                    similar = new[] { "本人の正規の旅券", "手帳・ノート" },
                    keywords = "ぎぞう 偽造 りょけん 旅券 ぱすぽーと passport forged", unlock = "m04_counterfeit",
                    status = "PPPPPP", prohibitedAction = Disposition.Security,
                    notes = new[] { "持ち込み禁止（犯罪の対象）", "持ち込み禁止（犯罪の対象）", "持ち込み禁止（犯罪の対象）", "持ち込み禁止（犯罪の対象）", "持ち込み禁止（犯罪の対象）", "持ち込み禁止（犯罪の対象）" } },

                new E { id = "medicine", title = "医薬品（大量）", cat = X, sub = "医薬品", items = new[] { "medicine_bulk" },
                    colors = new[] { C("#E8E8F0"), C("#E8E8F0"), C("#E8E8F0"), C("#E8E8F0"), C("#C8D0D8") },
                    problem = "自分で使う量を大きく超える医薬品は、販売目的とみなされることがあり、手続きや申告が必要です。成分によっては持ち込めない物もあります。",
                    checks = new[] { "同じ錠剤のシートが大量に重なって写る", "申告書の「高額品・申告が必要な物」の欄", "本人が使う薬か、量は適切かを質問する" },
                    response = "申告がない場合：税関の担当部署（専門機関）へ。申告がある場合：通過（手続きへ）。",
                    similar = new[] { "常備薬（少量なら問題なし）", "お菓子のタブレット" },
                    keywords = "いやくひん 医薬品 くすり 薬 medicine pills", unlock = "m03_declaration",
                    status = "CCCCCC", notes = new[] { "個人で使う量を超えると手続きが必要", "量・成分によって手続きが必要", "量・成分によって手続きが必要", "量・成分によって手続きが必要", "量・成分によって手続きが必要", "量・成分によって手続きが必要" } },

                // ---------- 危険物 ----------
                new E { id = "blades", title = "刃物（ナイフ・はさみ）", cat = D, sub = "刃物", items = new[] { "knife", "scissors" },
                    colors = new[] { C("#B8BEC6"), C("#2A2A2A"), C("#8A8F96"), C("#8A8F96") },
                    problem = "刃物は人を傷つけるおそれがあるため、この検査場では持ち込みを認めていません。これは機内持ち込みの基準を当てはめた、このゲーム独自のルールです（実際の入国時の扱いは国や刃物の種類で異なります）。",
                    checks = new[] { "細く薄い金属（青）の三角形の刃と、有機物の柄", "はさみは2枚の刃と、輪の形の持ち手", "キャンプ用品・化粧ポーチの中に注意" },
                    response = "没収・所定の処理（放棄してもらう）。",
                    similar = new[] { "金属のくし・定規", "ペーパーナイフ・バターナイフ（刃が短い）" },
                    keywords = "はもの 刃物 ないふ はさみ knife scissors blade", unlock = "",
                    status = "PPPPPP", gameOnly = true,
                    notes = new[] { "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）" } },
                new E { id = "firearms", title = "銃器・弾薬", cat = D, sub = "銃器・弾薬", items = new[] { "gun", "ammo" },
                    colors = new[] { C("#3A3D42"), C("#2E3135"), C("#3A3D42"), C("#2E3135") },
                    problem = "銃や弾薬は、許可なく持ち込むことが法律で厳しく禁止されています。部品の一部だけでも対象になります。",
                    checks = new[] { "銃身・握り・引き金の形をした、濃い金属の影", "小さなカプセル状の金属が規則正しく並ぶ（弾薬）", "「工具」「スポーツ用品」と申告されていないか" },
                    response = "警備担当者（警察）へ引き継ぐ。乗客を刺激せず、荷物にも触れない。",
                    similar = new[] { "おもちゃの銃（樹脂なら橙色に写る）", "工具・ドライバーセット" },
                    keywords = "じゅう 銃 けんじゅう 拳銃 だんやく 弾薬 gun ammo firearm", unlock = "m07_dangerous",
                    status = "PPPPPP", prohibitedAction = Disposition.Security,
                    notes = new[] { "許可なく持ち込めない", "許可なく持ち込めない", "許可なく持ち込めない", "許可なく持ち込めない", "許可なく持ち込めない", "許可なく持ち込めない" } },
                new E { id = "explosives", title = "爆発物の疑いがある物品", cat = D, sub = "爆発物の疑いがある物品", items = new[] { "ied" },
                    colors = new[] { C("#8C8C80"), C("#2B2B2B"), C("#2B2B2B"), C("#C0392B"), C("#2E6DB4"), C("#4A4A4A") },
                    problem = "電池・配線・有機物のかたまりがつながった物は、爆発物の可能性があります。疑いがある時点で、慎重に対応する必要があります。",
                    checks = new[] { "濃い有機物のかたまりに、電池（金属）と細い配線がつながっている", "時計・タイマーのような部品", "成分検査キット・探知犬の反応は参考情報" },
                    response = "警備担当者（警察）へ引き継ぐ。荷物を動かさない・開けない。",
                    similar = new[] { "電子機器・充電器（電池と基板）", "モバイルバッテリー" },
                    keywords = "ばくはつぶつ 爆発物 ばくだん 爆弾 explosive bomb ied", unlock = "m07_dangerous",
                    status = "PPPPPP", prohibitedAction = Disposition.Security,
                    notes = new[] { "持ち込み禁止", "持ち込み禁止", "持ち込み禁止", "持ち込み禁止", "持ち込み禁止", "持ち込み禁止" } },
                new E { id = "other_dangerous", title = "その他の危険物（引火性の液体・工具など）", cat = D, sub = "その他の危険物", items = new[] { "lighterfluid", "hammer" },
                    colors = new[] { C("#E0B000"), C("#E8C840") },
                    problem = "ライター用オイルなどの引火性の液体や、凶器になりうる工具は、この検査場では持ち込みを認めていません。これは機内持ち込みの基準を当てはめた、このゲーム独自のルールです。",
                    checks = new[] { "金属の缶の中に液体（有機物）が写る", "重い金属の頭と柄のある工具", "化粧品のボトルと見分ける（ガラスは緑に写る）" },
                    response = "没収・所定の処理。",
                    similar = new[] { "化粧品・香水のボトル", "水筒（中身が飲み物）" },
                    keywords = "きけんぶつ 危険物 おいる らいたー 工具 はんまー lighter hammer flammable", unlock = "m02_food",
                    status = "PPPPPP", gameOnly = true,
                    notes = new[] { "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）", "この検査場の独自基準（機内持ち込みの基準）" } },
            };
        }

        /// <summary>手続き（一次検査・開披検査・別室）の項目。判断材料の集め方で、持ち込みの可否ではない</summary>
        static List<E> Procedures()
        {
            var X = ManualCategory.Procedure;
            string[] a = { "缶詰・ボトルなど自体は持ち込める。隠された物があれば、その物の規則に従う" };
            return new List<E>
            {
                new E { id = "proc_documents", title = "書類の確認（旅券・搭乗券・申告書）", cat = X, sub = "手続き", items = new[] { "fakepassport" }, colors = new Color[0],
                    problem = "一次検査では、旅券・搭乗券・申告書を見比べます。他人の旅券を使うなりすましや、期限切れの旅券、申告と違う出発地などに気づくことが大切です。一方で、旧姓での予約や経由便など、正当な理由で情報が違うこともあります。",
                    checks = new[] { "旅券の写真と、目の前の本人の顔を見比べる（なりすまし → 警備担当者・警察へ）", "旅券と搭乗券の氏名：旧姓の記載があれば正常なことが多い", "旅券の有効期限：期限切れは担当部署へ", "申告した出発地と搭乗券の出発地・経由地", "昇進すると書類確認システム・顔照合が補助してくれる（誤検知もある）" },
                    response = "なりすまし：警備担当者・警察へ。期限切れ：担当部署へ。説明のつく違い（旧姓・経由便）は問題なし。",
                    similar = new[] { "旧姓で予約した航空券", "乗り継ぎ便（経由地の記載）" }, keywords = "りょけん パスポート とうじょうけん しょるい なりすまし passport", unlock = "", status = "P", notes = new[] { "偽造・他人の旅券の使用は重大な違反" } },
                new E { id = "proc_concealment", title = "隠匿の見つけ方（容器・荷物の構造・身体）", cat = X, sub = "手続き", items = new[] { "canned_food", "shampoo" }, colors = new Color[0],
                    problem = "違法な物を運ぶ人は、見つからないように隠しています。缶詰やボトル・電子機器・靴などの中（容器）、スーツケースの底や内張り（荷物の構造）、身体に隠すことがあり、複数を組み合わせることもあります。",
                    checks = new[] { "X線：容器の中の濃さが周りと違う／底面だけが厚い", "重さ：荷物全体や容器の重さが、表示や見た目と合わない", "二次検査：「中身を調べる」「内張り・底を調べる」「重さを量る」", "身体：機器の通知・本人の様子。確認は別室で専門職員に依頼する（自分では行わない）", "正常な缶詰・電池・補強板も濃く写る。見た目だけで決めない" },
                    response = "隠された物を見つけたら、その物の規則に従って処理する（薬物などは警備担当者・警察へ）。",
                    similar = new[] { "補強板の入ったスーツケース（正常）", "金属製の水筒・缶詰（正常でも濃く写る）" }, keywords = "いんとく かくす かんづめ ボトル うちばり にじゅうぞこ しんたい", unlock = "", status = "A", notes = a },
                new E { id = "proc_interview", title = "別室での問診", cat = X, sub = "手続き", items = new[] { "documents" }, colors = new Color[0],
                    problem = "さらに話を聞く必要があるときは「別室で問診」を選び、別室（二次検査室の北）で座って詳しく聞きます。渡航目的・滞在期間・荷物の所有者・渡航歴などを聞き、書類やこれまでの回答との矛盾を確かめます。",
                    checks = new[] { "滞在期間と復路の航空券", "荷物を詰めた人・頼まれた物", "申告した出発地と渡航歴・経由地", "緊張・矛盾・不自然な回答だけでは違反と決めない（判断材料の一つ）", "疑う理由の無い乗客を別室に案内すると減点" },
                    response = "問診のあと、検査の結果と合わせて最終判断をする。別室に案内されたこと自体は違反を意味しない。",
                    similar = new[] { "緊張しているだけの乗客", "覚え違いによる小さな食い違い" }, keywords = "べっしつ もんしん しつもん インタビュー", unlock = "", status = "A", notes = new[] { "問診は判断材料を集める手続き" } },
            };
        }

        class Country { public string code, name, file, summary, sources; }

        static readonly Country[] Countries =
        {
            new Country { code = "JP", name = "日本", file = "RuleSet_Japan", summary = "肉製品・果物・植物などは申告と検疫が必要（未申告は没収、申告ありは検疫所へ）。100万円相当を超える現金は申告が必要。薬物・銃器・偽造書類は警備へ。",
                sources = "農林水産省 動物検疫所（www.maff.go.jp/aqs/）・植物防疫所（www.maff.go.jp/pps/）、税関（www.customs.go.jp）" },
        };

        /// <summary>マニュアルの項目と国・地域の規則を作る。japan は既存の日本の規則</summary>
        public static void Create(ManualCatalog mc, BaggageCatalog bc, RuleSet japan)
        {
            var entries = Entries();
            entries.AddRange(Procedures());
            foreach (var e in entries)
            {
                if (mc.Find(e.id) != null) continue;
                var entry = new ManualCatalog.Entry
                {
                    id = e.id, title = e.title, category = e.cat, subcategory = e.sub, problem = e.problem, response = e.response,
                    keywords = e.keywords, unlockMission = e.unlock,
                };
                foreach (var i in e.items) { var it = bc.FindItem(i); if (it != null) entry.items.Add(it); }
                entry.colors.AddRange(e.colors);
                entry.checkpoints.AddRange(e.checks);
                entry.similar.AddRange(e.similar);
                mc.entries.Add(entry);
            }

            // 国・地域の規則
            var list = new List<RuleSet>();
            for (int ci = 0; ci < Countries.Length; ci++)
            {
                var c = Countries[ci];
                RuleSet rs = c.code == "JP" ? japan : AssetDatabase.LoadAssetAtPath<RuleSet>($"{RuleDir}/{c.file}.asset");
                if (rs == null) { rs = ScriptableObject.CreateInstance<RuleSet>(); AssetDatabase.CreateAsset(rs, $"{RuleDir}/{c.file}.asset"); }
                if (string.IsNullOrEmpty(rs.sources)) { rs.countryName = c.name; rs.code = c.code; rs.summary = c.summary; rs.sources = c.sources; EditorUtility.SetDirty(rs); }
                {
                    foreach (var e in entries)
                    {
                        if (rs.TryGetManualRule(e.id, out _)) continue;
                        var st = e.status[ci] == 'A' ? ManualStatus.Allowed : e.status[ci] == 'C' ? ManualStatus.Conditional : ManualStatus.Prohibited;
                        rs.manualRules.Add(new RuleSet.ManualRule { entryId = e.id, status = st, note = e.notes != null ? e.notes[ci] : "", gameOnly = e.gameOnly });
                        // 日本以外は、判定の処理も国の判定に合わせる（日本は従来どおり分類から決める）
                        if (c.code == "JP") continue;
                        foreach (var id in e.items)
                        {
                            var item = bc.FindItem(id);
                            if (item == null) continue;
                            Disposition und, dec;
                            if (st == ManualStatus.Allowed) { und = Disposition.Pass; dec = Disposition.Pass; }
                            else if (st == ManualStatus.Conditional)
                            {
                                bool money = item.category == ItemCategory.Contraband;
                                und = money ? Disposition.Agency : Disposition.Confiscate;
                                dec = money ? Disposition.Pass : Disposition.Agency;
                            }
                            else { und = e.prohibitedAction; dec = e.prohibitedAction; }
                            rs.overrides.Add(new RuleSet.Override { item = item, undeclared = und, declared = dec });
                        }
                    }
                    EditorUtility.SetDirty(rs);
                }
                list.Add(rs);
            }
            mc.countries.RemoveAll(x => x == null);
            foreach (var rs in list) if (!mc.countries.Contains(rs)) mc.countries.Add(rs);
            EditorUtility.SetDirty(mc);
        }
    }
}
