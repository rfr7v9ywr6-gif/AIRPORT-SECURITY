using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 警察犬（探知犬）とハンドラー（仕様書 11-2）。列に並ぶ乗客の荷物をかぎ、においのある物（薬物・爆発物・弾薬・肉や果物など）に反応する。
    /// 反応する確率はレベルで上がるが万能ではなく、まれに何も無い荷物にも反応する。かぐたびに体力が減り、少なくなると休む。
    /// </summary>
    public class DogUnit : MonoBehaviour
    {
        [SerializeField] Transform visual;
        [SerializeField] Transform dogBody;
        [SerializeField] Transform tail;
        [SerializeField] float range = 1.9f;
        [SerializeField] List<string> scentItems = new List<string> { "drugs", "ied", "ammo", "lighterfluid" };
        [Tooltip("1回かぐと減る体力")] [SerializeField] float sniffCost = 10f;
        [Tooltip("休んでいる間に1秒で戻る体力")] [SerializeField] float restRecovery = 6f;
        [Tooltip("この体力より少なくなると休む")] [SerializeField] float tiredThreshold = 20f;

        readonly System.Random rng = new System.Random(99);
        readonly HashSet<PassengerData> sniffed = new HashSet<PassengerData>();
        float reactTimer, tailPhase;
        Vector3 home;

        public int Alerts { get; private set; }
        public int Sniffs { get; private set; }
        SaveData.StaffEntry Entry => StaffManager.Instance != null ? StaffManager.Instance.Entry(StaffManager.Dog) : null;
        public bool Active => Entry != null && FacilityManager.Instance != null && FacilityManager.Instance.IsBuilt("kennel");
        public bool Working => Active && !Entry.resting;
        public float Stamina => Entry != null ? Entry.stamina : 0f;
        /// <summary>においのある物に反応する確率</summary>
        public float DetectChance => Entry == null ? 0f : Mathf.Clamp01(0.5f + 0.1f * Entry.level);

        public void Setup(Transform v, Transform body, Transform t) { visual = v; dogBody = body; tail = t; }

        void Start() { if (dogBody != null) home = dogBody.localPosition; }

        public bool HasScent(PassengerData p) => p.Bag != null && p.Bag.Items.Exists(x => x.item != null && (x.item.category == ItemCategory.Quarantine || scentItems.Contains(x.item.id)));

        void Update()
        {
            bool active = Active;
            if (visual != null && visual.gameObject.activeSelf != active) visual.gameObject.SetActive(active);
            if (!active) return;
            var e = Entry;
            float dt = Time.deltaTime;
            if (e.resting)
            {
                e.stamina = Mathf.Min(100f, e.stamina + restRecovery * dt);
                if (e.stamina >= 100f && e.resting && autoRested) { e.resting = false; autoRested = false; }
            }
            else
            {
                e.stamina = Mathf.Min(100f, e.stamina + 0.3f * dt);
                if (e.stamina < tiredThreshold) { e.resting = true; autoRested = true; GameManager.Instance?.Notify("警察犬が疲れたため休憩に入りました"); }
                var pm = PassengerManager.Instance;
                if (pm != null)
                    foreach (var p in pm.Passengers)
                        if (p != null && (p.State == PassengerState.Queue || p.State == PassengerState.PlacingBag) && !sniffed.Contains(p.Data) &&
                            Vector3.Distance(p.transform.position, transform.position) < range)
                            Sniff(p);
            }
            Animate(dt, e.resting);
        }

        bool autoRested;

        /// <summary>乗客の荷物をかぐ。反応したら true</summary>
        public bool Sniff(Passenger p)
        {
            var e = Entry;
            if (e == null || e.resting) return false;
            sniffed.Add(p.Data);
            Sniffs++;
            e.stamina = Mathf.Max(0f, e.stamina - sniffCost);
            bool react = HasScent(p.Data) ? rng.NextDouble() < DetectChance : rng.NextDouble() < 0.03;
            if (!react) return false;
            Alerts++;
            reactTimer = 2.5f;
            p.Data.DogAlert = true;
            p.Data.Hints.Add("探知犬が荷物に反応しました（参考情報：においのある物が入っている可能性）");
            AudioManager.PlayAt(Sfx.DogBark, transform.position);
            GameManager.Instance?.Notify($"探知犬が {p.Data.Name} さんの荷物に反応しました");
            return true;
        }

        /// <summary>イベント「探知犬の反応」：列の乗客に強く反応する（においのある物が無ければ空振りのこともある）</summary>
        public void ForceReact(Passenger p)
        {
            if (p == null || !Working) return;
            sniffed.Remove(p.Data);
            Alerts++;
            reactTimer = 3f;
            p.Data.DogAlert = true;
            p.Data.Hints.Add(HasScent(p.Data) ? "探知犬が強く反応しました（参考情報）" : "探知犬が反応しました（参考情報：はっきりしない反応）");
            AudioManager.PlayAt(Sfx.DogBark, transform.position);
            GameManager.Instance?.Notify($"⚠ 探知犬が {p.Data.Name} さんの荷物に強く反応しています");
        }

        void Animate(float dt, bool resting)
        {
            tailPhase += dt * (reactTimer > 0f ? 18f : 8f);
            reactTimer -= dt;
            if (tail != null) tail.localRotation = Quaternion.Euler(-40f, Mathf.Sin(tailPhase) * (resting ? 5f : 30f), 0f);
            if (dogBody != null)
            {
                // 反応したときは座る、休憩中は伏せる
                float y = resting ? -0.12f : reactTimer > 0f ? -0.06f : 0f;
                dogBody.localPosition = Vector3.Lerp(dogBody.localPosition, home + new Vector3(0, y, 0), dt * 6f);
            }
        }
    }
}
