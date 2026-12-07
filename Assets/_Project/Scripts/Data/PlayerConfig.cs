using UnityEngine;

namespace AirportSecurity
{
    /// <summary>プレイヤーの移動・視点・インタラクトの調整値（仕様書 3-1）。Inspector で調整する。</summary>
    [CreateAssetMenu(menuName = "Airport Security/Player Config", fileName = "PlayerConfig")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("移動")]
        public float walkSpeed = 4.3f;
        [Tooltip("Shift を押している間の速度倍率")] public float dashMultiplier = 1.5f;
        [Tooltip("加速の速さ（大きいほどキビキビ動く）")] public float acceleration = 34f;
        [Tooltip("止まるときの減速の速さ（大きいほど滑らずに止まる）")] public float deceleration = 48f;
        public float gravity = 20f;
        public float height = 1.75f;
        public float radius = 0.3f;
        public float eyeHeight = 1.62f;

        [Header("視点")]
        [Range(0.01f, 1f)] public float mouseSensitivity = 0.12f;
        public float maxPitch = 85f;
        public bool invertY;
        [Tooltip("モニターなどを見るときのカメラ移動の速さ")] public float focusSpeed = 5f;

        [Header("インタラクト")]
        [Tooltip("視線の先を調べられる距離（m）")] public float interactRange = 2.4f;
        [Tooltip("操作した後、次の操作を受け付けるまでの時間（秒）")] public float interactCooldown = 0.12f;
    }
}
