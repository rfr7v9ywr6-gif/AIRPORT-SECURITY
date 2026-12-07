using UnityEngine;

namespace AirportSecurity
{
    /// <summary>設備の表示灯。状態ごとのマテリアルを差し替える（消灯・緑・黄・赤）。</summary>
    public class IndicatorLamp : MonoBehaviour
    {
        public enum State { Off, Green, Amber, Red }

        [SerializeField] Renderer[] renderers;
        [SerializeField] Material off, green, amber, red;

        public State Current { get; private set; } = State.Off;

        public void Setup(Renderer[] r, Material offM, Material greenM, Material amberM, Material redM)
        {
            renderers = r; off = offM; green = greenM; amber = amberM; red = redM;
            Set(State.Off);
        }

        public void Set(State s)
        {
            Current = s;
            var m = s switch { State.Green => green, State.Amber => amber, State.Red => red, _ => off };
            if (renderers == null || m == null) return;
            foreach (var r in renderers) if (r != null && r.sharedMaterial != m) r.sharedMaterial = m;
        }
    }
}
