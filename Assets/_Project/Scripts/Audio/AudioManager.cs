using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    public enum Sfx
    {
        Button, Switch, PowerOn, PowerOff, GateClear, GateAlarm, DoorOpen, DoorClose, Deny, UiClick, Notify, PaChime,
        MachineHum, BeltRumble, Ambience,
        BagPickup, BagPlace, ScanComplete, DogBark,
        Footstep, Correct, Wrong, ShiftEnd, Hover, Stamp, Crowd,
        Alert,
    }

    /// <summary>
    /// 効果音・環境音（仕様書 17-2）。【仮サウンド】音はすべてコードで合成している（Phase 7 で録音素材に差し替え可能）。
    /// 差し替えるときは overrides に同じ Sfx の AudioClip を登録する。
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Serializable] public struct Override { public Sfx sfx; public AudioClip clip; }

        public static AudioManager Instance { get; private set; }

        [Range(0f, 1f)] [SerializeField] float masterVolume = 0.8f;
        [Range(0f, 1f)] [SerializeField] float ambienceVolume = 0.22f;
        [Tooltip("空港アナウンスのチャイムの間隔（秒）")] [SerializeField] Vector2 chimeInterval = new Vector2(50f, 90f);
        [SerializeField] List<Override> overrides = new List<Override>();

        readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource ui, ambience, crowd;
        int next;
        float nextChime;

        public float MasterVolume { get => masterVolume; set { masterVolume = Mathf.Clamp01(value); AudioListener.volume = masterVolume; } }
        /// <summary>効果音の音量（設定）。設備の動作音などもこれを掛ける</summary>
        public static float SfxScale => GameSettings.Data.sfxVolume;

        void ApplySettings()
        {
            var s = GameSettings.Data;
            MasterVolume = s.masterVolume;
            if (ambience != null) ambience.volume = ambienceVolume * s.ambienceVolume / 0.6f;
        }

        void Awake()
        {
            Instance = this;
            AudioListener.volume = masterVolume;
            foreach (var o in overrides) if (o.clip != null) clips[o.sfx] = o.clip;
            ui = gameObject.AddComponent<AudioSource>();
            ui.playOnAwake = false; ui.spatialBlend = 0f; ui.ignoreListenerPause = true;
            for (int i = 0; i < 10; i++)
            {
                var s = new GameObject("Sfx" + i).AddComponent<AudioSource>();
                s.transform.SetParent(transform, false);
                s.playOnAwake = false; s.spatialBlend = 1f; s.minDistance = 1.5f; s.maxDistance = 30f; s.dopplerLevel = 0f;
                pool.Add(s);
            }
            ambience = gameObject.AddComponent<AudioSource>();
            ambience.clip = Clip(Sfx.Ambience); ambience.loop = true; ambience.spatialBlend = 0f; ambience.volume = ambienceVolume;
            ambience.Play();
            // 乗客のざわめき（検査場にいる乗客の数で大きくなる）
            crowd = gameObject.AddComponent<AudioSource>();
            crowd.clip = Clip(Sfx.Crowd); crowd.loop = true; crowd.spatialBlend = 0f; crowd.volume = 0f;
            crowd.Play();
            ApplySettings();
            GameSettings.Changed += ApplySettings;
            nextChime = Time.time + UnityEngine.Random.Range(15f, 30f);
        }

        void OnDestroy() { if (Instance == this) Instance = null; GameSettings.Changed -= ApplySettings; }

        void Update()
        {
            int people = PassengerManager.Instance != null ? PassengerManager.Instance.ActiveCount : 0;
            float target = Mathf.Clamp01(people / 6f) * 0.35f * GameSettings.Data.ambienceVolume;
            if (crowd != null) crowd.volume = Mathf.MoveTowards(crowd.volume, target, Time.unscaledDeltaTime * 0.2f);
            if (Time.time < nextChime) return;
            nextChime = Time.time + UnityEngine.Random.Range(chimeInterval.x, chimeInterval.y);
            ui.PlayOneShot(Clip(Sfx.PaChime), 0.25f * GameSettings.Data.ambienceVolume);
            // 場内放送（勤務中、ときどき文も出す。控えめに）
            if (ShiftManager.Instance != null && ShiftManager.Instance.OnDuty && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing && UnityEngine.Random.value < 0.5f)
                GameManager.Instance.Notify("<color=#9FB0C0>（場内放送）" + Announcements[UnityEngine.Random.Range(0, Announcements.Length)] + "</color>");
        }

        static readonly string[] Announcements =
        {
            "ご案内いたします。税関検査場では、申告書と旅券をお手元にご用意ください。",
            "肉製品・果物などの持ち込みには、検疫の確認が必要です。",
            "お客様のお呼び出しを申し上げます。お心当たりの方は、到着ロビーの案内所までお越しください。",
            "免税範囲を超えるお品物をお持ちの方は、赤い検査台へお進みください。",
            "手荷物から目を離さないようお願いいたします。",
        };

        // ---------- 呼び出し用 ----------

        /// <summary>画面の音（位置なし）</summary>
        public static void Play(Sfx s, float volume = 1f)
        {
            if (Instance == null) return;
            Instance.ui.PlayOneShot(Instance.Clip(s), volume * SfxScale);
        }

        /// <summary>3D空間の位置から鳴らす</summary>
        public static void PlayAt(Sfx s, Vector3 position, float volume = 1f)
        {
            if (Instance == null) return;
            var src = Instance.pool[Instance.next];
            Instance.next = (Instance.next + 1) % Instance.pool.Count;
            src.transform.position = position;
            src.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
            src.PlayOneShot(Instance.Clip(s), volume * SfxScale);
        }

        /// <summary>設備の動作音などの繰り返し音を parent に付ける（音量は呼び出し側で変える）</summary>
        public static AudioSource CreateLoop(Sfx s, Transform parent, float volume)
        {
            if (Instance == null) return null;
            var src = new GameObject("Loop_" + s).AddComponent<AudioSource>();
            src.transform.SetParent(parent, false);
            src.clip = Instance.Clip(s); src.loop = true; src.volume = volume;
            src.spatialBlend = 1f; src.minDistance = 1.2f; src.maxDistance = 18f; src.dopplerLevel = 0f;
            src.Play();
            return src;
        }

        /// <summary>効果音の音（テスト・確認用）</summary>
        public AudioClip ClipFor(Sfx s) => Clip(s);

        AudioClip Clip(Sfx s)
        {
            if (!clips.TryGetValue(s, out var c) || c == null) clips[s] = c = Synth.Make(s);
            return c;
        }

        // ---------- 音の合成 ----------

        static class Synth
        {
            const int Rate = 44100;
            const float TwoPi = Mathf.PI * 2f;

            public static AudioClip Make(Sfx s)
            {
                var rnd = new System.Random((int)s * 7919 + 13);
                float Noise() => (float)(rnd.NextDouble() * 2.0 - 1.0);
                float lp = 0f, brown = 0f;
                float Low(float x, float k) { lp += (x - lp) * k; return lp; }
                float Brown() { brown = Mathf.Clamp(brown + Noise() * 0.04f, -1f, 1f); brown *= 0.998f; return brown; }
                float Tone(float t, float f) => Mathf.Sin(TwoPi * f * t);
                float Env(float t, float a, float d) => t < 0f ? 0f : (t < a ? t / a : Mathf.Exp(-(t - a) * d));
                float Click(float t) => t < 0f ? 0f : Noise() * Mathf.Exp(-t * 500f) + Tone(t, 3200f) * Mathf.Exp(-t * 160f) * 0.4f;

                switch (s)
                {
                    case Sfx.Button: return Build(s, 0.08f, t => Tone(t, 1700f) * Env(t, 0.002f, 55f) * 0.5f + Click(t) * 0.4f);
                    case Sfx.Switch: return Build(s, 0.1f, t => Click(t) * 0.6f + Click(t - 0.035f) * 0.4f);
                    case Sfx.UiClick: return Build(s, 0.05f, t => Tone(t, 1300f) * Env(t, 0.002f, 90f) * 0.4f);
                    case Sfx.PowerOn: return Build(s, 0.45f, t => Tone(t, 280f + 1400f * t) * Env(t, 0.03f, 6f) * 0.35f);
                    case Sfx.PowerOff: return Build(s, 0.45f, t => Tone(t, 900f - 1300f * t) * Env(t, 0.01f, 7f) * 0.35f);
                    case Sfx.GateClear: return Build(s, 0.4f, t => (t < 0.13f ? Tone(t, 1046f) * Env(t, 0.005f, 12f) : Tone(t, 1318f) * Env(t - 0.13f, 0.005f, 9f)) * 0.35f);
                    case Sfx.GateAlarm: return Build(s, 1.2f, t => Mathf.Sign(Tone(t, 760f)) * (Mathf.Repeat(t, 0.2f) < 0.12f ? 0.18f : 0f));
                    case Sfx.Deny: return Build(s, 0.25f, t => Tone(t, 300f) * ((t < 0.08f || (t > 0.12f && t < 0.2f)) ? 0.35f : 0f));
                    case Sfx.Notify: return Build(s, 0.25f, t => Tone(t, 880f) * Env(t, 0.01f, 14f) * 0.25f);
                    case Sfx.DoorOpen: return Build(s, 0.6f, t => Click(t) * 0.5f + Low(Noise(), 0.05f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.6f)) * 0.7f);
                    case Sfx.DoorClose: return Build(s, 0.4f, t => Tone(t, 85f) * Env(t, 0.003f, 16f) * 0.7f + Low(Noise(), 0.2f) * Env(t, 0.002f, 40f) * 0.5f + Click(t - 0.01f) * 0.4f);
                    case Sfx.PaChime:
                        return Build(s, 1.8f, t =>
                        {
                            float a = (Tone(t, 659f) + 0.3f * Tone(t, 1318f)) * Env(t, 0.01f, 3f);
                            float b = (Tone(t - 0.6f, 523f) + 0.3f * Tone(t - 0.6f, 1046f)) * (t > 0.6f ? Env(t - 0.6f, 0.01f, 2.5f) : 0f);
                            return (a + b) * 0.25f;
                        });
                    case Sfx.BagPickup: return Build(s, 0.25f, t => Low(Noise(), 0.15f) * Env(t, 0.01f, 14f) * 0.6f + Tone(t, 140f) * Env(t, 0.005f, 25f) * 0.3f);
                    case Sfx.BagPlace: return Build(s, 0.3f, t => Tone(t, 95f) * Env(t, 0.003f, 22f) * 0.7f + Low(Noise(), 0.3f) * Env(t, 0.002f, 35f) * 0.5f);
                    case Sfx.Alert: return Build(s, 0.5f, t => (t < 0.18f ? Tone(t, 880f) : t < 0.36f ? Tone(t, 660f) : 0f) * Env(t % 0.18f, 0.01f, 9f) * 0.22f); // 控えめな2音の注意音
                    case Sfx.ScanComplete: return Build(s, 0.3f, t => (t < 0.1f ? Tone(t, 1568f) : Tone(t, 2093f)) * Env(t % 0.1f, 0.003f, 25f) * 0.25f);
                    case Sfx.DogBark: return Build(s, 0.5f, t => (t < 0.15f ? Low(Noise(), 0.3f) * 0.6f + Tone(t, 420f - 600f * t) * 0.4f : t > 0.25f && t < 0.4f ? Low(Noise(), 0.3f) * 0.5f + Tone(t, 380f - 500f * (t - 0.25f)) * 0.35f : 0f) * Env(t % 0.25f, 0.005f, 12f));
                    case Sfx.Footstep: return Build(s, 0.12f, t => Low(Noise(), 0.25f) * Env(t, 0.003f, 45f) * 0.6f + Tone(t, 70f) * Env(t, 0.002f, 40f) * 0.4f);
                    case Sfx.Hover: return Build(s, 0.03f, t => Tone(t, 2400f) * Env(t, 0.001f, 160f) * 0.15f);
                    case Sfx.Stamp: return Build(s, 0.25f, t => Tone(t, 110f) * Env(t, 0.002f, 30f) * 0.7f + Low(Noise(), 0.4f) * Env(t, 0.001f, 60f) * 0.6f);
                    case Sfx.Correct:
                        return Build(s, 0.7f, t =>
                        {
                            float a = Tone(t, 784f) * Env(t, 0.005f, 9f);
                            float b = t > 0.12f ? Tone(t - 0.12f, 988f) * Env(t - 0.12f, 0.005f, 9f) : 0f;
                            float c = t > 0.24f ? (Tone(t - 0.24f, 1175f) + 0.3f * Tone(t - 0.24f, 2350f)) * Env(t - 0.24f, 0.005f, 5f) : 0f;
                            return (a + b + c) * 0.22f;
                        });
                    case Sfx.Wrong: return Build(s, 0.6f, t => (Mathf.Sign(Tone(t, 150f)) * 0.5f + Tone(t, 155f) * 0.5f) * (t < 0.22f ? Env(t, 0.005f, 3f) : t > 0.3f ? Env(t - 0.3f, 0.005f, 5f) : 0f) * 0.2f);
                    case Sfx.ShiftEnd:
                        return Build(s, 1.6f, t =>
                        {
                            float[] notes = { 523f, 659f, 784f, 1046f };
                            float v = 0f;
                            for (int i = 0; i < notes.Length; i++) { float st = i * 0.18f; if (t > st) v += (Tone(t - st, notes[i]) + 0.25f * Tone(t - st, notes[i] * 2f)) * Env(t - st, 0.01f, i == 3 ? 2.2f : 6f); }
                            return v * 0.16f;
                        });
                    case Sfx.Crowd:
                        return BuildLoop(s, 8f, t => (Low(Noise(), 0.08f) * 0.9f) * (0.6f + 0.4f * Mathf.Sin(t * 2.3f) * Mathf.Sin(t * 0.7f + 1f)));
                    case Sfx.MachineHum:
                        return BuildLoop(s, 2f, t => (0.5f * Tone(t, 120f) + 0.25f * Tone(t, 240f) + 0.1f * Tone(t, 360f)) * 0.5f + Low(Noise(), 0.08f) * 0.15f);
                    case Sfx.BeltRumble:
                        return BuildLoop(s, 2f, t => Brown() * 0.8f + Tone(t, 50f) * 0.15f + (Mathf.Repeat(t, 0.5f) < 0.01f ? Noise() * 0.3f : 0f));
                    case Sfx.Ambience:
                        return BuildLoop(s, 8f, t => Brown() * 0.9f + Low(Noise(), 0.02f) * 0.6f);
                }
                return Build(s, 0.05f, t => 0f);
            }

            static AudioClip Build(Sfx s, float seconds, Func<float, float> f)
            {
                int n = Mathf.CeilToInt(seconds * Rate);
                var data = new float[n];
                for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
                // 終わりのプツッという音を防ぐ
                int fade = Mathf.Min(n, Rate / 200);
                for (int i = 0; i < fade; i++) data[n - 1 - i] *= i / (float)fade;
                var clip = AudioClip.Create(s.ToString(), n, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }

            /// <summary>つなぎ目が目立たない繰り返し音（最後を最初に重ねる）</summary>
            static AudioClip BuildLoop(Sfx s, float seconds, Func<float, float> f)
            {
                int n = Mathf.CeilToInt(seconds * Rate), fade = Rate / 10;
                var buf = new float[n + fade];
                for (int i = 0; i < buf.Length; i++) buf[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
                var data = new float[n];
                for (int i = 0; i < n; i++) data[i] = buf[i];
                for (int i = 0; i < fade; i++) { float k = i / (float)fade; data[i] = buf[i] * k + buf[n + i] * (1f - k); }
                var clip = AudioClip.Create(s.ToString(), n, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }
        }
    }
}
