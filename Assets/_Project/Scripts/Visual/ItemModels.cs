using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// アイテムの3Dモデル。X線画像と同じデータ（ItemData.shapes：形・大きさ・厚み・材質、ItemPlacement：位置・回転）から作るので、
    /// 開けた荷物の中身は X線で写った物と必ず一致する。色・つやはアイテムごとの見た目の表で決める。
    /// 座標：画像の x（荷物の長さ）＝3D の Z、画像の y（荷物の幅）＝3D の −X、厚み＝Y。
    /// </summary>
    public static class ItemModels
    {
        /// <summary>アイテムの見た目（主な色・つや・金属）</summary>
        struct Look { public Color color; public float smooth, metal; public Color? accent; public Look(Color c, float s = 0.3f, float m = 0f, Color? a = null) { color = c; smooth = s; metal = m; accent = a; } }

        static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }

        static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>
        {
            { "apple", new Look(C("C8202A"), 0.7f) }, { "orange", new Look(C("F08A1C"), 0.45f) }, { "mango", new Look(C("F2B233"), 0.55f, 0, C("6FAE3A")) },
            { "potatoes", new Look(C("B08A5A"), 0.15f) }, { "cheese", new Look(C("F5D25C"), 0.35f, 0, C("C8392D")) }, { "sausage", new Look(C("9C3A2A"), 0.6f) },
            { "jerky", new Look(C("5C2E1E"), 0.25f) }, { "eggs", new Look(C("F3E6CF"), 0.4f) }, { "seeds", new Look(C("C9B48A"), 0.2f) },
            { "plant", new Look(C("3E8A3A"), 0.25f, 0, C("7A4A2A")) }, { "honey", new Look(C("E0A020"), 0.85f) }, { "noodles", new Look(C("E8502C"), 0.4f) },
            { "snacks", new Look(C("2C78D0"), 0.5f) }, { "muddy_boots", new Look(C("4A3A2A"), 0.15f, 0, C("6A5638")) }, { "turtle", new Look(C("5E7A3A"), 0.4f, 0, C("8A9A5A")) },
            { "ivory", new Look(C("EDE5D0"), 0.55f) }, { "fur", new Look(C("8A6A4A"), 0.05f) }, { "drugs", new Look(C("F4F4F0"), 0.2f, 0, C("D8D8D0")) },
            { "counterfeit", new Look(C("6A4A30"), 0.6f, 0, C("D8B060")) }, { "fakepassport", new Look(C("7A1E2C"), 0.3f, 0, C("D8B060")) }, { "cash", new Look(C("C8D4B8"), 0.2f, 0, C("7A9A6A")) },
            { "goldbar", new Look(C("E6B640"), 0.85f, 1f) }, { "luxurywatch", new Look(C("D8C06A"), 0.9f, 1f, C("1A1A1A")) }, { "watch", new Look(C("B8BCC4"), 0.8f, 1f, C("202020")) },
            { "gun", new Look(C("2A2C30"), 0.5f, 0.8f) }, { "ammo", new Look(C("C89A40"), 0.75f, 1f) }, { "knife", new Look(C("C8CDD4"), 0.9f, 1f, C("2A2420")) },
            { "scissors", new Look(C("C8CDD4"), 0.85f, 1f, C("D03030")) }, { "hammer", new Look(C("6A6E74"), 0.6f, 0.9f, C("A0703A")) }, { "ied", new Look(C("3A4A3A"), 0.3f, 0.2f, C("C03020")) },
            { "lighterfluid", new Look(C("D8D030"), 0.6f, 0, C("D03020")) }, { "medicine", new Look(C("F2F2F2"), 0.5f, 0, C("3A80D0")) }, { "medicine_bulk", new Look(C("E8E8E8"), 0.5f, 0, C("E0A030")) },
            { "laptop", new Look(C("A8ACB2"), 0.7f, 0.8f, C("202226")) }, { "smartphone", new Look(C("1C1E22"), 0.85f, 0.3f) }, { "camera", new Look(C("1E1E1E"), 0.4f, 0.2f, C("5A5E66")) },
            { "charger", new Look(C("F0F0F0"), 0.5f) }, { "headphones", new Look(C("26282C"), 0.5f, 0.1f) }, { "drone", new Look(C("E8E8EA"), 0.6f, 0, C("303236")) },
            { "toycar", new Look(C("D83030"), 0.7f, 0.3f) }, { "book", new Look(C("2C5A8A"), 0.2f, 0, C("F0EBDD")) }, { "documents", new Look(C("F2EFE6"), 0.15f) },
            { "tshirt", new Look(C("E8E8E8"), 0.05f) }, { "jeans", new Look(C("3A5A8A"), 0.08f) }, { "sweater", new Look(C("A04A3A"), 0.03f) },
            { "shoes", new Look(C("3A2A20"), 0.45f, 0, C("E8E0D0")) }, { "toiletry", new Look(C("6AB8D8"), 0.6f, 0, C("F0F0F0")) }, { "cosmetics", new Look(C("E89AB0"), 0.7f, 0, C("D8C06A")) },
            { "souvenir", new Look(C("D04A3A"), 0.5f, 0, C("E8C050")) }, { "umbrella", new Look(C("2A3A6A"), 0.3f, 0, C("8A8E94")) }, { "waterbottle", new Look(C("A8D8F0"), 0.9f, 0, C("2A6AB0")) },
            { "canned_food", new Look(C("C9302C"), 0.6f, 0, C("C8CCD2")) }, { "shampoo", new Look(C("3AA0C8"), 0.75f, 0, C("F2F2F2")) }, { "magazine", new Look(C("E8D24A"), 0.35f, 0, C("F2F0EA")) },
            { "pouch", new Look(C("5A4A7A"), 0.3f, 0, C("C8B060")) }, { "coffee", new Look(C("4A2E1E"), 0.5f, 0, C("D8B070")) }, { "ledger", new Look(C("2A2A2E"), 0.25f, 0, C("E8E4D8")) },
            { "usb_drive", new Look(C("1E2228"), 0.6f, 0.4f, C("A8ACB2")) }, { "drink", new Look(C("E86A2A"), 0.85f, 0, C("F2F2F2")) },
        };

        static Look LookFor(ItemData item, XRayMaterial mat, int partIndex)
        {
            if (item != null && looks.TryGetValue(item.id, out var l))
            {
                // 部品ごとに主な色と差し色を使い分ける（金属部品は金属の色）
                if (mat == XRayMaterial.Metal && l.metal < 0.5f) return new Look(C("9AA0A8"), 0.8f, 1f);
                if (partIndex > 0 && l.accent.HasValue && partIndex % 2 == 1) return new Look(l.accent.Value, l.smooth, l.metal * 0.5f);
                return l;
            }
            return mat switch
            {
                XRayMaterial.Metal => new Look(C("9AA0A8"), 0.8f, 1f),
                XRayMaterial.Inorganic => new Look(C("D8DCE0"), 0.6f),
                _ => new Look(C("B89A78"), 0.3f),
            };
        }

        /// <summary>アイテム1つの3Dモデル（底面の中心が原点、画像の x 方向＝ローカル +X）。高さ（m）を返す。ラベルがあれば貼る</summary>
        public static float Build(ItemData item, Transform root)
        {
            float h = Special(item, root);
            if (h < 0f) h = BuildShapes(item, root);
            if (item != null && !string.IsNullOrEmpty(item.labelText) && h > 0f) AddLabel(item, root, h);
            return h;
        }

        /// <summary>ラベル（商品名・内容・容量）を上面に貼る</summary>
        static void AddLabel(ItemData item, Transform root, float top)
        {
            var fp = item.Footprint / 100f;
            // 形全体の中心に貼る（はみ出さない大きさ）
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var s in item.shapes) { min = Vector2.Min(min, s.center - s.size / 2f); max = Vector2.Max(max, s.center + s.size / 2f); }
            var mid = (min + max) / 200f;
            if (item.id == "canned_food" || item.id == "drink" || item.id == "shampoo" || item.id == "cosmetics") mid = Vector2.zero;
            float w = Mathf.Min(Mathf.Clamp(fp.x * 0.86f, 0.05f, 0.3f), fp.x * 0.9f), d = Mathf.Min(Mathf.Clamp(fp.y * 0.7f, 0.035f, 0.2f), fp.y * 0.9f);
            if (item.id == "canned_food" || item.id == "drink" || item.id == "shampoo") { w = Mathf.Min(fp.x, fp.y) * 0.8f; d = w * 0.7f; }
            var paper = MaterialKit.Get(new Color(0.97f, 0.96f, 0.92f), 0.2f);
            var plate = MeshKit.Prim(root, "LabelPlate", PrimitiveType.Cube, paper, new Vector3(mid.x, top + 0.0012f, mid.y), new Vector3(w, 0.002f, d));
            var go = new GameObject("Label");
            go.SetActive(false);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(mid.x, top + 0.0026f, mid.y);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var wl = go.AddComponent<WorldLabel>();
            string brand = string.IsNullOrEmpty(item.brand) ? "" : $"<b>{item.brand}</b>\n";
            wl.Setup(brand + item.labelText, Mathf.Clamp(d * 0.2f, 0.006f, 0.022f), new Vector2(w * 0.96f, d * 0.96f), new Color(0.12f, 0.12f, 0.16f));
            go.SetActive(true);
            _ = plate;
        }

        /// <summary>形のデータだけでは分かりにくい物（缶・ボトル・袋・雑誌）の専用モデル。対象外なら −1</summary>
        static float Special(ItemData item, Transform root)
        {
            if (item == null) return -1f;
            var fp = item.Footprint / 100f;
            float maxT = 0f; foreach (var s in item.shapes) maxT = Mathf.Max(maxT, s.thickness / 100f);
            looks.TryGetValue(item.id, out var l);
            switch (item.id)
            {
                case "canned_food":
                    {
                        // 立てた缶：銀色の胴とふた、色付きのラベル帯
                        float dia = Mathf.Min(fp.x, fp.y), h = Mathf.Max(0.06f, maxT);
                        var metal = MaterialKit.Get(C("C8CCD2"), 0.75f, 0.3f);
                        MeshKit.Prim(root, "Body", PrimitiveType.Cylinder, metal, new Vector3(0, h / 2f, 0), new Vector3(dia, h / 2f, dia));
                        MeshKit.Prim(root, "Band", PrimitiveType.Cylinder, MaterialKit.Get(l.color, 0.45f), new Vector3(0, h * 0.48f, 0), new Vector3(dia * 1.02f, h * 0.34f, dia * 1.02f));
                        MeshKit.Prim(root, "Rim", PrimitiveType.Cylinder, metal, new Vector3(0, h - 0.002f, 0), new Vector3(dia * 1.03f, 0.003f, dia * 1.03f));
                        MeshKit.Prim(root, "Tab", PrimitiveType.Cube, metal, new Vector3(dia * 0.22f, h + 0.001f, 0), new Vector3(dia * 0.18f, 0.002f, dia * 0.1f));
                        return h;
                    }
                case "shampoo":
                case "drink":
                case "cosmetics":
                    {
                        // ボトル：寝かせた容器にキャップ
                        float len = Mathf.Max(fp.x, fp.y), wid = Mathf.Min(fp.x, fp.y), h = Mathf.Max(0.035f, Mathf.Min(maxT, wid));
                        var body = MeshKit.RoundedBox(new Vector3(len * 0.8f, h, wid), Mathf.Min(h, wid) * 0.45f, 3);
                        bool alongX = fp.x >= fp.y;
                        var rot = alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0);
                        MeshKit.Part(root, "Bottle", body, MaterialKit.Get(l.color, 0.8f), rot * new Vector3(-len * 0.08f, h / 2f, 0), rot);
                        MeshKit.Prim(root, "Cap", PrimitiveType.Cylinder, MaterialKit.Get(l.accent ?? Color.white, 0.6f), rot * new Vector3(len * 0.4f, h / 2f, 0), new Vector3(h * 0.7f, len * 0.08f, h * 0.7f), rot * Quaternion.Euler(0, 0, 90));
                        return h;
                    }
                case "snacks":
                case "coffee":
                    {
                        // 袋：ふくらんだ袋と、上下のシール部分
                        float h = Mathf.Max(0.02f, maxT * 1.2f);
                        var bagMesh = MeshKit.RoundedBox(new Vector3(fp.x * 0.92f, h, fp.y * 0.86f), h * 0.45f, 3);
                        MeshKit.Part(root, "Pouch", bagMesh, MaterialKit.Get(l.color, 0.65f), new Vector3(0, h / 2f, 0), Quaternion.identity);
                        var seal = MaterialKit.Get(l.accent ?? Color.white, 0.5f);
                        MeshKit.Prim(root, "SealA", PrimitiveType.Cube, seal, new Vector3(0, 0.004f, fp.y * 0.46f), new Vector3(fp.x * 0.92f, 0.004f, fp.y * 0.07f));
                        MeshKit.Prim(root, "SealB", PrimitiveType.Cube, seal, new Vector3(0, 0.004f, -fp.y * 0.46f), new Vector3(fp.x * 0.92f, 0.004f, fp.y * 0.07f));
                        return h;
                    }
                case "magazine":
                case "book":
                case "ledger":
                    {
                        float h = Mathf.Max(0.006f, maxT * (item.id == "book" ? 0.9f : 1f));
                        var cover = MaterialKit.Get(l.color, 0.35f);
                        var pages = MaterialKit.Get(l.accent ?? new Color(0.95f, 0.94f, 0.9f), 0.1f);
                        MeshKit.Prim(root, "Pages", PrimitiveType.Cube, pages, new Vector3(0.002f, h / 2f, 0), new Vector3(fp.x * 0.97f, h * 0.86f, fp.y * 0.96f));
                        MeshKit.Prim(root, "CoverTop", PrimitiveType.Cube, cover, new Vector3(0, h - 0.0008f, 0), new Vector3(fp.x, 0.0016f, fp.y));
                        MeshKit.Prim(root, "CoverBottom", PrimitiveType.Cube, cover, new Vector3(0, 0.0008f, 0), new Vector3(fp.x, 0.0016f, fp.y));
                        MeshKit.Prim(root, "Spine", PrimitiveType.Cube, cover, new Vector3(-fp.x / 2f, h / 2f, 0), new Vector3(0.002f, h, fp.y));
                        return h;
                    }
            }
            return -1f;
        }

        static float BuildShapes(ItemData item, Transform root)
        {
            float top = 0f;
            if (item == null || item.shapes == null) return top;
            // 厚い部品ほど下、同じ場所に重なる部品は上に積む
            int i = 0;
            foreach (var s in item.shapes)
            {
                var look = LookFor(item, s.material, i);
                // 金属は映り込みが無い場所でも黒くつぶれないよう、少し控えめにする
                var mat = MaterialKit.Get(look.color, Mathf.Min(look.smooth, 0.75f), look.metal * 0.3f);
                float h = Mathf.Max(0.3f, s.thickness) / 100f;
                float sx = Mathf.Max(0.3f, s.size.x) / 100f, sz = Mathf.Max(0.3f, s.size.y) / 100f;
                // 画像の (x, y) → ローカル (X, Z)。回転は画像の反時計回り＝Y軸のマイナス
                var pos = new Vector3(s.center.x / 100f, h / 2f, s.center.y / 100f);
                var rot = Quaternion.Euler(0f, -s.rotation, 0f);
                Transform t;
                switch (s.type)
                {
                    case XRayShapeType.Ellipse:
                        t = s.rounded
                            ? MeshKit.Prim(root, "Part" + i, PrimitiveType.Sphere, mat, pos, new Vector3(sx, h, sz), rot)
                            : MeshKit.Prim(root, "Part" + i, PrimitiveType.Cylinder, mat, pos, new Vector3(sx, h / 2f, sz), rot);
                        break;
                    case XRayShapeType.Capsule:
                        {
                            bool alongX = sx >= sz;
                            float d = Mathf.Min(sx, sz), len = Mathf.Max(sx, sz);
                            float thick = Mathf.Min(d, h * 1.2f);
                            pos.y = thick / 2f; h = thick;
                            var r = rot * Quaternion.Euler(alongX ? new Vector3(0, 0, 90) : new Vector3(90, 0, 0));
                            t = MeshKit.Prim(root, "Part" + i, PrimitiveType.Capsule, mat, pos, new Vector3(d, len / 2f, thick), r);
                            break;
                        }
                    case XRayShapeType.Triangle:
                        t = MeshKit.Part(root, "Part" + i, MeshKit.Wedge(new Vector3(sx, h, sz)), mat, pos, rot);
                        break;
                    default:
                        {
                            float rad = Mathf.Min(0.012f, Mathf.Min(sx, Mathf.Min(sz, h)) * 0.3f);
                            t = MeshKit.Part(root, "Part" + i, MeshKit.RoundedBox(new Vector3(sx, h, sz), rad, 2), mat, pos, rot);
                            break;
                        }
                }
                top = Mathf.Max(top, h);
                i++;
            }
            return top;
        }

        /// <summary>
        /// 荷物の中身を並べる。parent のローカル原点＝荷物の底面の中心、Z＝荷物の長さ、X＝幅（荷物の見た目と同じ向き）。
        /// 重なるアイテムは後から入れた物を上に積む。アイテムごとの親（ItemN）を返す。
        /// </summary>
        public static List<Transform> BuildContents(BaggageInstance bag, Transform parent, float floor)
        {
            var list = new List<Transform>();
            var rects = new List<(Rect r, float top)>();
            // 積む順番：大きく平たい物から下に（X線は真上から見た画像なので、順番が変わっても写り方は同じ）
            var order = new List<int>();
            for (int k = 0; k < bag.Items.Count; k++) { order.Add(k); list.Add(null); }
            // 隠されていた物は最後（見つけたら、いちばん上に取り出して見せる）
            order.Sort((a, b) =>
            {
                bool ha = bag.IsConcealed(a), hb = bag.IsConcealed(b);
                if (ha != hb) return ha ? 1 : -1;
                return Area(bag.Items[b].item).CompareTo(Area(bag.Items[a].item));
            });
            foreach (int k in order)
            {
                var p = bag.Items[k];
                var holder = new GameObject("Item" + k).transform;
                holder.SetParent(parent, false);
                var model = new GameObject("Model").transform;
                model.SetParent(holder, false);
                float height = Build(p.item, model);
                // 画像の座標 → 荷物のローカル（Z＝画像 x、X＝−画像 y）
                var fp = p.item != null ? p.item.Footprint : new Vector2(10, 10);
                float rr = p.rotation * Mathf.Deg2Rad;
                var ext = new Vector2(Mathf.Abs(Mathf.Cos(rr)) * fp.x + Mathf.Abs(Mathf.Sin(rr)) * fp.y, Mathf.Abs(Mathf.Sin(rr)) * fp.x + Mathf.Abs(Mathf.Cos(rr)) * fp.y);
                var rect = new Rect(p.position - ext / 2f, ext);
                float baseY = floor;
                foreach (var (r, top) in rects) if (r.Overlaps(rect)) baseY = Mathf.Max(baseY, top);
                rects.Add((rect, baseY + height));
                holder.localPosition = new Vector3(-p.position.y / 100f, baseY, p.position.x / 100f);
                // モデルのローカル +X（画像 x）を荷物の +Z に向け、画像の回転を加える
                holder.localRotation = Quaternion.Euler(0f, -90f - p.rotation, 0f);
                // 隠されていてまだ見つけていない物は見せない
                if (!bag.IsVisible(k)) holder.gameObject.SetActive(false);
                list[k] = holder;
            }
            return list;
        }

        static float Area(ItemData item) { if (item == null) return 0f; var f = item.Footprint; return f.x * f.y; }

        /// <summary>見た目の表があるか（テスト用）</summary>
        public static bool HasLook(string id) => looks.ContainsKey(id);
    }
}
