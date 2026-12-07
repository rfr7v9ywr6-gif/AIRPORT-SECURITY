using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    public enum PassengerState { Queue, PlacingBag, ToGate, ThroughGate, ToWaiting, Waiting, ToSecondary, SecondaryWaiting, ToInterview, InInterview, Leaving, Done, Lane2 }

    /// <summary>
    /// 3D空間の乗客（仕様書 5）。列に並び、荷物をベルトに置き、金属探知ゲートを通って判定を待つ。
    /// 話しかけると乗客対応画面（質問・申告書・最終判断）を開く。判定の後は出口か別室へ向かう。
    /// </summary>
    public class Passenger : Interactable
    {
        PassengerBody body;
        GameObject troubleMark;
        readonly Queue<Vector3> path = new Queue<Vector3>();
        float timer;
        int waitingSlot = -1;
        float blockedTime, stepDistance, stateTime;
        PassengerState lastState;

        public PassengerData Data { get; private set; }
        public PassengerState State { get; private set; }
        public Baggage BagObject { get; set; }
        public int WaitingSlot => waitingSlot;
        public bool HasDroppedBag => State >= PassengerState.ToGate;
        PassengerManager Manager => PassengerManager.Instance;

        public void Init(PassengerData data, PassengerCatalog cat)
        {
            Data = data;
            body = gameObject.AddComponent<PassengerBody>();
            body.Build(cat, data.AppearanceSeed);
            body.Mood = MoodFor(data);
            Configure("乗客 " + data.Name, body.Renderers);
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.height = 1.75f; col.radius = 0.25f; col.center = new Vector3(0, 0.875f, 0);
            State = PassengerState.Queue;
        }

        public PassengerBody Body => body;

        /// <summary>
        /// 乗客の様子を決める。違反品を持つ人がいつも怪しく見えると簡単すぎるので、落ち着いた密輸者もいる。
        /// 正直な人でも急いでいたり、荷物を心配したりする。
        /// </summary>
        public static PassengerMood MoodFor(PassengerData d)
        {
            var r = new System.Random(d.AppearanceSeed * 31 + 7);
            double x = r.NextDouble();
            if (d.Trouble) return PassengerMood.Reluctant;
            switch (d.Type)
            {
                case PassengerType.Smuggler: return x < 0.45 ? PassengerMood.Suspicious : x < 0.65 ? PassengerMood.Reluctant : PassengerMood.Calm;
                case PassengerType.Courier: return x < 0.35 ? PassengerMood.Suspicious : x < 0.6 ? PassengerMood.Worried : PassengerMood.Calm;
                case PassengerType.Hurried: return x < 0.8 ? PassengerMood.Hurried : PassengerMood.Calm;
                case PassengerType.Business: return x < 0.5 ? PassengerMood.Hurried : PassengerMood.Calm;
                case PassengerType.Family: return x < 0.4 ? PassengerMood.Worried : PassengerMood.Calm;
                case PassengerType.Unaware: case PassengerType.Mistaken: return x < 0.35 ? PassengerMood.Worried : x < 0.45 ? PassengerMood.Reluctant : PassengerMood.Calm;
                default: return x < 0.12 ? PassengerMood.Hurried : x < 0.24 ? PassengerMood.Worried : x < 0.3 ? PassengerMood.Suspicious : PassengerMood.Calm;
            }
        }

        public override string DisplayName => Data == null ? "乗客" : $"乗客　{Data.Name}（{StateName}）";

        public string StateName => State switch
        {
            PassengerState.Queue => "列に並んでいる",
            PassengerState.PlacingBag => "荷物を置いている",
            PassengerState.ToGate or PassengerState.ThroughGate or PassengerState.ToWaiting => "移動中",
            PassengerState.Waiting => "判定待ち",
            PassengerState.ToSecondary or PassengerState.SecondaryWaiting => "二次検査の待機",
            PassengerState.ToInterview => "別室へ移動中",
            PassengerState.InInterview => "別室で待機",
            PassengerState.Lane2 => "第2レーンで対応中",
            _ => "退出",
        };

        public override bool CanInteract(PlayerInteraction player) => State < PassengerState.Leaving;
        public override string GetActionHint(PlayerInteraction player) => CanInteract(player) ? "話しかける" : "対応済み";
        public override void Interact(PlayerInteraction player) => Game?.OpenTalk(this);

        // ---------- 移動 ----------

        void Update()
        {
            var gm = GameManager.Instance;
            // 対応画面を開いている間は立ち止まる
            // トラブル中は頭の上に印を出す
            bool trouble = Data.Trouble;
            if (trouble && troubleMark == null)
            {
                troubleMark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(troubleMark.GetComponent<Collider>());
                troubleMark.transform.SetParent(transform, false);
                troubleMark.transform.localPosition = new Vector3(0, 2.05f, 0);
                troubleMark.transform.localScale = Vector3.one * 0.18f;
                var r = troubleMark.GetComponent<Renderer>();
                if (body.Renderers.Length > 0) r.sharedMaterial = body.Renderers[0].sharedMaterial;
                r.material.color = new Color(1f, 0.2f, 0.1f);
            }
            if (troubleMark != null) { troubleMark.SetActive(trouble); if (trouble) troubleMark.transform.localPosition = new Vector3(0, 2.05f + Mathf.Abs(Mathf.Sin(Time.time * 4f)) * 0.1f, 0); }
            bool talkingToMe = gm != null && gm.State == GameState.Talk && gm.TalkTarget == this;
            body.Talking = talkingToMe;
            if (talkingToMe && gm.Player != null)
            {
                // 話しかけられたらプレイヤーの方を向く
                var d = gm.Player.transform.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * Time.unscaledDeltaTime);
            }
            if (gm != null && (gm.State == GameState.Talk || gm.State == GameState.Paused || gm.State == GameState.Manual)) { body.Animate(0f, Time.unscaledDeltaTime); return; }
            float dt = Time.deltaTime;
            if (State != lastState) { lastState = State; stateTime = 0f; }
            stateTime += dt;
            // 荷物を置くとき・判断のあと荷物を受け取るとき（立ち去り始め）は手を差し出す
            body.Reaching = State == PassengerState.PlacingBag || (State == PassengerState.Leaving && stateTime < 0.7f);
            switch (State)
            {
                case PassengerState.Queue:
                    {
                        int idx = Manager.QueueIndex(this);
                        bool arrived = MoveTo(Manager.QueuePosition(idx), dt);
                        if (idx == 0 && arrived)
                        {
                            Face(new Vector3(CheckpointLayout.Lane1X, 0, transform.position.z));
                            if (Manager.CanDropBag(this)) { State = PassengerState.PlacingBag; timer = 1.2f; }
                        }
                        break;
                    }
                case PassengerState.PlacingBag:
                    timer -= dt;
                    body.Animate(0f, dt);
                    if (timer <= 0f)
                    {
                        Manager.DropBag(this);
                        State = PassengerState.ToGate;
                    }
                    break;
                case PassengerState.ToGate:
                    if (MoveTo(CheckpointLayout.GateApproach, dt) && Manager.TryEnterGate(this)) State = PassengerState.ThroughGate;
                    break;
                case PassengerState.ThroughGate:
                    if (MoveTo(CheckpointLayout.GateExit, dt))
                    {
                        waitingSlot = Manager.ClaimWaitingSlot(this);
                        if (waitingSlot >= 0) { Manager.LeaveGate(this); State = PassengerState.ToWaiting; }
                    }
                    break;
                case PassengerState.ToWaiting:
                    if (MoveTo(CheckpointLayout.WaitingSlots[waitingSlot], dt))
                    {
                        State = PassengerState.Waiting; Face(new Vector3(CheckpointLayout.Lane1X, 0, 3.6f));
                        if (Data.ReadyTime < 0f && GameManager.Instance != null) Data.ReadyTime = GameManager.Instance.ElapsedOnDuty;
                    }
                    break;
                case PassengerState.Waiting:
                    body.Animate(0f, dt);
                    break;
                case PassengerState.SecondaryWaiting:
                    body.Animate(0f, dt);
                    // 部屋に着いたら、係員が荷物を検査台に運ぶ（X線を通り終えて、誰も持っていなければ）
                    timer -= dt;
                    if (timer <= 0f) { timer = 1f; BringBagToTable(); }
                    break;
                case PassengerState.ToSecondary:
                    if (FollowPath(dt)) { State = PassengerState.SecondaryWaiting; Face(CheckpointLayout.SecondaryTableTop); }
                    break;
                case PassengerState.ToInterview:
                    if (FollowPath(dt))
                    {
                        State = PassengerState.InInterview;
                        transform.position = CheckpointLayout.InterviewSeat;
                        Face(CheckpointLayout.InterviewTable);
                        body.Sitting = true;
                    }
                    break;
                case PassengerState.InInterview:
                    body.Animate(0f, dt);
                    break;
                case PassengerState.Leaving:
                    if (FollowPath(dt)) { State = PassengerState.Done; Manager.Remove(this); }
                    break;
                case PassengerState.Lane2:
                    if (FollowPath(dt)) { StaffManager.Instance?.JudgeLane2(this); State = PassengerState.Done; Manager.Remove(this); }
                    break;
            }
        }

        bool FollowPath(float dt)
        {
            if (path.Count == 0) return true;
            if (MoveTo(path.Peek(), dt)) path.Dequeue();
            return path.Count == 0;
        }

        /// <summary>target へ歩く。着いたら true。目の前にプレイヤーがいれば待つ</summary>
        bool MoveTo(Vector3 target, float dt)
        {
            var pos = transform.position;
            var d = target - pos; d.y = 0f;
            float dist = d.magnitude;
            if (dist < 0.05f) { body.Animate(0f, dt); return true; }
            var dir = d / dist;
            var gm = GameManager.Instance;
            // 安全策：よける→戻るを繰り返して、目的地に 10 秒近づけないときは、すれ違って通る（進行不能にしない）
            if ((target - progressTarget).sqrMagnitude > 0.01f) { progressTarget = target; bestDist = dist; noProgress = 0f; }
            else if (dist < bestDist - 0.25f) { bestDist = dist; noProgress = 0f; }
            else if ((noProgress += dt) > 10f && squeeze <= 0f) { squeeze = 1.5f; detour = null; blockedTime = 0f; askedToPass = false; noProgress = 0f; bestDist = dist; SqueezeCount++; }
            // よけて回る途中なら、まずよける地点へ
            if (detour.HasValue)
            {
                var dd = detour.Value - pos; dd.y = 0f;
                if (dd.magnitude < 0.08f || detourTime <= 0f) detour = null;
                else { detourTime -= dt; d = dd; dist = dd.magnitude; dir = d / dist; }
            }
            // 目の前にプレイヤーがいたら少し待ち、どいてくれなければ横へよけて回る（すり抜けない）
            squeeze -= dt;
            if (gm != null && gm.Player != null && !detour.HasValue && squeeze <= 0f)
            {
                var toPlayer = gm.Player.transform.position - pos; toPlayer.y = 0f;
                if (toPlayer.magnitude < 0.8f && Vector3.Dot(toPlayer.normalized, dir) > 0.3f)
                {
                    blockedTime += dt;
                    if (blockedTime > 0.6f && !TryDetour(dir, toPlayer))
                    {
                        body.Animate(0f, dt); FaceTowards(toPlayer, dt);
                        // よける場所がない狭い所：声をかけて、それでもどかなければ軽く押しのけて通る（すり抜けない）
                        if (blockedTime > 1.5f && !askedToPass) { askedToPass = true; gm.Notify($"{Data.Name} さん「すみません、通してください」"); }
                        if (blockedTime > 3f)
                        {
                            var pcon = gm.Player.GetComponent<PlayerController>();
                            var side = Vector3.Cross(Vector3.up, dir);
                            if (Vector3.Dot(side, toPlayer) < 0f) side = -side;
                            if (pcon != null) pcon.Nudge((side * 1.4f + dir * 0.6f) * dt);
                        }
                        // 最後の手段：柵などで押しのけることもできない狭い所では、体を縮めてすれ違う（進行不能にしない）
                        if (blockedTime > 7f) { squeeze = 1.5f; blockedTime = 0f; askedToPass = false; SqueezeCount++; }
                        else return false;
                    }
                    if (!detour.HasValue) { body.Animate(0f, dt); return false; }
                }
                else { blockedTime = 0f; askedToPass = false; }
            }
            // 前の乗客に近づきすぎない（重ならない。3 秒待ったら進む）
            if (!detour.HasValue && OtherPassengerAhead(pos, dir)) { crowdTime += dt; if (crowdTime < 3f) { body.Animate(0f, dt); return false; } }
            else crowdTime = 0f;
            float step = Mathf.Min(dist, Data.WalkSpeed * dt);
            stepDistance += step;
            if (stepDistance > 0.75f) { stepDistance = 0f; AudioManager.PlayAt(Sfx.Footstep, transform.position, 0.12f); }
            transform.position = pos + dir * step;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 540f * dt);
            body.Animate(Data.WalkSpeed, dt);
            if (detour.HasValue) return false; // よける途中は目的地に着いていない
            return dist - step < 0.05f;
        }

        Vector3? detour;
        bool askedToPass;
        float squeeze;
        /// <summary>狭い所で、すれ違うしかなかった回数（動作確認用）</summary>
        public static int SqueezeCount;
        float detourTime, crowdTime;
        Vector3 progressTarget = new Vector3(9999f, 0f, 9999f);
        float bestDist, noProgress;
        static readonly Collider[] probe = new Collider[8];

        /// <summary>プレイヤーをよける地点を探す（左右のうち、壁や設備・人がいない方）。見つかれば true</summary>
        bool TryDetour(Vector3 dir, Vector3 toPlayer)
        {
            var pos = transform.position;
            var side = Vector3.Cross(Vector3.up, dir);
            float pref = Vector3.Dot(side, toPlayer) > 0f ? -1f : 1f; // プレイヤーと反対側を先に試す
            foreach (float s in new[] { pref, -pref })
            {
                var p = pos + side * (s * 0.75f) + dir * 0.55f;
                if (!SpotFree(p)) continue;
                detour = p; detourTime = 2.5f; blockedTime = 0f;
                return true;
            }
            return false;
        }

        /// <summary>その位置に人が立てる（壁・設備・プレイヤー・ほかの乗客と重ならない）</summary>
        bool SpotFree(Vector3 p)
        {
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.3f, p + Vector3.up * 1.5f, 0.24f, probe, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!probe[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        bool OtherPassengerAhead(Vector3 pos, Vector3 dir)
        {
            var m = Manager;
            if (m == null) return false;
            foreach (var o in m.Passengers)
            {
                if (o == null || o == this || o.State >= PassengerState.Done) continue;
                var to = o.transform.position - pos; to.y = 0f;
                if (to.magnitude < 0.55f && Vector3.Dot(to.normalized, dir) > 0.6f) return true;
            }
            return false;
        }

        void FaceTowards(Vector3 d, float dt) { if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * dt); }

        void Face(Vector3 p)
        {
            var d = p - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        }

        // ---------- 判定の後 ----------

        /// <summary>第2検査レーン（一般検査員が担当）を通って出口へ向かう</summary>
        public void SendToLane2()
        {
            Manager.LeaveQueueIfNeeded(this);
            path.Clear();
            foreach (var p in CheckpointLayout.Lane2Path) path.Enqueue(p);
            transform.position = CheckpointLayout.Lane2Spawn;
            State = PassengerState.Lane2;
            Configure("乗客 " + Data.Name + "（第2レーン）", body.Renderers);
        }

        /// <summary>別室から出るときは、立ち上がって部屋の出口まで歩く</summary>
        void ExitInterviewRoom()
        {
            if (State != PassengerState.InInterview && State != PassengerState.ToInterview) return;
            body.Sitting = false;
            foreach (var p in CheckpointLayout.FromInterviewPath) path.Enqueue(p);
        }

        /// <summary>別室（問診室）へ移動して座って待つ</summary>
        public void GoToInterview()
        {
            Manager.ReleaseWaitingSlot(this);
            waitingSlot = -1;
            path.Clear();
            var start = State == PassengerState.SecondaryWaiting ? 1 : 0;
            if (State == PassengerState.SecondaryWaiting)
            {
                // 二次検査室からはドアを通って出る（壁を抜けない）
                GameManager.Instance?.SecondaryDoor?.SetOpen(true);
                foreach (var p in CheckpointLayout.FromSecondaryPath) path.Enqueue(p);
            }
            for (int i = start; i < CheckpointLayout.ToInterviewPath.Length; i++) path.Enqueue(CheckpointLayout.ToInterviewPath[i]);
            State = PassengerState.ToInterview;
        }

        /// <summary>二次検査室の前へ移動して待つ</summary>
        public void GoToSecondary()
        {
            Manager.ReleaseWaitingSlot(this);
            waitingSlot = -1;
            path.Clear();
            GameManager.Instance?.SecondaryDoor?.SetOpen(true);
            if (State == PassengerState.InInterview || State == PassengerState.ToInterview)
            {
                ExitInterviewRoom();
                for (int i = 1; i < CheckpointLayout.ToSecondaryPath.Length; i++) path.Enqueue(CheckpointLayout.ToSecondaryPath[i]);
                State = PassengerState.ToSecondary;
                return;
            }
            foreach (var p in CheckpointLayout.ToSecondaryPath) path.Enqueue(p);
            State = PassengerState.ToSecondary;
        }

        /// <summary>判定に従って退出する。どの判定でも、検査機器や壁を通り抜けずに通路を歩いて北の出口から出る
        /// （引き継ぎ・専門機関も、その場で消えずに出口へ連れて行かれる）</summary>
        public void Leave(Decision decision)
        {
            Manager.ReleaseWaitingSlot(this);
            Manager.LeaveGate(this);
            Manager.LeaveQueueIfNeeded(this);
            waitingSlot = -1;
            path.Clear();
            var from = State;
            ExitInterviewRoom();
            if (from == PassengerState.InInterview || from == PassengerState.ToInterview)
            {
                // 問診室の前の通路から、そのまま出口へ
            }
            else if (from == PassengerState.SecondaryWaiting || from == PassengerState.ToSecondary)
            {
                GameManager.Instance?.SecondaryDoor?.SetOpen(true);
                if (from == PassengerState.SecondaryWaiting || InsideSecondaryRoom())
                    foreach (var p in CheckpointLayout.FromSecondaryPath) path.Enqueue(p);
                // 第2レーンの東側にいれば東の通路を北へ、西側にいれば待機エリアの北を通る（ベルトを横切らない）
                if (from == PassengerState.SecondaryWaiting || InsideSecondaryRoom() || transform.position.x > CheckpointLayout.Gate2X - 0.4f)
                    path.Enqueue(new Vector3(5.45f, 0f, 6.4f));
                else path.Enqueue(CheckpointLayout.ExitPath[0]);
            }
            else
            {
                // 検査前の乗客は、列から金属探知ゲートを通って検査後エリアへ
                if (from <= PassengerState.ToGate) { path.Enqueue(CheckpointLayout.LoadSpot); path.Enqueue(CheckpointLayout.GateApproach); }
                if (from <= PassengerState.ThroughGate) path.Enqueue(CheckpointLayout.GateExit);
                path.Enqueue(CheckpointLayout.ExitPath[0]);
            }
            for (int i = 1; i < CheckpointLayout.ExitPath.Length; i++) path.Enqueue(CheckpointLayout.ExitPath[i]);
            State = PassengerState.Leaving;
            // 退出する乗客は、ほかの乗客への話しかけや通り道をふさがない
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        bool InsideSecondaryRoom()
        {
            var p = transform.position;
            return p.x > CheckpointLayout.RoomX0 - 0.1f && p.z > CheckpointLayout.RoomZ0 && p.z < CheckpointLayout.RoomZ1;
        }

        /// <summary>テスト用：これから歩く道順</summary>
        public Vector3[] PendingPath => path.ToArray();

        /// <summary>二次検査室の検査台に、この乗客の荷物を運ぶ（すでに置いてある・持っている・X線の途中なら何もしない）</summary>
        public bool BringBagToTable()
        {
            var bag = BagObject;
            if (bag == null || bag.IsHeld || bag.OnInspectionTable) return false;
            if (bag.Data.Scan == ScanState.Partial) return false;
            var p = bag.transform.position;
            // X線装置の中にある間は運ばない
            if (Mathf.Abs(p.x - CheckpointLayout.Lane1X) < 0.6f && Mathf.Abs(p.z) < CheckpointLayout.XRayHalfLength + 0.4f) return false;
            var size = bag.Data.SizeCm / 100f;
            var top = CheckpointLayout.SecondaryTableTop;
            var rb = bag.Body;
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            bag.transform.SetPositionAndRotation(new Vector3(top.x, top.y + size.z / 2f + 0.02f, top.z), Quaternion.identity);
            rb.position = bag.transform.position; rb.rotation = bag.transform.rotation;
            Physics.SyncTransforms();
            GameManager.Instance?.Notify($"係員が {Data.Name} さんの荷物を二次検査室の検査台に運びました。部屋に入って荷物を開けてください");
            return true;
        }

        /// <summary>テスト・自動操作用：すぐに判定待ちの位置へ移す</summary>
        public void WarpToWaiting()
        {
            if (!HasDroppedBag) Manager.DropBag(this);
            Manager.LeaveQueueIfNeeded(this);
            waitingSlot = Manager.ClaimWaitingSlot(this);
            if (waitingSlot < 0) waitingSlot = 0;
            transform.position = CheckpointLayout.WaitingSlots[waitingSlot];
            State = PassengerState.Waiting;
        }
    }
}
