using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// X線検査装置（仕様書 4-2）の本体。電源・表示灯・動作音と、トンネル内（ScanArea）にある荷物の検出を担当する。
    /// X線画像の生成・表示は Phase 2 の XRayDisplay で、この検出結果と荷物データを結び付けて行う。
    /// </summary>
    public class XRayMachine : MonoBehaviour, IPowered
    {
        [SerializeField] string deviceName = "X線検査装置";
        [SerializeField] Transform scanArea;
        [SerializeField] IndicatorLamp statusLamp;
        [SerializeField] IndicatorLamp beaconLamp;
        [SerializeField] float humVolume = 0.25f;

        static readonly Collider[] buffer = new Collider[32];
        readonly List<Rigidbody> inside = new List<Rigidbody>();
        AudioSource hum;

        public event Action<bool> PowerChanged;
        /// <summary>荷物の写った範囲が増えたとき</summary>
        public event Action<BaggageInstance> ScanUpdated;
        /// <summary>荷物が最後まで写ったとき</summary>
        public event Action<BaggageInstance> ScanCompleted;

        readonly List<BaggageInstance> history = new List<BaggageInstance>();
        [Tooltip("X線画面で見返せる荷物の数")] [SerializeField] int historySize = 10;

        /// <summary>スキャンした荷物（古い順）</summary>
        public IReadOnlyList<BaggageInstance> History => history;
        public BaggageInstance Latest => history.Count > 0 ? history[history.Count - 1] : null;
        /// <summary>写す位置（この線を越えた部分が写る）</summary>
        public float ScanLineZ => scanArea != null ? scanArea.position.z : transform.position.z;

        public string DeviceName => deviceName;
        public bool IsOn { get; private set; }
        /// <summary>トンネル内にある物体（荷物・トレイ）</summary>
        public IReadOnlyList<Rigidbody> ObjectsInTunnel => inside;
        public bool IsScanning => IsOn && inside.Count > 0;

        public void Setup(Transform scan, IndicatorLamp status, IndicatorLamp beacon)
        {
            scanArea = scan; statusLamp = status; beaconLamp = beacon;
        }

        void Start()
        {
            hum = AudioManager.CreateLoop(Sfx.MachineHum, transform, 0f);
            Refresh();
        }

        /// <summary>故障中（イベント）。点検パネルで直すまで電源が入らない</summary>
        public bool Broken { get; private set; }

        public void Break()
        {
            Broken = true;
            SetPower(false);
            AudioManager.PlayAt(Sfx.Deny, transform.position);
        }

        public void Repair()
        {
            if (!Broken) return;
            Broken = false;
            SetPower(true);
        }

        public void SetPower(bool on)
        {
            if (on && Broken) { AudioManager.PlayAt(Sfx.Deny, transform.position); GameManager.Instance?.Notify("故障中のため電源が入りません。点検パネルで点検・再起動してください"); return; }
            if (IsOn == on) return;
            IsOn = on;
            AudioManager.PlayAt(on ? Sfx.PowerOn : Sfx.PowerOff, transform.position);
            Refresh();
            PowerChanged?.Invoke(on);
        }

        void FixedUpdate() => Detect();

        /// <summary>トンネル内の物体を調べる</summary>
        public void Detect()
        {
            inside.Clear();
            if (scanArea == null) return;
            int n = Physics.OverlapBoxNonAlloc(scanArea.position, scanArea.lossyScale * 0.5f, buffer, scanArea.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var rb = buffer[i].attachedRigidbody;
                if (rb != null && !rb.isKinematic && !inside.Contains(rb)) inside.Add(rb);
            }
            if (!IsOn) return;
            foreach (var rb in inside)
            {
                var bag = rb.GetComponent<Baggage>();
                if (bag != null && bag.Data != null) Scan(bag);
            }
        }

        /// <summary>写す線を越えた部分を写す（ベルトは +Z 方向に進む）</summary>
        void Scan(Baggage bag)
        {
            var d = bag.Data;
            float len = d.SizeCm.x / 100f;
            float fz = bag.transform.forward.z;
            if (d.Revealed <= 0f) d.FrontIsPositive = fz >= 0f;
            float lead = bag.transform.position.z + Mathf.Abs(fz) * len / 2f;
            float frac = Mathf.Clamp01((lead - ScanLineZ) / len);
            if (frac <= d.Revealed) return;
            bool wasComplete = d.Scan == ScanState.Complete;
            if (d.Revealed <= 0f)
            {
                history.Remove(d);
                history.Add(d);
                if (history.Count > historySize) history.RemoveAt(0);
            }
            d.Revealed = frac > 0.995f ? 1f : frac;
            ScanUpdated?.Invoke(d);
            if (!wasComplete && d.Scan == ScanState.Complete)
            {
                AudioManager.PlayAt(Sfx.ScanComplete, transform.position + Vector3.up);
                // 解析支援が「注意が必要な影」を見つけたら、控えめな注意音で知らせる（装置の強化に合わせて見つけられる物が増える）
                if (d.Passenger != null && Advisor.ForXRay(d).Exists(a => a.Warning))
                {
                    AudioManager.PlayAt(Sfx.Alert, transform.position + Vector3.up, 0.8f);
                    GameManager.Instance?.Notify("X線：注意が必要な影があります。モニターで確認しましょう");
                }
                ScanCompleted?.Invoke(d);
            }
        }

        void Update() => Refresh();

        void Refresh()
        {
            if (statusLamp != null) statusLamp.Set(IsOn ? IndicatorLamp.State.Green : IndicatorLamp.State.Off);
            if (beaconLamp != null)
                beaconLamp.Set(!IsOn ? IndicatorLamp.State.Off : IsScanning ? (Mathf.Repeat(Time.time, 0.6f) < 0.3f ? IndicatorLamp.State.Amber : IndicatorLamp.State.Off) : IndicatorLamp.State.Off);
            if (hum != null) hum.volume = Mathf.MoveTowards(hum.volume, IsOn ? humVolume * (IsScanning ? 1.4f : 1f) * AudioManager.SfxScale : 0f, Time.deltaTime);
        }
    }
}
