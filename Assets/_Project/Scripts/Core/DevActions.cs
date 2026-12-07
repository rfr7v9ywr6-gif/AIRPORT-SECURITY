using System.Collections;
using System.Linq;
using UnityEngine;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity
{
    /// <summary>
    /// 動作確認用の操作（自動テストと、アプリの自己診断 -asselftest で共通に使う）。
    /// 実際のプレイでは使わない。
    /// </summary>
    public static class DevActions
    {
        static GameManager GM => GameManager.Instance;

        public static PowerSwitch SwitchFor(Object device) =>
            Object.FindObjectsByType<PowerSwitch>().FirstOrDefault(p => ReferenceEquals(p.Device, device));

        public static ConveyorButton DeskBeltButton =>
            Object.FindObjectsByType<ConveyorButton>().OrderBy(b => Vector3.Distance(b.transform.position, L.BeltButtonPos)).FirstOrDefault();

        /// <summary>レーン1のX線モニター（大型貨物検査のモニターではない方）</summary>
        public static XRayMonitor Monitor => Object.FindObjectsByType<XRayMonitor>().FirstOrDefault(m => m.Display != null && m.Display.Machine == GM.XRay);
        public static BaggageDispenser Dispenser => Object.FindAnyObjectByType<BaggageDispenser>();
        public static BaggageReturn ReturnCart => Object.FindAnyObjectByType<BaggageReturn>();
        public static PlayerCarry Carry => GM.Interaction.Carry;

        /// <summary>乗客の前に立って話しかける</summary>
        public static IEnumerator Talk(Passenger p)
        {
            yield return Use(p);
        }

        /// <summary>持っている荷物を二次検査室の検査台に置く</summary>
        public static IEnumerator PlaceOnInspectionTable()
        {
            float cx = (L.RoomX0 + L.RoomX1) / 2f + 0.3f, cz = (L.RoomZ0 + L.RoomZ1) / 2f;
            GM.Player.Teleport(new Vector3(cx - 1.0f, 0.02f, cz));
            yield return null;
            GM.Player.View.LookAt(new Vector3(cx, 0.88f, cz));
            Physics.SyncTransforms();
            GM.Interaction.UpdateTarget();
            GM.Interaction.ResetCooldown();
            GM.Interaction.Interact();
            yield return null;
        }

        /// <summary>検査台の荷物を開ける（二次検査画面を開く）</summary>
        public static IEnumerator OpenBagOnTable(Baggage bag)
        {
            float cx = (L.RoomX0 + L.RoomX1) / 2f + 0.3f, cz = (L.RoomZ0 + L.RoomZ1) / 2f;
            GM.Player.Teleport(new Vector3(cx - 1.0f, 0.02f, cz));
            yield return null;
            GM.Player.View.LookAt(bag.GetComponent<Collider>().bounds.center);
            Physics.SyncTransforms();
            GM.Interaction.UpdateTarget();
            GM.Interaction.ResetCooldown();
            GM.Interaction.Interact();
            yield return null;
        }

        /// <summary>研修用の荷物カートから荷物を受け取る</summary>
        public static IEnumerator TakeTrainingBag()
        {
            yield return Use(Dispenser);
        }

        /// <summary>持っている荷物をベルト（またはその手前の荷物置き台）の z の位置に置く</summary>
        public static IEnumerator PlaceOnLane(float z)
        {
            GM.Player.Teleport(new Vector3(L.Lane1X - 0.95f, 0.02f, z));
            yield return null;
            GM.Player.View.LookAt(new Vector3(L.Lane1X, L.BeltTop, z));
            Physics.SyncTransforms();
            GM.Interaction.UpdateTarget();
            GM.Interaction.ResetCooldown();
            GM.Interaction.Interact();
            yield return null;
        }

        /// <summary>置いてある荷物の横に立って持つ</summary>
        public static IEnumerator PickUp(Baggage bag)
        {
            var p = bag.transform.position;
            GM.Player.Teleport(new Vector3(L.Lane1X - 0.95f, 0.02f, p.z));
            yield return null;
            GM.Player.View.LookAt(bag.GetComponent<Collider>().bounds.center);
            Physics.SyncTransforms();
            GM.Interaction.UpdateTarget();
            GM.Interaction.ResetCooldown();
            GM.Interaction.Interact();
            yield return null;
        }
        public static TerminalPC Terminal => Object.FindAnyObjectByType<TerminalPC>();

        /// <summary>stand に立って target を見る</summary>
        public static IEnumerator Face(Vector3 stand, Component target)
        {
            // モニターから離れた直後は、カメラが戻りきるまで待つ
            float wait = 0f;
            while (GM.Player.View.FocusBlend > 0f && wait < 2f) { wait += Time.unscaledDeltaTime; yield return null; }
            GM.Player.Teleport(stand);
            yield return null;
            var col = target.GetComponentInChildren<Collider>();
            GM.Player.View.LookAt(col != null ? col.bounds.center : target.transform.position);
            Physics.SyncTransforms();
            GM.Interaction.UpdateTarget();
        }

        public static Vector3 StandFor(Component target)
        {
            if (target is SwingDoor) return new Vector3(5.6f, 0.02f, L.DoorHinge.z + L.DoorWidth / 2);
            if (target is TerminalPC) return new Vector3(-10.2f, 0.02f, L.TerminalPos.z);
            var tp = target.transform.position;
            if (tp.x > 7.5f && tp.z < 0.6f && tp.z > -6.5f) return new Vector3(7.1f, 0.02f, tp.z); // 大型貨物検査エリアの操作卓
            if (target is RepairPanel) return new Vector3(L.Lane1X - 0.9f, 0.02f, -1.9f);
            if (target is SuspiciousBag sb) return sb.transform.position + new Vector3(-1.0f, 0.02f, 0f);
            if (target is Passenger ps) return ps.transform.position + new Vector3(0f, 0.02f, -0.9f);
            if (target is BaggageDispenser) return new Vector3(L.DispenserPos.x, 0.02f, L.DispenserPos.z + 1.0f);
            if (target is BaggageReturn) return new Vector3(L.ReturnCartPos.x, 0.02f, L.ReturnCartPos.z - 0.9f);
            if (target is PowerSwitch p && ReferenceEquals(p.Device, GM.Gate)) return new Vector3(0.6f, 0.02f, L.GateSwitchPos.z);
            return L.OperatorStand;
        }

        /// <summary>対象の前に立って見て、操作する</summary>
        public static IEnumerator Use(Component target)
        {
            yield return Face(StandFor(target), target);
            GM.Interaction.ResetCooldown();
            GM.Interaction.Interact();
            yield return null;
        }

        /// <summary>金属探知ゲートを南から北へ歩いて通る</summary>
        public static IEnumerator WalkThroughGate()
        {
            GM.Player.Teleport(new Vector3(L.Gate1X, 0.02f, -1.3f));
            GM.Player.View.SetLook(0f, 0f);
            yield return null;
            GM.Player.SetMove(Vector2.up);
            float t = 0f;
            while (t < 4f && GM.Player.transform.position.z < 1.2f) { t += Time.deltaTime; yield return null; }
            GM.Player.SetMove(Vector2.zero);
        }
    }
}
