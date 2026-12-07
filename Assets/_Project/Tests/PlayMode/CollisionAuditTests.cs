using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity.Tests
{
    /// <summary>当たり判定の総点検（改善指示 3）：壁・机・装置を通り抜けない、荷物がめり込まない、乗客が重ならない</summary>
    public class CollisionAuditTests
    {
        static GameManager GM => GameManager.Instance;
        static PassengerManager PM => PassengerManager.Instance;

        [TearDown]
        public void TearDown() { Time.timeScale = 1f; PassengerManager.SuppressAutoSpawn = true; PassengerManager.OneAtATime = true; }

        static IEnumerator Load()
        {
            SaveManager.UseInMemory = true;
            SaveManager.Delete();
            GameSettings.ClearForTest();
            PassengerManager.SuppressAutoSpawn = true;
            SceneManager.LoadScene("Checkpoint");
            yield return null;
            yield return null;
            GM.Player.GetComponent<PlayerInputReader>().enabled = false;
            GM.BeginDuty();
            ProgressManager.Instance.Data.tutorialDone = true;
            yield return null;
        }

        static string Path(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }

        [UnityTest]
        public IEnumerator SolidObjects_AtBodyHeight_HaveColliders()
        {
            yield return Load();
            var missing = new List<string>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.GetComponentInParent<Canvas>() != null || r.transform.IsChildOf(GM.Player.transform)) continue;
                if (r.gameObject.layer == 30) continue; // 目視検査用の撮影ステージ
                // 対象外：開閉する自動ドア、壁に掛けた物、机の上の小物、植物の葉（鉢の当たり判定で囲む）、荷物の見本
                if (r.name is "AutoDoor" or "Whiteboard" or "PCTower" or "Leaves" or "Sphere" || r.transform.parent != null && r.transform.parent.name == "BaggageDispenser") continue;
                var b = r.bounds;
                // 体の高さ（足元〜胸）にかかり、ある程度の大きさがある物だけ（天井の照明・床の模様・小物は除く）
                if (b.max.y < 0.35f || b.min.y > 1.3f || b.size.y < 0.25f || Mathf.Max(b.size.x, b.size.z) < 0.4f) continue;
                if (b.center.y > 4f) continue;
                var hits = Physics.OverlapBox(b.center, b.extents * 0.9f + Vector3.one * 0.01f, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (hits.Length == 0) missing.Add($"{Path(r.transform)} size={b.size:F2} at={b.center:F1}");
            }
            Debug.Log("[Audit] 当たり判定のない物: " + missing.Count + "\n" + string.Join("\n", missing));
            Assert.IsEmpty(missing, "当たり判定がない物（通り抜けられる）");
        }

        [UnityTest]
        public IEnumerator Player_RandomWalk_NeverLeavesTheBuilding_OrEntersSolids()
        {
            yield return Load();
            var pc = GM.Player.GetComponent<PlayerController>();
            var cc = GM.Player.GetComponent<CharacterController>();
            var rng = new System.Random(5);
            Time.timeScale = 3f;
            float t = 0f, nextTurn = 0f; int inside = 0;
            var buf = new Collider[16];
            while (t < 40f)
            {
                if (t >= nextTurn)
                {
                    nextTurn = t + 0.8f + (float)rng.NextDouble() * 1.6f;
                    GM.Player.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    pc.SetMove(new Vector2(0f, 1f)); pc.SetDash(rng.NextDouble() < 0.4);
                }
                var p = GM.Player.transform.position;
                Assert.Less(Mathf.Abs(p.x), L.HallHalfX + 0.5f, $"建物の外へ出た {p}");
                Assert.Less(Mathf.Abs(p.z), L.HallHalfZ + 3.5f, $"建物の外へ出た {p}");
                Assert.Greater(p.y, -0.5f, "床を抜けた");
                // 体が設備や壁にめり込んでいないか（体を少し細くして調べる）
                var a = p + Vector3.up * (cc.radius + 0.25f); var b2 = p + Vector3.up * (cc.height - cc.radius - 0.1f);
                int n = Physics.OverlapCapsuleNonAlloc(a, b2, cc.radius * 0.6f, buf, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (buf[i] != cc && !buf[i].transform.IsChildOf(GM.Player.transform) && buf[i].GetComponentInParent<Passenger>() == null) { inside++; Debug.Log($"[Audit] めり込み {Path(buf[i].transform)} at {p}"); }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            pc.SetMove(Vector2.zero);
            Assert.AreEqual(0, inside, "壁や設備にめり込んだ");
        }

        [UnityTest]
        public IEnumerator Bags_DoNotSinkIntoBelt_OrSecondaryTable()
        {
            yield return Load();
            Assert.IsTrue(ShiftManager.Instance.StartShift(ProgressManager.Instance.FindMission("m01_training")));
            GM.XRay.SetPower(true); GM.Gate.SetPower(true); GM.Belt.SetRunning(true); // 勤務の最初に装置の電源を入れてベルトを動かす（トレーが流れる）
            yield return null;
            var p = PM.Spawn(PM.Generate());
            float minGap = 1f; float t = 0f;
            float nextLog = 0f;
            while (t < 40f && p.BagObject == null)
            {
                if (t >= nextLog) { nextLog = t + 2f; Debug.Log($"[AuditDbg] t={t:F1} {p.State} pos={p.transform.position:F3} idx={PM.QueueIndex(p)} canDrop={PM.CanDropBag(p)} insp={PM.InspectingCount} hits={string.Join(",", Physics.OverlapBox(new Vector3(L.Lane1X, L.BeltTop + 0.15f, L.BagDropZ), new Vector3(0.24f, 0.12f, p.Data.Bag.SizeCm.x / 200f + 0.05f), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Select(c => Path(c.transform)))}"); }
                t += Time.deltaTime; yield return null;
            }
            Assert.IsNotNull(p.BagObject, $"荷物をベルトに置く（{p.State} 位置 {p.transform.position} 列 {PM.QueueIndex(p)} 検査中 {PM.InspectingCount} 主人公 {GM.Player.transform.position} {PM.DebugState}）");
            Time.timeScale = 3f;
            t = 0f;
            while (t < 20f)
            {
                var b = Bounds(p.BagObject.gameObject);
                if (Mathf.Abs(b.center.x - L.Lane1X) < 0.6f && b.center.z > L.BeltStartZ && b.center.z < L.BeltEndZ) minGap = Mathf.Min(minGap, b.min.y - L.BeltTop);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log($"[Audit] ベルトとの最小の隙間 {minGap:F3}");
            Assert.Greater(minGap, -0.03f, "荷物がベルトにめり込んだ");
            // 二次検査室の検査台
            p.WarpToWaiting();
            PM.Resolve(p, Decision.AdditionalInspection);
            t = 0f;
            while (t < 60f && Vector3.Distance(p.BagObject.transform.position, L.SecondaryTableTop) > 0.8f) { t += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSeconds(1f);
            var tb = Bounds(p.BagObject.gameObject);
            float tableTop = GameObject.Find("InspectionTable").GetComponent<Collider>().bounds.max.y; // 実際の天板の高さ
            Debug.Log($"[Audit] 検査台との隙間 {tb.min.y - tableTop:F3}");
            Assert.Greater(tb.min.y - tableTop, -0.015f, "荷物が検査台にめり込んだ");
        }

        [UnityTest]
        public IEnumerator Passengers_QueueOneInspectionAtATime_WithoutOverlapping()
        {
            yield return Load();
            var m = ProgressManager.Instance.FindMission("m01_training");
            Assert.IsTrue(ShiftManager.Instance.StartShift(m));
            GM.XRay.SetPower(true); GM.Gate.SetPower(true); GM.Belt.SetRunning(true);
            PassengerManager.SuppressAutoSpawn = false;
            PM.FirstDelay = 0f;
            Time.timeScale = 6f;
            float t = 0f; int maxInspecting = 0, maxQueue = 0, overlaps = 0, served = 0;
            Passenger first = null;
            while (t < 45f)
            {
                maxInspecting = Mathf.Max(maxInspecting, PM.InspectingCount);
                maxQueue = Mathf.Max(maxQueue, PM.QueueCount);
                var ps = PM.Passengers.Where(x => x != null && x.State < PassengerState.Leaving && x.State != PassengerState.Lane2 && x.State != PassengerState.InInterview).ToList();
                for (int i = 0; i < ps.Count; i++)
                    for (int j = i + 1; j < ps.Count; j++)
                    {
                        var d = ps[i].transform.position - ps[j].transform.position; d.y = 0f;
                        if (d.magnitude < 0.35f) overlaps++;
                    }
                // 最初の 30 秒は判定しない（その間に次の乗客が列で待つ）。その後は判定待ちの乗客を通す
                var w = PM.Passengers.FirstOrDefault(x => x != null && x.State == PassengerState.Waiting);
                if (w != null && first == null) first = w;
                if (w != null && t > 30f) { PM.Resolve(w, Decision.Pass); served++; }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"[Audit] 検査中の最大 {maxInspecting} 列の最大 {maxQueue} 重なり {overlaps} 通した {served}");
            Assert.LessOrEqual(maxInspecting, 1, "検査は1人ずつ");
            Assert.GreaterOrEqual(maxQueue, 2, "次の乗客が列で待っている様子が見える");
            Assert.GreaterOrEqual(served, 2, "前の乗客が終わると、列の先頭の乗客が進んで検査を受ける");
            Assert.AreEqual(0, overlaps, "乗客が重なった");
            ShiftManager.Instance.EndShift(false);
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
