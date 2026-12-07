using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// X線モニター（仕様書 4-2・10-2）。画面の左にX線画像、右に装置と荷物の状態を出す。
    /// 見る（E）とカメラが画面の前へ移動し、X線検査画面（拡大・移動・表示モード・印）で詳しく調べられる。
    /// </summary>
    public class XRayMonitor : Interactable
    {
        [SerializeField] XRayMachine machine;
        [SerializeField] ConveyorBelt belt;
        [SerializeField] XRayDisplay display;
        [SerializeField] Renderer screen;
        [SerializeField] Material screenOff, screenOn;
        [SerializeField] WorldLabel screenText;
        [SerializeField] WorldImage screenImage;
        [SerializeField] Transform viewPoint;

        float nextRefresh;

        public Transform ViewPoint => viewPoint;
        public XRayDisplay Display => display;
        public string ScreenText => screenText != null ? screenText.Text : "";

        public void Setup(XRayMachine m, ConveyorBelt b, XRayDisplay d, Renderer scr, Material off, Material on, WorldLabel label, WorldImage image, Transform view)
        {
            machine = m; belt = b; display = d; screen = scr; screenOff = off; screenOn = on; screenText = label; screenImage = image; viewPoint = view;
        }

        public override string GetActionHint(PlayerInteraction player) => "X線画面を見る";
        public override void Interact(PlayerInteraction player) => Game?.EnterFocus(viewPoint, this);

        void OnEnable() { if (display != null) display.Changed += RefreshImage; }
        void OnDisable() { if (display != null) display.Changed -= RefreshImage; }

        void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.2f;
            Refresh();
        }

        void RefreshImage()
        {
            if (screenImage == null || display == null) return;
            bool on = machine != null && machine.IsOn;
            var tex = on ? display.Texture : null;
            screenImage.Show(display.Current != null ? tex : null, display.UvRect, tex != null ? (float)tex.width / tex.height : 1f);
        }

        public void Refresh()
        {
            bool on = machine != null && machine.IsOn;
            if (screen != null) screen.sharedMaterial = on ? screenOn : screenOff;
            RefreshImage();
            if (screenText == null) return;
            if (!on) { screenText.Text = "<color=#5A6470>NO SIGNAL\n<size=26>X線装置の電源が\n入っていません</size></color>"; return; }
            int count = machine.ObjectsInTunnel.Count;
            string beltText = belt != null && belt.Running ? "<color=#7CFC9A>稼働中</color>" : "<color=#FFC266>停止</color>";
            string tunnel = count > 0 ? $"<color=#FFC266>荷物あり（{count}）</color>" : "なし";
            var bag = display != null ? display.Current : null;
            string bagText = bag == null ? "<color=#7F8C99>荷物を流してください</color>"
                : $"{bag.Id}\n{BaggageInstance.ScanName(bag.Scan)}";
            screenText.Text =
                $"<b>AS-1000</b> Lv{(EquipmentManager.Instance != null ? EquipmentManager.Instance.Level(EquipmentManager.XRay) : 1)}\n<color=#7CFC9A>● READY</color>\n" +
                $"<size=28>ベルト：{beltText}\nトンネル：{tunnel}\n\n荷物：{bagText}\n\n<color=#7F8C99>［E］詳しく見る</color></size>";
        }
    }
}
