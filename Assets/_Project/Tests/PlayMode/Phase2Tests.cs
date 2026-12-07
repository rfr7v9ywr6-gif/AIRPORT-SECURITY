using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// Phase 2（荷物検査）の完成条件：荷物を検査台（ベルト）に置き、X線画面で中身を確認できる。
    /// </summary>
    public class Phase2Tests
    {
        static GameManager GM => GameManager.Instance;
        static BaggageManager BM => BaggageManager.Instance;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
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
            PassengerManager.SuppressAutoSpawn = true; // 乗客が来ると Phase 1・2 の確認の邪魔になる
            SaveManager.UseInMemory = true; // 本物のセーブデータに書かない
            SaveManager.Delete();
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            // 研修用の荷物を荷物置き台に1つ置いておく
            BM.Spawn(BM.CreateNextData(), L.InitialBagPos, Quaternion.identity);
            yield return null;
        }

        /// <summary>トレイがあとから流れて表示が切り替わらないように片付ける</summary>
        static void RemoveTrays()
        {
            foreach (var b in Object.FindObjectsByType<Baggage>()) if (b.IsTray) Object.Destroy(b.gameObject);
        }

        static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.deltaTime; yield return null; }
        }

        static IEnumerator WaitUntil(System.Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (t < timeout && !cond()) { t += Time.deltaTime; yield return null; }
        }

        // ================= データ =================

        [UnityTest]
        public IEnumerator Data_CatalogCoversAllCategories()
        {
            yield return Load();
            var cat = BM.Catalog;
            Assert.GreaterOrEqual(cat.items.Count, 40, "アイテムの数");
            foreach (ItemCategory c in System.Enum.GetValues(typeof(ItemCategory)))
                Assert.IsTrue(cat.items.Any(i => i.category == c), $"{ItemData.CategoryName(c)} のアイテムがある");
            foreach (var i in cat.items)
            {
                Assert.IsFalse(string.IsNullOrEmpty(i.displayName), i.id);
                Assert.Greater(i.shapes.Count, 0, $"{i.id} にX線の形がある");
            }
            Assert.GreaterOrEqual(cat.templates.Count, 20, "荷物の検査データの数");
            for (int d = 1; d <= 5; d++) Assert.IsTrue(cat.templates.Any(t => t.difficulty == d), $"難易度 {d} の検査データがある");
            Assert.IsTrue(cat.templates.Any(t => t.requiredItems.All(i => !i.IsViolation)), "違反の無い荷物もある");
            Assert.IsNotNull(cat.trayTemplate);
        }

        [UnityTest]
        public IEnumerator Generator_IsDeterministicAndKeepsItemsInsideBag()
        {
            yield return Load();
            foreach (var t in BM.Catalog.templates)
            {
                var a = BaggageGenerator.Generate(t, 1234, "A");
                var b = BaggageGenerator.Generate(t, 1234, "B");
                Assert.AreEqual(a.Items.Count, b.Items.Count, t.id);
                for (int i = 0; i < a.Items.Count; i++)
                {
                    Assert.AreSame(a.Items[i].item, b.Items[i].item, "同じ種から同じ荷物");
                    Assert.AreEqual(a.Items[i].position, b.Items[i].position);
                }
                var half = new Vector2(a.SizeCm.x, a.SizeCm.y) / 2f;
                foreach (var p in a.Items)
                {
                    Assert.LessOrEqual(Mathf.Abs(p.position.x), half.x, $"{t.id}: {p.item.id} が荷物の中にある");
                    Assert.LessOrEqual(Mathf.Abs(p.position.y), half.y, $"{t.id}: {p.item.id} が荷物の中にある");
                }
                foreach (var r in t.requiredItems) Assert.IsTrue(a.Items.Any(p => p.item == r), $"{t.id} に {r.id} が入る");
                Assert.AreEqual(t.requiredItems.Any(i => i.IsViolation), a.HasViolation, $"{t.id} の違反の有無");
            }
            var c = BaggageGenerator.Generate(BM.Catalog.FindTemplate("tourist"), 1);
            var d = BaggageGenerator.Generate(BM.Catalog.FindTemplate("tourist"), 2);
            Assert.IsFalse(c.Items.Count == d.Items.Count && c.Items.Select(x => x.position).SequenceEqual(d.Items.Select(x => x.position)), "種が違えば中身や配置が変わる");
        }

        // ================= X線画像 =================

        static Color Center(XRayViewMode mode, ItemData item, float revealed = 1f)
        {
            var bag = new BaggageInstance { Id = "T", BagType = BagType.Box, Declaration = "" };
            bag.Items.Add(new ItemPlacement { item = item, position = Vector2.zero, rotation = 0f });
            var cfg = ScriptableObject.CreateInstance<XRayConfig>();
            cfg.noise = 0f;
            var img = bag.GetImage(cfg);
            var tex = img.CreateTexture();
            img.Paint(tex, cfg, mode, revealed, true);
            var c = tex.GetPixel(img.Width / 2, img.Height / 2);
            Object.Destroy(tex);
            return c;
        }

        [UnityTest]
        public IEnumerator XRayImage_ColorsFollowMaterials()
        {
            yield return Load();
            var cat = BM.Catalog;
            var gold = Center(XRayViewMode.Color, cat.FindItem("goldbar"));
            Assert.Greater(gold.b, gold.r, "金属は青く写る");
            Assert.Less(gold.r + gold.g + gold.b, 1.2f, "厚い金属は暗く写る");
            var apple = Center(XRayViewMode.Color, cat.FindItem("orange"));
            Assert.Greater(apple.r, apple.b + 0.1f, "有機物は橙に写る");
            var plant = Center(XRayViewMode.Color, cat.FindItem("plant"));
            Assert.Greater(plant.g, plant.b, "土（無機物）は緑に写る");
            var gray = Center(XRayViewMode.Grayscale, cat.FindItem("goldbar"));
            Assert.AreEqual(gray.r, gray.b, 0.01f, "白黒モード");
            var organicOnly = Center(XRayViewMode.OrganicOnly, cat.FindItem("goldbar"));
            Assert.LessOrEqual(organicOnly.b, organicOnly.r + 0.02f, "有機物モードでは金属が青く写らない");
            var unscanned = Center(XRayViewMode.Color, cat.FindItem("goldbar"), 0f);
            Assert.Less(unscanned.r + unscanned.g + unscanned.b, 0.4f, "写っていない部分は暗い");
        }

        // ================= 持つ・置く =================

        [UnityTest]
        public IEnumerator Bag_StartsOnLoadingTable()
        {
            yield return Load();
            Assert.AreEqual(1, BM.Active.Count, "開始時に荷物が1つある");
            var bag = BM.Active[0];
            yield return Wait(0.5f);
            Assert.AreEqual(L.Lane1X, bag.transform.position.x, 0.05f);
            Assert.AreEqual(L.BeltTop, bag.transform.position.y, 0.03f, "荷物置き台の上");
            Assert.IsNotNull(bag.Data);
            Assert.IsFalse(string.IsNullOrEmpty(bag.Data.Declaration), "申告内容がある");
        }

        [UnityTest]
        public IEnumerator Carry_TakeFromDispenserAndPlaceOnBelt()
        {
            yield return Load();
            yield return DevActions.TakeTrainingBag();
            Assert.IsTrue(DevActions.Carry.IsHolding, "研修用の荷物を受け取って持つ");
            Assert.AreEqual(2, BM.Active.Count);
            var bag = DevActions.Carry.Held;
            yield return DevActions.PlaceOnLane(-1.6f);
            Assert.IsFalse(DevActions.Carry.IsHolding, "置いた");
            yield return Wait(0.5f);
            Assert.AreEqual(L.Lane1X, bag.transform.position.x, 0.05f, "ベルトの中央に寄る");
            Assert.AreEqual(L.BeltTop, bag.transform.position.y, 0.03f, "ベルトの上");
            Assert.Greater(Mathf.Abs(bag.transform.forward.z), 0.99f, "ベルトの向きにそろう");
            // もう一度持てる
            yield return DevActions.PickUp(bag);
            Assert.AreSame(bag, DevActions.Carry.Held);
        }

        [UnityTest]
        public IEnumerator Carry_RefusesBadPlacements()
        {
            yield return Load();
            yield return DevActions.TakeTrainingBag();
            // 壁を見ている
            GM.Player.Teleport(new Vector3(-10.5f, 0.02f, -1f));
            GM.Player.View.SetLook(-90f, 0f);
            Physics.SyncTransforms();
            Assert.IsFalse(DevActions.Carry.FindPlacement(out _, out _, out var reason));
            Assert.IsNotNull(reason);
            GM.Interaction.Interact();
            Assert.IsTrue(DevActions.Carry.IsHolding, "置けない場所では持ったまま");
            // ほかの荷物と重なる場所
            var first = BM.Active.First(b => b != DevActions.Carry.Held);
            yield return DevActions.PlaceOnLane(first.transform.position.z);
            Assert.IsTrue(DevActions.Carry.IsHolding, "ほかの荷物に重ねて置けない");
            // 持っている間はほかの荷物を持てない
            Assert.IsFalse(first.CanInteract(GM.Interaction));
        }

        // ================= スキャン =================

        [UnityTest]
        public IEnumerator Scan_RevealsImageAsBagPassesThroughTunnel()
        {
            yield return Load();
            var bag = BM.Active[0];
            yield return DevActions.PickUp(bag);
            RemoveTrays();
            yield return DevActions.PlaceOnLane(-1.6f);
            Assert.IsFalse(DevActions.Carry.IsHolding);
            Assert.AreEqual(ScanState.NotScanned, bag.Data.Scan);
            BaggageInstance completed = null;
            GM.XRay.ScanCompleted += b => completed = b;
            GM.XRay.SetPower(true);
            GM.Belt.SetRunning(true);
            Time.timeScale = 4f;
            yield return WaitUntil(() => bag.Data.Scan == ScanState.Partial, 30f);
            Assert.AreEqual(ScanState.Partial, bag.Data.Scan, "トンネルを通る間は途中まで写る");
            var display = DevActions.Monitor.Display;
            Assert.AreSame(bag.Data, display.Current, "モニターは新しく入った荷物を表示する");
            float partial = bag.Data.Revealed;
            yield return WaitUntil(() => bag.Data.Scan == ScanState.Complete, 30f);
            Assert.AreEqual(ScanState.Complete, bag.Data.Scan, "通り抜けると全部写る");
            Assert.Greater(bag.Data.Revealed, partial);
            Assert.AreSame(bag.Data, completed);
            Assert.IsNotNull(display.Texture);
            Assert.AreSame(bag.Data, GM.XRay.Latest);
            // 画像は荷物データの大きさに対応する
            var img = bag.Data.GetImage(display.Config);
            Assert.AreEqual(Mathf.RoundToInt(bag.Data.SizeCm.x * display.Config.pixelsPerCm), display.Texture.width);
            Assert.AreEqual(img.Height, display.Texture.height);
            // 出口まで運ばれる
            yield return WaitUntil(() => bag.transform.position.z > L.BeltEndZ, 40f);
            Assert.Greater(bag.transform.position.z, L.BeltEndZ);
        }

        [UnityTest]
        public IEnumerator XRayScreen_ZoomPanModesAndMarks()
        {
            yield return Load();
            var bag = BM.Active[0];
            yield return DevActions.PickUp(bag);
            RemoveTrays();
            yield return DevActions.PlaceOnLane(-1.6f);
            GM.XRay.SetPower(true);
            GM.Belt.SetRunning(true);
            Time.timeScale = 4f;
            yield return WaitUntil(() => bag.Data.Scan == ScanState.Complete, 30f);
            GM.Belt.SetRunning(false);
            Time.timeScale = 1f;

            yield return DevActions.Use(DevActions.Monitor);
            Assert.AreEqual(GameState.Focus, GM.State);
            Assert.IsTrue(Cursor.visible || Application.isBatchMode, "X線画面ではカーソルを出す");
            yield return Wait(1f);
            var ui = Object.FindAnyObjectByType<XRayScreenUI>();
            Assert.IsTrue(ui.IsOpen, "X線検査画面が開く");
            StringAssert.Contains(bag.Data.Declaration, ui.InfoText, "申告内容を表示");
            StringAssert.Contains(bag.Data.Id, ui.InfoText);

            var d = DevActions.Monitor.Display;
            d.ZoomBy(2f);
            Assert.AreEqual(2f, d.Zoom, 0.001f);
            Assert.AreEqual(0.5f, Mathf.Abs(d.UvRect.width), 0.001f, "拡大すると表示範囲が狭くなる");
            var c0 = d.Center;
            d.PanBy(new Vector2(0.1f, 0.05f));
            Assert.AreNotEqual(c0, d.Center, "表示位置を動かせる");
            d.PanBy(new Vector2(5f, 5f));
            Assert.LessOrEqual(d.Center.x, 0.75f + 1e-4f, "画像の外へは動かない");
            d.ResetView();
            Assert.AreEqual(1f, d.Zoom);

            var before = d.Texture.GetPixels32();
            d.SetMode(XRayViewMode.Inverted);
            yield return null;
            var after = d.Texture.GetPixels32();
            Assert.IsTrue(before.Where((p, i) => !p.Equals(after[i])).Any(), "表示モードで画像が変わる");

            d.AddMark(new Vector2(0.4f, 0.5f));
            Assert.AreEqual(1, bag.Data.Marks.Count, "疑わしい箇所に印を付けられる");
            var v = d.ImageToView(d.ViewToImage(new Vector2(0.3f, 0.7f)));
            Assert.AreEqual(0.3f, v.x, 1e-4f, "画面の位置と画像の位置を正しく変換する");
            d.ClearMarks();
            Assert.AreEqual(0, bag.Data.Marks.Count);
            GM.ExitFocus();
            yield return Wait(0.5f);
            Assert.IsFalse(ui.IsOpen);
        }

        [UnityTest]
        public IEnumerator Return_RemovesBagAndDispenserHasLimit()
        {
            yield return Load();
            var bag = BM.Active[0];
            yield return DevActions.PickUp(bag);
            Assert.IsTrue(DevActions.Carry.IsHolding);
            yield return DevActions.Use(DevActions.ReturnCart);
            Assert.IsFalse(DevActions.Carry.IsHolding);
            Assert.AreEqual(1, BM.ReturnedCount, "回収した");
            Assert.AreEqual(0, BM.Active.Count);
            yield return null;
            Assert.IsTrue(bag == null, "荷物は片付けられる");

            for (int i = 0; i < BM.MaxActiveBags; i++) BM.Spawn(BM.CreateNextData(), new Vector3(-8f + i * 0.8f, 0.05f, 6f), Quaternion.identity);
            Assert.IsFalse(BM.CanSpawn(out var reason), "上限を超えて荷物を出さない");
            StringAssert.Contains("回収", reason);
            Assert.IsFalse(DevActions.Dispenser.CanInteract(GM.Interaction));
        }
    }
}
