using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AirportSecurity
{
    /// <summary>
    /// 荷物の見た目を組み立てる（荷物の底面の中心が原点、長さ＝Z、幅＝X、高さ＝Y）。
    /// 角の丸い外装（MeshKit）に、ファスナー・角の保護材・持ち手・車輪・名札などを付ける。小さな部品は影を落とさない（軽く）。
    /// </summary>
    public static class BagVisuals
    {
        public static List<Renderer> Build(Transform root, BaggageInstance bag, BaggageCatalog cat, System.Random rng)
        {
            var list = new List<Renderer>();
            var s = bag.SizeCm / 100f;
            float L = s.x, W = s.y, H = s.z;
            Material body = cat != null && cat.bagColors != null && cat.bagColors.Length > 0 ? cat.bagColors[rng.Next(cat.bagColors.Length)] : null;
            Material metal = cat != null ? cat.metal : null, dark = cat != null ? cat.darkPlastic : null;
            if (body != null) MaterialKit.SetBase(body);

            Renderer Add(GameObject go, string n, Vector3 pos, Vector3 scale, Material m, Vector3 rot, bool shadow)
            {
                go.name = n;
                go.transform.SetParent(root, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.Euler(rot);
                go.transform.localScale = scale;
                var r = go.GetComponent<Renderer>();
                if (m != null) r.sharedMaterial = m;
                if (!shadow) r.shadowCastingMode = ShadowCastingMode.Off;
                list.Add(r);
                return r;
            }
            Renderer P(PrimitiveType t, string n, Vector3 pos, Vector3 scale, Material m, Vector3 rot = default, bool shadow = false)
            {
                var go = GameObject.CreatePrimitive(t);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                return Add(go, n, pos, scale, m, rot, shadow);
            }
            Renderer RB(string n, Vector3 pos, Vector3 size, float radius, Material m, bool shadow = false, Vector3 rot = default)
            {
                var go = new GameObject();
                go.AddComponent<MeshFilter>().sharedMesh = MeshKit.RoundedBox(size, radius);
                go.AddComponent<MeshRenderer>();
                return Add(go, n, pos, Vector3.one, m, rot, shadow);
            }
            var C = PrimitiveType.Cube; var Y = PrimitiveType.Cylinder;
            switch (bag.BagType)
            {
                case BagType.Suitcase:
                case BagType.CarryOn:
                    {
                        float rad = Mathf.Min(0.035f, W * 0.12f);
                        RB("Body", new Vector3(0, H / 2, 0), new Vector3(W, H * 0.96f, L), rad, body, true);
                        // ファスナーの帯（上下の殻の合わせ目）
                        RB("Seam", new Vector3(0, H * 0.45f, 0), new Vector3(W + 0.006f, 0.014f, L + 0.006f), rad, dark);
                        // 上の殻の溝（縦のリブ）
                        for (int i = -1; i <= 1; i++)
                            RB("Rib", new Vector3(W * 0.28f * i, H * 0.98f + 0.001f, 0), new Vector3(0.018f, 0.006f, L * 0.86f), 0.003f, dark);
                        // 角の保護材
                        foreach (var x in new[] { -1f, 1f })
                            foreach (var z in new[] { -1f, 1f })
                                RB("Corner", new Vector3(x * (W / 2 - 0.022f), H / 2, z * (L / 2 - 0.022f)), new Vector3(0.05f, H * 0.98f, 0.05f), 0.018f, dark);
                        // 持ち手（上面）と側面の持ち手
                        RB("Handle", new Vector3(0, H * 0.98f + 0.014f, -L * 0.18f), new Vector3(0.14f, 0.022f, 0.032f), 0.01f, dark);
                        foreach (var z in new[] { -0.07f, 0.07f })
                            RB("HandleMount", new Vector3(z, H * 0.98f + 0.004f, -L * 0.18f), new Vector3(0.03f, 0.012f, 0.04f), 0.005f, dark);
                        RB("SideHandle", new Vector3(W / 2 + 0.012f, H / 2, -L * 0.05f), new Vector3(0.022f, 0.026f, 0.13f), 0.01f, dark);
                        // 伸縮ハンドルの収納部と車輪（+Z 側の端）
                        RB("TrolleyCap", new Vector3(0, H * 0.5f, L / 2 + 0.006f), new Vector3(W * 0.62f, H * 0.42f, 0.016f), 0.006f, metal);
                        RB("TrolleyGrip", new Vector3(0, H * 0.5f, L / 2 + 0.02f), new Vector3(W * 0.42f, 0.024f, 0.024f), 0.01f, dark);
                        foreach (var x in new[] { -W / 2 + 0.04f, W / 2 - 0.04f })
                            foreach (var y in new[] { 0.035f, H - 0.035f })
                            {
                                RB("WheelHousing", new Vector3(x, y, L / 2 + 0.008f), new Vector3(0.05f, 0.05f, 0.022f), 0.01f, dark);
                                P(Y, "Wheel", new Vector3(x, y, L / 2 + 0.03f), new Vector3(0.045f, 0.01f, 0.045f), dark, new Vector3(0, 0, 90));
                            }
                        // 名札（持ち手に下げた紙のタグ）
                        if (rng.NextDouble() < 0.6)
                            RB("Tag", new Vector3(0.05f, H * 0.98f + 0.003f, -L * 0.18f - 0.06f), new Vector3(0.05f, 0.003f, 0.08f), 0.004f, cat != null ? cat.labelPaper : null, false, new Vector3(0, 20, 0));
                        break;
                    }
                case BagType.Backpack:
                    {
                        RB("Body", new Vector3(0, H * 0.45f, 0), new Vector3(W, H * 0.9f, L), Mathf.Min(0.05f, W * 0.2f), body, true);
                        RB("Pocket", new Vector3(0, H * 0.92f, -L * 0.1f), new Vector3(W * 0.72f, H * 0.2f, L * 0.48f), 0.03f, body, true);
                        RB("PocketZip", new Vector3(0, H * 1.02f, -L * 0.1f), new Vector3(W * 0.6f, 0.006f, 0.012f), 0.002f, dark);
                        RB("Zip", new Vector3(0, H * 0.9f, L * 0.2f), new Vector3(W * 0.85f, 0.006f, 0.012f), 0.002f, dark);
                        RB("Puller", new Vector3(W * 0.3f, H * 0.91f, L * 0.2f + 0.02f), new Vector3(0.012f, 0.004f, 0.03f), 0.002f, metal);
                        RB("StrapL", new Vector3(-W * 0.25f, 0.012f, 0), new Vector3(0.055f, 0.022f, L * 0.88f), 0.01f, dark);
                        RB("StrapR", new Vector3(W * 0.25f, 0.012f, 0), new Vector3(0.055f, 0.022f, L * 0.88f), 0.01f, dark);
                        RB("TopHandle", new Vector3(0, H * 0.45f, L / 2 + 0.01f), new Vector3(0.1f, 0.02f, 0.02f), 0.008f, dark);
                        RB("SidePocketL", new Vector3(-W / 2 - 0.012f, H * 0.3f, 0), new Vector3(0.03f, H * 0.4f, L * 0.4f), 0.012f, body);
                        RB("SidePocketR", new Vector3(W / 2 + 0.012f, H * 0.3f, 0), new Vector3(0.03f, H * 0.4f, L * 0.4f), 0.012f, body);
                        break;
                    }
                case BagType.Duffel:
                    P(Y, "Body", new Vector3(0, H / 2, 0), new Vector3(W, L / 2, H), body, new Vector3(90, 0, 0), true);
                    RB("Base", new Vector3(0, H * 0.18f, 0), new Vector3(W * 0.9f, H * 0.36f, L * 0.98f), 0.03f, body, true);
                    P(Y, "EndCapA", new Vector3(0, H / 2, L / 2), new Vector3(W * 1.02f, 0.008f, H * 1.02f), dark, new Vector3(90, 0, 0));
                    P(Y, "EndCapB", new Vector3(0, H / 2, -L / 2), new Vector3(W * 1.02f, 0.008f, H * 1.02f), dark, new Vector3(90, 0, 0));
                    RB("Zip", new Vector3(0, H + 0.002f, 0), new Vector3(0.014f, 0.006f, L * 0.85f), 0.003f, metal);
                    RB("HandleA", new Vector3(-0.05f, H + 0.03f, 0), new Vector3(0.022f, 0.05f, 0.26f), 0.01f, dark);
                    RB("HandleB", new Vector3(0.05f, H + 0.03f, 0), new Vector3(0.022f, 0.05f, 0.26f), 0.01f, dark);
                    RB("Wrap", new Vector3(0, H + 0.045f, 0), new Vector3(0.13f, 0.02f, 0.12f), 0.009f, dark);
                    break;
                case BagType.Crate:
                    {
                        var wood = cat != null ? cat.cardboard : null;
                        RB("Body", new Vector3(0, H / 2, 0), new Vector3(W, H, L), 0.006f, wood, true);
                        for (int i = 0; i < 4; i++) RB("Slat", new Vector3(0, H * (0.15f + i * 0.23f), L / 2 + 0.006f), new Vector3(W, 0.08f, 0.012f), 0.003f, dark);
                        foreach (var x in new[] { -1f, 1f })
                            foreach (var z in new[] { -1f, 1f })
                                RB("Post", new Vector3(x * (W / 2 - 0.03f), H / 2, z * (L / 2 + 0.004f)), new Vector3(0.06f, H, 0.012f), 0.003f, dark);
                        RB("BandA", new Vector3(0, H + 0.004f, -L / 4), new Vector3(W + 0.01f, 0.008f, 0.06f), 0.002f, metal);
                        RB("BandB", new Vector3(0, H + 0.004f, L / 4), new Vector3(W + 0.01f, 0.008f, 0.06f), 0.002f, metal);
                        RB("Label", new Vector3(W * 0.2f, H + 0.005f, 0), new Vector3(0.25f, 0.003f, 0.18f), 0.002f, cat != null ? cat.labelPaper : null);
                        break;
                    }
                case BagType.Box:
                    var box = cat != null ? cat.cardboard : null;
                    RB("Body", new Vector3(0, H / 2, 0), new Vector3(W, H, L), 0.004f, box, true);
                    RB("FlapSeam", new Vector3(0, H + 0.0005f, 0), new Vector3(0.004f, 0.002f, L - 0.01f), 0.001f, dark);
                    RB("Tape", new Vector3(0, H + 0.001f, 0), new Vector3(0.05f, 0.003f, L + 0.004f), 0.001f, cat != null ? cat.tape : null);
                    RB("TapeEndA", new Vector3(0, H - 0.04f, L / 2 + 0.002f), new Vector3(0.05f, 0.08f, 0.003f), 0.001f, cat != null ? cat.tape : null);
                    RB("TapeEndB", new Vector3(0, H - 0.04f, -L / 2 - 0.002f), new Vector3(0.05f, 0.08f, 0.003f), 0.001f, cat != null ? cat.tape : null);
                    RB("Label", new Vector3(W * 0.2f, H + 0.002f, -L * 0.2f), new Vector3(0.1f, 0.002f, 0.07f), 0.001f, cat != null ? cat.labelPaper : null);
                    break;
            }
            return list;
        }
    }
}
