using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>荷物の種類ごとの大きさ（cm）と、X線に写る荷物そのもの（外装・フレーム・ファスナー）。</summary>
    public static class BagSpec
    {
        /// <summary>長さ（ベルトの進む向き）・幅・高さ（cm）</summary>
        public static Vector3 Size(BagType t) => t switch
        {
            BagType.Suitcase => new Vector3(68f, 44f, 24f),
            BagType.CarryOn => new Vector3(52f, 36f, 20f),
            BagType.Backpack => new Vector3(44f, 30f, 18f),
            BagType.Duffel => new Vector3(58f, 30f, 26f),
            BagType.Box => new Vector3(40f, 32f, 26f),
            BagType.Tray => new Vector3(40f, 52f, 8f),
            BagType.Crate => new Vector3(110f, 80f, 70f),
            _ => new Vector3(50f, 35f, 20f),
        };

        public static string Name(BagType t) => t switch
        {
            BagType.Suitcase => "スーツケース",
            BagType.CarryOn => "機内持ち込み用ケース",
            BagType.Backpack => "リュックサック",
            BagType.Duffel => "ボストンバッグ",
            BagType.Box => "段ボール箱",
            BagType.Tray => "検査用トレイ",
            BagType.Crate => "貨物（木箱）",
            _ => "荷物",
        };

        static XRayShape S(XRayShapeType type, float x, float y, float w, float h, XRayMaterial mat, float thick, float rot = 0f, float hollow = 0f, bool rounded = false) =>
            new XRayShape { type = type, center = new Vector2(x, y), size = new Vector2(w, h), material = mat, thickness = thick, rotation = rot, hollow = hollow, rounded = rounded };

        /// <summary>荷物そのものの形（荷物の中心からの cm）</summary>
        public static List<XRayShape> Shell(BagType t)
        {
            var R = XRayShapeType.Rect; var E = XRayShapeType.Ellipse;
            var O = XRayMaterial.Organic; var I = XRayMaterial.Inorganic; var M = XRayMaterial.Metal;
            var s = Size(t);
            float L = s.x, W = s.y;
            var list = new List<XRayShape>();
            switch (t)
            {
                case BagType.Suitcase:
                case BagType.CarryOn:
                    list.Add(S(R, 0, 0, L, W, O, 0.35f));                        // 外装（樹脂）
                    list.Add(S(R, 0, 0, L - 1f, W - 1f, M, 0.15f, 0, 0.96f));    // ファスナー（外周）
                    list.Add(S(R, 0, W / 2 - 5f, L - 6f, 1.2f, M, 1.6f));       // キャリーバー
                    list.Add(S(R, 0, W / 2 - 11f, L - 6f, 1.2f, M, 1.6f));
                    list.Add(S(R, 0, W / 2 - 8f, L - 8f, 5f, M, 1.1f));          // キャリーバーの収納部（金属の板。ふつうの表示では中が見えない）
                    foreach (var p in new[] { new Vector2(L / 2 - 4, W / 2 - 4), new Vector2(L / 2 - 4, -W / 2 + 4), new Vector2(-L / 2 + 4, W / 2 - 4), new Vector2(-L / 2 + 4, -W / 2 + 4) })
                        list.Add(S(E, p.x, p.y, 5f, 5f, M, 1.5f, 0, 0.5f));    // 車輪
                    list.Add(S(R, -L / 2 + 3f, 0, 2f, 12f, I, 2f));             // 取っ手
                    break;
                case BagType.Backpack:
                    list.Add(S(R, 0, 0, L, W, O, 0.8f));
                    list.Add(S(R, 2f, 0, L - 10f, W - 4f, M, 0.15f, 0, 0.96f));
                    list.Add(S(R, -L / 2 + 6f, -W / 4, 3f, 2f, I, 1.2f));
                    list.Add(S(R, -L / 2 + 6f, W / 4, 3f, 2f, I, 1.2f));
                    list.Add(S(R, 0, -W / 4, L - 4f, 4f, O, 0.6f));             // 肩ひも
                    list.Add(S(R, 0, W / 4, L - 4f, 4f, O, 0.6f));
                    break;
                case BagType.Duffel:
                    list.Add(S(R, 0, 0, L, W, O, 0.7f));
                    list.Add(S(R, 0, 0, L - 6f, 0.8f, M, 0.4f));                // ファスナー
                    list.Add(S(R, -8f, 0, 3f, W - 6f, O, 1.2f));
                    list.Add(S(R, 8f, 0, 3f, W - 6f, O, 1.2f));
                    break;
                case BagType.Box:
                    list.Add(S(R, 0, 0, L, W, O, 0.5f));
                    list.Add(S(R, 0, 0, L, W, O, 0.8f, 0, 0.94f));
                    list.Add(S(R, 0, 0, L, 5f, O, 0.3f));                       // テープ
                    break;
                case BagType.Crate:
                    list.Add(S(R, 0, 0, L, W, O, 2.5f));                        // 木の板
                    list.Add(S(R, 0, 0, L, W, O, 4f, 0, 0.93f));               // 枠
                    list.Add(S(R, -L / 4, 0, 6f, W, O, 3f));
                    list.Add(S(R, L / 4, 0, 6f, W, O, 3f));
                    foreach (var p in new[] { new Vector2(L / 2 - 3, W / 2 - 3), new Vector2(L / 2 - 3, -W / 2 + 3), new Vector2(-L / 2 + 3, W / 2 - 3), new Vector2(-L / 2 + 3, -W / 2 + 3) })
                        list.Add(S(E, p.x, p.y, 2.5f, 2.5f, M, 1.2f));         // 金具
                    break;
                case BagType.Tray:
                    list.Add(S(R, 0, 0, L, W, O, 0.6f));
                    list.Add(S(R, 0, 0, L, W, O, 3f, 0, 0.92f));               // ふち
                    break;
            }
            return list;
        }
    }
}
