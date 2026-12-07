using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AirportSecurity.EditorTools
{
    /// <summary>
    /// 初期データ（アイテム・荷物の検査データ）を作る。既にあるアセットは上書きしない（Inspector で調整した値を残す）。
    /// 内容を初期値に戻したいときは、Data/Items・Data/Templates のアセットを消してから作り直す。
    /// </summary>
    public static class DefaultContent
    {
        const string ItemDir = "Assets/_Project/Data/Items";
        const string TemplateDir = "Assets/_Project/Data/Templates";

        const XRayMaterial O = XRayMaterial.Organic, I = XRayMaterial.Inorganic, M = XRayMaterial.Metal;
        const ItemCategory Gen = ItemCategory.General, Qua = ItemCategory.Quarantine, Con = ItemCategory.Contraband, Dan = ItemCategory.Dangerous;
        const ItemRule OK = ItemRule.Allowed, DEC = ItemRule.DeclareRequired, NG = ItemRule.Prohibited;

        static XRayShape R(float x, float y, float w, float h, XRayMaterial m, float t, float rot = 0f, float hollow = 0f) =>
            new XRayShape { type = XRayShapeType.Rect, center = new Vector2(x, y), size = new Vector2(w, h), material = m, thickness = t, rotation = rot, hollow = hollow };
        static XRayShape E(float x, float y, float w, float h, XRayMaterial m, float t, bool rounded = true, float hollow = 0f) =>
            new XRayShape { type = XRayShapeType.Ellipse, center = new Vector2(x, y), size = new Vector2(w, h), material = m, thickness = t, rounded = rounded, hollow = hollow };
        static XRayShape C(float x, float y, float w, float h, XRayMaterial m, float t, float rot = 0f, bool rounded = true) =>
            new XRayShape { type = XRayShapeType.Capsule, center = new Vector2(x, y), size = new Vector2(w, h), material = m, thickness = t, rotation = rot, rounded = rounded };
        static XRayShape T(float x, float y, float w, float h, XRayMaterial m, float t, float rot = 0f) =>
            new XRayShape { type = XRayShapeType.Triangle, center = new Vector2(x, y), size = new Vector2(w, h), material = m, thickness = t, rotation = rot };

        class Def { public string id, name, desc; public ItemCategory cat; public ItemRule rule; public int value; public XRayShape[] shapes; }
        static Def D(string id, string name, ItemCategory cat, ItemRule rule, int value, string desc, params XRayShape[] shapes) =>
            new Def { id = id, name = name, cat = cat, rule = rule, value = value, desc = desc, shapes = shapes };

        static List<Def> Items()
        {
            var list = new List<Def>
            {
                // ---------- 一般 ----------
                D("tshirt", "衣類（Tシャツ）", Gen, OK, 2000, "たたまれたTシャツ。", R(0, 0, 30, 24, O, 1.2f), R(0, 0, 30, 1, O, 0.8f)),
                D("jeans", "衣類（ジーンズ）", Gen, OK, 6000, "たたまれたジーンズ。金属のボタンとファスナーが付いている。", R(0, 0, 34, 26, O, 2.2f), E(8, 6, 1.5f, 1.5f, M, 0.5f), R(8, 0, 0.6f, 9, M, 0.25f)),
                D("sweater", "衣類（セーター）", Gen, OK, 5000, "厚手のセーター。", R(0, 0, 32, 28, O, 3f)),
                D("shoes", "靴", Gen, OK, 9000, "スニーカー1足。", C(0, 6, 28, 10, O, 3.5f), C(0, -6, 28, 10, O, 3.5f), E(-10, 6, 7, 8, O, 2f), E(-10, -6, 7, 8, O, 2f)),
                D("book", "本", Gen, OK, 1500, "厚めの単行本。", R(0, 0, 21, 15, O, 2.5f), R(-10, 0, 1.5f, 15, O, 3.5f)),
                D("laptop", "ノートパソコン", Gen, OK, 150000, "電池と基板が写る。", R(0, 0, 33, 23, I, 1.0f), R(0, -7, 28, 6, M, 1.0f), R(0, 4, 18, 10, I, 0.8f), E(-15, 10, 1, 1, M, 1f), E(15, 10, 1, 1, M, 1f), E(-15, -10, 1, 1, M, 1f), E(15, -10, 1, 1, M, 1f)),
                D("smartphone", "スマートフォン", Gen, OK, 100000, "電池と基板が写る。", R(0, 0, 7, 15, I, 0.6f), R(0, -1, 6, 10, M, 0.7f)),
                D("charger", "充電器とケーブル", Gen, OK, 3000, "巻いたケーブルと充電器。", R(0, 0, 6, 4, O, 2.5f), R(3.5f, 0.8f, 1.5f, 0.4f, M, 0.6f), R(3.5f, -0.8f, 1.5f, 0.4f, M, 0.6f), E(10, 0, 12, 12, M, 0.12f, false, 0.85f)),
                D("cosmetics", "化粧品（ボトル）", Gen, OK, 4000, "ガラス瓶に入った化粧水。", E(0, 0, 6, 14, I, 4f), E(0, -1, 5, 11, O, 3f), R(0, 8, 4, 3, O, 2f)),
                D("toiletry", "洗面用具", Gen, OK, 2000, "歯ブラシ・歯みがき粉などのポーチ。", R(0, 0, 20, 12, O, 2.5f), C(0, 2, 17, 3.5f, I, 1f), C(0, -3, 18, 1.2f, O, 1f)),
                D("umbrella", "折りたたみ傘", Gen, OK, 2500, "金属の骨が写る。", C(0, 0, 26, 5, O, 1.5f), C(0, 0, 26, 1.2f, M, 1f), R(0, 1.6f, 24, 0.4f, M, 0.5f), R(0, -1.6f, 24, 0.4f, M, 0.5f)),
                D("toycar", "おもちゃの車", Gen, OK, 2000, "樹脂の車体に金属の車軸。", R(0, 0, 14, 7, O, 3f), E(-4.5f, 3.5f, 3, 3, O, 1.5f), E(4.5f, 3.5f, 3, 3, O, 1.5f), E(-4.5f, -3.5f, 3, 3, O, 1.5f), E(4.5f, -3.5f, 3, 3, O, 1.5f), R(-4.5f, 0, 0.5f, 7, M, 0.6f), R(4.5f, 0, 0.5f, 7, M, 0.6f)),
                D("snacks", "お菓子（箱）", Gen, OK, 1000, "個包装のお菓子の箱。", R(0, 0, 22, 14, O, 2f), R(0, 0, 20, 12, I, 0.08f)),
                D("camera", "デジタルカメラ", Gen, OK, 60000, "レンズと電池が写る。", R(0, 0, 12, 7, O, 3f), E(2, 0, 6, 6, I, 4f), R(-4, 0, 3, 5, M, 0.8f)),
                D("headphones", "ヘッドホン", Gen, OK, 20000, "磁石が青く写る。", E(0, 0, 18, 16, O, 2f, false, 0.8f), E(0, 7, 6, 6, M, 0.8f), E(0, -7, 6, 6, M, 0.8f)),
                D("waterbottle", "水筒（金属製）", Gen, OK, 3000, "中に飲み物が入っている。", C(0, 0, 24, 7, M, 0.25f, 0, false), C(0, 0, 22, 6, O, 4f)),
                D("watch", "腕時計", Gen, OK, 15000, "一般的な腕時計。", E(0, 0, 4, 4, M, 0.6f), R(0, 0, 20, 2, O, 0.4f)),
                D("documents", "書類ファイル", Gen, OK, 0, "仕事の書類。", R(0, 0, 31, 23, O, 0.7f)),
                D("souvenir", "お土産（陶器）", Gen, OK, 5000, "箱に入った陶器のカップ。", R(0, 0, 13, 13, O, 1f), E(0, 0, 10, 10, I, 5f, true, 0.5f)),
                D("medicine", "常備薬", Gen, OK, 1500, "錠剤のシート。", R(0, 0, 8, 5, O, 1f), R(0, 0, 7, 4, I, 0.2f)),
                // 開披検査で見た目から分かる日用品・食品（ラベル付き）
                D("canned_food", "缶詰（トマトの水煮）", Qua, OK, 400, "金属の缶に入った加工食品。加工済みの缶詰は持ち込める。缶の中は X線で濃く写る。", E(0, 0, 8, 8, M, 0.06f, false), E(0, 0, 8, 8, M, 0.7f, false, 0.9f), E(0, 0, 7.6f, 7.6f, O, 9f, false)),
                D("shampoo", "シャンプー（ボトル）", Gen, OK, 1200, "樹脂のボトルに入ったシャンプー。液体が均一に写る。", C(0, 0, 20, 7, O, 5f, 0, true), R(10.5f, 0, 2.5f, 3, O, 2.5f)),
                D("drink", "飲料（ペットボトル）", Gen, OK, 200, "樹脂のボトルに入ったジュース。液体が均一に写る。", C(0, 0, 21, 6.5f, O, 6f, 0, true), R(11, 0, 1.5f, 2.6f, O, 2.2f)),
                D("magazine", "雑誌", Gen, OK, 900, "旅行雑誌。紙が薄く均一に写る。", R(0, 0, 28, 21, O, 0.8f)),
                D("pouch", "小物入れ（ポーチ）", Gen, OK, 2500, "ファスナー付きの布のポーチ。中に小物が入っている。", R(0, 0, 18, 11, O, 2.5f), R(0, 5, 17, 0.6f, M, 0.3f), E(-4, -1, 3, 3, I, 1f), E(3, 1, 2, 4, O, 1.5f)),
                D("coffee", "コーヒー豆（袋）", Gen, OK, 1800, "焙煎したコーヒー豆の袋。粒が細かく写る。", R(0, 0, 16, 11, O, 4f), R(0, 0, 17, 12, I, 0.15f)),
                D("ledger", "手書きのメモ", Gen, OK, 0, "記号や数字が書かれたメモ用紙の束。", R(0, 0, 14, 10, O, 0.6f)),
                D("usb_drive", "USBメモリ", Gen, OK, 3000, "小型の記憶装置。基板と端子が写る。", R(0, 0, 5, 2, I, 0.8f), R(2.2f, 0, 1.2f, 1.4f, M, 0.5f)),

                // ---------- 検疫対象 ----------
                D("apple", "果物（りんご）", Qua, DEC, 600, "生のりんご3個。植物検疫の対象。", E(-9, 0, 8, 8, O, 8f), E(0, 0.5f, 8, 8, O, 8f), E(9, -0.5f, 8, 8, O, 8f)),
                D("orange", "果物（みかん）", Qua, DEC, 500, "袋に入った生のみかん。植物検疫の対象。", E(-3.5f, -3.5f, 6, 6, O, 6f), E(3.5f, -3.5f, 6, 6, O, 6f), E(-3.5f, 3.5f, 6, 6, O, 6f), E(3.5f, 3.5f, 6, 6, O, 6f), R(0, 0, 15, 15, O, 0.1f)),
                D("mango", "果物（マンゴー）", Qua, DEC, 1200, "生のマンゴー。中に大きな種が写る。", E(0, 0, 13, 9, O, 8f), E(0, 0, 9, 4.5f, O, 3f)),
                D("sausage", "肉製品（ソーセージ）", Qua, DEC, 1500, "真空パックのソーセージ。動物検疫の対象。", C(0, -4.5f, 14, 2.5f, O, 3f), C(0, -1.5f, 14, 2.5f, O, 3f), C(0, 1.5f, 14, 2.5f, O, 3f), C(0, 4.5f, 14, 2.5f, O, 3f), R(0, 0, 18, 12, O, 0.2f)),
                D("jerky", "肉製品（ビーフジャーキー）", Qua, DEC, 1200, "アルミ袋入りの干し肉。動物検疫の対象。", R(0, 0, 16, 10, O, 1.6f), R(0, 0, 18, 12, I, 0.25f)),
                D("seeds", "種子（袋）", Qua, DEC, 300, "小さな袋に入った植物の種。", R(0, 0, 10, 7, O, 0.3f), E(-3, -2, 0.7f, 0.5f, O, 0.6f), E(-1, 1, 0.7f, 0.5f, O, 0.6f), E(1, -1, 0.7f, 0.5f, O, 0.6f), E(2.5f, 2, 0.7f, 0.5f, O, 0.6f), E(3.5f, -2.5f, 0.7f, 0.5f, O, 0.6f), E(-2, 2.5f, 0.7f, 0.5f, O, 0.6f)),
                D("plant", "土の付いた植物", Qua, DEC, 2000, "鉢植えの苗。根に土が付いている。", E(0, 0, 10, 10, I, 6f), R(0, 0, 11, 11, I, 1f, 0, 0.85f), R(3, 4, 0.5f, 14, O, 1f, 20), R(-2, 5, 0.5f, 12, O, 1f, -15), R(0, 6, 0.5f, 13, O, 1f)),
                D("eggs", "卵（パック）", Qua, DEC, 300, "生卵6個。動物検疫の対象。", E(-5, 2.8f, 4, 5.5f, I, 0.8f, true, 0.6f), E(0, 2.8f, 4, 5.5f, I, 0.8f, true, 0.6f), E(5, 2.8f, 4, 5.5f, I, 0.8f, true, 0.6f), E(-5, -2.8f, 4, 5.5f, I, 0.8f, true, 0.6f), E(0, -2.8f, 4, 5.5f, I, 0.8f, true, 0.6f), E(5, -2.8f, 4, 5.5f, I, 0.8f, true, 0.6f), R(0, 0, 16, 11, O, 0.4f)),
                D("fur", "動物製品（毛皮）", Qua, DEC, 80000, "動物の毛皮。種類によっては持ち込みが制限される。", R(0, 0, 30, 20, O, 2.5f), E(12, 6, 8, 6, O, 2f, false)),
                D("turtle", "生きた動物（カメ）", Qua, NG, 30000, "容器に入った生きたカメ。甲羅と骨が写る。", E(0, 0, 12, 9, O, 4f), E(0, 0, 10, 7.5f, I, 1.5f, true, 0.55f), C(6.5f, 0, 3, 2, I, 1f), R(0, 0, 16, 13, O, 0.5f, 0, 0.9f)),

                D("potatoes", "生の野菜（じゃがいも）", Qua, DEC, 500, "土の付いた生のじゃがいも。植物検疫の対象。", E(-6, 0, 7, 5.5f, O, 5f), E(1, 1.5f, 6.5f, 5f, O, 5f), E(7, -1, 6, 5.5f, O, 5f), E(-6, 1, 1, 1, I, 0.8f, false), E(2, -0.5f, 0.8f, 0.8f, I, 0.8f, false)),
                D("cheese", "乳製品（チーズ）", Qua, DEC, 2500, "ろうで覆われたチーズ。乳製品は国によって扱いが異なる。", T(0, 0, 14, 10, O, 5f), R(-7, 0, 1.5f, 10, O, 6f)),
                D("noodles", "肉エキス入りの即席麺", Qua, DEC, 400, "肉エキスや乾燥肉の具が入ったカップ麺。肉製品として扱われることがある。", E(0, 0, 11, 11, O, 1.0f, false, 0.85f), E(0, 0, 10, 10, O, 1.5f, false), E(2, 1, 2, 1.5f, O, 2f, false), E(-2, -1.5f, 2, 1.5f, O, 2f, false), E(-1, 2.5f, 1.5f, 1.2f, O, 2f, false)),
                D("muddy_boots", "土の付いた登山靴", Qua, DEC, 15000, "靴底に土がこびりついた登山靴。土には病害虫が含まれることがある。", C(0, 5, 29, 10, O, 4f), C(0, -5, 29, 10, O, 4f), E(-8, 5, 7, 6, I, 3f, false), E(6, -5, 8, 5, I, 3f, false), E(9, 5, 5, 4, I, 2.5f, false)),

                D("drone", "小型ドローン", Gen, OK, 60000, "電池・モーター・配線が写る。爆発物と見間違えやすいが、問題のない電子機器。", R(0, 0, 16, 10, O, 2.5f), R(-10, 0, 12, 1.2f, O, 1f, 30), R(10, 0, 12, 1.2f, O, 1f, -30), R(0, 0, 9, 4, M, 1.4f), E(-14, 5, 3, 3, M, 1.5f), E(14, 5, 3, 3, M, 1.5f), E(-14, -5, 3, 3, M, 1.5f), E(14, -5, 3, 3, M, 1.5f), R(5, 2, 7, 0.3f, M, 0.25f, 20)),
                D("honey", "はちみつ（瓶）", Qua, OK, 1500, "瓶入りのはちみつ。個人で使う量なら持ち込める。", E(0, 0, 8, 12, I, 4f), E(0, -1, 7, 10, O, 4.5f), R(0, 6.5f, 6, 1.5f, M, 0.6f)),
                D("medicine_bulk", "大量の医薬品", Con, DEC, 200000, "個人で使う量を大きく超える錠剤のシート。量によって手続きが必要。", R(-5, 3, 10, 5, O, 1.5f), R(-5, -3, 10, 5, O, 1.5f), R(6, 3, 10, 5, O, 1.5f), R(6, -3, 10, 5, O, 1.5f), R(0, 0, 24, 14, I, 0.2f)),

                // ---------- 密輸・不正品 ----------
                D("drugs", "違法薬物（包み）", Con, NG, 5000000, "テープで巻かれた白い粉の包み。", R(-3, 0, 12, 8, O, 4.5f), R(4, 1, 12, 8, O, 4.5f, 15), R(0, 0, 26, 12, O, 0.3f)),
                D("counterfeit", "偽ブランド品のバッグ", Con, NG, 300000, "有名ブランドを模した偽物。金具が写る。", R(0, 0, 28, 20, O, 1.5f), R(0, 6, 3, 2, M, 1f), R(0, 9, 20, 0.6f, M, 0.5f)),
                D("cash", "多額の現金（札束）", Con, DEC, 3000000, "帯の付いた札束。申告が必要な金額。", R(-3, 0, 16, 7, O, 2.5f), R(0, 1, 16, 7, O, 2.5f, 8), R(3, -1, 16, 7, O, 2.5f, -6)),
                D("goldbar", "金の延べ棒", Con, DEC, 12000000, "非常に重く、X線をほとんど通さない。", R(0, 0, 11, 5, M, 2.5f)),
                D("luxurywatch", "高級腕時計（未申告）", Con, DEC, 3000000, "箱入りの高級腕時計が3本。", R(0, 0, 14, 10, O, 3f), E(-4, 0, 4, 4, M, 1.2f), E(0, 0, 4, 4, M, 1.2f), E(4, 0, 4, 4, M, 1.2f)),
                D("fakepassport", "偽造書類（旅券）", Con, NG, 0, "本物そっくりの偽造旅券。", R(0, 0, 12.5f, 8.8f, O, 0.5f), R(3, 0, 1, 1, M, 0.2f)),
                D("ivory", "象牙の彫刻（保護対象）", Con, NG, 2000000, "保護対象の動物から作られた彫刻。", E(0, 0, 18, 5, I, 5f), E(-6, 0, 5, 6, I, 4f)),

                // ---------- 危険物 ----------
                D("knife", "刃物（ナイフ）", Dan, NG, 5000, "刃渡りの長いナイフ。", T(4, 0, 14, 3, M, 0.35f), R(-8, 0, 10, 2.5f, O, 1.8f), E(-10, 0, 0.6f, 0.6f, M, 1f), E(-6, 0, 0.6f, 0.6f, M, 1f)),
                D("scissors", "はさみ", Dan, NG, 1000, "刃の長いはさみ。", T(4, 0.6f, 10, 2, M, 0.35f, 8), T(4, -0.6f, 10, 2, M, 0.35f, -8), E(-4, 2, 4, 3, O, 1f, false, 0.55f), E(-4, -2, 4, 3, O, 1f, false, 0.55f), E(-1, 0, 0.8f, 0.8f, M, 0.8f)),
                D("gun", "銃器（拳銃）", Dan, NG, 0, "拳銃。銃身・握り・引き金が写る。", R(2, 3, 17, 3, M, 2.5f), R(-6, -3, 4, 11, M, 2.2f, -15), E(-1, -1.2f, 4, 3, M, 0.6f, false, 0.7f), R(-6, -3.5f, 2.6f, 8, M, 1.2f, -15)),
                D("ammo", "弾薬", Dan, NG, 0, "箱に入った実弾。", R(0, 0, 15, 7, O, 0.5f), C(-6, 2, 3, 1, M, 1f), C(-3, 2, 3, 1, M, 1f), C(0, 2, 3, 1, M, 1f), C(3, 2, 3, 1, M, 1f), C(6, 2, 3, 1, M, 1f), C(-6, -1, 3, 1, M, 1f), C(-3, -1, 3, 1, M, 1f), C(0, -1, 3, 1, M, 1f), C(3, -1, 3, 1, M, 1f), C(6, -1, 3, 1, M, 1f)),
                D("ied", "爆発物の疑いがある物品", Dan, NG, 0, "有機物の塊に電池と配線がつながっている。", R(0, 0, 14, 8, O, 5f), C(-9, 2, 5, 2, M, 1.5f), C(-9, -2, 5, 2, M, 1.5f), R(-4, 2.5f, 8, 0.3f, M, 0.25f, 15), R(-4, -2.5f, 8, 0.3f, M, 0.25f, -15), R(6, 0, 4, 3, I, 1f)),
                D("lighterfluid", "ライター用オイル", Dan, NG, 500, "引火性の液体。", E(0, 0, 5, 12, M, 0.3f, false), E(0, 0, 4.5f, 11, O, 4f)),
                D("hammer", "工具（ハンマー）", Dan, NG, 2000, "金属の頭と木の柄。", R(9, 0, 3, 10, M, 3f), R(-2, 0, 22, 2.5f, O, 2f)),
            };
            return list;
        }

        class Tpl { public string id, title, decl, feature; public BagType bag; public string[] req, pool; public Vector2Int fill; public int diff; public float weight; }
        static Tpl P(string id, string title, BagType bag, string decl, int diff, float weight, string[] req, string[] pool, Vector2Int fill, string feature = "") =>
            new Tpl { id = id, title = title, bag = bag, decl = decl, diff = diff, weight = weight, req = req, pool = pool, fill = fill, feature = feature };

        static readonly string[] Clothes = { "tshirt", "tshirt", "jeans", "sweater", "shoes", "toiletry", "cosmetics", "book", "charger", "umbrella", "medicine", "snacks", "headphones", "camera", "watch" };
        static readonly string[] Business = { "documents", "charger", "smartphone", "tshirt", "toiletry", "book", "headphones", "medicine", "watch" };
        static readonly string[] Student = { "book", "snacks", "charger", "waterbottle", "headphones", "smartphone", "tshirt" };

        static List<Tpl> Templates()
        {
            string[] none = new string[0];
            return new List<Tpl>
            {
                P("tourist", "観光客の着替え", BagType.Suitcase, "衣類・日用品", 1, 4f, none, Clothes, new Vector2Int(5, 8)),
                P("business", "出張の荷物", BagType.CarryOn, "仕事用のパソコン・書類・着替え", 1, 3f, new[] { "laptop", "documents" }, Business, new Vector2Int(2, 4)),
                P("student", "学生のリュック", BagType.Backpack, "本・パソコン・お菓子", 1, 3f, new[] { "laptop" }, Student, new Vector2Int(2, 4)),
                P("souvenir", "お土産の箱", BagType.Box, "お土産（陶器・お菓子）", 1, 2f, new[] { "souvenir", "snacks" }, new[] { "snacks", "souvenir" }, new Vector2Int(0, 2)),
                P("family_toys", "家族の荷物", BagType.Duffel, "衣類・子どものおもちゃ", 1, 2f, new[] { "toycar" }, Clothes, new Vector2Int(3, 6)),
                P("fruit", "申告していない果物", BagType.Suitcase, "衣類・子どものおもちゃ", 1, 1.2f, new[] { "apple", "mango" }, Clothes, new Vector2Int(4, 6), "未申告の果物"),
                P("citrus", "みかんの袋", BagType.Backpack, "お菓子・本", 1, 1f, new[] { "orange" }, Student, new Vector2Int(2, 3), "未申告の果物"),
                P("meat", "肉製品", BagType.Duffel, "衣類・お土産", 2, 1f, new[] { "sausage", "jerky" }, Clothes, new Vector2Int(3, 5), "未申告の肉製品"),
                P("plant", "土付きの植物", BagType.Backpack, "身の回り品", 2, 1f, new[] { "plant" }, Student, new Vector2Int(1, 3), "土が付いた植物"),
                P("eggs", "卵", BagType.Box, "食品（お菓子）", 2, 0.8f, new[] { "eggs" }, new[] { "snacks" }, new Vector2Int(1, 2)),
                P("seeds", "種子", BagType.CarryOn, "書類・身の回り品", 3, 0.8f, new[] { "seeds" }, Business, new Vector2Int(3, 5), "小さな種の袋が書類にまぎれている"),
                P("turtle", "生きた動物", BagType.Duffel, "衣類", 3, 0.6f, new[] { "turtle" }, Clothes, new Vector2Int(3, 5), "生きた動物"),
                P("fur", "毛皮", BagType.Suitcase, "衣類（コート）", 3, 0.6f, new[] { "fur" }, Clothes, new Vector2Int(3, 5)),
                P("vegetable", "生の野菜", BagType.Backpack, "身の回り品・お土産", 1, 1f, new[] { "potatoes" }, Student, new Vector2Int(2, 3), "未申告の野菜"),
                P("dairy", "チーズ", BagType.Suitcase, "衣類・お菓子", 2, 0.8f, new[] { "cheese" }, Clothes, new Vector2Int(4, 6)),
                P("noodles", "肉エキス入りの麺", BagType.Box, "食品（インスタント食品）", 2, 0.8f, new[] { "noodles", "noodles" }, new[] { "snacks" }, new Vector2Int(1, 2)),
                P("hiking", "土の付いた登山靴", BagType.Duffel, "登山用品・衣類", 3, 0.7f, new[] { "muddy_boots" }, Clothes, new Vector2Int(3, 5), "靴底に土"),
                P("drone_hobby", "ドローン（問題なし）", BagType.Backpack, "撮影機材・身の回り品", 2, 1f, new[] { "drone" }, Student, new Vector2Int(1, 3), "爆発物と見間違えやすい電子機器"),
                P("honey", "はちみつ", BagType.Suitcase, "衣類・お土産（はちみつ）", 2, 0.9f, new[] { "honey" }, Clothes, new Vector2Int(4, 6), "持ち込める食品（見間違えに注意）"),
                P("medicine", "大量の医薬品", BagType.CarryOn, "常備薬・身の回り品", 3, 0.6f, new[] { "medicine_bulk" }, Business, new Vector2Int(2, 4)),
                P("multi_food", "複数の検疫対象品", BagType.Suitcase, "衣類・お菓子", 4, 0.5f, new[] { "apple", "sausage", "seeds" }, Clothes, new Vector2Int(4, 6), "複数の違反"),
                P("multi_smuggle", "薬物と現金", BagType.Suitcase, "衣類・書類", 4, 0.4f, new[] { "drugs", "cash" }, Clothes, new Vector2Int(5, 7), "複数の違反"),
                P("multi_weapons", "銃器と刃物", BagType.Duffel, "スポーツ用品・工具", 4, 0.35f, new[] { "gun", "ammo", "knife" }, Clothes, new Vector2Int(3, 5), "複数の違反"),
                P("multi_valuables", "高額品と偽ブランド品", BagType.Suitcase, "衣類・お土産", 4, 0.4f, new[] { "goldbar", "luxurywatch", "counterfeit" }, Clothes, new Vector2Int(4, 6), "複数の違反"),
                P("cargo_general", "貨物：衣類・雑貨", BagType.Crate, "衣類・雑貨（輸入貨物）", 3, 0f, new string[0], new[] { "tshirt", "jeans", "sweater", "shoes", "book", "toycar", "headphones", "umbrella" }, new Vector2Int(12, 18)),
                P("cargo_electronics", "貨物：電子機器（問題なし）", BagType.Crate, "電子機器（ドローン・カメラ）", 3, 0f, new[] { "drone", "drone", "drone" }, new[] { "camera", "charger", "smartphone", "laptop" }, new Vector2Int(6, 10), "爆発物と見間違えやすい"),
                P("cargo_fruit", "貨物：果物", BagType.Crate, "加工食品", 3, 0f, new[] { "apple", "apple", "mango", "orange", "orange" }, new[] { "snacks" }, new Vector2Int(6, 10), "品名と中身が違う"),
                P("cargo_meat", "貨物：肉製品", BagType.Crate, "食品（菓子）", 4, 0f, new[] { "sausage", "sausage", "jerky", "jerky" }, new[] { "snacks" }, new Vector2Int(6, 9), "品名と中身が違う"),
                P("cargo_counterfeit", "貨物：偽ブランド品", BagType.Crate, "かばん・雑貨", 4, 0f, new[] { "counterfeit", "counterfeit", "counterfeit", "counterfeit" }, new[] { "tshirt", "shoes" }, new Vector2Int(6, 9)),
                P("cargo_ivory", "貨物：象牙", BagType.Crate, "民芸品（木彫り）", 4, 0f, new[] { "ivory", "ivory" }, new[] { "souvenir" }, new Vector2Int(6, 9)),
                P("cargo_drugs", "貨物：薬物", BagType.Crate, "衣類（輸入貨物）", 5, 0f, new[] { "drugs", "drugs" }, new[] { "tshirt", "jeans", "sweater" }, new Vector2Int(12, 16), "衣類の中に隠されている"),
                P("scissors", "はさみ", BagType.CarryOn, "化粧品・洗面用具", 1, 1f, new[] { "scissors" }, new[] { "cosmetics", "toiletry", "medicine", "tshirt" }, new Vector2Int(2, 4)),
                P("knife", "ナイフ", BagType.Backpack, "日用品・キャンプ用品", 2, 1f, new[] { "knife" }, Student, new Vector2Int(2, 4)),
                P("hammer", "工具", BagType.Backpack, "身の回り品", 2, 0.6f, new[] { "hammer" }, Student, new Vector2Int(1, 3)),
                P("lighter", "引火性の液体", BagType.CarryOn, "化粧品・洗面用具", 2, 0.6f, new[] { "lighterfluid" }, new[] { "cosmetics", "toiletry", "medicine" }, new Vector2Int(2, 4)),
                P("cash", "多額の現金", BagType.CarryOn, "書類・パソコン", 3, 0.7f, new[] { "cash", "laptop" }, Business, new Vector2Int(2, 3), "書類の下に札束"),
                P("gold", "金の延べ棒", BagType.Suitcase, "衣類", 3, 0.6f, new[] { "goldbar", "goldbar" }, Clothes, new Vector2Int(5, 7), "衣類の間に金塊"),
                P("watches", "高級腕時計", BagType.CarryOn, "身の回り品", 3, 0.6f, new[] { "luxurywatch" }, Business, new Vector2Int(2, 4)),
                P("counterfeit", "偽ブランド品", BagType.Suitcase, "衣類・お土産", 3, 0.7f, new[] { "counterfeit", "counterfeit" }, Clothes, new Vector2Int(3, 5)),
                P("passport", "偽造書類", BagType.CarryOn, "書類", 4, 0.4f, new[] { "fakepassport" }, Business, new Vector2Int(3, 5), "書類にまぎれた偽造旅券"),
                P("ivory", "象牙", BagType.Suitcase, "民芸品のお土産", 4, 0.4f, new[] { "ivory" }, Clothes, new Vector2Int(4, 6)),
                P("drugs", "違法薬物", BagType.Suitcase, "衣類・本", 4, 0.5f, new[] { "drugs" }, Clothes, new Vector2Int(7, 9), "衣類の間に隠されている"),
                P("gun", "拳銃", BagType.CarryOn, "仕事の書類・工具", 4, 0.4f, new[] { "gun" }, Business, new Vector2Int(3, 5)),
                P("ammo", "弾薬", BagType.Duffel, "スポーツ用品", 4, 0.4f, new[] { "ammo" }, Clothes, new Vector2Int(3, 5)),
                P("ied", "爆発物の疑い", BagType.Box, "電子部品のサンプル", 5, 0.3f, new[] { "ied" }, new[] { "charger", "smartphone" }, new Vector2Int(1, 2), "電池と配線のつながった塊"),
            };
        }

        /// <summary>アイテムと検査データを作り、catalog に登録する</summary>
        public static void Create(BaggageCatalog catalog)
        {
            EnsureFolder(ItemDir);
            EnsureFolder(TemplateDir);
            var byId = new Dictionary<string, ItemData>();
            foreach (var d in Items())
            {
                string path = $"{ItemDir}/{d.id}.asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemData>();
                    item.id = d.id; item.displayName = d.name; item.description = d.desc; item.category = d.cat; item.defaultRule = d.rule; item.value = d.value;
                    item.shapes = new List<XRayShape>(d.shapes);
                    AssetDatabase.CreateAsset(item, path);
                }
                byId[d.id] = item;
            }
            catalog.items.RemoveAll(x => x == null);
            foreach (var it in byId.Values) if (!catalog.items.Contains(it)) catalog.items.Add(it);
            ApplyLabels(byId);
            // 分類から決まらない処理（重大な物は警備へ、保護対象・生きた動物は専門機関へ）
            var special = new Dictionary<string, Disposition>
            {
                ["drugs"] = Disposition.Security, ["gun"] = Disposition.Security, ["ammo"] = Disposition.Security, ["ied"] = Disposition.Security,
                ["fakepassport"] = Disposition.Security, ["turtle"] = Disposition.Agency, ["ivory"] = Disposition.Agency, ["counterfeit"] = Disposition.Confiscate,
            };
            foreach (var kv in special)
                if (byId.TryGetValue(kv.Key, out var it) && it.undeclaredAction == Disposition.Unset)
                {
                    it.undeclaredAction = kv.Value; it.declaredAction = kv.Value;
                    EditorUtility.SetDirty(it);
                }

            ItemData Get(string id) { if (!byId.TryGetValue(id, out var it)) throw new System.Exception("unknown item " + id); return it; }
            BaggageTemplate MakeTemplate(Tpl t)
            {
                string path = $"{TemplateDir}/{t.id}.asset";
                var tpl = AssetDatabase.LoadAssetAtPath<BaggageTemplate>(path);
                if (tpl != null) return tpl;
                tpl = ScriptableObject.CreateInstance<BaggageTemplate>();
                tpl.id = t.id; tpl.title = t.title; tpl.bagType = t.bag; tpl.declaration = t.decl; tpl.difficulty = t.diff; tpl.weight = t.weight; tpl.feature = t.feature;
                tpl.fillerCount = t.fill;
                foreach (var r in t.req) tpl.requiredItems.Add(Get(r));
                foreach (var p in t.pool) tpl.fillerPool.Add(Get(p));
                AssetDatabase.CreateAsset(tpl, path);
                return tpl;
            }
            catalog.templates.RemoveAll(x => x == null);
            foreach (var t in Templates())
            {
                var tpl = MakeTemplate(t);
                if (!catalog.templates.Contains(tpl)) catalog.templates.Add(tpl);
            }
            // 開披検査で見分けられる日用品・食品を、一般の荷物にも入れる
            void Fill(string tid, params string[] ids)
            {
                var tpl = catalog.FindTemplate(tid);
                if (tpl == null) return;
                bool changed = false;
                foreach (var id in ids) if (byId.TryGetValue(id, out var it) && !tpl.fillerPool.Contains(it)) { tpl.fillerPool.Add(it); changed = true; }
                if (changed) EditorUtility.SetDirty(tpl);
            }
            Fill("tourist", "canned_food", "shampoo", "drink", "magazine", "pouch", "coffee");
            Fill("family_toys", "canned_food", "shampoo", "drink", "pouch");
            Fill("business", "magazine", "pouch", "coffee");
            Fill("student", "drink", "magazine", "pouch");
            Fill("fruit", "shampoo", "drink");
            Fill("drugs", "canned_food", "shampoo", "coffee", "pouch");
            Fill("multi_smuggle", "canned_food", "shampoo", "coffee");
            Fill("cash", "magazine", "pouch");
            Fill("gold", "shampoo", "pouch");
            if (catalog.trayTemplate == null)
                catalog.trayTemplate = MakeTemplate(P("tray", "検査用トレイ", BagType.Tray, "トレイ（身の回りの小物）", 1, 0f, new string[0], new string[0], new Vector2Int(0, 0)));
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>ラベル（架空のブランド・内容・容量）・重さ・隠せる構造を設定する（未設定のときだけ）</summary>
        static void ApplyLabels(Dictionary<string, ItemData> byId)
        {
            var table = new (string id, string brand, string label, int grams, bool container)[]
            {
                ("canned_food", "ROSSO FARM", "トマトの水煮\n内容量 400g", 460, true),
                ("shampoo", "AQUA LEAF", "シャンプー\n500mL", 560, true),
                ("drink", "SUNNY", "オレンジジュース\n500mL", 540, true),
                ("cosmetics", "LUMIÈRE", "化粧水\n150mL", 260, true),
                ("toiletry", "", "洗面用具ポーチ", 380, true),
                ("snacks", "Sweet Harbor", "チョコレート菓子\n12個入り", 300, true),
                ("noodles", "NOODLE KING", "ビーフ味カップ麺\n肉エキス入り", 95, false),
                ("coffee", "Highland Roast", "コーヒー豆（焙煎）\n500g", 520, true),
                ("magazine", "TRAVEL NOW", "旅行雑誌\n12月号", 380, true),
                ("book", "", "単行本", 450, true),
                ("pouch", "", "小物入れ", 220, true),
                ("shoes", "STRIDE", "スニーカー\n26.5cm", 820, true),
                ("laptop", "NOVA BOOK", "ノートパソコン", 1500, true),
                ("camera", "OPTIX", "デジタルカメラ", 520, true),
                ("headphones", "SONIQ", "ヘッドホン", 280, true),
                ("waterbottle", "TRAIL", "ステンレス水筒\n500mL", 640, true),
                ("souvenir", "", "陶器のカップ（箱入り）", 420, true),
                ("charger", "VOLT", "USB充電器・ケーブル", 160, false),
                ("smartphone", "", "スマートフォン", 190, false),
                ("honey", "Golden Bee", "はちみつ\n300g", 420, false),
                ("medicine", "", "常備薬（錠剤）", 40, false),
                ("cheese", "Alpen", "セミハードチーズ", 400, false),
                ("jerky", "Prairie", "ビーフジャーキー", 120, false),
                ("sausage", "Bauer", "スモークソーセージ", 350, false),
                ("documents", "", "書類ファイル", 600, false),
                ("tshirt", "", "", 180, false), ("jeans", "", "", 650, false), ("sweater", "", "", 500, false),
                ("drugs", "", "", 1000, false), ("cash", "", "", 1100, false), ("goldbar", "", "", 1000, false),
                ("fakepassport", "", "", 40, false), ("ledger", "", "", 60, false), ("usb_drive", "", "", 15, false), ("seeds", "", "", 30, false), ("luxurywatch", "", "", 450, false),
            };
            foreach (var (id, brand, label, grams, container) in table)
            {
                if (!byId.TryGetValue(id, out var it)) continue;
                if (it.weight > 0 || !string.IsNullOrEmpty(it.labelText) || it.container) continue;
                it.brand = brand; it.labelText = label; it.weight = grams; it.container = container;
                EditorUtility.SetDirty(it);
            }
        }

        /// <summary>メインストーリーの勤務（ミッション）を作る</summary>
        public static void CreateStory(ProgressConfig pc)
        {
            EnsureFolder(MissionDir);
            var T = PassengerType.Tourist; var B = PassengerType.Business; var F = PassengerType.Family; var U = PassengerType.Unaware; var Mi = PassengerType.Mistaken;
            var S = PassengerType.Smuggler; var St = PassengerType.Student; var Co = PassengerType.Courier; var H = PassengerType.Hurried;
            foreach (var def in StoryCatalog.Missions)
            {
                string path = $"{MissionDir}/{def.Id}.asset";
                var m = AssetDatabase.LoadAssetAtPath<MissionData>(path);
                if (m == null)
                {
                    m = ScriptableObject.CreateInstance<MissionData>();
                    m.id = def.Id; m.title = def.Title; m.description = def.Desc; m.tier = MissionTier.Story; m.order = 100 + def.Index;
                    m.storyChapter = def.Chapter; m.storyIndex = def.Index;
                    m.passengerCount = def.Count; m.timeLimit = def.TimeLimit; m.maxDifficulty = def.Difficulty;
                    m.maxConcurrent = def.Final ? 5 : 4; m.spawnInterval = def.Final ? new Vector2(14f, 22f) : new Vector2(16f, 26f);
                    m.requiredAccuracy = 0.6f; m.maxMissed = 2; m.salary = 3000 + def.Index * 400; m.clearReward = 4000 + def.Index * 1000;
                    m.eventRate = def.Final ? 0f : 0.35f;
                    // 通常の乗客がほとんど（ストーリーに関係する乗客は一部だけ）
                    var weights = new List<(PassengerType, float)> { (T, 3f), (B, 2f), (F, 2f), (U, 1.5f), (Mi, 1f), (St, 1f), (H, 0.8f), (S, 0.6f + 0.15f * def.Chapter) };
                    if (def.Chapter >= 3) weights.Add((Co, 0.5f));
                    foreach (var (t, w) in weights) m.typeWeights.Add(new MissionData.TypeWeight { type = t, weight = w });
                    AssetDatabase.CreateAsset(m, path);
                }
                if (!pc.missions.Contains(m)) pc.missions.Add(m);
            }
            pc.missions.Sort((a, b) => a.order.CompareTo(b.order));
            EditorUtility.SetDirty(pc);
        }

        /// <summary>乗客のタイプ・名前・出発地を作る（既に設定があれば変えない）</summary>
        public static void CreatePassengers(PassengerCatalog pc, BaggageCatalog bc)
        {
            if (pc.types.Count == 0)
            {
                PassengerCatalog.TypeDef T(PassengerType t, Honesty h, float weight, float speed, string[] templates, string[] purposes)
                {
                    var d = new PassengerCatalog.TypeDef { type = t, label = PassengerCatalog.TypeName(t), honesty = h, weight = weight, walkSpeed = speed };
                    foreach (var id in templates) { var tpl = bc.FindTemplate(id); if (tpl != null) d.templates.Add(tpl); }
                    d.purposes.AddRange(purposes);
                    return d;
                }
                pc.types.Add(T(PassengerType.Tourist, Honesty.Honest, 3f, 1.15f, new[] { "tourist", "souvenir", "family_toys", "tourist", "fruit", "citrus" }, new[] { "観光", "観光", "友人を訪ねる" }));
                pc.types.Add(T(PassengerType.Business, Honesty.Honest, 2f, 1.35f, new[] { "business", "business", "student", "cash", "watches" }, new[] { "出張", "会議への出席", "商談" }));
                pc.types.Add(T(PassengerType.Family, Honesty.Honest, 2f, 1.0f, new[] { "family_toys", "tourist", "souvenir", "eggs" }, new[] { "家族旅行", "帰省", "親族を訪ねる" }));
                pc.types.Add(T(PassengerType.Hurried, Honesty.Honest, 1.2f, 1.75f, new[] { "business", "tourist", "scissors", "lighter" }, new[] { "乗り継ぎ", "出張", "帰国" }));
                pc.types.Add(T(PassengerType.Unaware, Honesty.Unaware, 1.5f, 1.1f, new[] { "fruit", "citrus", "meat", "plant", "knife", "scissors", "lighter", "hammer", "seeds", "eggs" }, new[] { "観光", "留学", "友人を訪ねる" }));
                pc.types.Add(T(PassengerType.Mistaken, Honesty.Forgetful, 1f, 1.2f, new[] { "cash", "watches", "fruit", "meat", "gold", "fur" }, new[] { "帰国", "出張", "観光" }));
                pc.types.Add(T(PassengerType.Smuggler, Honesty.Smuggler, 1f, 1.2f, new[] { "drugs", "gun", "ammo", "ied", "counterfeit", "ivory", "gold", "passport", "turtle", "cash" }, new[] { "観光", "出張", "友人を訪ねる" }));
            }
            // 後から追加した検査データを、既存のタイプにも加える
            void Ensure(PassengerType t, params string[] ids)
            {
                var d = pc.Find(t);
                if (d == null) return;
                foreach (var id in ids) { var tpl = bc.FindTemplate(id); if (tpl != null && !d.templates.Contains(tpl)) d.templates.Add(tpl); }
            }
            Ensure(PassengerType.Tourist, "vegetable", "dairy");
            Ensure(PassengerType.Unaware, "vegetable", "dairy", "noodles", "hiking");
            Ensure(PassengerType.Family, "noodles");
            Ensure(PassengerType.Mistaken, "dairy", "multi_valuables", "medicine");
            Ensure(PassengerType.Tourist, "honey", "drone_hobby");
            Ensure(PassengerType.Unaware, "multi_food", "honey");
            Ensure(PassengerType.Smuggler, "multi_smuggle", "multi_weapons");
            // Phase 6 で増えたタイプ
            PassengerCatalog.TypeDef NewType(PassengerType t, Honesty h, float weight, float speed, string[] ids, string[] purposes)
            {
                var d = new PassengerCatalog.TypeDef { type = t, label = PassengerCatalog.TypeName(t), honesty = h, weight = weight, walkSpeed = speed };
                foreach (var id in ids) { var tpl = bc.FindTemplate(id); if (tpl != null) d.templates.Add(tpl); }
                d.purposes.AddRange(purposes);
                return d;
            }
            if (pc.Find(PassengerType.Student) == null)
                pc.types.Add(NewType(PassengerType.Student, Honesty.Honest, 1.2f, 1.25f, new[] { "student", "drone_hobby", "honey", "medicine", "seeds" }, new[] { "留学", "語学研修", "研究のための渡航" }));
            if (pc.Find(PassengerType.Courier) == null)
                pc.types.Add(NewType(PassengerType.Courier, Honesty.Smuggler, 0.8f, 1.2f, new[] { "multi_smuggle", "multi_valuables", "cash", "gold", "drugs", "medicine" }, new[] { "観光", "出張", "知人を訪ねる" }));
            if (pc.names.Count == 0)
                pc.names.AddRange(new[]
                {
                    "佐藤 健", "鈴木 美咲", "高橋 大輔", "田中 結衣", "伊藤 翔", "渡辺 さくら", "山本 拓海", "中村 葵",
                    "John Smith", "Emily Johnson", "Michael Brown", "Sophie Martin", "Lucas Dubois", "Anna Schmidt", "Lukas Müller",
                    "Olivia Wilson", "Liam Taylor", "Chen Wei", "Li Na", "Kim Minjun", "Park Jiyeon", "Nguyen Van An", "Maria Garcia",
                    "Carlos Silva", "Priya Sharma", "Arjun Patel", "Fatima Khan", "Ahmed Hassan", "Isabella Rossi", "Noah Anderson",
                });
            if (pc.origins.Count == 0)
                pc.origins.AddRange(new[]
                {
                    "ロンドン（イギリス）", "パリ（フランス）", "フランクフルト（ドイツ）", "ニューヨーク（アメリカ）", "ロサンゼルス（アメリカ）",
                    "シドニー（オーストラリア）", "ソウル（韓国）", "台北（台湾）", "上海（中国）", "バンコク（タイ）", "シンガポール",
                    "ホノルル（アメリカ）", "マニラ（フィリピン）", "ハノイ（ベトナム）", "ドバイ（UAE）", "サンパウロ（ブラジル）",
                });
            EditorUtility.SetDirty(pc);
        }

        const string MissionDir = "Assets/_Project/Data/Missions";

        /// <summary>ランクとミッションを作る（既にあるアセットは変えない）</summary>
        public static void CreateProgress(ProgressConfig pc)
        {
            if (pc.ranks.Count == 0)
            {
                pc.ranks.Add(new ProgressConfig.Rank { name = "研修生", requiredEvaluation = 0, promotionReward = 0 });
                pc.ranks.Add(new ProgressConfig.Rank { name = "検査員", requiredEvaluation = 500, promotionReward = 5000 });
                pc.ranks.Add(new ProgressConfig.Rank { name = "主任検査員", requiredEvaluation = 1800, promotionReward = 10000 });
                pc.ranks.Add(new ProgressConfig.Rank { name = "検査官", requiredEvaluation = 4000, promotionReward = 20000 });
                pc.ranks.Add(new ProgressConfig.Rank { name = "保安責任者", requiredEvaluation = 8000, promotionReward = 40000 });
            }
            EnsureFolder(MissionDir);
            var T = PassengerType.Tourist; var B = PassengerType.Business; var F = PassengerType.Family; var H = PassengerType.Hurried;
            var U = PassengerType.Unaware; var Mi = PassengerType.Mistaken; var S = PassengerType.Smuggler;
            MissionData M(string id, int order, string title, MissionTier tier, string desc, int count, float limit, int diff, int concurrent, Vector2 interval,
                float acc, int missed, int salary, int reward, int rank, (PassengerType t, float w)[] weights, bool repeatable = false, params string[] prereq)
            {
                string path = $"{MissionDir}/{id}.asset";
                var m = AssetDatabase.LoadAssetAtPath<MissionData>(path);
                if (m != null) return m;
                m = ScriptableObject.CreateInstance<MissionData>();
                m.id = id; m.order = order; m.title = title; m.tier = tier; m.description = desc; m.passengerCount = count; m.timeLimit = limit;
                m.maxDifficulty = diff; m.maxConcurrent = concurrent; m.spawnInterval = interval; m.requiredAccuracy = acc; m.maxMissed = missed;
                m.salary = salary; m.clearReward = reward; m.requiredRank = rank; m.repeatable = repeatable;
                foreach (var w in weights) m.typeWeights.Add(new MissionData.TypeWeight { type = w.t, weight = w.w });
                foreach (var p in prereq) { var pm = AssetDatabase.LoadAssetAtPath<MissionData>($"{MissionDir}/{p}.asset"); if (pm != null) m.prerequisites.Add(pm); }
                AssetDatabase.CreateAsset(m, path);
                return m;
            }
            var list = new List<MissionData>
            {
                M("m01_training", 1, "研修：はじめての勤務", MissionTier.Beginner, "先輩の見守りのもと、初めて乗客を担当します。一般の荷物の検査と、申告内容の照合に慣れましょう。違反の無い乗客を止めないことも大切です。",
                    4, 0f, 1, 3, new Vector2(16f, 24f), 0.5f, 1, 2000, 3000, 0, new[] { (T, 3f), (B, 2f), (F, 2f), (U, 1f) }),
                M("m02_food", 2, "食品の持ち込み確認", MissionTier.Beginner, "旅行シーズンで、果物や肉製品を持ち込む乗客が増えています。申告の有無を確かめ、正しく処理しましょう。",
                    6, 0f, 2, 4, new Vector2(16f, 26f), 0.6f, 1, 2500, 5000, 0, new[] { (T, 3f), (F, 2f), (U, 3f), (B, 1f) }, false, "m01_training"),
                M("m03_declaration", 3, "申告内容の照合", MissionTier.Beginner, "申告書の書き間違いや申告漏れが目立ちます。申告書と荷物の中身を丁寧に見比べましょう。",
                    6, 0f, 3, 4, new Vector2(16f, 26f), 0.6f, 1, 2500, 5000, 0, new[] { (B, 3f), (Mi, 3f), (T, 2f) }, false, "m01_training"),
                M("m09_regular", 4, "通常勤務", MissionTier.Beginner, "いつもの勤務です。何度でも担当でき、報酬を稼げます。荷物の難しさはランクに応じて上がります。",
                    8, 0f, 3, 4, new Vector2(16f, 26f), 0.6f, 2, 3000, 2000, 0, new (PassengerType, float)[0], true, "m01_training"),
                M("m04_counterfeit", 5, "偽ブランド品と未申告品", MissionTier.Intermediate, "偽ブランド品や未申告の高額品の持ち込みが報告されています。X線画像の金具や札束の形に注意しましょう。",
                    8, 600f, 3, 4, new Vector2(15f, 24f), 0.65f, 1, 4000, 9000, 1, new[] { (S, 2f), (Mi, 2f), (B, 2f), (T, 2f) }, false, "m02_food", "m03_declaration"),
                M("m05_wildlife", 6, "動植物の不正持ち込み", MissionTier.Intermediate, "土の付いた植物や生きた動物など、検疫や保護の対象となる物の持ち込みを防ぎます。",
                    8, 600f, 3, 4, new Vector2(15f, 24f), 0.65f, 1, 4000, 9000, 1, new[] { (U, 3f), (S, 2f), (F, 2f), (T, 1f) }, false, "m02_food"),
                M("m06_drugs", 7, "違法薬物の発見", MissionTier.Advanced, "薬物の密輸の情報が入りました。衣類の間に隠された包みを見落とさないようにしましょう。正しい引き継ぎ先も重要です。",
                    10, 720f, 4, 5, new Vector2(14f, 22f), 0.7f, 0, 6000, 15000, 2, new[] { (S, 3f), (T, 2f), (B, 2f), (H, 1f) }, false, "m04_counterfeit"),
                M("m07_dangerous", 8, "重大な危険物への対応", MissionTier.Advanced, "銃器や爆発物の疑いがある物品への対応訓練を兼ねた勤務です。危険物は警備担当者へ確実に引き継ぎましょう。",
                    10, 720f, 5, 5, new Vector2(14f, 22f), 0.7f, 0, 7000, 18000, 2, new[] { (S, 3f), (U, 2f), (H, 2f), (B, 1f) }, false, "m04_counterfeit", "m05_wildlife"),
                M("m10_dog", 9, "探知犬との連携", MissionTier.Advanced, "探知犬チームと連携する勤務です。探知犬の反応は参考情報として活かしつつ、最後は自分の目で確かめましょう。探知犬は万能ではありません。",
                    10, 720f, 4, 5, new Vector2(14f, 22f), 0.7f, 1, 6000, 16000, 2, new[] { (S, 2f), (U, 3f), (T, 2f), (F, 1f) }, false, "m05_wildlife"),
                M("m11_incident", 11, "重大事件の対応", MissionTier.Special, "密輸組織が動いているとの情報が入りました。特別検査の要請と監査が入る緊張した勤務です。複数の違反が絡む荷物にも注意しましょう。",
                    12, 900f, 5, 5, new Vector2(12f, 20f), 0.7f, 1, 9000, 30000, 3, new[] { (S, 3f), (PassengerType.Courier, 2f), (B, 2f), (T, 1f) }, false, "m07_dangerous"),
                M("m12_multi", 12, "複数の違反が関係するケース", MissionTier.Special, "1つの荷物に複数の違反品が入っているケースが続いています。いちばん重い対応を選ぶことが大切です。",
                    10, 720f, 4, 5, new Vector2(14f, 22f), 0.7f, 1, 7000, 20000, 2, new[] { (U, 2f), (S, 2f), (PassengerType.Courier, 2f), (Mi, 2f) }, false, "m06_drugs"),
                M("m13_quarantine", 13, "検疫強化週間", MissionTier.Special, "家畜の伝染病の流行を受けた検疫強化週間です。特別な検査目標：検疫対象品を4件以上、正しく処理しましょう。",
                    10, 720f, 3, 5, new Vector2(14f, 22f), 0.65f, 1, 6000, 15000, 1, new[] { (U, 3f), (T, 2f), (F, 2f), (PassengerType.Student, 1f) }, false, "m05_wildlife"),
                M("m30_cargo", 30, "大型貨物検査", MissionTier.Special, "大型貨物検査エリアで、輸入貨物を検査します。貨物の申告（品名）と中身が合っているか、大型X線ゲートの画像で確かめましょう。",
                    6, 900f, 5, 3, new Vector2(10f, 16f), 0.65f, 1, 8000, 25000, 3, new (PassengerType, float)[0], false, "m07_dangerous"),
                M("m31_cargo_regular", 31, "貨物検査（通常勤務）", MissionTier.Special, "大型貨物検査エリアでの通常勤務です。何度でも担当できます。",
                    5, 0f, 4, 3, new Vector2(10f, 16f), 0.6f, 1, 6000, 3000, 3, new (PassengerType, float)[0], true, "m30_cargo"),
                M("m08_rush", 10, "繁忙日：大量の乗客", MissionTier.Special, "大型連休の初日。多くの乗客が一度に到着します。正確さと速さの両方が求められます。",
                    14, 900f, 4, 6, new Vector2(8f, 14f), 0.7f, 1, 9000, 25000, 3, new (PassengerType, float)[0], false, "m06_drugs"),
            };
            // 後から増えた設定（イベント・目標・貨物）を反映する
            var rates = new Dictionary<string, float> { ["m02_food"] = 0.3f, ["m03_declaration"] = 0.3f, ["m09_regular"] = 0.5f, ["m04_counterfeit"] = 0.5f, ["m05_wildlife"] = 0.5f, ["m06_drugs"] = 0.6f,
                ["m07_dangerous"] = 0.6f, ["m10_dog"] = 0.6f, ["m08_rush"] = 1.0f, ["m11_incident"] = 0.8f, ["m12_multi"] = 0.5f, ["m13_quarantine"] = 0.5f,
                ["m30_cargo"] = 0.3f, ["m31_cargo_regular"] = 0.3f };
            foreach (var m in list)
                if (m.eventRate <= 0f && rates.TryGetValue(m.id, out var rate)) { m.eventRate = rate; EditorUtility.SetDirty(m); }
            var inc = list.Find(x => x.id == "m11_incident");
            if (inc != null && inc.forcedEvents.Count == 0) { inc.forcedEvents.Add(EventType.Intel); inc.forcedEvents.Add(EventType.Audit); inc.forcedEvents.Add(EventType.Suspicious); EditorUtility.SetDirty(inc); }
            var rush = list.Find(x => x.id == "m08_rush");
            if (rush != null && rush.forcedEvents.Count == 0) { rush.forcedEvents.Add(EventType.Congestion); EditorUtility.SetDirty(rush); }
            var q = list.Find(x => x.id == "m13_quarantine");
            if (q != null && !q.useObjective) { q.useObjective = true; q.objectiveCategory = ItemCategory.Quarantine; q.objectiveCount = 4; EditorUtility.SetDirty(q); }
            foreach (var id in new[] { "m30_cargo", "m31_cargo_regular" })
            {
                var c = list.Find(x => x.id == id);
                if (c != null && !c.isCargo) { c.isCargo = true; c.requiredFacility = "cargo_area"; EditorUtility.SetDirty(c); }
            }
            var dogMission = list.Find(x => x.id == "m10_dog");
            if (dogMission != null && string.IsNullOrEmpty(dogMission.requiredStaff)) { dogMission.requiredStaff = "dog"; EditorUtility.SetDirty(dogMission); }
            pc.missions.RemoveAll(x => x == null);
            foreach (var m in list) if (!pc.missions.Contains(m)) pc.missions.Add(m);
            pc.missions.Sort((a, b) => a.order.CompareTo(b.order));
            EditorUtility.SetDirty(pc);
        }

        /// <summary>設備・人員・施設のデータを作る（既に設定があれば変えない）</summary>
        public static void CreateGrowth(GrowthCatalog g)
        {
            CreateGrowthBase(g);
            // 検査機器の補助（X線 Lv2 濃度・陰影分析／Lv3 厚み異常検知／Lv4 AI異常領域マーキング／Lv5 高度画像解析）を説明に加える
            var x = g.FindEquipment("xray");
            if (x != null && x.levelEffects != null && x.levelEffects.Length == 5 && !x.levelEffects[1].Contains("陰影"))
            {
                string[] add = { "基本X線検査", "濃度・陰影分析", "厚み異常検知", "AI異常領域マーキング", "高度画像解析（総合判断の補助）" };
                for (int i = 0; i < 5; i++) x.levelEffects[i] = x.levelEffects[i] + "／" + add[i];
                EditorUtility.SetDirty(g);
            }
        }

        static void CreateGrowthBase(GrowthCatalog g)
        {
            if (g.equipment.Count == 0)
            {
                GrowthCatalog.Equipment E(string id, string name, string desc, int[] costs, string[] fx, string facility = null) =>
                    new GrowthCatalog.Equipment { id = id, name = name, description = desc, upgradeCosts = costs, levelEffects = fx, requiredFacility = facility, facilityGateLevel = facility != null ? 4 : 6 };
                g.equipment.Add(E("xray", "X線検査装置", "画像の鮮明さ・ベルトの速さ・解析支援", new[] { 6000, 14000, 28000, 50000 }, new[]
                {
                    "標準画質／ベルト 0.35m/秒", "画質向上（ざらつき減）／ベルト 0.40m/秒", "高画質／ベルト 0.45m/秒／解析支援：危険物を自動表示",
                    "超高画質／ベルト 0.50m/秒／解析支援：＋密輸・不正品", "最高画質／ベルト 0.55m/秒／解析支援：すべての違反品",
                }, "analysis_room"));
                g.equipment.Add(E("monitor", "検査モニター", "拡大率・表示モード・分析情報", new[] { 4000, 10000, 20000, 36000 }, new[]
                {
                    "最大2.5倍／表示モード2種（カラー・白黒）", "最大3倍／表示モード4種（＋有機物・無機物）", "最大4倍／表示モード6種（＋反転・高透過）",
                    "最大5倍／写っている物の数を表示", "最大6倍／材質の割合を表示",
                }, "analysis_room"));
                g.equipment.Add(E("secondary", "二次検査室", "開ける時間・検査用設備", new[] { 4000, 9000, 18000, 30000 }, new[]
                {
                    "荷物を開ける時間 2.5秒", "開ける時間 1.8秒", "開ける時間 1.4秒／成分検査キット（薬物・爆発物）", "開ける時間 1.0秒／成分検査キット", "開ける時間 0.7秒／成分検査キット／申告との自動照合",
                }));
                g.equipment.Add(E("lane", "検査レーン", "荷物の処理速度・同時に対応できる乗客", new[] { 5000, 12000, 24000, 40000 }, new[]
                {
                    "標準", "ベルト +0.05m/秒", "ベルト +0.10m/秒／同時に来る乗客 +1", "ベルト +0.15m/秒／同時に来る乗客 +1", "ベルト +0.20m/秒／同時に来る乗客 +2",
                }));
            }
            if (g.staff.Count == 0)
            {
                GrowthCatalog.Staff S(string id, StaffKind k, string name, string desc, int cost, int wage, string facility) =>
                    new GrowthCatalog.Staff { id = id, kind = k, name = name, description = desc, hireCost = cost, wage = wage, requiredFacility = facility };
                g.staff.Add(S("inspector", StaffKind.Inspector, "一般検査員", "第2検査レーンがあれば、乗客の一部をそちらで担当します（正確さはレベルで上がる）。", 8000, 1200, "staffroom"));
                g.staff.Add(S("specialist", StaffKind.Specialist, "専門検査員", "専門分野（危険物・密輸品・検疫）の疑いを、X線検査の後に助言します。外れることもあります。", 10000, 1500, "staffroom"));
                g.staff.Add(S("guard", StaffKind.Guard, "警備員", "落ち着かない様子の乗客に気づくことがあります。警備への引き継ぎが正しければ加点。", 6000, 900, "staffroom"));
                g.staff.Add(S("quarantine", StaffKind.Quarantine, "検疫担当者", "検疫対象（果物・肉・植物・動物）の疑いを、X線検査の後に助言します。", 8000, 1100, "quarantine_room"));
                g.staff.Add(S("dog", StaffKind.Dog, "警察犬とハンドラー", "列に並ぶ乗客の荷物をかぎ、薬物・爆発物・食品などに反応します（万能ではない）。体力が減ると休憩します。", 18000, 1500, "kennel"));
            }
            if (g.facilities.Count == 0)
            {
                GrowthCatalog.Facility F(string id, string name, string desc, int cost, int rank) => new GrowthCatalog.Facility { id = id, name = name, description = desc, cost = cost, requiredRank = rank };
                g.facilities.Add(F("staffroom", "スタッフルーム", "人員（一般検査員・専門検査員・警備員）を雇えるようになります。", 12000, 0));
                g.facilities.Add(F("lane2", "第2検査レーン", "閉鎖中のレーンを開放します。一般検査員が乗客の一部を担当します。", 40000, 1));
                g.facilities.Add(F("quarantine_room", "検疫検査室", "検疫担当者を雇えるようになります。", 25000, 1));
                g.facilities.Add(F("kennel", "犬舎（探知犬ユニット）", "警察犬とハンドラーを迎えられるようになります。", 20000, 1));
                g.facilities.Add(F("analysis_room", "情報分析室", "X線検査装置・検査モニターを Lv4 以上に強化できるようになります。", 35000, 2));
            }
            if (g.FindFacility("maintenance_room") == null)
                g.facilities.Add(new GrowthCatalog.Facility { id = "maintenance_room", name = "設備管理室", description = "設備の故障が起きにくくなり、故障したときも早く直せます。", cost = 30000, requiredRank = 2 });
            if (g.FindFacility("cargo_area") == null)
                g.facilities.Add(new GrowthCatalog.Facility { id = "cargo_area", name = "大型貨物検査エリア", description = "大型X線ゲートで輸入貨物を検査できるようになります（貨物検査のミッションが解放）。", cost = 60000, requiredRank = 3 });
            EditorUtility.SetDirty(g);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
