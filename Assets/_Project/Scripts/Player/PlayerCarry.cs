using System;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 荷物を持つ・置く（仕様書 Phase 2）。E で持ち、持っている間に E で見ている場所へ置く。
    /// 置く場所は平らで、ほかの物と重ならないこと。ベルトなどに置くと向きがそろう。
    /// </summary>
    public class PlayerCarry : MonoBehaviour
    {
        [SerializeField] Transform holdPoint;
        [SerializeField] Transform cameraTransform;
        [SerializeField] float range = 2.6f;

        static readonly RaycastHit[] hits = new RaycastHit[16];
        static readonly Collider[] overlaps = new Collider[16];

        public event Action<Baggage> PickedUp;
        public event Action<Baggage> Placed;

        public Baggage Held { get; private set; }
        public bool IsHolding => Held != null;
        public Transform HoldPoint => holdPoint;

        public void Setup(Transform hold, Transform cam) { holdPoint = hold; cameraTransform = cam; }

        Vector3 holdBase;
        float sway;

        void Start() { if (holdPoint != null) holdBase = holdPoint.localPosition; }

        /// <summary>歩くと持っている荷物が少し揺れる</summary>
        void LateUpdate()
        {
            if (holdPoint == null) return;
            var pc = GetComponent<PlayerController>();
            float speed = pc != null ? new Vector2(pc.Velocity.x, pc.Velocity.z).magnitude : 0f;
            sway += speed * Time.deltaTime * 5f;
            float k = Mathf.Clamp01(speed / 3f) * (IsHolding ? 1f : 0f);
            holdPoint.localPosition = holdBase + new Vector3(Mathf.Sin(sway) * 0.015f, Mathf.Abs(Mathf.Cos(sway)) * 0.02f, 0f) * k;
        }

        public bool Pickup(Baggage bag)
        {
            if (bag == null || IsHolding || bag.IsHeld) return false;
            bag.SetHeld(true, holdPoint);
            Held = bag;
            AudioManager.PlayAt(Sfx.BagPickup, bag.transform.position);
            PickedUp?.Invoke(bag);
            return true;
        }

        /// <summary>置かずに手放す（回収カートなどへ渡すとき）</summary>
        public Baggage Release()
        {
            var b = Held;
            Held = null;
            return b;
        }

        /// <summary>見ている場所に置けるか調べる</summary>
        public bool FindPlacement(out Vector3 position, out Quaternion rotation, out string reason)
        {
            position = default; rotation = Quaternion.identity; reason = null;
            if (!IsHolding) { reason = "何も持っていない"; return false; }
            var ray = new Ray(cameraTransform.position, cameraTransform.forward);
            int n = Physics.RaycastNonAlloc(ray, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= bestDist || h.collider.transform.IsChildOf(transform)) continue;
                best = h; bestDist = h.distance;
            }
            if (bestDist == float.MaxValue) { reason = "置く場所を見てください"; return false; }
            if (best.normal.y < 0.6f) { reason = "平らな場所を見てください"; return false; }

            var fwd = transform.forward; fwd.y = 0f;
            rotation = Quaternion.LookRotation(fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward);
            position = best.point + Vector3.up * 0.003f;
            var surface = best.collider.GetComponentInParent<PlacementSurface>();
            if (surface != null) surface.Adjust(ref position, ref rotation, fwd);

            // ほかの物と重ならないか
            var size = Held.SizeMeters;
            var center = position + Vector3.up * (size.y / 2f + 0.01f);
            int m = Physics.OverlapBoxNonAlloc(center, size / 2f - new Vector3(0.01f, 0.012f, 0.01f), overlaps, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < m; i++)
            {
                var c = overlaps[i];
                if (c.transform.IsChildOf(transform)) continue;
                reason = "ほかの物にぶつかるため置けない";
                return false;
            }
            return true;
        }

        public bool TryPlace(out string reason)
        {
            if (!FindPlacement(out var pos, out var rot, out reason)) return false;
            var bag = Held;
            Held = null;
            bag.PlaceAt(pos, rot);
            AudioManager.PlayAt(Sfx.BagPlace, pos);
            Placed?.Invoke(bag);
            return true;
        }
    }
}
