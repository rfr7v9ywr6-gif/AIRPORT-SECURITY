using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 一人称の視点操作（仕様書 3-1）。左右はプレイヤー本体、上下はカメラを回す。
    /// SetFocus でモニターなどの前へカメラを滑らかに移動させ、解除すると元の視点へ戻る。
    /// </summary>
    public class PlayerCamera : MonoBehaviour
    {
        [SerializeField] PlayerConfig config;
        [SerializeField] Transform body;
        [SerializeField] float bobAmount = 0.015f;

        float yaw, pitch, bobPhase, walk, focusBlend;
        Transform focus;
        bool focusActive;

        public float Yaw => yaw;
        public float Pitch => pitch;
        public bool InputEnabled { get; set; } = true;
        /// <summary>0 = 通常の視点、1 = 注視先に到着</summary>
        public float FocusBlend => focusBlend;

        void Awake()
        {
            if (config == null) config = ScriptableObject.CreateInstance<PlayerConfig>();
            if (body == null) body = transform.parent;
            yaw = body != null ? body.eulerAngles.y : 0f;
            transform.localPosition = new Vector3(0f, config.eyeHeight, 0f);
        }

        /// <summary>マウスの移動量（感度を掛ける前）を加える</summary>
        public void AddLook(Vector2 delta)
        {
            if (!InputEnabled) return;
            var s = GameSettings.Data;
            delta *= s.mouseSensitivity;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch + (s.invertY ? delta.y : -delta.y), -config.maxPitch, config.maxPitch);
            Apply();
        }

        public void SetLook(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, -config.maxPitch, config.maxPitch);
            Apply();
        }

        /// <summary>world の位置を見る</summary>
        public void LookAt(Vector3 world)
        {
            Vector3 d = world - (body != null ? body.position + Vector3.up * config.eyeHeight : transform.position);
            if (d.sqrMagnitude < 1e-6f) return;
            SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(d.y / d.magnitude, -1f, 1f)) * Mathf.Rad2Deg);
        }

        /// <summary>注視先（null で解除）。カメラは注視先の位置・向きへ移動する</summary>
        public void SetFocus(Transform target)
        {
            focusActive = target != null;
            if (target != null) focus = target;
        }

        public void SetWalkSpeed(float normalized) => walk = normalized;

        void Apply()
        {
            if (body != null) body.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        Camera cam;

        void LateUpdate()
        {
            // 視野角（設定）。注視中（モニター）は標準の視野角に寄せる
            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = Mathf.Lerp(GameSettings.Data.fieldOfView, 60f, focusBlend);
            float dt = Time.unscaledDeltaTime;
            bobPhase += walk * Time.deltaTime * 2.0f;
            float bob = Mathf.Sin(bobPhase * Mathf.PI) * bobAmount * Mathf.Clamp01(walk);
            transform.localPosition = new Vector3(0f, config.eyeHeight + bob, 0f);
            transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            focusBlend = Mathf.MoveTowards(focusBlend, focusActive ? 1f : 0f, dt * config.focusSpeed);
            if (focusBlend > 0f && focus != null)
            {
                float s = Mathf.SmoothStep(0f, 1f, focusBlend);
                transform.position = Vector3.Lerp(transform.position, focus.position, s);
                transform.rotation = Quaternion.Slerp(transform.rotation, focus.rotation, s);
            }
        }
    }
}
