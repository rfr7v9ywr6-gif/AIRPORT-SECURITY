using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 第1保安検査場（研修用）の配置寸法（m）。シーンの組み立て・テスト・自動動作確認で同じ値を使う。
    /// 南（-Z）が出発ロビー側、北（+Z）が搭乗口側。乗客は南から北へ進む。
    /// </summary>
    public static class CheckpointLayout
    {
        public const float HallHalfX = 12f, HallHalfZ = 10f, HallHeight = 6f;

        // レーン1（稼働中）
        public const float Lane1X = -2f;
        public const float BeltTop = 0.78f;
        public const float BeltStartZ = -4.2f, BeltEndZ = 2.6f;
        public const float LoadStartZ = -5.8f;
        public const float ExitEndZ = 4.8f;
        public const float XRayHalfLength = 1.0f;
        public const float Gate1X = -0.85f;
        public static readonly float[] TrayStartZ = { -3.8f, -3.1f, -2.4f };

        // レーン2（閉鎖中：施設拡張で使う）
        public const float Lane2X = 3.0f;
        public const float Gate2X = 4.15f;

        // 操作卓（レーン1の西側）
        public static readonly Vector3 OperatorStand = new Vector3(-4.3f, 0.02f, 0.45f);
        public static readonly Vector3 MonitorPos = new Vector3(-3.2f, 1.22f, 0.8f);
        public static readonly Vector3 PowerSwitchPos = new Vector3(-3.55f, 0.84f, 0.05f);
        public static readonly Vector3 BeltButtonPos = new Vector3(-3.55f, 0.84f, 0.32f);
        /// <summary>開始時の荷物の置き場所（荷物置き台）と、回収したトレイを戻す場所</summary>
        public static readonly Vector3 InitialBagPos = new Vector3(-2f, 0.783f, -5.0f);
        public static readonly Vector3 TrayReturnPos = new Vector3(-2f, 0.80f, -5.55f);
        public static readonly Vector3 DispenserPos = new Vector3(-3.45f, 0f, -5.5f);
        public static readonly Vector3 ReturnCartPos = new Vector3(-3.0f, 0f, 4.2f);
        public static readonly Vector3 LoadButtonPos = new Vector3(-2.6f, 0.915f, -4.9f);

        // 金属探知ゲート
        public static readonly Vector3 GateSwitchPos = new Vector3(-0.3f, 1.15f, 0.2f);

        // 二次検査室（北東）
        public const float RoomX0 = 6.5f, RoomX1 = 11.5f, RoomZ0 = 1f, RoomZ1 = 7f, RoomHeight = 3f;
        public static readonly Vector3 DoorHinge = new Vector3(6.5f, 0f, 2.5f);
        public const float DoorWidth = 1.0f;

        // 別室（問診室）：二次検査室の北。座って話を聞く
        public const float InterviewX0 = 6.5f, InterviewX1 = 11.5f, InterviewZ0 = 7.15f, InterviewZ1 = 9.85f;
        public const float InterviewDoorZ0 = 7.9f, InterviewDoorZ1 = 9.0f;
        public static readonly Vector3 InterviewSeat = new Vector3(10.35f, 0f, 8.5f);
        public static readonly Vector3 InterviewOfficerSeat = new Vector3(8.2f, 0f, 8.5f);
        public static readonly Vector3 InterviewTable = new Vector3(9.3f, 0f, 8.5f);
        public static readonly Vector3[] ToInterviewPath = { new Vector3(1.5f, 0f, 5.4f), new Vector3(5.6f, 0f, 6.4f), new Vector3(5.6f, 0f, 8.45f), new Vector3(7.3f, 0f, 8.45f), new Vector3(7.9f, 0f, 7.62f), new Vector3(10.35f, 0f, 7.62f), new Vector3(10.35f, 0f, 8.5f) };
        /// <summary>机（x 8.7〜9.9, z 8.1〜8.9）の南側を回って座席と出入口を行き来する</summary>
        public static readonly Vector3[] FromInterviewPath = { new Vector3(10.35f, 0f, 7.62f), new Vector3(7.9f, 0f, 7.62f), new Vector3(7.3f, 0f, 8.45f), new Vector3(5.6f, 0f, 8.45f) };

        // 職員エリア（西）
        public static readonly Vector3 TerminalPos = new Vector3(-11.35f, 1.05f, -4.2f);

        // 乗客の通り道
        /// <summary>到着口（南の壁の入口）。乗客は外の通路から入口を通って入ってくる</summary>
        public const float EntranceX0 = -1.7f, EntranceX1 = 0.7f, EntranceHeight = 2.6f;
        /// <summary>出口（北のガラス壁の出口）</summary>
        public const float ExitX0 = 2.0f, ExitX1 = 4.0f;
        public static readonly Vector3 PassengerSpawn = new Vector3(-0.5f, 0f, -12.8f);
        /// <summary>荷物をベルトに置く位置（列の先頭）</summary>
        public static readonly Vector3 LoadSpot = new Vector3(-1.2f, 0f, -3.7f);
        public static readonly Vector3[] QueueSlots =
        {
            new Vector3(-1.2f, 0f, -3.7f), new Vector3(-1.0f, 0f, -4.6f), new Vector3(-0.8f, 0f, -5.5f),
            new Vector3(-0.6f, 0f, -6.4f), new Vector3(-0.5f, 0f, -7.3f), new Vector3(-0.5f, 0f, -8.2f),
        };
        /// <summary>乗客が荷物を置くベルト上の位置</summary>
        public const float BagDropZ = -3.7f;
        public static readonly Vector3 GateApproach = new Vector3(Gate1X, 0f, -1.3f);
        public static readonly Vector3 GateExit = new Vector3(Gate1X, 0f, 1.4f);
        public static readonly Vector3[] WaitingSlots =
        {
            new Vector3(-1.15f, 0f, 3.0f), new Vector3(-1.15f, 0f, 3.9f), new Vector3(-0.45f, 0f, 3.0f),
            new Vector3(-0.45f, 0f, 3.9f), new Vector3(0.25f, 0f, 3.0f), new Vector3(0.25f, 0f, 3.9f),
        };
        /// <summary>二次検査：乗客は部屋に入り、検査台の向こう側（東）に立って立ち会う</summary>
        public static readonly Vector3[] ToSecondaryPath = { new Vector3(1.5f, 0f, 5.4f), new Vector3(5.4f, 0f, 5.4f), new Vector3(5.5f, 0f, 3.0f), new Vector3(7.2f, 0f, 3.0f), new Vector3(7.6f, 0f, 5.95f), new Vector3(10.35f, 0f, 5.95f), new Vector3(10.35f, 0f, 4.0f) };
        public static readonly Vector3 SecondaryWait = new Vector3(10.35f, 0f, 4.0f);
        /// <summary>二次検査室の検査台の上（荷物を置く位置）</summary>
        public static readonly Vector3 SecondaryTableTop = new Vector3(9.3f, 0.9f, 4.0f);
        /// <summary>二次検査室から出る道</summary>
        public static readonly Vector3[] FromSecondaryPath = { new Vector3(10.35f, 0f, 5.95f), new Vector3(7.6f, 0f, 5.95f), new Vector3(7.2f, 0f, 3.0f), new Vector3(5.5f, 0f, 3.0f) };
        public static readonly Vector3[] ExitPath = { new Vector3(1.5f, 0f, 6.0f), new Vector3(3.0f, 0f, 9.2f), new Vector3(3.0f, 0f, 12.2f) };
        public static readonly Vector3[] EscortPath = { new Vector3(5.6f, 0f, 3.0f), new Vector3(6.3f, 0f, 3.0f) };

        // 第2検査レーン（一般検査員が担当）
        public static readonly Vector3 Lane2Spawn = new Vector3(-0.2f, 0f, -12.8f);
        public static readonly Vector3[] Lane2Path = { new Vector3(-0.2f, 0f, -9.4f), new Vector3(2.4f, 0f, -9.0f), new Vector3(3.75f, 0f, -7.8f), new Vector3(3.75f, 0f, -3.2f), new Vector3(Gate2X, 0f, -1.3f), new Vector3(Gate2X, 0f, 1.5f), new Vector3(Gate2X, 0f, 5.6f), new Vector3(3.0f, 0f, 9.2f), new Vector3(3.0f, 0f, 12.2f) };
        public static readonly Vector3 DogPos = new Vector3(1.0f, 0f, -5.2f);

        public static readonly Vector3 PlayerStart = new Vector3(-8.5f, 0.05f, -4.5f);
        public const float PlayerStartYaw = 55f;
    }
}
