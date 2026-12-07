using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AirportSecurity
{
    public enum GameState { Title, Playing, Focus, Terminal, Paused, Talk, Inspect, Result, Manual, Cargo, CaseFile, Ending }

    /// <summary>
    /// ゲーム全体の状態（タイトル・プレイ中・モニター注視・端末操作・一時停止）とカーソルを管理し、
    /// 主要な部品への参照をまとめる。勤務（シフト）としての時間・評価は Phase 4 の ShiftManager が担当する。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] PlayerController player;
        [SerializeField] PlayerInteraction interaction;
        [SerializeField] XRayMachine xray;
        [SerializeField] ConveyorBelt belt;
        [SerializeField] MetalDetectorGate gate;
        [SerializeField] SwingDoor secondaryDoor;
        [SerializeField] bool startAtTitle = true;
        [SerializeField] string facilityName = "第1税関・保安検査場（研修用）";

        public event Action<GameState> StateChanged;
        public event Action<string> Notified;
        public event Action<bool> InfoToggled;

        public GameState State { get; private set; } = GameState.Title;
        public bool InfoVisible { get; private set; }
        /// <summary>勤務を始めてからの時間（一時停止中は進まない）</summary>
        public float ElapsedOnDuty { get; private set; }
        public PlayerController Player => player;
        public PlayerInteraction Interaction => interaction;
        public XRayMachine XRay => xray;
        public ConveyorBelt Belt => belt;
        public MetalDetectorGate Gate => gate;
        public SwingDoor SecondaryDoor => secondaryDoor;
        /// <summary>勤務している空港・検査場（海外派遣ではその空港）</summary>
        public string FacilityName
        {
            get
            {
                var sm = ShiftManager.Instance;
                return sm != null && sm.OnDuty && sm.Mission != null && !string.IsNullOrEmpty(sm.Mission.airportName) ? sm.Mission.airportName : facilityName;
            }
        }
        public bool IsCursorCaptured => Cursor.lockState == CursorLockMode.Locked;
        /// <summary>注視している物（X線モニターなど）</summary>
        public UnityEngine.Object FocusOwner { get; private set; }
        public BaggageManager Baggage => BaggageManager.Instance;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void Start() => SetState(startAtTitle ? GameState.Title : GameState.Playing);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (State != GameState.Title && State != GameState.Paused) ElapsedOnDuty += Time.deltaTime;
        }

        /// <summary>タイトル画面からゲームを始める（continueGame：続きから）</summary>
        public void BeginDuty(bool continueGame = false)
        {
            if (State != GameState.Title) return;
            ProgressManager.Instance?.StartGame(continueGame);
            SetState(GameState.Playing);
            var msg = SaveManager.LastMessage;
            Notify(!string.IsNullOrEmpty(msg) ? msg : "第1税関・保安検査場へようこそ。本日の業務を始めましょう");
        }

        /// <summary>勤務結果画面を出す</summary>
        public void ShowShiftResult()
        {
            if (State == GameState.Focus) player.View.SetFocus(null);
            FocusOwner = null; TalkTarget = null; InspectTarget = null;
            interaction.ClearTarget();
            SetState(GameState.Result);
        }

        public void CloseShiftResult()
        {
            if (State == GameState.Result) SetState(GameState.Playing);
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) SetState(GameState.Paused);
            else if (State == GameState.Paused) SetState(GameState.Playing);
        }

        public void ToggleInfo()
        {
            InfoVisible = !InfoVisible;
            InfoToggled?.Invoke(InfoVisible);
        }

        /// <summary>モニターなどの前にカメラを寄せて見る</summary>
        public void EnterFocus(Transform viewPoint, UnityEngine.Object owner = null)
        {
            if (State != GameState.Playing || viewPoint == null) return;
            interaction.ClearTarget();
            FocusOwner = owner;
            player.View.SetFocus(viewPoint);
            SetState(GameState.Focus);
        }

        public void ExitFocus()
        {
            if (State != GameState.Focus) return;
            player.View.SetFocus(null);
            FocusOwner = null;
            SetState(GameState.Playing);
        }

        public void OpenTerminal()
        {
            if (State != GameState.Playing) return;
            interaction.ClearTarget();
            SetState(GameState.Terminal);
        }

        /// <summary>乗客対応画面を開く</summary>
        public Passenger TalkTarget { get; private set; }
        /// <summary>二次検査で開いている荷物</summary>
        public Baggage InspectTarget { get; private set; }

        public void OpenTalk(Passenger p)
        {
            if (State != GameState.Playing || p == null) return;
            interaction.ClearTarget();
            TalkTarget = p;
            SetState(GameState.Talk);
        }

        public void OpenInspection(Baggage bag)
        {
            if (State != GameState.Playing || bag == null) return;
            interaction.ClearTarget();
            InspectTarget = bag;
            SetState(GameState.Inspect);
        }

        /// <summary>貨物検査端末の画面を開く</summary>
        public void OpenCargo()
        {
            if (State != GameState.Playing) return;
            interaction.ClearTarget();
            SetState(GameState.Cargo);
        }

        /// <summary>乗客対応・二次検査・貨物検査端末の画面を閉じる</summary>
        public void CloseOverlay()
        {
            if (State != GameState.Talk && State != GameState.Inspect && State != GameState.Cargo) return;
            TalkTarget = null;
            InspectTarget = null;
            SetState(GameState.Playing);
        }

        // ---------- 税関検査マニュアル ----------

        GameState beforeManual = GameState.Playing;
        /// <summary>マニュアルを開くとき（開く項目の ID。null なら前回の続き）</summary>
        public event Action<string> ManualRequested;

        /// <summary>マニュアルを開く。検査中（モニター・乗客対応・二次検査・端末）でも開ける</summary>
        public void OpenManual(string entryId = null)
        {
            if (State == GameState.Title || State == GameState.Result || State == GameState.Manual) return;
            // 開いていた画面に戻る（貨物検査端末も）
            beforeManual = State == GameState.Paused ? GameState.Playing : State;
            interaction.ClearTarget();
            SetState(GameState.Manual);
            ManualRequested?.Invoke(entryId);
        }

        public void CloseManual()
        {
            if (State != GameState.Manual) return;
            ManualManager.Instance?.SaveProgress();
            SetState(beforeManual);
        }

        // ---------- CASE FILE ----------

        GameState beforeCaseFile = GameState.Playing;

        /// <summary>CASE FILE を開く（プレイ中・端末・乗客対応・二次検査から。閉じると元の画面に戻る）</summary>
        public void OpenCaseFile()
        {
            if (State == GameState.Title || State == GameState.Result || State == GameState.CaseFile || State == GameState.Ending || State == GameState.Manual || State == GameState.Paused) return;
            if (State == GameState.Focus) { player.View.SetFocus(null); FocusOwner = null; beforeCaseFile = GameState.Playing; }
            else beforeCaseFile = State;
            interaction.ClearTarget();
            SetState(GameState.CaseFile);
        }

        public void CloseCaseFile()
        {
            if (State != GameState.CaseFile) return;
            ProgressManager.Instance?.Save();
            SetState(beforeCaseFile);
        }

        public void CloseTerminal()
        {
            if (State == GameState.Terminal) SetState(GameState.Playing);
        }

        public void Notify(string message) => Notified?.Invoke(message);

        public void SetState(GameState s)
        {
            State = s;
            Time.timeScale = s == GameState.Paused ? 0f : 1f;
            // モニターを見ている間はマウスで画面を操作するため、カーソルを出す
            bool locked = s == GameState.Playing;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            StateChanged?.Invoke(s);
        }

        /// <summary>マウスをゲーム画面に捕まえる（プレイ中のみ）</summary>
        public void CaptureCursor()
        {
            if (State != GameState.Playing) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void ReturnToTitle()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
