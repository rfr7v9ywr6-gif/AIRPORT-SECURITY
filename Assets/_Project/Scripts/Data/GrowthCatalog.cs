using System;
using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    public enum StaffKind { Inspector, Specialist, Guard, Quarantine, Dog }

    /// <summary>
    /// 成長要素のデータ（仕様書 10〜12）：設備（レベル1〜5の費用と効果）・人員（雇用費・給料・必要な施設）・施設（建設費・必要なランク）。
    /// 効果の数値は EquipmentManager などで使う。Inspector で調整できる。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Growth Catalog", fileName = "GrowthCatalog")]
    public class GrowthCatalog : ScriptableObject
    {
        [Serializable]
        public class Equipment
        {
            public string id;
            public string name;
            [TextArea] public string description;
            [Tooltip("レベル2〜5に上げる費用")] public int[] upgradeCosts = new int[4];
            [Tooltip("レベル1〜5の効果の説明")] public string[] levelEffects = new string[5];
            [Tooltip("このレベル以上にするのに必要な施設（空なら不要）")] public int facilityGateLevel = 6;
            public string requiredFacility;
        }

        [Serializable]
        public class Staff
        {
            public string id;
            public StaffKind kind;
            public string name;
            [TextArea] public string description;
            public int hireCost;
            [Tooltip("勤務1回ごとの給料")] public int wage;
            public string requiredFacility;
        }

        [Serializable]
        public class Facility
        {
            public string id;
            public string name;
            [TextArea] public string description;
            public int cost;
            public int requiredRank;
        }

        public List<Equipment> equipment = new List<Equipment>();
        public List<Staff> staff = new List<Staff>();
        public List<Facility> facilities = new List<Facility>();
        [Tooltip("人員のレベルが上がる勤務回数（レベル2〜5）")] public int[] staffLevelShifts = { 3, 6, 10, 15 };

        [Header("設備の効果（レベル1〜5）")]
        public float[] xrayNoise = { 0.08f, 0.05f, 0.03f, 0.015f, 0f };
        public float[] xrayEdge = { 0.8f, 1.2f, 1.5f, 1.8f, 2.2f };
        public float[] xrayBeltSpeed = { 0.55f, 0.62f, 0.69f, 0.76f, 0.83f }; // ベルトの速さ（m/秒）。テンポ改善で約 1.5 倍に
        public float[] monitorMaxZoom = { 2.5f, 3f, 4f, 5f, 6f };
        public int[] monitorModes = { 2, 4, 6, 6, 6 };
        public float[] secondaryOpen = { 2.5f, 1.8f, 1.4f, 1.0f, 0.7f };
        public float[] laneBeltBonus = { 0f, 0.05f, 0.1f, 0.15f, 0.2f };
        public int[] laneConcurrentBonus = { 0, 0, 1, 1, 2 };

        public Equipment FindEquipment(string id) => equipment.Find(e => e.id == id);
        public Staff FindStaff(string id) => staff.Find(s => s.id == id);
        public Facility FindFacility(string id) => facilities.Find(f => f.id == id);
    }
}
