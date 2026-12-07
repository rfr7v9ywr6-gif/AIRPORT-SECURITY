using System.Collections.Generic;
using System.Linq;

namespace AirportSecurity
{
    /// <summary>申告書（仕様書 5-1）：3つの質問への「はい／いいえ」と、申告内容の記述</summary>
    public class DeclarationForm
    {
        public bool FoodAnimalPlant;
        public bool CashValuables;
        public bool Prohibited;
        public string Contents;

        public bool Declared(DeclareGroup g) => g switch
        {
            DeclareGroup.FoodAnimalPlant => FoodAnimalPlant,
            DeclareGroup.CashValuables => CashValuables,
            DeclareGroup.Prohibited => Prohibited,
            _ => false,
        };

        public static string Question(DeclareGroup g) => g switch
        {
            DeclareGroup.FoodAnimalPlant => "肉製品・果物・植物・動物などを持っていますか",
            DeclareGroup.CashValuables => "100万円相当を超える現金・貴金属・高額品を持っていますか",
            DeclareGroup.Prohibited => "持ち込みが禁止・制限されている物を持っていますか",
            _ => "",
        };
    }

    /// <summary>
    /// 乗客1人のデータ（仕様書 5-1）：ID・名前・出発地・渡航先・旅行目的・荷物・申告内容・会話・検査結果・違反の有無。
    /// </summary>
    public class PassengerData
    {
        public string Id;
        public string Name;
        public string Origin;
        public string Destination;
        public string Purpose;
        public PassengerType Type;
        public Honesty Honesty;
        public float WalkSpeed = 1.2f;
        public bool MetalOnBody;
        public int AppearanceSeed;
        public BaggageInstance Bag;
        public DeclarationForm Form = new DeclarationForm();
        /// <summary>会話の記録（質問・回答）</summary>
        public readonly List<string> Conversation = new List<string>();
        public JudgmentResult Result;
        /// <summary>検査場に来た時刻（勤務時間）</summary>
        public float SpawnTime;
        /// <summary>判定を待ち始めた時刻（勤務時間。列で順番を待った時間は対応速度に含めない）。まだなら -1</summary>
        public float ReadyTime = -1f;
        /// <summary>警備員・探知犬などからの参考情報</summary>
        public readonly List<string> Hints = new List<string>();
        public bool DogAlert;
        /// <summary>イベント：特別検査の要請の対象・トラブル中</summary>
        public bool Intel;
        public bool Trouble;
        /// <summary>貨物（乗客ではなく荷主）</summary>
        public bool IsCargo;

        // ---------- 書類・渡航情報（一次検査） ----------
        public Passport Passport;
        public BoardingPass Boarding;
        /// <summary>便名・経由地（空なら直行）</summary>
        public string FlightNo = "";
        public string Transit = "";
        /// <summary>書類の問題（なりすまし・期限切れなど。旧姓は問題なし）</summary>
        public DocIssue DocIssue;

        // ---------- 問診（別室）で分かること ----------
        /// <summary>本人が言う滞在日数・航空券（復路）から分かる滞在日数</summary>
        public int StayDays = 7, TicketStayDays = 7;
        public string Hotel = "";
        /// <summary>荷物を誰が詰めたか（本人が言う内容）・本当のところ</summary>
        public bool PackedByOther;
        public bool AdmitsPackedByOther;
        /// <summary>緊張している（それだけでは違反の証拠にならない）</summary>
        public bool Nervous;
        public string TravelHistory = "";
        /// <summary>問診・確認で分かったこと（表示用）</summary>
        public readonly List<string> Findings = new List<string>();
        public int Contradictions;
        public bool Interviewed;
        /// <summary>別室での問診を指示した</summary>
        public bool InterviewRequested;
        /// <summary>身体検査機器などが身体の異常を知らせた（誤検知もある）</summary>
        public bool BodyAlert;

        // ---------- 身体への隠匿（専門職員の確認が必要） ----------
        public readonly List<ItemData> BodyItems = new List<ItemData>();
        public bool BodyChecked, BodyFound;

        // ---------- ストーリー ----------
        /// <summary>ストーリーの事件（無関係な乗客は null）</summary>
        public StoryCase Case;

        public bool HasViolation => (Bag != null && Bag.HasViolation) || BodyItems.Count > 0 || DocIssue == DocIssue.Impersonation || DocIssue == DocIssue.Expired;
        /// <summary>荷物・身体・書類にもとづく、疑う理由になりうる特徴（判断材料。これだけで違反とは決まらない）</summary>
        public bool HasRedFlag => DocIssue != DocIssue.None || Nervous || !string.IsNullOrEmpty(Transit) || (Bag != null && (Bag.ReinforcedBottom || !string.IsNullOrEmpty(Bag.TagMark))) || Case != null || DogAlert || Intel;
        public bool IsDeclared(ItemData item) => item != null && Form.Declared(item.Group);

        /// <summary>申告書のその質問に当たる物（食品・動植物は持ち込み可の物も含む：申告しておくのが正しい）</summary>
        public IEnumerable<ItemData> ItemsOf(DeclareGroup g) => Bag == null ? Enumerable.Empty<ItemData>() :
            Bag.Items.Select(p => p.item).Where(i => i != null && i.Group == g && (i.IsViolation || g == DeclareGroup.FoodAnimalPlant)).Distinct();
        public bool Has(DeclareGroup g) => ItemsOf(g).Any();
    }
}
