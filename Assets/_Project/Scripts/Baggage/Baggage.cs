using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 3D空間の荷物。中身のデータ（BaggageInstance）を持ち、プレイヤーが持ち運べる。
    /// ベルトに載せると運ばれ、X線装置を通ると画像が写る。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Baggage : Interactable
    {
        [Tooltip("検査用トレイ（起動時に中身を作る）")] [SerializeField] bool isTray;

        Rigidbody rb;
        Collider[] colliders;

        public BaggageInstance Data { get; private set; }
        public bool IsHeld { get; private set; }
        public bool IsTray => isTray;
        public Rigidbody Body => rb != null ? rb : rb = GetComponent<Rigidbody>();
        /// <summary>大きさ（m）：幅 X・高さ Y・長さ Z</summary>
        public Vector3 SizeMeters => Data == null ? new Vector3(0.4f, 0.2f, 0.5f) : new Vector3(Data.SizeCm.y, Data.SizeCm.z, Data.SizeCm.x) / 100f;

        public void MarkAsTray() => isTray = true;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>();
        }

        void Start()
        {
            if (Data == null && isTray && BaggageManager.Instance != null) Init(BaggageManager.Instance.CreateTrayData());
        }

        public void Init(BaggageInstance data)
        {
            Data = data;
            if (rb == null) Awake();
        }

        public override string DisplayName => Data != null ? Data.Label : BagSpec.Name(isTray ? BagType.Tray : BagType.Suitcase);

        /// <summary>二次検査台の上にあるか</summary>
        public bool OnInspectionTable => !IsHeld && !isTray && SecondaryInspectionTable.IsOnTable(transform);

        public override bool CanInteract(PlayerInteraction player) => player != null && player.Carry != null && !player.Carry.IsHolding;

        public override string GetActionHint(PlayerInteraction player)
        {
            if (player == null || player.Carry == null) return "調べる";
            if (player.Carry.IsHolding) return "手がふさがっている";
            return OnInspectionTable ? "開けて調べる（二次検査）" : "持つ";
        }

        public override void Interact(PlayerInteraction player)
        {
            if (OnInspectionTable) Game?.OpenInspection(this);
            else player.Carry.Pickup(this);
        }

        /// <summary>持つ・置く。持っている間は物理を止めて手元に付ける</summary>
        public void SetHeld(bool held, Transform holdPoint)
        {
            IsHeld = held;
            if (colliders == null) Awake();
            foreach (var c in colliders) if (c != null) c.enabled = !held;
            rb.isKinematic = held;
            if (held)
            {
                transform.SetParent(holdPoint, false);
                transform.localPosition = new Vector3(0f, -SizeMeters.y * 0.5f, 0f);
                transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                SetHighlighted(false);
            }
            else transform.SetParent(null, true);
        }

        public void PlaceAt(Vector3 bottomCenter, Quaternion rotation)
        {
            SetHeld(false, null);
            transform.SetPositionAndRotation(bottomCenter, rotation);
            rb.position = bottomCenter;
            rb.rotation = rotation;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }
}
