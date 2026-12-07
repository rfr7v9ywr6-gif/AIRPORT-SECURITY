using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AirportSecurity
{
    /// <summary>
    /// 画質・画面の設定を反映する。画質「低」は影と後処理を省いて描画解像度を下げ、MacBook でも軽く動くようにする。
    /// （エディタでは描画設定のアセットを書き換えないよう、解像度の倍率と影の距離はアプリでだけ変える）
    /// </summary>
    public class SettingsApplier : MonoBehaviour
    {
        [SerializeField] Light sun;
        [SerializeField] Camera playerCamera;

        public void Setup(Light s, Camera c) { sun = s; playerCamera = c; }

        void Start()
        {
            Apply();
            GameSettings.Changed += Apply;
        }

        void OnDestroy() => GameSettings.Changed -= Apply;

        public void Apply()
        {
            var s = GameSettings.Data;
            int q = s.quality;
            if (sun != null) sun.shadows = q == 0 ? LightShadows.None : q == 1 ? LightShadows.Hard : LightShadows.Soft;
            if (playerCamera != null)
            {
                var data = playerCamera.GetComponent<UniversalAdditionalCameraData>();
                if (data != null)
                {
                    data.renderPostProcessing = q > 0;
                    data.antialiasing = q == 0 ? AntialiasingMode.None : q == 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                }
            }
            if (!Application.isEditor)
            {
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                {
                    urp.renderScale = q == 0 ? 0.75f : q == 1 ? 0.9f : 1f;
                    urp.shadowDistance = q == 0 ? 20f : q == 1 ? 30f : 40f;
                    // 高画質：輪郭のギザギザを抑える（MacBook でも動く範囲）
                    urp.msaaSampleCount = q == 2 ? 4 : q == 1 ? 2 : 1;
                }
                var mode = s.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (Screen.fullScreenMode != mode)
                {
                    if (s.fullscreen) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, mode);
                    else Screen.SetResolution(1600, 900, mode);
                }
            }
        }
    }
}
