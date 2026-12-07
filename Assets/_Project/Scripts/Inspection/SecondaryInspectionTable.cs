using UnityEngine;

namespace AirportSecurity
{
    /// <summary>二次検査台の目印。この上に置いた荷物は、開けて中を調べられる（仕様書 6）。</summary>
    public class SecondaryInspectionTable : MonoBehaviour
    {
        public static bool IsOnTable(Transform bag)
        {
            if (bag == null) return false;
            if (Physics.Raycast(bag.position + Vector3.up * 0.05f, Vector3.down, out var hit, 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<SecondaryInspectionTable>() != null;
            return false;
        }
    }
}
