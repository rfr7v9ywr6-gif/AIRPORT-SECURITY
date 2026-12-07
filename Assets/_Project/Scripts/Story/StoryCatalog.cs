using System.Collections.Generic;
using System.Linq;

namespace AirportSecurity
{
    /// <summary>証拠の分類（仕様書 8）</summary>
    public enum EvidenceCategory { Passenger, Baggage, Flight, Seizure, Document, Police, Record, Analysis }

    /// <summary>ストーリーの事件で乗客が持つ物（host は隠している入れ物の番号）</summary>
    public struct CaseItem
    {
        public string id; public Concealment conceal; public int host;
        public CaseItem(string id, Concealment c = Concealment.None, int host = -1) { this.id = id; conceal = c; this.host = host; }
    }

    /// <summary>
    /// ストーリーの事件（1人の乗客）。通常の乗客と同じ流れで検査し、正しく処理する・隠された物を見つけると証拠が CASE FILE に登録される。
    /// Innocent は「似た特徴を持つが無関係な乗客」（止めると不当な足止め）。
    /// </summary>
    public class StoryCase
    {
        public string Id, Title, Mission;
        public int SpawnAt;
        public bool Key, Innocent, Boss, Target;
        public string Name, Origin, BoardingFrom, Purpose, Flight = "", Transit = "", Hotel = "", Declaration, TagMark = "";
        public PassengerType Type = PassengerType.Tourist;
        public Honesty Honesty = Honesty.Smuggler;
        public BagType Bag = BagType.Suitcase;
        public bool DeclFood, DeclCash, DeclNg, Reinforced, Nervous, PackedByOther, AdmitsPacked;
        public int Stay = 5, TicketStay = -1, Seed;
        public DocIssue Doc;
        public CaseItem[] Items = new CaseItem[0];
        public string[] Body = new string[0];
        public readonly Dictionary<InterviewQuestion, (string answer, string finding)> Interview = new Dictionary<InterviewQuestion, (string, string)>();
        /// <summary>正しく処理したとき・隠された物や矛盾を見つけたときに登録する証拠</summary>
        public string[] OnJudge = new string[0], OnDiscover = new string[0];
        /// <summary>正しく処理したときに届く連絡</summary>
        public string MessageOnJudge;

        public StoryCase Q(InterviewQuestion q, string answer, string finding = null) { Interview[q] = (answer, finding); return this; }
    }

    public class EvidenceDef
    {
        public string Id, Name, Desc, CaseId;
        public EvidenceCategory Category;
        public int Importance;
        public bool Key;
        public int Chapter;
        public string Hint;
    }

    public class StoryMessage
    {
        public string Id, Sender, Title, Body;
        /// <summary>1＝注意喚起、2＝捜査情報、3＝重要情報（0＝業務連絡）</summary>
        public int Tier;
    }

    public class ChapterDef
    {
        public int No;
        public string Code, Title, Summary, Goal;
    }

    /// <summary>ストーリーの勤務（ミッション）の内容。アセットは Editor の DefaultContent が作る</summary>
    public class StoryMissionDef
    {
        public string Id, Title, Desc;
        public int Chapter, Index, Count = 9;
        public float TimeLimit;
        public int Difficulty = 3;
        public string StartMessage;
        public bool Final;
    }

    /// <summary>
    /// メインストーリー「OPERATION: BLACK NETWORK」（全5章）の内容。
    /// 組織・人物・地名・便名はすべて架空。密輸の手口はゲーム用に抽象化している。
    /// </summary>
    public static class StoryCatalog
    {
        public const string NetworkFlight = "SK702", NetworkHub = "ポートレナ", Mark = "黒い三角形のシール", Company = "ノースライン貿易";
        public const string OperationName = "OPERATION: BLACK NETWORK";

        public static readonly ChapterDef[] Chapters =
        {
            new ChapterDef { No = 1, Code = "FIRST ANOMALY", Title = "最初の異常", Summary = "税関職員として勤務を始める。通常の検査に慣れながら、ある乗客の荷物の異常に気づく。", Goal = "基本の検査を覚え、最初の重要事件を処理する" },
            new ChapterDef { No = 2, Code = "HIDDEN CONNECTIONS", Title = "隠されたつながり", Summary = "別々に見える事件に共通点が現れる。同じ特徴があるだけでは犯罪とは限らない。", Goal = "事件ごとに証拠を集め、過去の事件との共通点を見つける" },
            new ChapterDef { No = 3, Code = "THE ORGANIZATION", Title = "組織の存在", Summary = "警察から正式な協力要請。事件の背後に組織的な活動があることが見えてくる。", Goal = "組織の存在を示す証拠を集める" },
            new ChapterDef { No = 4, Code = "DECISIVE EVIDENCE", Title = "決定的な証拠", Summary = "組織の中心につながる情報を追い、過去の記録を見直して決定的な証拠を集める。", Goal = "最終作戦に必要な主要証拠をそろえる" },
            new ChapterDef { No = 5, Code = "FINAL OPERATION", Title = "最終作戦", Summary = "警察・空港警備との合同作戦。これまでの知識をすべて使い、組織を摘発する。", Goal = "通常業務を続けながら、作戦の対象を特定して確保する" },
        };

        public static readonly StoryMissionDef[] Missions =
        {
            new StoryMissionDef { Id = "s1_1", Chapter = 1, Index = 1, Count = 8, Difficulty = 2, Title = "第1章　最初の異常", StartMessage = "M_START",
                Desc = "研修を終えて、初めての本格的な勤務です。旅券・搭乗券・申告書の確認、X線検査、必要なら二次検査（荷物の開披）と別室での問診。手順を一つずつ確かめましょう。" },
            new StoryMissionDef { Id = "s2_1", Chapter = 2, Index = 2, Count = 9, Difficulty = 3, Title = "第2章　似た荷物",
                Desc = "通常業務です。最近、容器に物を隠す手口が報告されています。ただし、缶詰やボトルを持っているだけで疑ってはいけません。" },
            new StoryMissionDef { Id = "s2_2", Chapter = 2, Index = 3, Count = 9, Difficulty = 3, Title = "第2章　渡航情報の不一致",
                Desc = "通常業務です。申告された出発地と搭乗券の内容にも目を向けましょう。経由便そのものは珍しくありません。" },
            new StoryMissionDef { Id = "s2_3", Chapter = 2, Index = 4, Count = 10, Difficulty = 3, Title = "第2章　別の乗客との関連",
                Desc = "通常業務です。複数の乗客に共通する情報が見つかるかもしれません。共通点だけで関与は確定しません。" },
            new StoryMissionDef { Id = "s3_1", Chapter = 3, Index = 5, Count = 9, Difficulty = 4, Title = "第3章　組織との関連が疑われる乗客", StartMessage = "P03",
                Desc = "警察との協力が始まりました。荷物に何も無くても、身体に隠している場合があります。身体の確認は、別室で専門職員に依頼します。" },
            new StoryMissionDef { Id = "s3_2", Chapter = 3, Index = 6, Count = 10, Difficulty = 4, Title = "第3章　重要な荷物",
                Desc = "通常業務です。荷物の構造（底・内張り）に注意してください。補強板が入っているだけの正常な荷物もあります。" },
            new StoryMissionDef { Id = "s3_3", Chapter = 3, Index = 7, Count = 10, Difficulty = 4, Title = "第3章　決定的な共通点",
                Desc = "通常業務です。複数の方法を組み合わせた隠し方にも注意しましょう。" },
            new StoryMissionDef { Id = "s4_1", Chapter = 4, Index = 8, Count = 10, Difficulty = 4, Title = "第4章　重要人物に関係する情報",
                Desc = "通常業務です。旅券の写真と本人を見比べることを忘れずに。" },
            new StoryMissionDef { Id = "s4_2", Chapter = 4, Index = 9, Count = 10, Difficulty = 4, Title = "第4章　複数の事件の再調査", StartMessage = "P08",
                Desc = "通常業務と並行して、過去の記録を見直します。CASE FILE（C キー）で、関係しそうな証拠同士を関連付けて、警察に照合を依頼できます。" },
            new StoryMissionDef { Id = "s4_3", Chapter = 4, Index = 10, Count = 11, Difficulty = 5, Title = "第4章　決定的な証拠",
                Desc = "通常業務です。組織の活動を裏付ける物が運ばれてくるとの情報があります。" },
            new StoryMissionDef { Id = "s4_4", Chapter = 4, Index = 11, Count = 12, Difficulty = 5, Title = "第4章　作戦前の繁忙日",
                Desc = "乗客の多い一日です。正確さと公平さを保ちましょう。" },
            new StoryMissionDef { Id = "s5_1", Chapter = 5, Index = 12, Count = 10, Difficulty = 5, Title = "第5章　作戦の準備", StartMessage = "P06",
                Desc = "最終作戦の準備が始まりました。通常の検査を装いながら、必要な確認を進めます。" },
            new StoryMissionDef { Id = "s5_2", Chapter = 5, Index = 13, Count = 10, Difficulty = 5, Title = "第5章　作戦前夜",
                Desc = "通常業務です。組織と同じ便・経由地を使う一般の乗客も多くいます。" },
            new StoryMissionDef { Id = "s5_3", Chapter = 5, Index = 14, Count = 14, Difficulty = 5, Title = "第5章　最終作戦", StartMessage = "P07", Final = true,
                Desc = $"{OperationName}。{NetworkFlight}便で組織の関係者が到着します。通常の検査を装い、対象を特定して確保してください。無関係な乗客を止めないことも作戦の一部です。" },
        };

        static StoryCase C(string id, string mission, int at, string title, string name, string origin) =>
            new StoryCase { Id = id, Mission = mission, SpawnAt = at, Title = title, Name = name, Origin = origin, Seed = id.GetHashCode() & 0x7fffffff };

        static readonly Concealment Cn = Concealment.Container, Li = Concealment.Lining;

        public static readonly List<StoryCase> Cases = new List<StoryCase>
        {
            // ---------- 第1章 ----------
            C("CASE-000", "s1_1", 4, "缶詰を持つ旅行者", "Marco Belli", "ローマ（イタリア）").With(c =>
            {
                c.Key = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Hotel = "ホテル・グランカナル"; c.TagMark = Mark;
                c.Declaration = "衣類・缶詰（お土産）"; c.DeclFood = true; c.Stay = 7; c.TicketStay = 3; c.Nervous = true; c.PackedByOther = true;
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("jeans"), new CaseItem("canned_food"), new CaseItem("canned_food"), new CaseItem("canned_food"), new CaseItem("toiletry"), new CaseItem("book"), new CaseItem("drugs", Cn, 3) };
                c.OnJudge = new[] { "EV01", "EV02", "EV03", "EV04" }; c.OnDiscover = new[] { "EV05" }; c.MessageOnJudge = "P01";
            }).Q(InterviewQuestion.Purpose, "観光です。ローマから来ました。……ええ、乗り継ぎはありました。")
              .Q(InterviewQuestion.Stay, "1週間です。ホテル・グランカナルに泊まります。", "矛盾：滞在期間（回答 7日／復路の航空券は 3日後）")
              .Q(InterviewQuestion.Contents, "服と、缶詰です。缶詰はお土産で……空港の店で買いました。", "曖昧：缶詰の購入場所の説明があいまい")
              .Q(InterviewQuestion.History, $"{NetworkHub}？　乗り継ぎで寄っただけです。")
              .Q(InterviewQuestion.Request, "いいえ、誰にも頼まれていません。……本当です。"),

            // ---------- 第2章 ----------
            C("CASE-001", "s2_1", 3, "過去の事件と似た荷物", "Elena Novak", "ウィーン（オーストリア）").With(c =>
            {
                c.Key = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Declaration = "衣類・化粧品";
                c.Items = new[] { new CaseItem("sweater"), new CaseItem("tshirt"), new CaseItem("shampoo"), new CaseItem("shampoo"), new CaseItem("cosmetics"), new CaseItem("magazine"), new CaseItem("drugs", Cn, 2) };
                c.OnJudge = new[] { "EV06", "EV07" };
            }).Q(InterviewQuestion.Contents, "化粧品とシャンプーは、いつも使っているものです。")
              .Q(InterviewQuestion.Request, "……知り合いに、シャンプーを一本届けるよう頼まれました。", "情報：シャンプーの一本は知人に頼まれて運んでいる")
              .Q(InterviewQuestion.History, $"{NetworkHub}で乗り継ぎました。"),
            C("DECOY-001", "s2_1", 6, "缶詰を持つ家族旅行者（無関係）", "Nguyen Thi Lan", "ハノイ（ベトナム）").With(c =>
            {
                c.Innocent = true; c.Type = PassengerType.Family; c.Honesty = Honesty.Honest; c.Purpose = "家族旅行"; c.TagMark = "赤い丸のシール";
                c.Declaration = "衣類・缶詰・お菓子（お土産）"; c.DeclFood = true;
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("canned_food"), new CaseItem("canned_food"), new CaseItem("canned_food"), new CaseItem("snacks"), new CaseItem("souvenir") };
            }).Q(InterviewQuestion.Contents, "缶詰は魚の缶詰です。日本の親戚へのお土産です。", "説明あり：缶詰は親戚へのお土産（購入品）"),

            C("CASE-002", "s2_2", 4, "渡航情報の不一致", "Thomas Wright", "シンガポール").With(c =>
            {
                c.Key = true; c.Type = PassengerType.Courier; c.Purpose = "出張"; c.Flight = NetworkFlight; c.BoardingFrom = NetworkHub; c.Declaration = "仕事の書類・着替え";
                c.PackedByOther = true; c.Stay = 4;
                c.Items = new[] { new CaseItem("documents"), new CaseItem("tshirt"), new CaseItem("jeans"), new CaseItem("charger"), new CaseItem("smartphone"), new CaseItem("drugs", Li) };
                c.OnJudge = new[] { "EV08", "EV09", "EV10" };
            }).Q(InterviewQuestion.Purpose, "出張です。シンガポールの会社から来ました。")
              .Q(InterviewQuestion.History, "シンガポールから直行です。", $"矛盾：出発地（回答 シンガポール直行／搭乗券は {NetworkHub}発 {NetworkFlight}便）")
              .Q(InterviewQuestion.Owner, "このスーツケースは知人から借りたものです。中身は自分で詰めました。", "情報：スーツケースは知人から借りた物"),

            C("CASE-003", "s2_3", 3, "別の乗客との関連", "Li Hua", "上海（中国）").With(c =>
            {
                c.Key = true; c.Type = PassengerType.Business; c.Purpose = "出張"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Hotel = "ホテル・グランカナル 1208号室";
                c.Bag = BagType.CarryOn; c.Declaration = "仕事用のパソコン・書類"; c.Stay = 3;
                c.Items = new[] { new CaseItem("laptop"), new CaseItem("documents"), new CaseItem("charger"), new CaseItem("tshirt"), new CaseItem("drugs", Cn, 0) };
                c.OnJudge = new[] { "EV11", "EV12" };
            }).Q(InterviewQuestion.Stay, "3日間です。ホテル・グランカナルの1208号室です。", "情報：滞在先はホテル・グランカナル 1208号室")
              .Q(InterviewQuestion.Owner, "パソコンは会社から渡された物です。", "曖昧：パソコンは他人から渡された物"),
            C("DECOY-002", "s2_3", 7, "同じホテルに泊まる旅行者（無関係）", "Sarah Cole", "ロンドン（イギリス）").With(c =>
            {
                c.Innocent = true; c.Honesty = Honesty.Honest; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Hotel = "ホテル・グランカナル 803号室";
                c.TagMark = "黒い四角のシール"; c.Declaration = "衣類・カメラ"; c.Stay = 10;
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("sweater"), new CaseItem("book"), new CaseItem("camera"), new CaseItem("toiletry") };
                c.OnJudge = new[] { "EV13" };
            }).Q(InterviewQuestion.Stay, "10日間、ホテル・グランカナルです。観光に便利なので。", "情報：滞在先はホテル・グランカナル（別の事件の乗客と同じホテル）")
              .Q(InterviewQuestion.History, $"{NetworkHub}経由がいちばん安かったんです。"),

            // ---------- 第3章 ----------
            C("CASE-004", "s3_1", 4, "組織との関連が疑われる乗客", "Daniel Costa", "リスボン（ポルトガル）").With(c =>
            {
                c.Key = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Bag = BagType.Backpack; c.Declaration = "身の回り品";
                c.Nervous = true; c.Body = new[] { "drugs" };
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("snacks"), new CaseItem("waterbottle"), new CaseItem("book"), new CaseItem("charger") };
                c.OnDiscover = new[] { "EV14" }; c.OnJudge = new[] { "EV15" };
            }).Q(InterviewQuestion.Consistency, "……気分が悪いだけです。何もありません。", "曖昧：体調についての説明があいまい")
              .Q(InterviewQuestion.Request, "いいえ……。早く行かせてください。"),

            C("CASE-005", "s3_2", 5, "重要な荷物", "Viktor Hahn", "フランクフルト（ドイツ）").With(c =>
            {
                c.Key = true; c.Type = PassengerType.Business; c.Purpose = "商談"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Bag = BagType.CarryOn; c.Declaration = "仕事の書類・パソコン";
                c.Stay = 2;
                c.Items = new[] { new CaseItem("documents"), new CaseItem("laptop"), new CaseItem("tshirt"), new CaseItem("toiletry"), new CaseItem("ledger", Li), new CaseItem("drugs", Li) };
                c.OnDiscover = new[] { "EV16" }; c.OnJudge = new[] { "EV17" };
            }).Q(InterviewQuestion.Purpose, $"商談です。{Company}という会社と取引があります。", $"情報：取引先「{Company}」"),
            C("DECOY-003", "s3_2", 8, "補強板の入ったスーツケース（無関係）", "太田 健司", "バンコク（タイ）").With(c =>
            {
                c.Innocent = true; c.Type = PassengerType.Business; c.Honesty = Honesty.Honest; c.Purpose = "帰国"; c.Reinforced = true; c.Nervous = true; c.Declaration = "衣類・お土産";
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("jeans"), new CaseItem("snacks"), new CaseItem("souvenir"), new CaseItem("charger") };
            }).Q(InterviewQuestion.Consistency, "すみません、こういう場所は緊張してしまって。", "回答に大きな矛盾は見られない"),

            C("CASE-006", "s3_3", 4, "決定的な共通点", "Ines Mora", "マドリード（スペイン）").With(c =>
            {
                c.Key = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Declaration = "衣類・靴";
                c.Items = new[] { new CaseItem("shoes"), new CaseItem("tshirt"), new CaseItem("jeans"), new CaseItem("sweater"), new CaseItem("pouch"), new CaseItem("drugs", Cn, 0), new CaseItem("cash", Li), new CaseItem("ledger", Li) };
                c.OnDiscover = new[] { "EV19" }; c.OnJudge = new[] { "EV18" };
            }).Q(InterviewQuestion.Owner, "自分で詰めました。靴は……もらい物です。", "曖昧：靴は他人からもらった物"),

            // ---------- 第4章 ----------
            C("CASE-007", "s4_1", 4, "重要人物に関係する情報", "Yuri Berg", "ヘルシンキ（フィンランド）").With(c =>
            {
                c.Key = true; c.Type = PassengerType.Business; c.Purpose = "商談"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Bag = BagType.CarryOn; c.Doc = DocIssue.Impersonation;
                c.Declaration = "書類・本";
                c.Items = new[] { new CaseItem("book"), new CaseItem("documents"), new CaseItem("tshirt"), new CaseItem("smartphone"), new CaseItem("fakepassport", Cn, 0), new CaseItem("cash", Li) };
                c.OnJudge = new[] { "EV20", "EV21" };
            }).Q(InterviewQuestion.Documents, "私の旅券です。……写真が古いだけです。", "要確認：旅券の写真についての説明があいまい")
              .Q(InterviewQuestion.Purpose, $"{Company}の打ち合わせです。", $"情報：{Company}と関係がある"),
            C("DECOY-004", "s4_2", 5, "同じシールを貼った旅行者（無関係）", "Emma Fischer", "ウィーン（オーストリア）").With(c =>
            {
                c.Innocent = true; c.Honesty = Honesty.Honest; c.Purpose = "観光"; c.TagMark = Mark; c.Declaration = "衣類・お土産";
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("sweater"), new CaseItem("souvenir"), new CaseItem("magazine"), new CaseItem("cosmetics") };
                c.OnJudge = new[] { "EV23" };
            }).Q(InterviewQuestion.Contents, "シールは空港の売店で買ったんです。かわいいでしょう？", "説明あり：シールは売店で購入した物"),

            C("CASE-009", "s4_3", 5, "決定的な証拠", "Maya Thorn", "シドニー（オーストラリア）").With(c =>
            {
                c.Key = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Declaration = "衣類・コーヒー豆（お土産）";
                c.Items = new[] { new CaseItem("shoes"), new CaseItem("coffee"), new CaseItem("tshirt"), new CaseItem("sweater"), new CaseItem("camera"), new CaseItem("usb_drive", Cn, 0), new CaseItem("drugs", Cn, 1) };
                c.OnDiscover = new[] { "EV24" }; c.OnJudge = new[] { "EV25" }; c.MessageOnJudge = "P05";
            }).Q(InterviewQuestion.Request, "……コーヒー豆は、友人に渡すよう言われた物です。", "情報：コーヒー豆は他人に渡す物"),
            C("CASE-010", "s4_4", 6, "組織の運び屋", "Paul Martin", "パリ（フランス）").With(c =>
            {
                c.Type = PassengerType.Courier; c.Purpose = "知人を訪ねる"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Declaration = "衣類";
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("jeans"), new CaseItem("book"), new CaseItem("toiletry"), new CaseItem("drugs", Concealment.Shell) };
                c.OnJudge = new[] { "EV26" };
            }),

            // ---------- 第5章 ----------
            C("CASE-011", "s5_1", 4, "作戦の下見役", "Lucas Weber", "チューリッヒ（スイス）").With(c =>
            {
                c.Key = true; c.Type = PassengerType.Business; c.Purpose = "出張"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Bag = BagType.CarryOn; c.Declaration = "仕事の書類・雑誌";
                c.Items = new[] { new CaseItem("magazine"), new CaseItem("documents"), new CaseItem("tshirt"), new CaseItem("charger"), new CaseItem("ledger", Cn, 0), new CaseItem("cash", Li) };
                c.OnDiscover = new[] { "EV27" }; c.OnJudge = new[] { "EV28" };
            }),
            C("CASE-012", "s5_2", 5, "組織の資金", "伊東 博", "香港").With(c =>
            {
                c.Type = PassengerType.Mistaken; c.Purpose = "帰国"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Declaration = "衣類";
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("sweater"), new CaseItem("toiletry"), new CaseItem("book"), new CaseItem("goldbar", Li) };
                c.OnJudge = new[] { "EV29" };
            }),
            C("DECOY-005", "s5_2", 8, "経由地が同じ学生（無関係）", "Mia Johansson", "ストックホルム（スウェーデン）").With(c =>
            {
                c.Innocent = true; c.Type = PassengerType.Student; c.Honesty = Honesty.Honest; c.Purpose = "留学"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Bag = BagType.Backpack;
                c.Declaration = "本・パソコン"; c.Nervous = true; c.Stay = 120;
                c.Items = new[] { new CaseItem("book"), new CaseItem("laptop"), new CaseItem("snacks"), new CaseItem("charger") };
            }),

            // 最終作戦（対象 3人＋カラス、無関係な乗客 2人）
            C("FINAL-1", "s5_3", 3, "作戦の対象（運び屋A）", "Felix Moreau", "マルセイユ（フランス）").With(c =>
            {
                c.Key = true; c.Target = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Declaration = "衣類・缶詰（お土産）"; c.DeclFood = true;
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("canned_food"), new CaseItem("canned_food"), new CaseItem("jeans"), new CaseItem("drugs", Cn, 1) };
                c.OnJudge = new[] { "EV30" };
            }),
            C("DECOY-006", "s5_3", 5, "同じ便の家族（無関係）", "Rossi Giulia", "ローマ（イタリア）").With(c =>
            {
                c.Innocent = true; c.Type = PassengerType.Family; c.Honesty = Honesty.Honest; c.Purpose = "家族旅行"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Declaration = "衣類・おもちゃ";
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("toycar"), new CaseItem("snacks"), new CaseItem("shampoo") };
            }),
            C("FINAL-2", "s5_3", 6, "作戦の対象（運び屋B）", "Anna Kowalski", "ワルシャワ（ポーランド）").With(c =>
            {
                c.Key = true; c.Target = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Declaration = "衣類";
                c.Items = new[] { new CaseItem("sweater"), new CaseItem("tshirt"), new CaseItem("magazine"), new CaseItem("toiletry"), new CaseItem("drugs", Li) };
                c.OnJudge = new[] { "EV31" };
            }),
            C("FINAL-3", "s5_3", 8, "作戦の対象（運び屋C）", "Sam Rivera", "マイアミ（アメリカ）").With(c =>
            {
                c.Key = true; c.Target = true; c.Purpose = "観光"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.TagMark = Mark; c.Bag = BagType.Backpack; c.Declaration = "身の回り品";
                c.Nervous = true; c.Body = new[] { "drugs" };
                c.Items = new[] { new CaseItem("tshirt"), new CaseItem("waterbottle"), new CaseItem("snacks"), new CaseItem("charger") };
                c.OnDiscover = new[] { "EV32" }; c.OnJudge = new[] { "EV32" };
            }),
            C("DECOY-007", "s5_3", 9, "同じ便の出張者（無関係）", "Hans Weber", "ベルリン（ドイツ）").With(c =>
            {
                c.Innocent = true; c.Type = PassengerType.Business; c.Honesty = Honesty.Honest; c.Purpose = "会議への出席"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Bag = BagType.CarryOn;
                c.TagMark = "黒い四角のシール"; c.Declaration = "仕事用のパソコン・書類"; c.Reinforced = false;
                c.Items = new[] { new CaseItem("laptop"), new CaseItem("documents"), new CaseItem("charger"), new CaseItem("tshirt") };
            }),
            C("FINAL-BOSS", "s5_3", 11, "通称「カラス」", "Adrian Novik", "ウィーン（オーストリア）").With(c =>
            {
                c.Key = true; c.Boss = true; c.Type = PassengerType.Business; c.Purpose = "商談"; c.Flight = NetworkFlight; c.Transit = NetworkHub; c.Bag = BagType.CarryOn; c.Doc = DocIssue.Impersonation;
                c.Declaration = "仕事の書類"; c.Stay = 5; c.TicketStay = 1;
                c.Items = new[] { new CaseItem("documents"), new CaseItem("laptop"), new CaseItem("book"), new CaseItem("tshirt"), new CaseItem("cash", Li), new CaseItem("ledger", Cn, 2) };
                c.OnJudge = new[] { "EV33" }; c.OnDiscover = new[] { "EV33" };
            }).Q(InterviewQuestion.Documents, "旅券に何か問題でも？　……写真は数年前のものだ。", "要確認：旅券の写真と本人が似ていない")
              .Q(InterviewQuestion.Stay, "5日ほど。", "矛盾：滞在期間（回答 5日／復路の航空券は 翌日）")
              .Q(InterviewQuestion.Purpose, "商談だ。それ以上は話す必要がない。"),
        };

        public static readonly List<EvidenceDef> Evidence = new List<EvidenceDef>
        {
            E("EV01", 1, EvidenceCategory.Seizure, 3, true, "CASE-000", "缶詰に隠された違法薬物", "お土産として申告された缶詰の1つに、違法薬物の包みが押し込まれていた。外見は普通の缶詰と変わらない。"),
            E("EV02", 1, EvidenceCategory.Baggage, 3, true, "CASE-000", "荷物タグの黒い三角形のシール", $"押収した荷物のタグに「{Mark}」が貼られていた。目印の可能性がある。"),
            E("EV03", 1, EvidenceCategory.Flight, 2, false, "CASE-000", $"{NetworkFlight}便（{NetworkHub}経由）", $"CASE-000 の乗客は {NetworkHub}を経由する {NetworkFlight}便で到着した。"),
            E("EV04", 1, EvidenceCategory.Passenger, 2, false, "CASE-000", "乗客 Marco Belli", "滞在期間の回答と航空券が一致しなかった。荷物は誰かに詰めてもらった可能性がある。"),
            E("EV05", 1, EvidenceCategory.Analysis, 1, false, "CASE-000", "缶詰のふたの再密封の跡", "開披検査で、缶詰のふたに一度開けて閉め直した跡が見つかった。"),
            E("EV06", 2, EvidenceCategory.Seizure, 2, false, "CASE-001", "シャンプーボトルに隠された違法薬物", "シャンプーボトルの中に薬物が隠されていた。"),
            E("EV07", 2, EvidenceCategory.Record, 3, true, "CASE-001", "CASE-000 と同じ手口", "日用品の容器に隠す手口と、荷物タグの印が CASE-000 と共通している。"),
            E("EV08", 2, EvidenceCategory.Document, 3, true, "CASE-002", $"搭乗券：{NetworkHub}発（申告はシンガポール）", "申告した出発地と搭乗券の出発地が異なっていた。乗客は直行便だと説明した。"),
            E("EV09", 2, EvidenceCategory.Seizure, 3, true, "CASE-002", "内張りに隠された違法薬物", "スーツケースの底の内張りの下に、薄く広げた包みが隠されていた。"),
            E("EV10", 2, EvidenceCategory.Passenger, 2, false, "CASE-002", "スーツケースを貸した「知人」", "乗客はスーツケースを知人から借りたと説明した。荷物を用意する人物がいる可能性。"),
            E("EV11", 2, EvidenceCategory.Seizure, 2, false, "CASE-003", "ノートパソコンに隠された違法薬物", "会社から渡されたというノートパソコンの電池部分に薬物が隠されていた。"),
            E("EV12", 2, EvidenceCategory.Passenger, 3, true, "CASE-003", "滞在先：ホテル・グランカナル 1208号室", "CASE-003 の乗客の滞在先。CASE-000 の乗客も同じホテルを申告していた。"),
            E("EV13", 2, EvidenceCategory.Record, 1, false, "CASE-003", "同じホテルの別の乗客（関与なし）", "同じホテル・同じ便の乗客を検査したが、違反は無かった。共通点だけでは関与は示されない。"),
            E("EV14", 3, EvidenceCategory.Analysis, 3, true, "CASE-004", "身体に隠された違法薬物（専門職員の確認）", "専門職員による身体検査で、身体に隠された薬物が見つかった。荷物には何も無かった。"),
            E("EV15", 3, EvidenceCategory.Flight, 2, false, "CASE-004", $"{NetworkFlight}便の利用が続いている", $"事件の乗客の多くが {NetworkFlight}便を使っている。ただし一般の乗客も多い便である。"),
            E("EV16", 3, EvidenceCategory.Document, 3, true, "CASE-005", "暗号のような取引メモ「▲-702／N.L.」", "スーツケースの内張りから見つかった手書きのメモ。記号の意味はまだ分からない。"),
            E("EV17", 3, EvidenceCategory.Seizure, 2, false, "CASE-005", "内張りの薬物と取引メモ", "取引メモと薬物が同じ場所に隠されていた。"),
            E("EV18", 3, EvidenceCategory.Seizure, 2, false, "CASE-006", "靴と内張りの二重の隠匿", "靴の中と内張りの両方に物が隠されていた。複数の方法を組み合わせた隠し方。"),
            E("EV19", 3, EvidenceCategory.Document, 3, true, "CASE-006", $"「{Company}」の送り状", "内張りから見つかった送り状。差出人の略号「N.L.」が CASE-005 のメモと一致する。"),
            E("EV20", 4, EvidenceCategory.Passenger, 3, true, "CASE-007", "通称「カラス」の側近", "他人の旅券を使っていた男。警察の照会で、組織の幹部「カラス」の側近と判明した。カラスも他人の旅券を使うとみられる。"),
            E("EV21", 4, EvidenceCategory.Document, 2, false, "CASE-007", "本の中に隠された偽造旅券", "本をくり抜いて偽造旅券が隠されていた。"),
            E("EV22", 4, EvidenceCategory.Record, 3, true, "CASE-008", "取引メモの記号の意味", $"「▲」は荷物タグの{Mark}、「702」は {NetworkFlight}便を指していた。過去の事件は一つの組織につながる。"),
            E("EV23", 4, EvidenceCategory.Record, 1, false, "CASE-008", "同じシールの乗客（関与なし）", "組織の印と同じシールを貼っていたが、売店で買った物で、違反は無かった。印だけでは判断できない。"),
            E("EV24", 4, EvidenceCategory.Seizure, 3, true, "CASE-009", "靴に隠されたUSBメモリ", "靴のかかとの中から、暗号化されたUSBメモリが見つかった。"),
            E("EV25", 4, EvidenceCategory.Analysis, 3, true, "CASE-009", "USBメモリの解析結果", $"専門職員の解析で、組織の取引記録と、最終便（{NetworkFlight}）の予定が見つかった。"),
            E("EV26", 4, EvidenceCategory.Seizure, 1, false, "CASE-010", "改造されたキャリーバッグ", "キャリーバーの収納部を改造して薬物が隠されていた。外からは分からず、X線の高透過表示で見つかる手口。"),
            E("EV27", 5, EvidenceCategory.Document, 3, true, "CASE-011", "最終便の到着予定表", $"雑誌に挟まれていた予定表。作戦の日に {NetworkFlight}便で4人が到着する。うち1人が「カラス」。"),
            E("EV28", 5, EvidenceCategory.Passenger, 2, false, "CASE-011", "作戦の下見役", "空港の検査の様子を調べていた人物。"),
            E("EV29", 5, EvidenceCategory.Seizure, 1, false, "CASE-012", "組織の資金（金の延べ棒）", "内張りに隠された金の延べ棒。"),
            E("EV30", 5, EvidenceCategory.Seizure, 2, false, "FINAL-1", "最終作戦：運び屋Aの確保", "缶詰に隠した薬物を運んでいた運び屋を確保した。"),
            E("EV31", 5, EvidenceCategory.Seizure, 2, false, "FINAL-2", "最終作戦：運び屋Bの確保", "内張りに隠した薬物を運んでいた運び屋を確保した。"),
            E("EV32", 5, EvidenceCategory.Analysis, 2, false, "FINAL-3", "最終作戦：運び屋Cの確保", "身体に隠した薬物を運んでいた運び屋を、専門職員の確認で確保した。"),
            E("EV33", 5, EvidenceCategory.Passenger, 3, false, "FINAL-BOSS", "最終作戦：「カラス」の確保", "他人の旅券で入国しようとした組織の幹部「カラス」を確保した。"),
        };

        static EvidenceDef E(string id, int ch, EvidenceCategory cat, int imp, bool key, string caseId, string name, string desc) =>
            new EvidenceDef { Id = id, Chapter = ch, Category = cat, Importance = imp, Key = key, CaseId = caseId, Name = name, Desc = desc };

        /// <summary>本当に関連している証拠の組（プレイヤーが関連付けて照合を依頼すると確認される）</summary>
        public static readonly (string a, string b)[] TrueLinks =
        {
            ("EV16", "EV02"), ("EV16", "EV03"), ("EV19", "EV16"), ("EV07", "EV01"), ("EV12", "EV04"), ("EV09", "EV10"), ("EV20", "EV21"), ("EV24", "EV25"),
        };

        /// <summary>CASE-008（再調査）：この2組を確かめると、記号の意味が分かる</summary>
        public static readonly (string a, string b)[] Case008Links = { ("EV16", "EV02"), ("EV16", "EV03") };

        public static bool IsTrueLink(string a, string b) => TrueLinks.Any(t => (t.a == a && t.b == b) || (t.a == b && t.b == a));

        public static readonly List<StoryMessage> Messages = new List<StoryMessage>
        {
            new StoryMessage { Id = "M_START", Sender = "上司（保安検査課長）", Tier = 0, Title = "本日から本格的な勤務です",
                Body = "研修おつかれさま。今日から一人の検査員として乗客を担当してもらう。\n\n手順を確認しておこう。\n1. 一次検査：旅券・搭乗券・申告書を確認し、X線で荷物を調べる。\n2. 二次検査：気になる点があれば二次検査室で荷物を開けて確かめる。缶詰やボトルは「中身を調べる」、荷物の構造は「内張り・底を調べる」。\n3. 別室：さらに話を聞く必要があれば、別室で座って問診する。身体の確認は専門職員に依頼する。\n\n緊張している、矛盾がある、というだけで犯罪者と決めつけるな。証拠にもとづいて判断すること。違法物を見つけたら警察へ引き継ぐ。記録は CASE FILE（C キー）に残る。" },
            new StoryMessage { Id = "P01", Sender = "警察（薬物対策課）", Tier = 1, Title = "【注意喚起】押収品について",
                Body = "今回の押収品について確認しました。現在、詳細を調べています。\n\n今回の件について、少し気になる点があります。過去にも似た特徴を持つ事件が報告されています。まだ関連性は確認できていませんが、今後の検査では荷物の内容だけでなく、乗客の渡航情報や過去の記録にも注意してください。" },
            new StoryMessage { Id = "M_CH1_END", Sender = "上司（保安検査課長）", Tier = 0, Title = "第1章　完了",
                Body = "よくやった。最初の事件は警察が引き継いだ。単独犯ではない可能性もあるそうだ。通常業務を続けながら、気になる点は CASE FILE で見返してくれ。" },
            new StoryMessage { Id = "P02", Sender = "警察（薬物対策課）", Tier = 2, Title = "【捜査情報】複数の事件の比較",
                Body = $"現在、複数の事件を比較しています。一見すると無関係な事件ですが、いくつかの共通点が見つかっています。\n\n・{NetworkHub}を経由する便の利用\n・荷物タグの目印のようなシール\n・荷物を他人が用意している可能性\n\n今後は、個々の乗客だけでなく、利用した航空便や過去の押収記録も照合してください。ただし、同じ便や経由地を使う一般の乗客も多くいます。共通点だけで判断しないでください。" },
            new StoryMessage { Id = "P03", Sender = "警察（組織犯罪対策本部）", Tier = 2, Title = "【協力要請】共同捜査について",
                Body = "これまでの検査で得られた情報は、重要な捜査資料として扱っています。正式に、税関との共同捜査をお願いしたい。\n\n最近、荷物ではなく身体に物を隠す手口が確認されています。荷物に問題が無くても、機器の通知や本人の様子に注意し、必要なら別室で専門職員に身体の確認を依頼してください。不適切な身体検査は行わないでください。" },
            new StoryMessage { Id = "P04", Sender = "警察（組織犯罪対策本部）", Tier = 3, Title = "【重要情報】組織の存在について",
                Body = "これまで別々の事件として扱ってきましたが、複数の事件に同じ組織が関与している可能性が高くなりました。\n\n空港を利用した国際的な密輸ネットワークが存在する疑いがあります。私たちはこれを「BLACK NETWORK」と呼んでいます。\n\nあなたが発見した情報は、今後の捜査にとって重要なものになります。" },
            new StoryMessage { Id = "P08", Sender = "警察（組織犯罪対策本部）", Tier = 2, Title = "【捜査情報】過去の記録の見直し",
                Body = "押収した取引メモの記号が解読できていません。メモに書かれた記号が、別の事件で見つかった何かを指しているかもしれません。\n\nCASE FILE で関係しそうな証拠を2つ選んで関連付け、照合を依頼してください。照合で確認できなかった関連は「関連の可能性」のまま残ります。" },
            new StoryMessage { Id = "P09", Sender = "警察（組織犯罪対策本部）", Tier = 3, Title = "【重要情報】取引メモの記号",
                Body = "メモの「▲」と「702」に注目してください。どちらも、これまでの事件の荷物や航空便に見覚えがあるはずです。" },
            new StoryMessage { Id = "P05", Sender = "警察（組織犯罪対策本部）", Tier = 3, Title = "【重要情報】最終作戦の準備",
                Body = $"USBメモリの解析で、組織の取引記録と今後の予定が見つかりました。組織は近く、{NetworkFlight}便で関係者を送り込むとみられます。\n\n最終作戦の準備を始めます。不足している情報があれば、引き続き通常業務の中で集めてください。" },
            new StoryMessage { Id = "P06", Sender = "警察（組織犯罪対策本部）", Tier = 3, Title = "【作戦】最終作戦の概要",
                Body = $"最終作戦の概要です。作戦の日、{NetworkFlight}便で組織の関係者が到着します。\n\n・運び屋は、これまでと同じ手口（容器・内張り・身体）を使うとみられます。\n・幹部「カラス」は他人の旅券を使う可能性があります。写真と本人の照合を徹底してください。\n・同じ便には一般の乗客も多く乗っています。無関係な乗客を止めないでください。\n\n通常の検査を装い、必要な確認を進めてください。" },
            new StoryMessage { Id = "P07", Sender = "警察（組織犯罪対策本部）", Tier = 3, Title = "【作戦開始】OPERATION: BLACK NETWORK",
                Body = $"作戦を開始します。{NetworkFlight}便が到着します。運び屋3人と「カラス」を確保してください。空港警備が待機しています。対象を確保したら「警備担当者・警察へ」で引き継いでください。" },
            new StoryMessage { Id = "G1", Sender = "警察（薬物対策課）", Tier = 1, Title = "【注意喚起】容器への隠匿", Body = "缶詰・ボトル・電子機器など、容器の中に物を隠す手口が報告されています。X線の濃さや重さに違和感があれば、中身を確かめてください。正常な容器も濃く写ることがあります。" },
            new StoryMessage { Id = "G2", Sender = "警察（薬物対策課）", Tier = 1, Title = "【注意喚起】荷物の構造を使った隠匿", Body = "スーツケースの底や内張りの下に、物を薄く広げて隠す手口があります。荷物全体の重さと、見えている中身の重さを比べるのも有効です。" },
            new StoryMessage { Id = "G3", Sender = "税関・監視部門", Tier = 1, Title = "【注意喚起】書類の確認", Body = "他人の旅券を使うなりすましが報告されています。旅券の写真と本人の顔を見比べてください。旧姓での予約など、正当な理由で名前が違うこともあります。" },
            new StoryMessage { Id = "G5", Sender = "警察（薬物対策課）", Tier = 1, Title = "【注意喚起】改造されたキャリーバッグ", Body = "キャリーバーの収納部など、キャリーバッグ本体を改造して物を隠す手口が報告されています。外からは分からず、ふつうのX線表示では金属の陰に隠れます。X線画面の「高透過」表示で収納部の中を確かめ、必要なら二次検査で本体を分解してください。" },
            new StoryMessage { Id = "G4", Sender = "税関・監視部門", Tier = 1, Title = "【注意喚起】公平な検査", Body = "緊張している・経由便を使っている、といった特徴だけで乗客を疑わないでください。不必要な別室での問診や身体検査は、乗客の負担になります。" },
        };

        public static StoryCase FindCase(string id) => Cases.Find(c => c.Id == id);
        public static EvidenceDef FindEvidence(string id) => Evidence.Find(e => e.Id == id);
        public static StoryMessage FindMessage(string id) => Messages.Find(m => m.Id == id);
        public static StoryMissionDef FindMission(string id) => Missions.FirstOrDefault(m => m.Id == id);
        public static ChapterDef Chapter(int no) => Chapters[UnityEngine.Mathf.Clamp(no, 1, Chapters.Length) - 1];
        public static IEnumerable<StoryCase> CasesFor(string missionId) => Cases.Where(c => c.Mission == missionId);
        public static int KeyEvidenceCount => Evidence.Count(e => e.Key);

        public static string CategoryName(EvidenceCategory c) => c switch
        {
            EvidenceCategory.Passenger => "乗客情報",
            EvidenceCategory.Baggage => "荷物情報",
            EvidenceCategory.Flight => "航空便情報",
            EvidenceCategory.Seizure => "押収品情報",
            EvidenceCategory.Document => "書類情報",
            EvidenceCategory.Police => "警察からの捜査情報",
            EvidenceCategory.Record => "過去の検査記録",
            _ => "専門職員による分析結果",
        };

        static StoryCase With(this StoryCase c, System.Action<StoryCase> a) { a(c); return c; }
    }
}
