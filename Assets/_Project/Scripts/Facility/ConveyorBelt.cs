using System;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 手荷物のベルトコンベア。動いている間、上に載った物（Rigidbody）をベルトの向きに運ぶ。
    /// X線装置の電源が入っていないと動かない（電源を切ると止まる）。速度は Inspector で調整できる。
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ConveyorBelt : MonoBehaviour
    {
        [SerializeField] string deviceName = "手荷物ベルト";
        [Tooltip("ベルトの速さ（m/秒）")] [SerializeField] float speed = 0.55f;
        [SerializeField] XRayMachine powerSource;
        [Tooltip("動いて見せるためのベルトの模様（ローカル Z 方向に流れる）")] [SerializeField] Transform[] stripes;
        [SerializeField] float stripeSpacing = 0.25f;
        [SerializeField] float rumbleVolume = 0.18f;
        [Tooltip("横にずれた荷物を中央へ戻す強さ")] [SerializeField] float centering = 2f;

        static readonly Collider[] buffer = new Collider[32];
        BoxCollider box;
        AudioSource rumble;
        float offset;

        public event Action<bool> RunningChanged;

        public string DeviceName => deviceName;
        public bool Running { get; private set; }
        public float Speed { get => speed; set => speed = Mathf.Max(0f, value); }
        public bool HasPower => powerSource == null || powerSource.IsOn;
        public Vector3 Direction => transform.forward;

        public void Setup(XRayMachine power, Transform[] stripeObjects, float spacing)
        {
            powerSource = power; stripes = stripeObjects; stripeSpacing = spacing;
        }

        void Awake() => box = GetComponent<BoxCollider>();

        void OnEnable() { if (powerSource != null) powerSource.PowerChanged += OnPower; }
        void OnDisable() { if (powerSource != null) powerSource.PowerChanged -= OnPower; }
        void OnPower(bool on) { if (!on) SetRunning(false); }

        void Start() => rumble = AudioManager.CreateLoop(Sfx.BeltRumble, transform, 0f);

        /// <summary>ベルトを動かす・止める。電源が無いと動かせない</summary>
        public bool SetRunning(bool on)
        {
            if (on && !HasPower) return false;
            if (Running == on) return true;
            Running = on;
            AudioManager.PlayAt(Sfx.Button, transform.position);
            RunningChanged?.Invoke(on);
            return true;
        }

        void FixedUpdate()
        {
            // ベルトの上面の少し上にある物を、ベルトと一緒に動かす（止まっているときは一緒に止める）。
            // ベルト面は摩擦なしにして、速度はここで決める。横ずれは中央へ戻す（レールに引っかからないように）。
            var b = box.bounds;
            var center = new Vector3(b.center.x, b.max.y + 0.06f, b.center.z);
            var half = new Vector3(b.extents.x, 0.07f, b.extents.z);
            int n = Physics.OverlapBoxNonAlloc(center, half, buffer, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 dir = Direction, right = transform.right;
            for (int i = 0; i < n; i++)
            {
                var rb = buffer[i].attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                float lateral = Vector3.Dot(rb.worldCenterOfMass - transform.position, right);
                Vector3 target = (Running ? dir * speed : Vector3.zero) - right * (lateral * centering);
                var v = rb.linearVelocity;
                if (!Running && new Vector2(v.x, v.z).sqrMagnitude < 1e-6f) continue; // 止まっている物は眠らせておく
                rb.linearVelocity = new Vector3(target.x, v.y, target.z);
                if (Running) rb.WakeUp();
            }
        }

        void Update()
        {
            if (rumble != null) rumble.volume = Mathf.MoveTowards(rumble.volume, Running ? rumbleVolume * AudioManager.SfxScale : 0f, Time.deltaTime);
            if (!Running || stripes == null || stripes.Length == 0) return;
            // 模様を流して、ベルトが動いているように見せる
            offset = Mathf.Repeat(offset + speed * Time.deltaTime, stripeSpacing);
            float length = stripes.Length * stripeSpacing;
            float start = -length * 0.5f;
            for (int i = 0; i < stripes.Length; i++)
            {
                if (stripes[i] == null) continue;
                var p = stripes[i].localPosition;
                p.z = start + Mathf.Repeat(i * stripeSpacing + offset, length);
                stripes[i].localPosition = p;
            }
        }
    }
}
