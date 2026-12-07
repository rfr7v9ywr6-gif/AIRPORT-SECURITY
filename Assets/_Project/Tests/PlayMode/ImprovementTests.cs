using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AirportSecurity.Tests
{
    /// <summary>改善：二次検査室に入る流れ・改造されたキャリーバッグと高透過・複数の処理の選択・人物の形</summary>
    public class ImprovementTests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;
        static BaggageCatalog Cat => BaggageManager.Instance.Catalog;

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
        public IEnumerator Secondary_PassengerEntersRoom_BagBroughtToTable()
        {
            yield return Load();
            var p = PM.Spawn(PM.CreateFromTemplate(PassengerType.Tourist, "tourist"));
            p.WarpToWaiting();
            yield return null;
            PM.Resolve(p, Decision.AdditionalInspection);
            Time.timeScale = 6f;
            float t = 0f;
            while (t < 30f && p.State != PassengerState.SecondaryWaiting) { t += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSeconds(1.5f);
            Time.timeScale = 1f;
            Assert.AreEqual(PassengerState.SecondaryWaiting, p.State);
            var pos = p.transform.position;
            Assert.IsTrue(pos.x > CheckpointLayout.RoomX0 && pos.x < CheckpointLayout.RoomX1 && pos.z > CheckpointLayout.RoomZ0 && pos.z < CheckpointLayout.RoomZ1, $"乗客が二次検査室の中にいる {pos}");
            Assert.IsTrue(GM.SecondaryDoor.IsOpen, "ドアが開いている");
            Assert.IsTrue(p.BagObject.OnInspectionTable, "荷物が検査台に運ばれている");
            p.BagObject.Interact(GM.Interaction);
            Assert.AreEqual(GameState.Inspect, GM.State, "検査台の荷物を開けられる");
            GM.CloseOverlay();
            PM.Resolve(p, Decision.Pass);
            Assert.AreEqual(PassengerState.Leaving, p.State);
        }

        /// <summary>検査が終わった乗客は、どこから・どの判定でも、ベルトや壁を通り抜けずに北の出口から出ていく</summary>
        [UnityTest]
        public IEnumerator LeavingPassengers_WalkClearRouteToExit()
        {
            yield return Load();
            var cases = new[] { ("waiting", Decision.Pass), ("waiting", Decision.Security), ("waiting", Decision.Confiscate), ("secondary", Decision.Pass), ("secondary", Decision.Security), ("interview", Decision.Agency), ("queue", Decision.Pass) };
            var problems = new List<string>();
            foreach (var (where, decision) in cases)
            {
                var p = PM.Spawn(PM.CreateFromTemplate(PassengerType.Tourist, "tourist"));
                yield return null;
                Time.timeScale = 6f;
                float t = 0f;
                if (where != "queue")
                {
                    p.WarpToWaiting();
                    yield return null;
                    if (where == "secondary")
                    {
                        PM.Resolve(p, Decision.AdditionalInspection);
                        while (t < 30f && p.State != PassengerState.SecondaryWaiting) { t += Time.unscaledDeltaTime; yield return null; }
                    }
                    else if (where == "interview")
                    {
                        p.GoToInterview();
                        while (t < 30f && p.State != PassengerState.InInterview) { t += Time.unscaledDeltaTime; yield return null; }
                    }
                }
                Time.timeScale = 1f;
                var label = where + "→" + decision;
                p.Leave(decision);
                // 道順の各区間を、人の太さのカプセルでなぞって障害物に当たらないか確かめる
                var pts = new List<Vector3> { p.transform.position };
                pts.AddRange(p.PendingPath);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[i + 1]; var d = b - a; d.y = 0f;
                    if (d.magnitude < 0.01f) continue;
                    foreach (var h in Physics.CapsuleCastAll(a + Vector3.up * 0.45f, a + Vector3.up * 1.55f, 0.2f, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var c = h.collider;
                        if (c.GetComponentInParent<Passenger>() != null || c.GetComponentInParent<Baggage>() != null || c.GetComponentInParent<SwingDoor>() != null) continue;
                        if (GM.Player != null && c.transform.IsChildOf(GM.Player.transform)) continue;
                        if (h.distance == 0f && h.point == Vector3.zero) continue;
                        problems.Add($"{label}: {a}→{b} が {c.name} を通り抜ける");
                    }
                }
                // 実際に歩かせて、出口の外まで行ってから消えることを確かめる
                Time.timeScale = 8f;
                t = 0f;
                var last = p.transform.position;
                while (t < 40f && p != null) { last = p.transform.position; t += Time.unscaledDeltaTime; yield return null; }
                Time.timeScale = 1f;
                if (p != null) { var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; string F(string n) => typeof(Passenger).GetField(n, bf)?.GetValue(p)?.ToString() ?? "-";
                    problems.Add($"{label}: 出口に着かない（{p.transform.position} {p.State} 残り{p.PendingPath.Length} 次={(p.PendingPath.Length > 0 ? p.PendingPath[0].ToString() : "-")} 状態{GM.State} 速度{Time.timeScale} 主人公={GM.Player.transform.position} detour={F("detour")} blocked={F("blockedTime")} crowd={F("crowdTime")} squeeze={F("squeeze")} noProgress={F("noProgress")} best={F("bestDist")} 他={string.Join(",", PM.Passengers.Where(x => x != null && x != p).Select(x => x.State + x.transform.position.ToString("F2")))}）"); Object.Destroy(p.gameObject); }
                else if (last.z < CheckpointLayout.HallHalfZ || last.x < CheckpointLayout.ExitX0 || last.x > CheckpointLayout.ExitX1) problems.Add($"{label}: 出口以外で消えた {last}");
                yield return null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        static float Diff(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        [UnityTest]
        public IEnumerator ModifiedCarryBag_OnlyClearInHighPenetration_FoundByDisassembly()
        {
            yield return Load();
            var bag = BaggageGenerator.FromItems(BagType.Suitcase, new List<ItemData> { Cat.FindItem("tshirt"), Cat.FindItem("book"), Cat.FindItem("drugs") }, "衣類", 21);
            Concealer.Hide(bag, 2, Concealment.Shell);
            var cfg = BaggageManager.Instance.XRayConfig;
            // 同じ荷物で、本体に隠した物が「ある」画像と「ない」画像を比べる
            var plain = BaggageGenerator.FromItems(BagType.Suitcase, new List<ItemData> { Cat.FindItem("tshirt"), Cat.FindItem("book") }, "衣類", 21);
            var img = bag.GetImage(cfg); var img0 = plain.GetImage(cfg);
            var tex = img.CreateTexture(); var tex0 = img0.CreateTexture();
            var pos = bag.Items[2].position;
            int py = Mathf.RoundToInt(pos.y * img.PixelsPerCm + img.Height / 2f);
            int px = Mathf.RoundToInt((pos.x + bag.SizeCm.x * 0.15f) * img.PixelsPerCm + img.Width / 2f);
            img.Paint(tex, cfg, XRayViewMode.Color, 1f, true); img0.Paint(tex0, cfg, XRayViewMode.Color, 1f, true);
            float normal = Diff(tex.GetPixel(px, py), tex0.GetPixel(px, py));
            img.Paint(tex, cfg, XRayViewMode.HighPenetration, 1f, true); img0.Paint(tex0, cfg, XRayViewMode.HighPenetration, 1f, true);
            float high = Diff(tex.GetPixel(px, py), tex0.GetPixel(px, py));
            string dbg = $"厚み あり={img.Thickness(px, py)} なし={img0.Thickness(px, py)}";
            Assert.Greater(high, normal * 1.5f, $"高透過のほうが本体の中の物がはっきり見える（通常 {normal:0.00} / 高透過 {high:0.00}）{dbg}");
            Assert.Greater(high, 0.25f, dbg);
            // 二次検査：内張りでは見つからず、本体を分解すると見つかる
            bag.Revealed = 1f;
            var obj = BaggageManager.Instance.Spawn(bag, CheckpointLayout.SecondaryTableTop + Vector3.up * 0.2f, Quaternion.identity);
            GM.OpenInspection(obj);
            var ui = Object.FindAnyObjectByType<InspectUI>();
            yield return null;
            ui.FinishOpening();
            yield return null; yield return null;
            ui.CheckLining();
            float w = 0f; while (!bag.LiningChecked && w < 4f) { w += Time.unscaledDeltaTime; yield return null; }
            Assert.IsFalse(bag.Found.Contains(2), "内張りでは見つからない");
            ui.DisassembleShell();
            w = 0f; while (!bag.ShellChecked && w < 5f) { w += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(bag.Found.Contains(2), "本体を分解すると見つかる");
            GM.CloseOverlay();
        }

        [UnityTest]
        public IEnumerator MultipleViolations_CanChooseSeveralDispositions()
        {
            yield return Load();
            var d = PM.CreateFromTemplate(PassengerType.Smuggler, "multi_weapons");
            d.Form.Prohibited = false;
            var jm = JudgmentManager.Instance;
            var set = jm.ExpectedSet(d);
            Assert.Greater(set.Count, 1, "銃器（警備）と刃物（没収）で処理が2つ");
            var p = PM.Spawn(d);
            p.WarpToWaiting();
            yield return null;
            GM.OpenTalk(p);
            var ui = Object.FindAnyObjectByType<TalkUI>();
            yield return null;
            foreach (var x in set) ui.RequestDecision(x == Disposition.Security ? Decision.Security : x == Disposition.Agency ? Decision.Agency : Decision.Confiscate);
            Assert.AreEqual(set.Count, ui.MultiSelection.Count, "複数選べる");
            var r = ui.Confirm();
            Assert.IsTrue(r.Correct, r.Summary);
            Assert.AreEqual(set.Count, r.ChosenSet.Count);
            Assert.IsTrue(r.Reasons.Any(s => s.Contains("ほかの違反品の処理")), r.Summary);
            ui.CloseResult();
            // 1つだけだと、足りない処理を知らせる
            var d2 = PM.CreateFromTemplate(PassengerType.Smuggler, "multi_weapons");
            var r2 = jm.Judge(d2, Decision.Security, 0f, new List<Decision>());
            Assert.IsTrue(r2.Reasons.Any(s => s.Contains("も必要でした")), r2.Summary);
        }

        [UnityTest]
        public IEnumerator Passengers_HaveTwoArmsOnly()
        {
            yield return Load();
            for (int seed = 0; seed < 60; seed++)
            {
                var go = new GameObject("Body");
                var b = go.AddComponent<PassengerBody>();
                b.Build(PM.Catalog, seed * 7919 + 13);
                var names = go.GetComponentsInChildren<Renderer>().Select(r => r.name).ToList();
                Assert.AreEqual(2, names.Count(n => n == "Arm"), $"seed {seed}");
                Assert.AreEqual(2, names.Count(n => n == "Hand"), $"seed {seed}");
                Assert.LessOrEqual(names.Count(n => n == "Jacket"), 1, $"seed {seed}：上着の身ごろが腕のように見えない");
                // 上着は胴体の幅からはみ出さない
                var torso = go.GetComponentsInChildren<Renderer>().First(r => r.name == "Torso").bounds;
                foreach (var j in go.GetComponentsInChildren<Renderer>().Where(r => r.name == "Jacket"))
                    Assert.LessOrEqual(j.bounds.size.x, torso.size.x * 1.15f, $"seed {seed}");
                Object.Destroy(go);
            }
        }
    }
}
