using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    public enum ScanState { NotScanned, Partial, Complete }

    /// <summary>荷物の中のアイテム1つと、その配置（荷物の中心からの cm、回転は度）</summary>
    [System.Serializable]
    public struct ItemPlacement
    {
        public ItemData item;
        public Vector2 position;
        public float rotation;
        /// <summary>隠し方（None＝普通に入っている）</summary>
        public Concealment conceal;
        /// <summary>Container のとき、隠している入れ物（Items の番号）</summary>
        public int host;
    }

    /// <summary>
    /// 1つの荷物の内容（仕様書 4-1）：荷物ID・所有者・申告内容・中身・違反の有無・難易度・検査結果・特徴。
    /// X線画像はこのデータから作る（XRayImage）。
    /// </summary>
    public class BaggageInstance
    {
        public string Id;
        public string Owner = "研修用の荷物";
        public BaggageTemplate Template;
        public BagType BagType;
        public string Declaration;
        public int Difficulty;
        public string Feature;
        public readonly List<ItemPlacement> Items = new List<ItemPlacement>();
        /// <summary>持ち主（研修用の荷物では null）</summary>
        public PassengerData Passenger;

        /// <summary>二次検査（仕様書 6）：済んだか・違反として記録したアイテム（Items の番号）・開けたか</summary>
        public bool SecondaryOpened;
        public bool SecondaryDone;
        public readonly HashSet<int> SecondaryFlags = new HashSet<int>();
        /// <summary>二次検査を指示された</summary>
        public bool SecondaryRequested;
        /// <summary>専門検査員・検疫担当者からの助言</summary>
        public readonly List<string> Advice = new List<string>();
        public bool AdviceGiven;

        /// <summary>X線で写った範囲（進行方向の先頭からの割合 0〜1）</summary>
        public float Revealed;
        /// <summary>荷物の +Z 側が先頭でトンネルに入ったか（画像の向きを決める）</summary>
        public bool FrontIsPositive = true;
        /// <summary>X線画面で付けた「疑わしい箇所」の印（画像の 0〜1 座標）</summary>
        public readonly List<Vector2> Marks = new List<Vector2>();

        /// <summary>荷物・乗客・航空便の ID（証拠の記録に使う）</summary>
        public string FlightNo = "";
        /// <summary>荷物タグに貼られたシール（空なら無し）</summary>
        public string TagMark = "";
        /// <summary>底に補強板が入っている（正常。厚み・重さの誤検知の原因になる）</summary>
        public bool ReinforcedBottom;
        /// <summary>開披検査：見つけた隠匿物（Items の番号）・中を調べた物・内張りを調べたか</summary>
        public readonly HashSet<int> Found = new HashSet<int>();
        public readonly HashSet<int> Probed = new HashSet<int>();
        public bool LiningChecked, ShellChecked;
        /// <summary>二次検査の工程（外装の確認・荷物全体の重さ・密度計・拭き取り）を済ませたか</summary>
        public bool ExteriorChecked, BagWeighed, DensityChecked, Swabbed;
        /// <summary>二次検査で行った工程と結果の記録（新しい順ではなく、行った順）</summary>
        public readonly List<string> InspectionLog = new List<string>();

        /// <summary>見えている物と、見つけた物から計算した重さ（kg）。荷物全体を量った値との差で、まだ見つけていない物がわかる</summary>
        public float KnownWeightKg
        {
            get
            {
                float g = 0f;
                for (int i = 0; i < Items.Count; i++) if (Items[i].item != null && (Items[i].conceal == Concealment.None || Found.Contains(i))) g += Items[i].item.Grams;
                return Tare(BagType) + g / 1000f;
            }
        }

        /// <summary>開けたときに見える物か（隠されていて、まだ見つけていない物は見えない）</summary>
        public bool IsVisible(int i) => i >= 0 && i < Items.Count && (Items[i].conceal == Concealment.None || Found.Contains(i));
        public bool IsConcealed(int i) => i >= 0 && i < Items.Count && Items[i].conceal != Concealment.None;
        public bool HasConcealed { get { for (int i = 0; i < Items.Count; i++) if (Items[i].conceal != Concealment.None) return true; return false; } }

        /// <summary>荷物そのものの重さ（kg）</summary>
        public static float Tare(BagType t) => t switch
        {
            BagType.Suitcase => 4.2f, BagType.CarryOn => 2.8f, BagType.Backpack => 1.0f, BagType.Duffel => 1.4f,
            BagType.Box => 0.6f, BagType.Crate => 25f, BagType.Tray => 0.9f, _ => 2f,
        };

        /// <summary>量った重さ（kg）：中身すべて（隠された物を含む）</summary>
        public float WeightKg
        {
            get
            {
                float g = 0f;
                foreach (var p in Items) if (p.item != null) g += p.item.Grams;
                return Tare(BagType) + (ReinforcedBottom ? 1.1f : 0f) + g / 1000f;
            }
        }

        /// <summary>見えている中身から推定した重さ（kg）</summary>
        public float VisibleWeightKg
        {
            get
            {
                float g = 0f;
                for (int i = 0; i < Items.Count; i++) if (Items[i].item != null && Items[i].conceal == Concealment.None) g += Items[i].item.Grams;
                return Tare(BagType) + g / 1000f;
            }
        }

        /// <summary>アイテム1つを量った重さ（g）：中に隠された物も含む</summary>
        public int MeasuredGrams(int i)
        {
            if (i < 0 || i >= Items.Count || Items[i].item == null) return 0;
            int g = Items[i].item.Grams;
            for (int k = 0; k < Items.Count; k++) if (Items[k].conceal == Concealment.Container && Items[k].host == i && Items[k].item != null) g += Items[k].item.Grams;
            return g;
        }

        XRayImage image;
        /// <summary>中身が変わったとき（隠匿の設定など）は X線画像を作り直す</summary>
        public void InvalidateImage() => image = null;

        public Vector3 SizeCm => BagSpec.Size(BagType);
        public string TypeName => BagSpec.Name(BagType);
        public string Label => $"{TypeName}（{Id}）";
        public bool HasViolation { get { foreach (var p in Items) if (p.item != null && p.item.IsViolation) return true; return false; } }
        public ScanState Scan => Revealed >= 0.999f ? ScanState.Complete : Revealed > 0f ? ScanState.Partial : ScanState.NotScanned;

        public IEnumerable<ItemData> ViolationItems { get { foreach (var p in Items) if (p.item != null && p.item.IsViolation) yield return p.item; } }

        /// <summary>X線画像の元データ（初めて使うときに作る）</summary>
        public XRayImage GetImage(XRayConfig config) => image ??= XRayImage.Render(this, config);

        public static string ScanName(ScanState s) => s switch
        {
            ScanState.NotScanned => "未検査",
            ScanState.Partial => "スキャン途中",
            _ => "スキャン済み",
        };
    }
}
