using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 金属探知ゲート。電源が入っている間、ゲートを通った人や物を検知して表示灯と音で知らせる。
    /// Phase 1 は通過の検知のみ（常に「異常なし」）。乗客の所持金属による反応は Phase 3 で乗客データと結び付ける。
    /// </summary>
    public class MetalDetectorGate : MonoBehaviour, IPowered
    {
        [SerializeField] string deviceName = "金属探知ゲート";
        [SerializeField] Transform detectArea;
        [SerializeField] IndicatorLamp lamp;

        static readonly Collider[] buffer = new Collider[16];
        readonly HashSet<Collider> inside = new HashSet<Collider>();
        readonly HashSet<Collider> now = new HashSet<Collider>();
        float flash;

        public event Action<Collider> Passed;

        public string DeviceName => deviceName;
        public bool IsOn { get; private set; }
        public int PassCount { get; private set; }
        public int AlarmCount { get; private set; }
        float alarm;

        public void Setup(Transform area, IndicatorLamp l) { detectArea = area; lamp = l; }

        public void SetPower(bool on)
        {
            if (IsOn == on) return;
            IsOn = on;
            inside.Clear();
            AudioManager.PlayAt(on ? Sfx.PowerOn : Sfx.PowerOff, transform.position);
        }

        void FixedUpdate()
        {
            if (!IsOn || detectArea == null) return;
            now.Clear();
            int n = Physics.OverlapBoxNonAlloc(detectArea.position, detectArea.lossyScale * 0.5f, buffer, detectArea.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = buffer[i];
                if (c is CharacterController || (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) || c.GetComponent<Passenger>() != null) now.Add(c);
            }
            foreach (var c in now)
            {
                if (inside.Contains(c)) continue;
                PassCount++;
                var passenger = c.GetComponent<Passenger>();
                if (passenger != null && passenger.Data != null && passenger.Data.MetalOnBody)
                {
                    // 体に金属を身に着けている（ベルト・時計など）。荷物の違反とは関係しない
                    AlarmCount++;
                    alarm = 1.6f;
                    AudioManager.PlayAt(Sfx.GateAlarm, transform.position + Vector3.up * 2f);
                    GameManager.Instance?.Notify($"金属探知ゲートが反応しました（{passenger.Data.Name} さん：身に着けた金属）");
                }
                else
                {
                    flash = 1.2f;
                    AudioManager.PlayAt(Sfx.GateClear, transform.position + Vector3.up * 2f);
                }
                Passed?.Invoke(c);
            }
            inside.Clear();
            inside.UnionWith(now);
        }

        void Update()
        {
            flash -= Time.deltaTime;
            alarm -= Time.deltaTime;
            if (lamp != null) lamp.Set(!IsOn ? IndicatorLamp.State.Off : alarm > 0f ? (Mathf.Repeat(alarm, 0.4f) < 0.2f ? IndicatorLamp.State.Red : IndicatorLamp.State.Off) : flash > 0f ? IndicatorLamp.State.Green : IndicatorLamp.State.Amber);
        }
    }
}
