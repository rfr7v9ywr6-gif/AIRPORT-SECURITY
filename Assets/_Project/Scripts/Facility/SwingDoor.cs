using UnityEngine;

namespace AirportSecurity
{
    /// <summary>開き戸（二次検査室など）。E で開ける・閉める。蝶番（hinge）を中心に回る。</summary>
    public class SwingDoor : Interactable
    {
        [SerializeField] Transform hinge;
        [SerializeField] float openAngle = 95f;
        [SerializeField] float speed = 160f;

        float angle;

        public bool IsOpen { get; private set; }
        public float Angle => angle;

        public void Setup(Transform h, float open) { hinge = h; openAngle = open; }

        public override string GetActionHint(PlayerInteraction player) => IsOpen ? "閉める" : "開ける";
        public override void Interact(PlayerInteraction player) => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            IsOpen = open;
            AudioManager.PlayAt(open ? Sfx.DoorOpen : Sfx.DoorClose, transform.position);
        }

        void Update()
        {
            angle = Mathf.MoveTowards(angle, IsOpen ? openAngle : 0f, speed * Time.deltaTime);
            if (hinge != null) hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }
    }
}
