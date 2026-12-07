using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AirportSecurity.Tests
{
    /// <summary>税関検査マニュアル（検査員ハンドブック）とチュートリアル。</summary>
    public class ManualTests
    {
        static GameManager GM => GameManager.Instance;
        static ManualManager MM => ManualManager.Instance;
        static ProgressManager PG => ProgressManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
            PassengerManager.SuppressAutoSpawn = true;
            var s = SceneManager.GetSceneByName("Checkpoint");
            if (s.isLoaded)
            {
                var empty = SceneManager.CreateScene("Empty_" + Time.frameCount);
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        static IEnumerator Load()
        {
            SaveManager.UseInMemory = true;
            SaveManager.Delete();
            PassengerManager.SuppressAutoSpawn = true;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            yield return null;
        }

        static IEnumerator WaitUntil(System.Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (t < timeout && !cond()) { t += Time.unscaledDeltaTime; yield return null; }
        }

        [UnityTest]
        public IEnumerator Catalog_HasAllCategoriesAndCompletePages()
        {
            yield return Load();
            var cat = MM.Catalog;
            string[] subs = { "肉製品", "果物・野菜", "乳製品", "種子", "加工食品", "生きた動物", "植物", "希少動物の製品", "害虫・病害虫", "違法薬物", "偽ブランド品", "未申告の高額品", "不正な現金持ち込み", "偽造書類", "刃物", "銃器・弾薬", "爆発物の疑いがある物品", "その他の危険物" };
            foreach (var s in subs) Assert.IsTrue(cat.entries.Any(e => e.subcategory == s), $"小分類「{s}」がある");
            foreach (ManualCategory c in System.Enum.GetValues(typeof(ManualCategory))) Assert.IsTrue(cat.entries.Any(e => e.category == c));
            foreach (var e in cat.entries)
            {
                Assert.IsNotEmpty(e.title, e.id);
                Assert.Greater(e.items.Count, 0, $"{e.id} に該当アイテムがある");
                Assert.IsNotEmpty(e.problem, $"{e.id}：何が問題か");
                Assert.GreaterOrEqual(e.checkpoints.Count, 2, $"{e.id}：確認ポイント");
                Assert.IsNotEmpty(e.response, $"{e.id}：対応");
                Assert.Greater(e.similar.Count, 0, $"{e.id}：類似アイテム");
                var tex = IllustrationRenderer.Render(e.items[0], e.colors);
                Assert.IsNotNull(tex, $"{e.id} のイラスト");
                var px = tex.GetPixels();
                Assert.IsTrue(px.Any(p => Mathf.Abs(p.r - 0.95f) > 0.05f || Mathf.Abs(p.g - 0.95f) > 0.05f), $"{e.id} のイラストに絵が描かれている");
                Assert.IsNotNull(IllustrationRenderer.RenderXRay(e.items[0], BaggageManager.Instance.XRayConfig), $"{e.id} のX線像");
            }
            // 国・地域
            Assert.AreEqual(1, cat.countries.Count, "プレイする税関は日本だけ");
            string[] codes = { "JP" };
            foreach (var code in codes)
            {
                var rs = cat.countries.FirstOrDefault(c => c.code == code);
                Assert.IsNotNull(rs, $"{code} の規則");
                Assert.IsNotEmpty(rs.sources, $"{code} の出典");
                Assert.IsNotEmpty(rs.disclaimer, $"{code} の注意書き");
                Assert.AreEqual(cat.entries.Count, rs.manualRules.Count, $"{code} はすべての項目に判定がある");
            }
            Assert.IsTrue(cat.countries[0].manualRules.Any(r => r.gameOnly), "ゲーム独自のルールを区別している");
        }

        [UnityTest]
        public IEnumerator JapanRules_StatusAndJudgment()
        {
            yield return Load();
            var cat = MM.Catalog;
            var jp = cat.countries[0];
            Assert.AreEqual("JP", jp.code);
            Assert.AreEqual(ManualStatus.Conditional, MM.Status(cat.Find("dairy"), jp), "乳製品は条件付き");
            Assert.AreEqual(ManualStatus.Allowed, MM.Status(cat.Find("honey"), jp), "はちみつは持ち込み可");
            Assert.AreEqual(ManualStatus.Prohibited, MM.Status(cat.Find("drugs"), jp));
            var cheese = BaggageManager.Instance.Catalog.FindItem("cheese");
            Assert.AreEqual(Disposition.Agency, jp.Resolve(cheese, true), "申告ありは検疫所へ");
            Assert.AreEqual(Disposition.Confiscate, jp.Resolve(cheese, false), "申告なしは没収");
            StringAssert.Contains("100万円", MM.Note(cat.Find("cash"), jp, out _));
            foreach (var m in PG.Missions) { Assert.IsNull(m.ruleSet, $"{m.id} は日本の規則"); Assert.IsTrue(string.IsNullOrEmpty(m.airportName), $"{m.id} は日本の検査場"); }
            ShiftManager.Instance.StartShift(PG.FindMission("m01_training"));
            Assert.AreSame(jp, JudgmentManager.Instance.Rules, "勤務中も日本の規則");
            Assert.AreSame(jp, MM.CurrentCountry);
            ShiftManager.Instance.EndShift(true);
        }

        [UnityTest]
        public IEnumerator Unlock_ByMissionAndByDiscovery()
        {
            yield return Load();
            var cat = MM.Catalog;
            Assert.IsTrue(MM.IsUnlocked(cat.Find("fruit")), "最初は簡単な食品・植物から");
            Assert.IsTrue(MM.IsUnlocked(cat.Find("plant")));
            Assert.IsFalse(MM.IsUnlocked(cat.Find("dairy")));
            Assert.IsFalse(MM.IsUnlocked(cat.Find("drugs")));
            // ミッションが解放されると項目が増え、通知される
            string toast = null;
            GM.Notified += s => toast = s;
            PG.Data.Record("m01_training", true).cleared = true;
            PG.ApplyShift(new ShiftResult { Mission = PG.FindMission("m01_training"), Cleared = true, Grade = "B" });
            Assert.IsTrue(MM.IsUnlocked(cat.Find("dairy")), "次のミッションの対象が追加される");
            StringAssert.Contains("マニュアル", toast);
            StringAssert.Contains("新しいカテゴリー", toast, "新しいカテゴリー（密輸・不正品）の登場を知らせる");
            Assert.IsTrue(MM.IsNew(cat.Find("dairy")), "新しい項目に印が付く");
            // 勤務中に発見した物は、記録され復習できる（未掲載なら追加される）
            var d = PassengerGenerator.Create(PM.Catalog, PM.Catalog.Find(PassengerType.Smuggler), BaggageManager.Instance.Catalog.FindTemplate("drugs"), new System.Random(1));
            d.Bag.Revealed = 1f;
            JudgmentManager.Instance.Judge(d, Decision.Security);
            Assert.IsTrue(MM.IsUnlocked(cat.Find("drugs")), "発見した物がマニュアルに追加される");
            StringAssert.Contains("違法薬物", toast);
            Assert.AreEqual(1, MM.Discoveries(cat.Find("drugs")));
            Assert.Contains(cat.Find("drugs"), MM.Search("", null, true), "発見したものだけを表示できる");
        }

        [UnityTest]
        public IEnumerator UI_OpenAnytimeSearchAndDetail()
        {
            yield return Load();
            var ui = Object.FindAnyObjectByType<ManualUI>();
            GM.OpenManual();
            yield return null;
            Assert.AreEqual(GameState.Manual, GM.State);
            Assert.IsTrue(ui.IsOpen);
            ui.SetQuery("りんご");
            yield return null;
            yield return null;
            Assert.AreEqual(1, ui.ShownCount, "検索で絞り込める（ひらがな）");
            Assert.AreEqual("fruit", ui.Selected.id);
            StringAssert.Contains("植物検疫", ui.DetailText, "何が問題かを説明する");
            StringAssert.Contains("確認するポイント", ui.DetailText);
            StringAssert.Contains("条件付き", ui.DetailText, "持ち込みの判定");
            StringAssert.Contains("類似", ui.DetailText);
            StringAssert.Contains("出典", ui.FooterText, "出典を表示する");
            ui.SetQuery("ナイフ");
            yield return null;
            Assert.AreEqual("blades", ui.Selected.id, "カタカナでも探せる");
            StringAssert.Contains("ゲーム独自", ui.DetailText, "ゲーム独自のルールを区別して表示");
            ui.SetQuery("");
            ui.Select(MM.Catalog.Find("fruit"));
            yield return null;
            StringAssert.Contains("日本", ui.DetailText, "日本の規則で判定を表示");
            StringAssert.DoesNotContain("各国", ui.DetailText, "ほかの国は載せない");
            GM.CloseManual();
            Assert.AreEqual(GameState.Playing, GM.State);

            // 乗客対応の途中でも開け、閉じると元の画面に戻る
            var p = PM.Spawn(PM.Generate(PassengerType.Tourist));
            yield return null;
            p.WarpToWaiting();
            yield return DevActions.Talk(p);
            Assert.AreEqual(GameState.Talk, GM.State);
            GM.OpenManual();
            Assert.AreEqual(GameState.Manual, GM.State);
            GM.CloseManual();
            Assert.AreEqual(GameState.Talk, GM.State, "検査中でも確認できる");
            GM.CloseOverlay();
            // 二次検査画面から、そのアイテムのページを開く
            ManualUI.OpenFor(BaggageManager.Instance.Catalog.FindItem("apple"));
            yield return null;
            Assert.AreEqual("fruit", ui.Selected.id);
            GM.CloseManual();
        }

        [UnityTest]
        public IEnumerator Tutorial_GuidesFirstShiftWithManual()
        {
            yield return Load();
            var tut = TutorialManager.Instance;
            Assert.IsFalse(tut.Active);
            PassengerManager.SuppressAutoSpawn = false;
            PM.FirstDelay = 0.1f;
            ShiftManager.Instance.StartShift(PG.FindMission("m01_training"));
            Assert.IsTrue(tut.Active, "最初の勤務でチュートリアルが始まる");
            Assert.AreEqual(0, tut.Step);
            yield return WaitUntil(() => PM.Passengers.Count > 0, 5f);
            var first = PM.Passengers[0];
            Assert.IsTrue(first.Data.Bag.Items.Any(x => x.item.category == ItemCategory.Quarantine), "最初の乗客は簡単な食品（果物）");
            PassengerManager.SuppressAutoSpawn = true;
            GM.OpenManual();
            yield return null;
            Assert.AreEqual(1, tut.Step, "マニュアルを開くと次へ");
            Object.FindAnyObjectByType<ManualUI>().Select(MM.Catalog.Find("fruit"));
            yield return null;
            Assert.AreEqual(2, tut.Step, "果物のページを読むと次へ");
            GM.CloseManual();
            GM.XRay.SetPower(true);
            GM.Belt.SetRunning(true);
            yield return null;
            Assert.AreEqual(3, tut.Step, "装置を動かすと次へ");
            StringAssert.Contains("X線モニター", tut.Text);
            ShiftManager.Instance.EndShift(true);
            Assert.IsFalse(tut.Active);
            Assert.IsTrue(PG.Data.tutorialDone, "チュートリアルは一度だけ");
            GM.CloseShiftResult();
            ShiftManager.Instance.StartShift(PG.FindMission("m01_training"));
            Assert.IsFalse(tut.Active);
        }
    }
}
