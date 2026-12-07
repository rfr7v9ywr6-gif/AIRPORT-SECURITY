using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 一人称の移動（仕様書 3-1）：WASD で歩く、Shift で小走り。CharacterController で壁や設備に当たる。
    /// 入力は SetMove / SetDash で受け取る（PlayerInputReader やテストから呼ぶ）。視点は PlayerCamera。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] PlayerConfig config;
        [SerializeField] PlayerCamera playerCamera;

        CharacterController cc;
        Vector2 moveInput;
        bool dash;
        Vector3 velocity;
        float verticalVelocity, stepDistance;

        public float SpeedMultiplier { get; set; } = 1f;
        public bool InputEnabled { get; set; } = true;
        public PlayerConfig Config => config;
        public PlayerCamera View => playerCamera;
        public Vector3 Velocity => velocity;

        void Awake()
        {
            if (config == null) config = ScriptableObject.CreateInstance<PlayerConfig>();
            cc = GetComponent<CharacterController>();
            cc.height = config.height;
            cc.radius = config.radius;
            cc.center = new Vector3(0f, config.height * 0.5f, 0f);
            cc.stepOffset = 0.3f;
            cc.minMoveDistance = 0f; // 高いフレームレートでも小さな移動を無視しない
        }

        public void SetMove(Vector2 v) => moveInput = Vector2.ClampMagnitude(v, 1f);
        public void SetDash(bool on) => dash = on;

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            // プレイ中以外（タイトル・モニター注視・端末・一時停止）は歩かない
            var gm = GameManager.Instance;
            bool canMove = InputEnabled && (gm == null || gm.State == GameState.Playing);
            Vector2 input = canMove ? moveInput : Vector2.zero;
            float speed = config.walkSpeed * SpeedMultiplier * (dash && canMove ? config.dashMultiplier : 1f);
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * speed;
            // 動き出しは加速、止まる・向きを変えるときは強めに減速する（滑らず、キビキビ止まる）
            bool slowing = wish.sqrMagnitude < velocity.sqrMagnitude * 0.98f || Vector3.Dot(wish, velocity) < 0f;
            velocity = Vector3.MoveTowards(velocity, wish, (slowing ? config.deceleration : config.acceleration) * dt);
            if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -1f;
            verticalVelocity -= config.gravity * dt;
            cc.Move((velocity + Vector3.up * verticalVelocity) * dt);
            float horizontal = new Vector2(velocity.x, velocity.z).magnitude;
            if (playerCamera != null) playerCamera.SetWalkSpeed(horizontal / config.walkSpeed);
            // 足音（歩いた距離に合わせて鳴らす）
            if (cc.isGrounded && horizontal > 0.5f)
            {
                stepDistance += horizontal * dt;
                if (stepDistance > 0.7f) { stepDistance = 0f; AudioManager.Play(Sfx.Footstep, 0.22f); }
            }
        }

        /// <summary>少し押される（狭い所で乗客が通るとき）。壁や設備にはめり込まない</summary>
        public void Nudge(Vector3 delta) { if (cc != null && cc.enabled) { delta.y = 0f; cc.Move(delta); } }

        /// <summary>指定位置へ移動する（開始位置・テスト用）</summary>
        public void Teleport(Vector3 pos)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            velocity = Vector3.zero;
            verticalVelocity = 0f;
        }
    }
}
