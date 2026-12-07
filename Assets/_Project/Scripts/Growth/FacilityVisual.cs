using UnityEngine;

namespace AirportSecurity
{
    /// <summary>施設を建てたら表示する（showWhenBuilt=false なら建てたら隠す：閉鎖中の看板・拡張予定地など）物の目印。</summary>
    public class FacilityVisual : MonoBehaviour
    {
        [SerializeField] string facilityId;
        [SerializeField] bool showWhenBuilt = true;

        public string FacilityId => facilityId;
        public bool ShowWhenBuilt => showWhenBuilt;

        public void Setup(string id, bool show) { facilityId = id; showWhenBuilt = show; }
    }
}
