using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AirportSecurity
{
    /// <summary>乗客の様子（改善指示 6）：普通・急いでいる・検査を嫌がる・荷物を心配する・落ち着きがない（不審）</summary>
    public enum PassengerMood { Calm, Hurried, Reluctant, Worried, Suspicious }

    /// <summary>
    /// 人物の見た目と動き。体格（身長・肩幅・おなか）、顔（目・眉・鼻・口・耳・眼鏡・ひげ）、髪型（短髪・長髪・まとめ髪・
    /// ポニーテール・坊主・帽子）、服装（半袖・長袖・上着・コート・スカート・短パン）を乱数で組み合わせる。見た目はタイプと関係させない。
    /// 関節（肩・肘・股・膝・首）を持ち、歩く・待つ・荷物を差し出す・話す動きを付ける。
    /// </summary>
    public class PassengerBody : MonoBehaviour
    {
        Transform rig, legL, legR, kneeL, kneeR, armL, armR, elbowL, elbowR, torso, head;
        float phase, idle, reach, talk, speedSmooth;
        Vector3 torsoScale, rigBase;
        readonly List<Renderer> clothing = new List<Renderer>();
        readonly List<GameObject> outer = new List<GameObject>();
        /// <summary>荷物を置く・受け取る、話す動き（0〜1 にだんだん近づける）</summary>
        public bool Reaching { get; set; }
        /// <summary>乗客ごとの様子（待っている間のしぐさ・話し方）</summary>
        public PassengerMood Mood { get; set; }
        float reactTimer; bool reactHappy;
        /// <summary>判定の後の反応（安心してうなずく／肩を落とす）を数秒見せる</summary>
        public void React(bool happy) { reactHappy = happy; reactTimer = 4f; }
        public bool Talking { get; set; }
        /// <summary>椅子に座っている（別室）</summary>
        public bool Sitting { get; set; }
        float sit;
        public Renderer[] Renderers { get; private set; }

        static readonly Color[] SkinTones = { C(0.98f, 0.84f, 0.72f), C(0.93f, 0.76f, 0.62f), C(0.85f, 0.66f, 0.5f), C(0.72f, 0.52f, 0.38f), C(0.55f, 0.38f, 0.27f), C(0.4f, 0.27f, 0.19f) };
        static readonly Color[] HairColors = { C(0.05f, 0.04f, 0.04f), C(0.16f, 0.1f, 0.06f), C(0.3f, 0.19f, 0.1f), C(0.55f, 0.38f, 0.2f), C(0.78f, 0.65f, 0.42f), C(0.62f, 0.62f, 0.62f), C(0.9f, 0.9f, 0.88f), C(0.5f, 0.15f, 0.1f) };
        static readonly Color[] ClothColors =
        {
            C(0.9f, 0.9f, 0.9f), C(0.12f, 0.12f, 0.14f), C(0.2f, 0.28f, 0.5f), C(0.55f, 0.15f, 0.15f), C(0.2f, 0.42f, 0.3f), C(0.8f, 0.68f, 0.45f),
            C(0.45f, 0.45f, 0.48f), C(0.85f, 0.5f, 0.2f), C(0.5f, 0.3f, 0.55f), C(0.35f, 0.6f, 0.8f), C(0.9f, 0.75f, 0.2f), C(0.95f, 0.6f, 0.65f), C(0.3f, 0.22f, 0.15f),
        };
        static readonly Color[] PantsColors = { C(0.2f, 0.28f, 0.45f), C(0.1f, 0.1f, 0.12f), C(0.6f, 0.52f, 0.38f), C(0.35f, 0.35f, 0.38f), C(0.28f, 0.33f, 0.24f), C(0.75f, 0.75f, 0.72f) };
        static Color C(float r, float g, float b) => new Color(r, g, b);

        public void Build(PassengerCatalog cat, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            T Pick<T>(T[] a) => a[rng.Next(a.Length)];
            if (cat != null && cat.skins != null && cat.skins.Length > 0) MaterialKit.SetBase(cat.skins[0]);
            Color Vary(Color c) => new Color(Mathf.Clamp01(c.r + (R() - 0.5f) * 0.08f), Mathf.Clamp01(c.g + (R() - 0.5f) * 0.08f), Mathf.Clamp01(c.b + (R() - 0.5f) * 0.08f));
            var skin = MaterialKit.Get(Pick(SkinTones), 0.35f);
            var hairMat = MaterialKit.Get(Pick(HairColors), 0.45f);
            var top = MaterialKit.Get(Vary(Pick(ClothColors)), 0.15f);
            var jacketMat = MaterialKit.Get(Vary(Pick(ClothColors)), 0.2f);
            var pants = MaterialKit.Get(Vary(Pick(PantsColors)), 0.1f);
            var shoes = MaterialKit.Get(R() < 0.5f ? C(0.08f, 0.08f, 0.09f) : R() < 0.5f ? C(0.92f, 0.92f, 0.9f) : C(0.35f, 0.22f, 0.12f), 0.45f);
            var dark = MaterialKit.Get(C(0.06f, 0.05f, 0.05f), 0.6f);
            var soleMat = MaterialKit.Get(C(0.88f, 0.86f, 0.82f), 0.3f);
            var lips = MaterialKit.Get(C(0.62f, 0.32f, 0.3f), 0.4f);
            var eyeWhite = MaterialKit.Get(C(0.95f, 0.94f, 0.92f), 0.7f);
            var iris = MaterialKit.Get(R() < 0.6f ? C(0.12f, 0.07f, 0.04f) : R() < 0.5f ? C(0.2f, 0.35f, 0.55f) : C(0.25f, 0.35f, 0.2f), 0.8f);
            float h = 0.9f + R() * 0.2f;          // 身長
            float w = 0.88f + R() * 0.3f;          // 肩幅・体の太さ
            float belly = R() < 0.25f ? 0.2f + R() * 0.3f : 0f;
            int sleeve = rng.Next(3);              // 0＝半袖、1＝長袖、2＝上着（長袖）
            bool coat = sleeve == 2 && R() < 0.4f;
            bool skirt = R() < 0.18f, shorts = !skirt && R() < 0.15f;
            int hairStyle = rng.Next(7);           // 0 短髪 1 長髪 2 まとめ髪 3 ポニーテール 4 坊主 5 帽子 6 くせ毛
            bool glasses = R() < 0.3f, beard = R() < 0.18f, mustache = !beard && R() < 0.12f;

            rig = new GameObject("Rig").transform; rig.SetParent(transform, false);
            Transform Pivot(string n, Transform parent, Vector3 pos) { var t = new GameObject(n).transform; t.SetParent(parent, false); t.localPosition = pos; return t; }
            Transform Part(PrimitiveType t, string n, Transform parent, Vector3 pos, Vector3 scale, Material m, bool shadow = true, Vector3 rot = default)
            {
                var go = GameObject.CreatePrimitive(t);
                go.name = n;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = Quaternion.Euler(rot);
                var r = go.GetComponent<Renderer>();
                if (m != null) r.sharedMaterial = m;
                if (!shadow) r.shadowCastingMode = ShadowCastingMode.Off;
                return go.transform;
            }
            Transform Cloth(PrimitiveType t, string n, Transform parent, Vector3 pos, Vector3 scale, Material m, bool shadow = true)
            {
                var tr = Part(t, n, parent, pos, scale, m, shadow);
                clothing.Add(tr.GetComponent<Renderer>());
                return tr;
            }

            // 脚（股 → 膝）
            float hip = 0.86f * h, thigh = 0.42f * h, shin = 0.42f * h;
            var legMat = skirt || shorts ? skin : pants;
            legL = Pivot("LegL", rig, new Vector3(-0.09f * w, hip, 0)); legR = Pivot("LegR", rig, new Vector3(0.09f * w, hip, 0));
            foreach (var (leg, side) in new[] { (legL, 0), (legR, 1) })
            {
                Cloth(PrimitiveType.Capsule, "Leg", leg, new Vector3(0, -thigh / 2, 0), new Vector3(0.15f * w, thigh / 2 + 0.04f, 0.15f * w), skirt ? skin : pants);
                var knee = Pivot("Knee", leg, new Vector3(0, -thigh, 0));
                var shinT = Part(PrimitiveType.Capsule, "Shin", knee, new Vector3(0, -shin / 2, 0), new Vector3(0.12f * w, shin / 2 + 0.03f, 0.12f * w), legMat);
                if (!(skirt || shorts)) clothing.Add(shinT.GetComponent<Renderer>());
                MeshKit.Part(knee, "Shoe", MeshKit.RoundedBox(new Vector3(0.11f * w, 0.075f, 0.26f), 0.03f, 2), shoes, new Vector3(0, -shin - 0.008f, 0.045f), Quaternion.identity);
                MeshKit.Part(knee, "Sole", MeshKit.RoundedBox(new Vector3(0.115f * w, 0.018f, 0.265f), 0.008f, 1), soleMat, new Vector3(0, -shin - 0.045f, 0.045f), Quaternion.identity);
                if (side == 0) kneeL = knee; else kneeR = knee;
            }
            if (skirt) outer.Add(Cloth(PrimitiveType.Cylinder, "Skirt", rig, new Vector3(0, hip - 0.14f * h, 0), new Vector3(0.36f * w, 0.17f * h, 0.29f * w), pants).gameObject);
            if (shorts) foreach (var leg in new[] { legL, legR }) Cloth(PrimitiveType.Capsule, "Shorts", leg, new Vector3(0, -0.12f * h, 0), new Vector3(0.17f * w, 0.14f * h, 0.17f * w), pants);

            // 胴体（おなかの出具合）・首・頭
            torso = Cloth(PrimitiveType.Capsule, "Torso", rig, new Vector3(0, 1.17f * h, 0.01f * belly), new Vector3(0.36f * w, 0.36f * h, (0.24f + belly * 0.12f) * w), top);
            if (sleeve == 2)
            {
                // 上着：胴体を包む1枚の身ごろ（腕と見間違えないよう、胴体からはみ出さない）＋前の開き（中のシャツ）とえり
                float jd = (0.255f + belly * 0.12f) * w, jy = (coat ? 1.06f : 1.16f) * h, jh = (coat ? 0.43f : 0.34f) * h;
                outer.Add(Cloth(PrimitiveType.Capsule, "Jacket", rig, new Vector3(0, jy, 0.01f * belly), new Vector3(0.385f * w, jh, jd), jacketMat).gameObject);
                float front = jd / 2f + 0.004f;
                outer.Add(Cloth(PrimitiveType.Cube, "JacketOpening", rig, new Vector3(0, 1.22f * h, front - 0.012f), new Vector3(0.075f * w, 0.2f * h, 0.03f), top, false).gameObject);
                foreach (var x in new[] { -1f, 1f })
                    outer.Add(Part(PrimitiveType.Cube, "Lapel", rig, new Vector3(x * 0.05f * w, 1.3f * h, front - 0.004f), new Vector3(0.05f * w, 0.12f * h, 0.012f), jacketMat, false, new Vector3(0, 0, x * 18f)).gameObject);
                for (int bi = 0; bi < (coat ? 3 : 2); bi++)
                    outer.Add(Part(PrimitiveType.Sphere, "Button", rig, new Vector3(0.05f * w, (1.12f - bi * 0.08f) * h, front + 0.002f), new Vector3(0.018f, 0.018f, 0.008f), dark, false).gameObject);
            }
            else
            {
                // えり（シャツ）
                Part(PrimitiveType.Cube, "Collar", rig, new Vector3(0, 1.43f * h, (0.07f + belly * 0.03f) * w), new Vector3(0.13f, 0.03f, 0.05f), top, false);
            }
            // ベルト（ズボンのとき）
            if (!skirt) Part(PrimitiveType.Cylinder, "Belt", rig, new Vector3(0, hip + 0.03f * h, 0.01f * belly), new Vector3(0.33f * w, 0.018f, (0.23f + belly * 0.1f) * w), dark, false);
            Part(PrimitiveType.Cylinder, "Neck", rig, new Vector3(0, 1.48f * h, 0), new Vector3(0.09f, 0.05f, 0.09f), skin);
            head = Pivot("HeadPivot", rig, new Vector3(0, 1.52f * h, 0));
            var hd = Part(PrimitiveType.Sphere, "Head", head, new Vector3(0, 0.11f, 0), new Vector3(0.2f, 0.24f, 0.22f), skin);
            // 顔（前＝+Z）
            float eyeY = 0.125f, faceZ = 0.1f;
            foreach (var x in new[] { -0.042f, 0.042f })
            {
                Part(PrimitiveType.Sphere, "EyeWhite", head, new Vector3(x, eyeY, faceZ - 0.002f), new Vector3(0.03f, 0.021f, 0.012f), eyeWhite, false);
                Part(PrimitiveType.Sphere, "Eye", head, new Vector3(x, eyeY - 0.001f, faceZ + 0.003f), new Vector3(0.016f, 0.017f, 0.008f), iris, false);
                Part(PrimitiveType.Sphere, "EyeShine", head, new Vector3(x + 0.004f, eyeY + 0.004f, faceZ + 0.007f), new Vector3(0.004f, 0.004f, 0.002f), eyeWhite, false);
                Part(PrimitiveType.Cube, "Brow", head, new Vector3(x, eyeY + 0.03f, faceZ + 0.002f), new Vector3(0.04f, 0.008f, 0.01f), hairMat, false, new Vector3(0, 0, x > 0 ? -6 - R() * 8 : 6 + R() * 8));
                Part(PrimitiveType.Sphere, "Ear", head, new Vector3(x * 2.45f, 0.11f, 0), new Vector3(0.025f, 0.055f, 0.04f), skin, false);
            }
            Part(PrimitiveType.Capsule, "Nose", head, new Vector3(0, 0.1f, faceZ + 0.012f), new Vector3(0.026f, 0.025f, 0.03f), skin, false);
            Part(PrimitiveType.Cube, "Mouth", head, new Vector3(0, 0.058f, faceZ - 0.004f), new Vector3(0.05f, 0.009f, 0.01f), lips, false);
            if (glasses)
            {
                var frame = MaterialKit.Get(R() < 0.5f ? C(0.05f, 0.05f, 0.05f) : C(0.6f, 0.45f, 0.2f), 0.7f, 0.5f);
                foreach (var x in new[] { -0.042f, 0.042f })
                    Part(PrimitiveType.Cylinder, "Glasses", head, new Vector3(x, eyeY, faceZ + 0.014f), new Vector3(0.045f, 0.003f, 0.04f), frame, false, new Vector3(90, 0, 0));
                Part(PrimitiveType.Cube, "GlassesBridge", head, new Vector3(0, eyeY + 0.005f, faceZ + 0.016f), new Vector3(0.03f, 0.005f, 0.005f), frame, false);
            }
            if (beard) Part(PrimitiveType.Sphere, "Beard", head, new Vector3(0, 0.045f, 0.06f), new Vector3(0.17f, 0.11f, 0.12f), hairMat, false);
            if (mustache) Part(PrimitiveType.Cube, "Mustache", head, new Vector3(0, 0.076f, faceZ + 0.004f), new Vector3(0.06f, 0.012f, 0.014f), hairMat, false);
            // 髪型
            switch (hairStyle)
            {
                case 0: Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.17f, -0.015f), new Vector3(0.215f, 0.16f, 0.23f), hairMat); break;
                case 1:
                    Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.165f, -0.02f), new Vector3(0.225f, 0.18f, 0.235f), hairMat);
                    Part(PrimitiveType.Cube, "HairLong", head, new Vector3(0, 0.02f, -0.07f), new Vector3(0.21f, 0.26f, 0.08f), hairMat);
                    break;
                case 2:
                    Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.17f, -0.015f), new Vector3(0.215f, 0.16f, 0.23f), hairMat);
                    Part(PrimitiveType.Sphere, "Bun", head, new Vector3(0, 0.24f, -0.09f), new Vector3(0.09f, 0.09f, 0.09f), hairMat);
                    break;
                case 3:
                    Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.17f, -0.015f), new Vector3(0.215f, 0.16f, 0.23f), hairMat);
                    Part(PrimitiveType.Capsule, "Ponytail", head, new Vector3(0, 0.08f, -0.13f), new Vector3(0.05f, 0.09f, 0.05f), hairMat, true, new Vector3(-15, 0, 0));
                    break;
                case 4: Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.15f, -0.01f), new Vector3(0.205f, 0.2f, 0.225f), hairMat, false); break;
                case 5:
                    {
                        var hatMat = MaterialKit.Get(Vary(Pick(ClothColors)), 0.2f);
                        outer.Add(Part(PrimitiveType.Sphere, "Hat", head, new Vector3(0, 0.19f, -0.005f), new Vector3(0.22f, 0.14f, 0.235f), hatMat).gameObject);
                        outer.Add(Part(PrimitiveType.Cube, "Brim", head, new Vector3(0, 0.185f, 0.12f), new Vector3(0.17f, 0.01f, 0.1f), hatMat, false, new Vector3(-8, 0, 0)).gameObject);
                        break;
                    }
                default:
                    Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.18f, -0.01f), new Vector3(0.24f, 0.19f, 0.25f), hairMat);
                    break;
            }
            // 腕（肩 → 肘）
            float upper = 0.29f * h, fore = 0.27f * h;
            armL = Pivot("ArmL", rig, new Vector3(-0.23f * w - belly * 0.02f, 1.42f * h, 0)); armR = Pivot("ArmR", rig, new Vector3(0.23f * w + belly * 0.02f, 1.42f * h, 0));
            var sleeveMat = sleeve == 2 ? jacketMat : top;
            foreach (var (arm, side) in new[] { (armL, 0), (armR, 1) })
            {
                Cloth(PrimitiveType.Capsule, "Arm", arm, new Vector3(0, -upper / 2, 0), new Vector3(0.105f, upper / 2 + 0.03f, 0.105f), sleeveMat);
                var elbow = Pivot("Elbow", arm, new Vector3(0, -upper, 0));
                var f = Part(PrimitiveType.Capsule, "Forearm", elbow, new Vector3(0, -fore / 2, 0), new Vector3(0.085f, fore / 2 + 0.02f, 0.085f), sleeve == 0 ? skin : sleeveMat);
                if (sleeve != 0) clothing.Add(f.GetComponent<Renderer>());
                Part(PrimitiveType.Capsule, "Hand", elbow, new Vector3(0, -fore - 0.035f, 0.004f), new Vector3(0.062f, 0.05f, 0.04f), skin, false);
                Part(PrimitiveType.Capsule, "Thumb", elbow, new Vector3(side == 0 ? 0.024f : -0.024f, -fore - 0.02f, 0.022f), new Vector3(0.022f, 0.025f, 0.022f), skin, false, new Vector3(30, 0, side == 0 ? -30 : 30));
                if (side == 0) elbowL = elbow; else elbowR = elbow;
            }
            if (R() < 0.25f) Part(PrimitiveType.Cylinder, "Watch", elbowL, new Vector3(0, -fore + 0.02f, 0), new Vector3(0.075f, 0.01f, 0.075f), dark, false);
            Renderers = GetComponentsInChildren<Renderer>();
            torsoScale = torso.localScale;
            rigBase = rig.localPosition;
            idle = R() * 6f;
        }

        /// <summary>制服を着せる（職員）：上着・帽子・スカートは外す</summary>
        public void SetUniform(Material m)
        {
            if (m == null) return;
            foreach (var g in outer) if (g != null) g.SetActive(false);
            foreach (var r in clothing) if (r != null) r.sharedMaterial = m;
            Renderers = GetComponentsInChildren<Renderer>();
        }

        /// <summary>歩く速さ（m/秒）に合わせて動かす。止まっているときは待機の動き</summary>
        public void Animate(float speed, float dt)
        {
            if (legL == null) return;
            speedSmooth = Mathf.MoveTowards(speedSmooth, speed, dt * 6f);
            float k = Mathf.Clamp01(speedSmooth / 1.2f);
            phase += speedSmooth * dt * 5.5f;
            idle += dt;
            reach = Mathf.MoveTowards(reach, Reaching ? 1f : 0f, dt * 3f);
            talk = Mathf.MoveTowards(talk, Talking ? 1f : 0f, dt * 3f);
            sit = Mathf.MoveTowards(sit, Sitting ? 1f : 0f, dt * 3f);
            if (sit > 0f) k *= 1f - sit;
            float sin = Mathf.Sin(phase);
            // 脚：股を振り、前へ出す脚は膝を曲げる
            float a = sin * 28f * k;
            legL.localRotation = Quaternion.Euler(a, 0, 0);
            legR.localRotation = Quaternion.Euler(-a, 0, 0);
            kneeL.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(phase - 1.3f)) * 50f * k + 3f, 0, 0);
            kneeR.localRotation = Quaternion.Euler(Mathf.Max(0f, -Mathf.Sin(phase - 1.3f)) * 50f * k + 3f, 0, 0);
            // 体：歩くと上下に弾み、止まると重心をゆっくり左右に移す
            float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.025f * k;
            float sway = (1f - k) * Mathf.Sin(idle * 0.7f) * 0.012f;
            rig.localPosition = rigBase + new Vector3(sway, bob - 0.012f * k, 0);
            if (sit > 0f)
            {
                // 座る：股を前へ 90°、膝を 90° 曲げて腰を椅子の高さまで下げる
                float hipY = legL.localPosition.y;
                rig.localPosition += new Vector3(0, -(hipY - 0.47f) * sit, -0.12f * sit);
                legL.localRotation = Quaternion.Euler(-88f * sit, 0, -3f * sit);
                legR.localRotation = Quaternion.Euler(-88f * sit, 0, 3f * sit);
                kneeL.localRotation = Quaternion.Euler(88f * sit, 0, 0);
                kneeR.localRotation = Quaternion.Euler(88f * sit, 0, 0);
            }
            rig.localRotation = Quaternion.Euler(4f * k + 6f * reach, sin * 4f * k, (1f - k) * Mathf.Sin(idle * 0.7f) * 1.2f);
            // 腕：歩くと振る、荷物を差し出すときは前へ伸ばす、話すときは身ぶり
            float gesture = Mathf.Sin(idle * 3.1f) * 14f * talk;
            armL.localRotation = Quaternion.Euler(-a * 0.8f - 70f * reach - 20f * talk + gesture, 0, -4f);
            armR.localRotation = Quaternion.Euler(a * 0.8f - 70f * reach - 10f * talk - gesture, 0, 4f);
            float elbowWalk = 12f + 18f * k;
            elbowL.localRotation = Quaternion.Euler(-(elbowWalk + Mathf.Max(0f, -sin) * 20f * k) * (1f - reach) - 10f * reach - 55f * talk, 0, 0);
            elbowR.localRotation = Quaternion.Euler(-(elbowWalk + Mathf.Max(0f, sin) * 20f * k) * (1f - reach) - 10f * reach - 35f * talk - Mathf.Max(0f, gesture), 0, 0);
            // 頭：待っている間はときどき周りを見る、話すときはうなずく
            float look = (1f - k) * (1f - talk) * Mathf.Sin(idle * 0.35f) * Mathf.Sin(idle * 0.13f) * 35f;
            float nod = talk * Mathf.Sin(idle * 2.2f) * 4f + reach * 15f;
            head.localRotation = Quaternion.Euler(nod, look, 0);
            // 様子ごとのしぐさ（止まっているとき）
            float still = (1f - k) * (1f - sit);
            reactTimer = Mathf.Max(0f, reactTimer - dt);
            float rt = Mathf.Clamp01(reactTimer / 1.5f);
            switch (Mood)
            {
                case PassengerMood.Hurried: // 足踏みと、ときどき腕時計を見る
                    legL.localRotation *= Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(idle * 9f)) * 10f * still * (1f - talk), 0, 0);
                    if (Mathf.Repeat(idle, 7f) < 1.4f) { armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-75f, 25f, -10f), still); head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(28f, -18f, 0), still); }
                    break;
                case PassengerMood.Reluctant: // 腕を組んで少しのけぞる
                    armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-55f, 0, 35f), still * (1f - reach));
                    armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(-55f, 0, -35f), still * (1f - reach));
                    elbowL.localRotation = Quaternion.Slerp(elbowL.localRotation, Quaternion.Euler(-95f, 0, 0), still * (1f - reach));
                    elbowR.localRotation = Quaternion.Slerp(elbowR.localRotation, Quaternion.Euler(-95f, 0, 0), still * (1f - reach));
                    rig.localRotation *= Quaternion.Euler(-4f * still, 0, 0);
                    break;
                case PassengerMood.Worried: // 荷物（X線装置）の方を何度も気にする
                    if (Mathf.Repeat(idle, 5f) < 2.2f) head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(18f, -55f, 0), still * (1f - talk));
                    break;
                case PassengerMood.Suspicious: // 落ち着きなく周りを見回し、話すときは目をそらす
                    head.localRotation *= Quaternion.Euler(0, Mathf.Sin(idle * 2.7f) * 30f * still * (1f - talk) + talk * (18f + Mathf.Sin(idle * 1.3f) * 10f), 0);
                    rig.localPosition += new Vector3(Mathf.Sin(idle * 2.1f) * 0.012f * still, 0, 0);
                    break;
            }
            if (reactTimer > 0f)
            {
                // 安心：うなずく／不満・落胆：うつむいて肩を落とす
                if (reactHappy) head.localRotation *= Quaternion.Euler(Mathf.Sin(idle * 6f) * 10f * rt, 0, 0);
                else { head.localRotation *= Quaternion.Euler(22f * rt, 0, 0); rig.localRotation *= Quaternion.Euler(7f * rt, 0, 0); }
            }
            // 呼吸
            float breathe = speedSmooth < 0.05f ? Mathf.Sin(idle * 1.6f) * 0.012f : 0f;
            torso.localScale = torsoScale + new Vector3(0, breathe, breathe * 0.5f);
        }
    }
}
