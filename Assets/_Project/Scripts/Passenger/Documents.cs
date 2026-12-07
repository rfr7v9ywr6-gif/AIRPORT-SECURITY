using System;
using System.Linq;

namespace AirportSecurity
{
    /// <summary>書類の問題。旧姓・期限が近いは正常（誤検知の原因になる）</summary>
    public enum DocIssue { None, MaidenName, ExpiringSoon, Impersonation, Expired }

    /// <summary>旅券（パスポート）</summary>
    public class Passport
    {
        public string Name, Nationality, Number, FormerName = "";
        public DateTime Expiry;
        /// <summary>写真の顔（乗客の見た目の番号と同じなら本人）</summary>
        public int PhotoSeed;
    }

    /// <summary>搭乗券（搭乗情報）</summary>
    public class BoardingPass
    {
        public string Name, FlightNo, From, Transit = "", Seat;
    }

    /// <summary>書類（旅券・搭乗券）と渡航情報を作る</summary>
    public static class Documents
    {
        /// <summary>ゲームの中の日付</summary>
        public static readonly DateTime Today = new DateTime(2026, 12, 1);

        static readonly string[] Airlines = { "SK", "PA", "NE", "JL", "AU", "EV" };
        static readonly string[] Hotels = { "ホテル・サクラ東京", "ベイサイドホテル", "シティイン新宿", "友人宅", "実家", "ホテル・グランカナル", "ゲストハウス浅草", "社員寮" };
        static readonly string[] Trips = { "半年以内の渡航：なし", "先月：ソウル", "3か月前：バンコク", "今年：出張で3回", "先月：シンガポール", "半年前：ホノルル" };

        public static string Country(string origin)
        {
            if (string.IsNullOrEmpty(origin)) return "不明";
            int a = origin.IndexOf('（'), b = origin.IndexOf('）');
            return a >= 0 && b > a ? origin.Substring(a + 1, b - a - 1) : origin;
        }

        static bool Latin(string name) => name.Any(c => c < 128 && char.IsLetter(c));

        public static void Fill(PassengerData p, Random rng)
        {
            p.Passport = new Passport
            {
                Name = p.Name,
                Nationality = Latin(p.Name) ? Country(p.Origin) : "日本",
                Number = $"{(char)('A' + rng.Next(26))}{(char)('A' + rng.Next(26))}{rng.Next(1000000, 9999999)}",
                Expiry = Today.AddDays(200 + rng.Next(3000)),
                PhotoSeed = p.AppearanceSeed,
            };
            p.FlightNo = $"{Airlines[rng.Next(Airlines.Length)]}{rng.Next(100, 990)}";
            p.Boarding = new BoardingPass { Name = p.Name, FlightNo = p.FlightNo, From = p.Origin, Seat = $"{rng.Next(10, 60)}{(char)('A' + rng.Next(8))}" };
            p.StayDays = p.Type switch
            {
                PassengerType.Business => 2 + rng.Next(5),
                PassengerType.Family => 5 + rng.Next(10),
                PassengerType.Student => 30 + rng.Next(150),
                _ => 4 + rng.Next(8),
            };
            p.TicketStayDays = p.StayDays;
            p.Hotel = Hotels[rng.Next(Hotels.Length)];
            p.TravelHistory = Trips[rng.Next(Trips.Length)];
        }

        public static void SetFlight(PassengerData p, string flight, string transit)
        {
            p.FlightNo = flight; p.Transit = transit ?? "";
            if (p.Boarding != null) { p.Boarding.FlightNo = flight; p.Boarding.Transit = p.Transit; }
            if (p.Bag != null) p.Bag.FlightNo = flight;
        }

        /// <summary>旧姓で航空券を予約している（正常。旅券に旧姓の記載がある）</summary>
        public static void MakeMaidenName(PassengerData p)
        {
            string former = Latin(p.Name) ? "Taylor " + p.Name.Split(' ')[0] : "田中 " + (p.Name.Contains(' ') ? p.Name.Split(' ')[1] : p.Name);
            if (former == p.Name) former = Latin(p.Name) ? "Moore " + p.Name.Split(' ')[0] : "小林 " + p.Name.Split(' ').Last();
            p.DocIssue = DocIssue.MaidenName;
            p.Passport.FormerName = former;
            p.Boarding.Name = former;
        }

        /// <summary>他人の旅券を使っている（写真が本人と違う）</summary>
        public static void MakeImpersonation(PassengerData p, Random rng)
        {
            p.DocIssue = DocIssue.Impersonation;
            p.Passport.PhotoSeed = p.AppearanceSeed ^ (0x5A5A5A + rng.Next(1, 999999));
        }

        public static bool IsExpired(Passport pp) => pp != null && pp.Expiry < Today;
        public static string Date(DateTime d) => $"{d.Year}年{d.Month}月{d.Day}日";

        public static string IssueName(DocIssue d) => d switch
        {
            DocIssue.MaidenName => "旧姓での予約（説明があれば問題なし）",
            DocIssue.ExpiringSoon => "有効期限が近い（問題なし）",
            DocIssue.Impersonation => "なりすまし（他人の旅券）",
            DocIssue.Expired => "旅券の有効期限切れ",
            _ => "なし",
        };
    }
}
