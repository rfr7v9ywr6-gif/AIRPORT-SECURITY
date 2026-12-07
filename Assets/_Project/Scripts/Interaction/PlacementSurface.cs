using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 荷物を置く場所（ベルト・荷物置き台・出口の台・検査台）。置いた荷物をこの物の前後方向にそろえ、
    /// 必要なら中央の線に寄せる（ベルトの上でレールに当たらないように）。
    /// </summary>
    public class PlacementSurface : MonoBehaviour
    {
        [SerializeField] bool alignToForward = true;
        [SerializeField] bool snapToCenterLine = true;

        public void Setup(bool align, bool snap) { alignToForward = align; snapToCenterLine = snap; }

        /// <summary>置く位置と向きを整える</summary>
        public void Adjust(ref Vector3 point, ref Quaternion rotation, Vector3 playerForward)
        {
            var fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            if (snapToCenterLine)
            {
                var c = transform.position;
                float along = Vector3.Dot(point - c, fwd);
                var p = c + fwd * along;
                point = new Vector3(p.x, point.y, p.z);
            }
            if (alignToForward)
            {
                // 先に進む向き（ベルトの向き）にそろえる
                rotation = Quaternion.LookRotation(fwd, Vector3.up);
            }
        }
    }

    /// <summary>持っている荷物を受け取れるもの（回収カートなど）</summary>
    public interface IHeldReceiver
    {
        bool CanReceive(PlayerCarry carry, out string reason);
        string ReceiveHint { get; }
        void Receive(PlayerCarry carry);
    }
}
