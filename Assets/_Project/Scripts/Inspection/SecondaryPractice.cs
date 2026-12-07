using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// 二次検査の練習（タイトル画面から）。二次検査室で、違反品が隠された荷物を次々に調べる。
    /// ・勤務・乗客・お金・ランクは関係しない。セーブデータは読み書きしない（練習中は保存を止める）
    /// ・「検査を完了」を押すと、隠されていた物を見つけられたか・違反品を正しく記録できたかを採点する
    /// ・問題が進むと、隠し方が増え、何も隠されていない荷物（補強板だけ）も混ざる
    /// </summary>
    public class SecondaryPractice : MonoBehaviour
    {
        public static SecondaryPractice Instance { get; private set; }
        public static bool Active => Instance != null && Instance.active;

        GameManager game;
        bool active, evaluated;
        int round, totalScore;
        float startTime;
        Baggage current;
        GameObject resultPanel;
        Text resultText, bannerText;
        GameObject banner;

        static readonly string[] Normals = { "tshirt", "jeans", "sweater", "book", "magazine", "toiletry", "shampoo", "cosmetics", "snacks", "souvenir", "canned_food", "coffee", "drink", "waterbottle", "camera", "laptop", "headphones", "shoes", "pouch", "charger", "umbrella" };
        static readonly string[] Containers = { "canned_food", "shampoo", "coffee", "book", "shoes", "camera", "laptop", "souvenir", "snacks" };
        static readonly string[] Payloads = { "drugs", "cash", "goldbar", "fakepassport", "seeds", "luxurywatch" };
        static readonly string[] VisibleViolations = { "jerky", "sausage", "apple", "mango", "knife", "scissors", "counterfeit", "medicine_bulk" };

        public int Round => round;
        public Baggage Current => current;
        public bool Evaluated => evaluated;
        public string LastResult { get; private set; } = "";

        /// <summary>タイトル画面から練習を始める</summary>
        public static void Begin(GameManager gm)
        {
            if (gm == null || gm.State != GameState.Title) return;
            var p = Instance != null ? Instance : new GameObject("SecondaryPractice").AddComponent<SecondaryPractice>();
            p.StartPractice(gm);
        }

        void Awake()
        {
            Instance = this;
            SaveManager.Suspended = false; // シーンを読み直したら（タイトルへ戻ったら）保存を元に戻す
            BuildUI();
        }

        void OnDestroy()
        {
            if (Instance == this) { Instance = null; SaveManager.Suspended = false; }
        }

        void StartPractice(GameManager gm)
        {
            game = gm;
            active = true;
            round = 0; totalScore = 0;
            SaveManager.Suspended = true; // 練習の結果でセーブデータを変えない
            ProgressManager.Instance?.StartPractice();
            game.SetState(GameState.Playing);
            banner.SetActive(true);
            NextBag();
        }

        /// <summary>次の荷物を検査台に置いて、二次検査の画面を開く</summary>
        public void NextBag()
        {
            if (!active) return;
            if (game.State == GameState.Inspect) game.CloseOverlay();
            if (current != null) Destroy(current.gameObject);
            round++;
            evaluated = false;
            resultPanel.SetActive(false);
            var data = MakeBag(round, System.Environment.TickCount ^ (round * 7919));
            current = BaggageManager.Instance.Spawn(data, CheckpointLayout.SecondaryTableTop + Vector3.up * 0.2f, Quaternion.identity);
            // 二次検査室の検査台の前に立つ
            var pc = game.Player != null ? game.Player.GetComponent<PlayerController>() : null;
            if (pc != null) { pc.Teleport(new Vector3(8.3f, 0.05f, 4.0f)); game.Player.transform.rotation = Quaternion.Euler(0f, 90f, 0f); }
            startTime = Time.time;
            game.OpenInspection(current);
            bannerText.text = $"<b>二次検査の練習</b>　第 {round} 問　合計 {totalScore} 点　<color=#9FB0C0>違反品と隠された物を見つけて記録し、「検査を完了」を押す（閉じたときは検査台の荷物を調べると戻れます）</color>";
        }

        /// <summary>練習用の荷物を作る（問題が進むほど難しい）</summary>
        public static BaggageInstance MakeBag(int round, int seed)
        {
            var rng = new System.Random(seed);
            var cat = BaggageManager.Instance.Catalog;
            ItemData F(string id) => cat.FindItem(id);
            var types = round <= 2 ? new[] { BagType.Suitcase } : new[] { BagType.Suitcase, BagType.CarryOn, BagType.Backpack, BagType.Duffel };
            var type = types[rng.Next(types.Length)];
            var items = new List<ItemData>();
            // 隠し場所になる入れ物を 1〜2 個
            int containers = 1 + rng.Next(2);
            for (int i = 0; i < containers; i++) items.Add(F(Containers[rng.Next(Containers.Length)]));
            int normals = 2 + rng.Next(3);
            for (int i = 0; i < normals; i++) items.Add(F(Normals[rng.Next(Normals.Length)]));
            bool clean = round >= 3 && rng.NextDouble() < 0.2; // 何も隠されていない荷物（見逃さないだけでなく、疑いすぎない練習）
            int hidden = clean ? 0 : round <= 2 ? 1 : 1 + rng.Next(2);
            int firstPayload = items.Count;
            for (int i = 0; i < hidden; i++) items.Add(F(Payloads[rng.Next(Payloads.Length)]));
            if (!clean && round >= 2 && rng.NextDouble() < 0.35) items.Add(F(VisibleViolations[rng.Next(VisibleViolations.Length)]));
            items.RemoveAll(x => x == null);
            var bag = BaggageGenerator.FromItems(type, items, "衣類・身の回り品", seed);
            // 隠す（1 問目は缶詰などの入れ物の中、2 問目からは内張り・本体の改造も）
            for (int i = 0; i < bag.Items.Count; i++)
            {
                var it = bag.Items[i];
                if (it.item == null || !Payloads.Contains(it.item.id) || it.conceal != Concealment.None) continue;
                var ways = new List<Concealment>();
                int host = Concealer.FindHost(bag, i, rng);
                if (host >= 0) ways.Add(Concealment.Container);
                if (round >= 2 && Concealer.LiningOk(bag.BagType)) ways.Add(Concealment.Lining);
                if (round >= 3 && Concealer.ShellOk(bag.BagType)) ways.Add(Concealment.Shell);
                if (ways.Count == 0) continue;
                var way = ways[rng.Next(ways.Count)];
                Concealer.Hide(bag, i, way, way == Concealment.Container ? host : -1);
            }
            if (bag.BagType == BagType.Suitcase && rng.NextDouble() < (clean ? 0.6 : 0.2)) bag.ReinforcedBottom = true;
            bag.Revealed = 1f; // X線検査は済んでいる
            return bag;
        }

        void Update()
        {
            if (!active || game == null) return;
            banner.SetActive(game.State == GameState.Playing || game.State == GameState.Inspect);
            if (current == null) return;
            var d = current.Data;
            if (!evaluated && d.SecondaryDone) { evaluated = true; Evaluate(d); }
            // 採点を出したあとは、画面を閉じても結果に戻る（次の荷物かタイトルへ）
            if (evaluated && game.State == GameState.Playing) game.OpenInspection(current);
            resultPanel.SetActive(evaluated && game.State == GameState.Inspect);
        }

        void Evaluate(BaggageInstance d)
        {
            var should = Enumerable.Range(0, d.Items.Count).Where(i => d.Items[i].item != null && d.Items[i].item.IsViolation).ToList();
            var flags = d.SecondaryFlags;
            int correct = should.Count(flags.Contains);
            var wrong = flags.Where(i => !should.Contains(i)).ToList();
            var missed = should.Where(i => !flags.Contains(i)).ToList();
            var hiddenIdx = Enumerable.Range(0, d.Items.Count).Where(i => d.Items[i].conceal != Concealment.None).ToList();
            int found = hiddenIdx.Count(d.Found.Contains);
            int score = Mathf.Clamp(100 - missed.Count * 30 - wrong.Count * 15, 0, 100);
            float sec = Time.time - startTime;
            if (score == 100 && sec < 90f) score += 10; // 手早く正確に調べた
            totalScore += score;
            string grade = score >= 100 ? "S" : score >= 85 ? "A" : score >= 60 ? "B" : "C";
            var sb = new StringBuilder();
            sb.Append($"<size=44><b>{grade}</b></size>　<size=30>{score} 点</size>　<color=#9FB0C0>（{sec:0} 秒）</color>\n\n");
            sb.Append(hiddenIdx.Count == 0 ? "この荷物には、何も隠されていませんでした。\n" : $"隠された物：{found} / {hiddenIdx.Count} 個を発見\n");
            sb.Append($"違反品の記録：正しく記録 {correct} / {should.Count}" + (wrong.Count > 0 ? $"　<color=#FFB060>問題ない物を記録 {wrong.Count}</color>" : "") + "\n");
            foreach (var i in hiddenIdx)
            {
                var it = d.Items[i];
                bool ok = d.Found.Contains(i);
                sb.Append($"\n{(ok ? "<color=#80F29A>○</color>" : "<color=#FF7060>×</color>")} {it.item.displayName}：{Concealer.MethodName(it.conceal)}" +
                          (it.conceal == Concealment.Container && it.host >= 0 ? $"（{d.Items[it.host].item.displayName}の中）" : ""));
                if (!ok) sb.Append($"\n　<color=#9FB0C0>{Hint(it.conceal)}</color>");
            }
            foreach (var i in missed.Where(i => !hiddenIdx.Contains(i)))
                sb.Append($"\n<color=#FF7060>×</color> {d.Items[i].item.displayName}：記録していない（{ItemData.CategoryName(d.Items[i].item.category)}）");
            if (d.ReinforcedBottom) sb.Append("\n\n<color=#9FB0C0>※ この荷物の底の硬さ・重さは、製品の補強板によるものでした</color>");
            var steps = new List<string>();
            if (d.ExteriorChecked) steps.Add("外装"); if (d.BagWeighed) steps.Add("全体の重さ"); if (d.DensityChecked) steps.Add("密度計"); if (d.Swabbed) steps.Add("拭き取り");
            if (d.Probed.Count > 0) steps.Add($"開封 {d.Probed.Count} 個"); if (d.LiningChecked) steps.Add("内張り"); if (d.ShellChecked) steps.Add("本体の分解");
            sb.Append($"\n\n<color=#66D1FF>行った工程</color>　{(steps.Count > 0 ? string.Join("・", steps) : "なし")}");
            LastResult = sb.ToString();
            resultText.text = LastResult;
            AudioManager.Play(score >= 85 ? Sfx.Notify : Sfx.Deny, 0.8f);
        }

        static string Hint(Concealment c) => c switch
        {
            Concealment.Container => "手がかり：その物の重さ・密度計の値が高い → 「選んだ物を開けて確認」",
            Concealment.Lining => "手がかり：内張りの縫い直し・底の密度が高い・全体が重い → 「内張り・底を調べる」",
            Concealment.Shell => "手がかり：キャリーバーのネジの跡・持ち手の密度が高い → 「本体を分解する」",
            _ => "",
        };

        /// <summary>練習をやめてタイトルへ（シーンを読み直す。保存の停止も元に戻る）</summary>
        public void Quit()
        {
            active = false;
            SaveManager.Suspended = false;
            game.ReturnToTitle();
        }

        void BuildUI()
        {
            var canvas = UIFactory.Canvas(transform, "PracticeCanvas", 17).transform;
            // 下の帯（二次検査の画面の下の余白）：何問目か・やること
            banner = UIFactory.Box(canvas, "PracticeBanner", new Vector2(0.5f, 0f), new Vector2(0, 2), new Vector2(1700, 36), new Color(0.02f, 0.05f, 0.09f, 0.88f), new Vector2(0.5f, 0f)).gameObject;
            bannerText = UIFactory.Label(banner.transform, "Text", "", 19, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1680, 34));
            banner.SetActive(false);
            // 採点（二次検査の画面の上に出す）
            var win = UIFactory.Window(canvas, "PracticeResult", "二次検査の練習 ― 採点", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980, 760));
            resultPanel = win.gameObject;
            resultText = UIFactory.Label(win.transform, "Text", "", 22, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(40, -86), new Vector2(900, 560), new Vector2(0f, 1f));
            resultText.horizontalOverflow = HorizontalWrapMode.Wrap; resultText.verticalOverflow = VerticalWrapMode.Truncate;
            resultText.lineSpacing = 1.1f;
            var next = UIFactory.Button(win.transform, "PracticeNext", "次の荷物へ", new Vector2(0.5f, 0f), new Vector2(-200, 40), new Vector2(360, 70), () => { AudioManager.Play(Sfx.UiClick); NextBag(); });
            next.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            var quit = UIFactory.Button(win.transform, "PracticeQuit", "タイトルへ戻る", new Vector2(0.5f, 0f), new Vector2(200, 40), new Vector2(360, 70), () => { AudioManager.Play(Sfx.UiClick); Quit(); });
            quit.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            resultPanel.SetActive(false);
        }
    }
}
