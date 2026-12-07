using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    public enum BagType { Suitcase, CarryOn, Backpack, Duffel, Box, Tray, Crate }

    /// <summary>
    /// 荷物の検査データ（仕様書 4-1）。必ず入るアイテム（違反品など）と、ランダムに加える一般品の候補、
    /// 申告内容、難易度を持つ。生成器（BaggageGenerator）がこれに中身と配置のばらつきを加えて荷物を作る。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Baggage Template", fileName = "BaggageTemplate")]
    public class BaggageTemplate : ScriptableObject
    {
        public string id;
        [Tooltip("管理用の名前（プレイヤーには見せない）")] public string title;
        public BagType bagType = BagType.Suitcase;
        [Tooltip("乗客の申告内容")] [TextArea] public string declaration;
        [Tooltip("必ず入るアイテム")] public List<ItemData> requiredItems = new List<ItemData>();
        [Tooltip("ランダムに加える一般品の候補")] public List<ItemData> fillerPool = new List<ItemData>();
        public Vector2Int fillerCount = new Vector2Int(3, 6);
        [Range(1, 5)] public int difficulty = 1;
        [Tooltip("出やすさ")] public float weight = 1f;
        [Tooltip("特殊な特徴（例：違反品が衣類の下に隠されている）")] public string feature;
    }
}
