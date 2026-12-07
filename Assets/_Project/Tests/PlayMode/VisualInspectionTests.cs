using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AirportSecurity.Tests
{
    /// <summary>
    /// 目視検査（3D表示）：荷物の開閉・中身の3D表示・選択・回転・詳細。中身は X線と同じデータから作られる。
    /// </summary>
    public class VisualInspectionTests
    {
        static GameManager GM => GameManager.Instance;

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
            ProgressManager.Instance.Data.tutorialDone = true;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ItemModels_EveryItemHasA3DModel()
        {
            yield return Load();
            var root = new GameObject("Test").transform;
            foreach (var item in BaggageManager.Instance.Catalog.items)
            {
                var t = new GameObject(item.id).transform; t.SetParent(root, false);
                float h = ItemModels.Build(item, t);
                Assert.Greater(h, 0f, item.id);
                // 形のデータから作る（缶・ボトル・袋・本は専用の形、ラベルも貼る）。大きさは X線と同じ
                Assert.Greater(t.GetComponentsInChildren<Renderer>().Length, 0, $"{item.id}：部品がある");
                Assert.IsTrue(ItemModels.HasLook(item.id), $"{item.id} の見た目（色・質感）");
                // 大きさが X線の形と合う（誤差 2cm）
                var b = t.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                var fp = item.Footprint / 100f;
                Assert.AreEqual(Mathf.Max(fp.x, fp.y), Mathf.Max(b.size.x, b.size.z), 0.02f + Mathf.Max(fp.x, fp.y) * 0.05f, item.id);
            }
            Object.Destroy(root.gameObject);
        }

        [UnityTest]
        public IEnumerator Contents_MatchXRayPlacement()
        {
            yield return Load();
            var cat = BaggageManager.Instance.Catalog;
            var bag = BaggageGenerator.Generate(cat.templates.First(t => t.requiredItems != null && t.requiredItems.Count > 0), 5);
            var root = new GameObject("Bag").transform;
            var list = ItemModels.BuildContents(bag, root, 0.01f);
            Assert.AreEqual(bag.Items.Count, list.Count, "中身の数が X線と同じ");
            for (int i = 0; i < list.Count; i++)
            {
                var p = bag.Items[i].position / 100f;
                Assert.AreEqual(-p.y, list[i].localPosition.x, 1e-4f);
                Assert.AreEqual(p.x, list[i].localPosition.z, 1e-4f);
                // 荷物の外にはみ出さない
                var size = bag.SizeCm / 100f;
                Assert.LessOrEqual(Mathf.Abs(list[i].localPosition.z), size.x / 2f);
                Assert.LessOrEqual(Mathf.Abs(list[i].localPosition.x), size.y / 2f);
            }
            Object.Destroy(root.gameObject);
        }

        [UnityTest]
        public IEnumerator Inspect_OpenSelectRotateDetailAndClose()
        {
            yield return Load();
            yield return DevActions.TakeTrainingBag();
            var bag = DevActions.Carry.Held;
            Assert.IsNotNull(bag);
            yield return DevActions.PlaceOnInspectionTable();
            yield return new WaitForSeconds(0.3f);
            yield return DevActions.OpenBagOnTable(bag);
            Assert.AreEqual(GameState.Inspect, GM.State);
            var insp = Object.FindAnyObjectByType<InspectUI>();
            yield return null;
            var stage = insp.Stage;
            Assert.IsNotNull(stage.Texture);
            Assert.AreEqual(bag.Data.Items.Count, stage.ItemCount, "3D表示の中身＝荷物の中身");
            Assert.Less(stage.Openness, 0.5f, "最初は閉じている");
            // 開けるにつれて蓋が開く
            float t = 0f; while (t < 6f && !bag.Data.SecondaryOpened) { t += Time.deltaTime; yield return null; }
            Assert.IsTrue(bag.Data.SecondaryOpened);
            t = 0f; while (t < 1.5f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(1f, stage.Openness, 1e-3f, "蓋が開ききる");

            // 3D表示の中のアイテムをクリックして選ぶ
            var cam = Object.FindObjectsByType<Camera>().First(c => c.name == "InspectCamera");
            int target = bag.Data.Items.Count - 1;
            var holder = GameObject.Find("Stage/Bag/Contents/Item" + target).transform;
            var center = holder.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; }).center;
            var vp = cam.WorldToViewportPoint(center);
            int picked = stage.Pick(new Vector2(vp.x, vp.y));
            Assert.GreaterOrEqual(picked, 0, "クリックした所のアイテムを選べる");
            insp.Select(picked);
            yield return null;
            Assert.AreEqual(picked, stage.Selected);

            // 詳しく見る：取り出して回す・拡大
            insp.ToggleDetail();
            Assert.IsTrue(stage.Detail);
            var turntable = GameObject.Find("Stage/Detail/Turntable").transform;
            var r0 = turntable.rotation;
            stage.Drag(new Vector2(120, 40));
            stage.Zoom(3f);
            t = 0f; while (t < 0.5f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.Greater(Quaternion.Angle(r0, turntable.rotation), 20f, "ドラッグでアイテムが回る");
            insp.ToggleDetail();
            Assert.IsFalse(stage.Detail, "荷物に戻す");

            // 検査を完了すると蓋が閉じる
            insp.Complete();
            t = 0f; while (t < 1.5f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.Less(stage.Openness, 0.05f, "検査が済むと蓋を閉じる");
            GM.CloseOverlay();
            yield return null;
            Assert.IsNull(GameObject.Find("Stage/Bag"), "閉じたら3D表示を片付ける");
        }

        [UnityTest]
        public IEnumerator Passengers_VariedLooksAndJointAnimation()
        {
            yield return Load();
            var cat = PassengerManager.Instance.Catalog;
            var styles = new System.Collections.Generic.HashSet<string>();
            var colors = new System.Collections.Generic.HashSet<Color>();
            var heights = new System.Collections.Generic.List<float>();
            int glasses = 0, outerwear = 0;
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("P" + i);
                var body = go.AddComponent<PassengerBody>();
                body.Build(cat, 1000 + i * 7);
                var names = go.GetComponentsInChildren<Renderer>().Select(r => r.name).ToList();
                foreach (var n in new[] { "Bun", "Ponytail", "HairLong", "Hat", "Skirt", "Shorts", "Beard", "Mustache" }) if (names.Contains(n)) styles.Add(n);
                if (names.Contains("Glasses")) glasses++;
                if (names.Contains("Jacket")) outerwear++;
                colors.Add(go.transform.Find("Rig/Torso").GetComponent<Renderer>().sharedMaterial.color);
                heights.Add(go.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y));
                Assert.IsNotNull(go.transform.Find("Rig/HeadPivot/Eye"), "顔（目）がある");
                Object.Destroy(go);
            }
            Assert.GreaterOrEqual(styles.Count, 6, "髪型・服装・ひげの種類：" + string.Join(",", styles));
            Assert.Greater(glasses, 3); Assert.Greater(outerwear, 3);
            Assert.GreaterOrEqual(colors.Count, 10, "服の色がばらつく");
            Assert.Greater(heights.Max() - heights.Min(), 0.15f, "身長がばらつく");

            // 歩くと膝が曲がる・荷物を差し出すと腕が前へ
            var w = new GameObject("Walker").AddComponent<PassengerBody>();
            w.Build(cat, 5);
            var knee = w.transform.Find("Rig/LegL/Knee");
            float maxKnee = 0f;
            for (int i = 0; i < 60; i++) { w.Animate(1.3f, 0.03f); maxKnee = Mathf.Max(maxKnee, knee.localEulerAngles.x); }
            Assert.Greater(maxKnee, 25f, "歩くと膝が曲がる");
            w.Reaching = true;
            for (int i = 0; i < 60; i++) w.Animate(0f, 0.03f);
            var hand = w.transform.Find("Rig/ArmR/Elbow/Hand");
            Assert.Greater(w.transform.InverseTransformPoint(hand.position).z, 0.25f, "荷物を差し出すと手が前に出る");
            // 制服：上着・帽子は外れる
            w.SetUniform(PassengerManager.Instance.Catalog.clothes[0]);
            Assert.IsTrue(w.GetComponentsInChildren<Renderer>().All(r => r.name != "Jacket" && r.name != "Hat"));
        }
    }
}
