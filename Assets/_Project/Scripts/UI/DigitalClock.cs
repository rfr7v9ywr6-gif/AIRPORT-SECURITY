using UnityEngine;

namespace AirportSecurity
{
    /// <summary>検査場の案内表示の横にあるデジタル時計（現在時刻）</summary>
    public class DigitalClock : MonoBehaviour
    {
        WorldLabel label;
        float timer;

        void Start() => label = GetComponentInChildren<WorldLabel>();

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f || label == null) return;
            timer = 1f;
            var t = System.DateTime.Now;
            label.Text = $"{t.Hour}:{t.Minute:00}";
        }
    }
}
