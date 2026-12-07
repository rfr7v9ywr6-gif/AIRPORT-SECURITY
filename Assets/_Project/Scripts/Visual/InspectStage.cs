using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 二次検査の3D表示。検査場から離れた場所に台を置き、専用カメラで RenderTexture に描く（開いているときだけ描画）。
    /// 荷物の本体と蓋を分けて作り、蓋を開閉する。中身は X線と同じデータ（ItemModels）から作る。
    /// 全体表示：ドラッグで荷物の周りを回る、ホイールで拡大、クリックでアイテムを選ぶ。
    /// 詳細表示：選んだアイテムを手前の台に取り出し、ドラッグで回転、ホイールで拡大。
    /// </summary>
    public class InspectStage : MonoBehaviour
    {
        /// <summary>3D表示専用のレイヤー（検査場のカメラには写さない）</summary>
        public const int Layer = 30;
        static readonly Vector3 Origin = new Vector3(400f, 0f, 400f);

        Camera cam;
        Transform stageRoot, bagRoot, lid, contentsRoot, detailRoot;
        Light key, fill;
        readonly List<Transform> items = new List<Transform>();
        readonly List<Vector3> itemHome = new List<Vector3>();
        BaggageInstance bag;
        float open, openTarget;
        float yaw = 235f, pitch = 48f, distance = 1.6f, detailYaw, detailPitch = 20f, detailZoom = 1f;
        Vector3 bagSize;
        int selected = -1;

        public RenderTexture Texture { get; private set; }
        public bool Detail { get; private set; }
        /// <summary>蓋の開き具合（0＝閉、1＝開）</summary>
        public float Openness => open;
        public int ItemCount => items.Count;
        public int Selected => selected;

        public static InspectStage Create(Transform parent)
        {
            var go = new GameObject("InspectStage");
            go.transform.SetParent(parent, false);
            return go.AddComponent<InspectStage>();
        }

        void Awake()
        {
            Texture = new RenderTexture(1024, 704, 24) { name = "InspectView", antiAliasing = 2 };
            stageRoot = new GameObject("Stage").transform;
            stageRoot.position = Origin;
            var camGo = new GameObject("InspectCamera");
            camGo.transform.SetParent(stageRoot, false);
            cam = camGo.AddComponent<Camera>();
            cam.targetTexture = Texture;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.13f, 0.17f);
            cam.fieldOfView = 38f; cam.nearClipPlane = 0.02f; cam.farClipPlane = 10f;
            cam.enabled = false;
            // 検査台の天板と照明（検査室の明るい照明を想定）
            var table = MeshKit.Prim(stageRoot, "Table", PrimitiveType.Cube, MaterialKit.Get(new Color(0.75f, 0.77f, 0.8f), 0.55f, 0.6f), new Vector3(0, -0.02f, 0), new Vector3(2.4f, 0.04f, 1.8f));
            var mat = MaterialKit.Get(new Color(0.22f, 0.36f, 0.3f), 0.15f);
            MeshKit.Prim(stageRoot, "Mat", PrimitiveType.Cube, mat, new Vector3(0, 0.001f, 0), new Vector3(1.3f, 0.002f, 1.2f));
            key = new GameObject("Key").AddComponent<Light>();
            key.transform.SetParent(stageRoot, false);
            key.type = LightType.Spot; key.spotAngle = 70f; key.range = 6f; key.intensity = 9f; key.shadows = LightShadows.Soft;
            key.transform.localPosition = new Vector3(0.6f, 1.9f, -0.7f); key.transform.LookAt(stageRoot.position);
            fill = new GameObject("Fill").AddComponent<Light>();
            fill.transform.SetParent(stageRoot, false);
            fill.type = LightType.Point; fill.range = 4f; fill.intensity = 1.6f; fill.color = new Color(0.8f, 0.88f, 1f);
            fill.transform.localPosition = new Vector3(-0.9f, 1.0f, 0.8f);
            key.cullingMask = fill.cullingMask = 1 << Layer;
            SetLayer(stageRoot);
            stageRoot.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Texture != null) Texture.Release();
            if (stageRoot != null) Destroy(stageRoot.gameObject);
        }

        static void SetLayer(Transform t) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = Layer; }

        // ---------- 荷物を並べる ----------

        /// <summary>荷物を台に置く（蓋は閉じた状態から）。body は検査場の荷物の本体の材質（同じ色にする）</summary>
        public void Show(BaggageInstance data, Material body, bool alreadyOpen)
        {
            Hide();
            bag = data;
            lastBody = body;
            stageRoot.gameObject.SetActive(true);
            cam.enabled = true;
            bagRoot = new GameObject("Bag").transform;
            bagRoot.SetParent(stageRoot, false);
            var s = data.SizeCm / 100f;
            bagSize = new Vector3(s.y, s.z, s.x);
            float W = bagSize.x, H = bagSize.y, L = bagSize.z;
            var shell = body != null ? body : MaterialKit.Get(new Color(0.2f, 0.25f, 0.35f), 0.4f);
            var lining = MaterialKit.Get(data.BagType == BagType.Box || data.BagType == BagType.Crate ? new Color(0.62f, 0.5f, 0.36f) : new Color(0.16f, 0.17f, 0.22f), 0.05f);
            var trim = MaterialKit.Get(new Color(0.12f, 0.12f, 0.13f), 0.4f);
            float wall = Mathf.Clamp(Mathf.Min(W, L) * 0.04f, 0.008f, 0.02f);
            float baseH = data.BagType == BagType.Suitcase || data.BagType == BagType.CarryOn ? H * 0.62f : H * 0.85f;
            float lidH = H - baseH;
            float rad = data.BagType == BagType.Box || data.BagType == BagType.Crate ? 0.004f : Mathf.Min(0.04f, Mathf.Min(W, L) * 0.12f);
            // 本体：底と4つの壁（中が見えるように中空）
            var b = new GameObject("Base").transform; b.SetParent(bagRoot, false);
            MeshKit.Part(b, "Bottom", MeshKit.RoundedBox(new Vector3(W, wall, L), rad * 0.5f), shell, new Vector3(0, wall / 2, 0), Quaternion.identity);
            MeshKit.Part(b, "WallL", MeshKit.RoundedBox(new Vector3(wall, baseH, L), wall * 0.45f), shell, new Vector3(-W / 2 + wall / 2, baseH / 2, 0), Quaternion.identity);
            MeshKit.Part(b, "WallR", MeshKit.RoundedBox(new Vector3(wall, baseH, L), wall * 0.45f), shell, new Vector3(W / 2 - wall / 2, baseH / 2, 0), Quaternion.identity);
            MeshKit.Part(b, "WallF", MeshKit.RoundedBox(new Vector3(W, baseH, wall), wall * 0.45f), shell, new Vector3(0, baseH / 2, L / 2 - wall / 2), Quaternion.identity);
            MeshKit.Part(b, "WallB", MeshKit.RoundedBox(new Vector3(W, baseH, wall), wall * 0.45f), shell, new Vector3(0, baseH / 2, -L / 2 + wall / 2), Quaternion.identity);
            MeshKit.Prim(b, "Lining", PrimitiveType.Cube, lining, new Vector3(0, wall + 0.001f, 0), new Vector3(W - wall * 2, 0.002f, L - wall * 2));
            // ファスナー（縁に沿った帯。中は空ける）
            MeshKit.Prim(b, "Zip", PrimitiveType.Cube, trim, new Vector3(-W / 2 + wall / 2, baseH - 0.004f, 0), new Vector3(wall + 0.004f, 0.008f, L + 0.004f));
            MeshKit.Prim(b, "Zip", PrimitiveType.Cube, trim, new Vector3(W / 2 - wall / 2, baseH - 0.004f, 0), new Vector3(wall + 0.004f, 0.008f, L + 0.004f));
            MeshKit.Prim(b, "Zip", PrimitiveType.Cube, trim, new Vector3(0, baseH - 0.004f, L / 2 - wall / 2), new Vector3(W + 0.004f, 0.008f, wall + 0.004f));
            MeshKit.Prim(b, "Zip", PrimitiveType.Cube, trim, new Vector3(0, baseH - 0.004f, -L / 2 + wall / 2), new Vector3(W + 0.004f, 0.008f, wall + 0.004f));
            // 蓋：背面（−X 側）の縁を軸に開く
            var hinge = new GameObject("LidHinge").transform; hinge.SetParent(bagRoot, false);
            hinge.localPosition = new Vector3(-W / 2, baseH, 0);
            lid = hinge;
            var lidMesh = MeshKit.RoundedBox(new Vector3(W, Mathf.Max(lidH, 0.02f), L), rad);
            MeshKit.Part(hinge, "Lid", lidMesh, shell, new Vector3(W / 2, Mathf.Max(lidH, 0.02f) / 2, 0), Quaternion.identity);
            MeshKit.Prim(hinge, "LidLining", PrimitiveType.Cube, lining, new Vector3(W / 2, -0.001f, 0), new Vector3(W - wall * 2, 0.002f, L - wall * 2));
            if (data.BagType == BagType.Suitcase || data.BagType == BagType.CarryOn)
            {
                MeshKit.Prim(hinge, "Strap", PrimitiveType.Cube, MaterialKit.Get(new Color(0.3f, 0.3f, 0.32f), 0.1f), new Vector3(W / 2, -0.004f, 0), new Vector3(0.04f, 0.004f, L * 0.8f));
                MeshKit.Prim(b, "Handle", PrimitiveType.Cube, trim, new Vector3(W / 2 + 0.012f, baseH * 0.6f, 0), new Vector3(0.02f, 0.025f, 0.16f));
            }
            // 中身（X線画像と同じ配置）
            contentsRoot = new GameObject("Contents").transform; contentsRoot.SetParent(bagRoot, false);
            items.Clear(); itemHome.Clear();
            foreach (var t in ItemModels.BuildContents(data, contentsRoot, wall + 0.002f)) { items.Add(t); itemHome.Add(t.localPosition); }
            detailRoot = new GameObject("Detail").transform; detailRoot.SetParent(stageRoot, false);
            // 詳細表示は荷物から離れた所（背景に荷物が写らない向き）で見せる
            detailRoot.localPosition = new Vector3(0, 0.35f, 5f);
            var dl = new GameObject("DetailLight").AddComponent<Light>();
            dl.transform.SetParent(detailRoot, false);
            dl.transform.localPosition = new Vector3(0.5f, 0.7f, -0.7f);
            dl.type = LightType.Point; dl.range = 3f; dl.intensity = 3f;
            var dl2 = new GameObject("DetailRim").AddComponent<Light>();
            dl2.transform.SetParent(detailRoot, false);
            dl2.transform.localPosition = new Vector3(-0.6f, 0.3f, 0.6f);
            dl2.type = LightType.Point; dl2.range = 3f; dl2.intensity = 1.5f; dl2.color = new Color(0.75f, 0.85f, 1f);
            SetLayer(bagRoot); SetLayer(detailRoot);
            foreach (var r in bagRoot.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            open = openTarget = alreadyOpen ? 1f : 0f;
            selected = -1; Detail = false;
            distance = Mathf.Clamp(Mathf.Max(L, W) * 1.9f + 0.4f, 0.9f, 3.2f);
            yaw = 235f; pitch = 58f;
            ApplyLid();
        }

        Material lastBody;

        /// <summary>中身が変わった（隠された物を見つけた）ときに作り直す。視点はそのまま</summary>
        public void Rebuild()
        {
            if (bag == null) return;
            float y = yaw, p = pitch, d = distance; int sel = selected;
            Show(bag, lastBody, true);
            yaw = y; pitch = p; distance = d;
            Select(sel);
        }

        public void Hide()
        {
            if (bagRoot != null) Destroy(bagRoot.gameObject);
            if (detailRoot != null) Destroy(detailRoot.gameObject);
            bagRoot = null; detailRoot = null; bag = null;
            items.Clear(); itemHome.Clear();
            if (cam != null) cam.enabled = false;
            if (stageRoot != null) stageRoot.gameObject.SetActive(false);
        }

        /// <summary>蓋を開ける・閉める（アニメーションで動く）</summary>
        public void SetOpen(bool on) => openTarget = on ? 1f : 0f;
        /// <summary>開き具合を直接決める（開ける時間の進み具合に合わせる）</summary>
        public void SetOpenAmount(float v) { openTarget = Mathf.Clamp01(v); }

        void ApplyLid()
        {
            if (lid == null) return;
            // 開けるときはまずファスナー（少し）→ 大きく開く（蓋は後ろへ倒れて立つ）
            float e = open < 0.15f ? open / 0.15f * 0.05f : 0.05f + Mathf.SmoothStep(0f, 1f, (open - 0.15f) / 0.85f) * 0.95f;
            lid.localRotation = Quaternion.Euler(0, 0, e * 108f);
            if (contentsRoot != null) contentsRoot.gameObject.SetActive(open > 0.05f);
        }

        // ---------- 選択・詳細 ----------

        public void Select(int index)
        {
            if (index == selected) return;
            selected = index;
            if (Detail) ShowDetail(true);
        }

        /// <summary>詳細表示：選んだアイテムを取り出して大きく見る</summary>
        public void ShowDetail(bool on)
        {
            if (bag == null) return;
            Detail = on && selected >= 0 && selected < items.Count && open > 0.9f;
            foreach (Transform c in detailRoot) if (c.GetComponent<Light>() == null) Destroy(c.gameObject);
            for (int i = 0; i < items.Count; i++) items[i].gameObject.SetActive(bag.IsVisible(i) && !(Detail && i == selected));
            if (!Detail) return;
            var holder = new GameObject("Turntable").transform;
            holder.SetParent(detailRoot, false);
            var model = new GameObject("Model").transform; model.SetParent(holder, false);
            ItemModels.Build(bag.Items[selected].item, model);
            // 中心に置く
            var bounds = new Bounds(holder.position, Vector3.zero); bool first = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) { if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds); }
            model.position -= bounds.center - holder.position;
            float size = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            detailZoom = Mathf.Clamp(0.35f / Mathf.Max(0.03f, size), 0.6f, 6f);
            holder.localScale = Vector3.one * detailZoom;
            detailYaw = 30f; detailPitch = 35f;
            SetLayer(detailRoot);
        }

        /// <summary>ドラッグ（ピクセル）：全体表示は視点を回す、詳細表示はアイテムを回す</summary>
        public void Drag(Vector2 d)
        {
            if (Detail) { detailYaw -= d.x * 0.5f; detailPitch = Mathf.Clamp(detailPitch + d.y * 0.5f, -85f, 85f); }
            else { yaw += d.x * 0.3f; pitch = Mathf.Clamp(pitch - d.y * 0.25f, 12f, 85f); }
        }

        public void Zoom(float wheel)
        {
            if (Detail) detailZoom = Mathf.Clamp(detailZoom * (1f + wheel * 0.1f), 0.3f, 8f);
            else distance = Mathf.Clamp(distance * (1f - wheel * 0.08f), 0.5f, 3.5f);
        }

        /// <summary>表示上の位置（0〜1）にあるアイテムの番号（無ければ −1）</summary>
        public int Pick(Vector2 uv)
        {
            if (bag == null || Detail || open < 0.5f) return -1;
            var ray = cam.ViewportPointToRay(new Vector3(uv.x, uv.y, 0));
            int best = -1; float bestDist = float.MaxValue;
            for (int i = 0; i < items.Count; i++)
                foreach (var r in items[i].GetComponentsInChildren<Renderer>())
                    if (r.bounds.IntersectRay(ray, out float dist) && dist < bestDist)
                    {
                        // 箱の当たりは大きめなので、上に積まれている物（手前）を優先
                        bestDist = dist; best = i;
                    }
            return best;
        }

        void LateUpdate()
        {
            if (bag == null) return;
            float dt = Time.unscaledDeltaTime;
            open = Mathf.MoveTowards(open, openTarget, dt * 1.4f);
            ApplyLid();
            // 選んだアイテムは少し持ち上げ、ゆっくり揺らす
            for (int i = 0; i < items.Count; i++)
            {
                float lift = i == selected && !Detail ? 0.14f + Mathf.Sin(Time.unscaledTime * 3f) * 0.008f : 0f;
                var target = itemHome[i] + Vector3.up * lift;
                items[i].localPosition = Vector3.Lerp(items[i].localPosition, target, dt * 10f);
            }
            var turn = detailRoot != null ? detailRoot.Find("Turntable") : null;
            if (Detail && turn != null)
            {
                var t = turn;
                t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(detailPitch, detailYaw, 0), dt * 12f);
                t.localScale = Vector3.Lerp(t.localScale, Vector3.one * detailZoom, dt * 10f);
            }
            // カメラ
            Vector3 focus = Detail ? detailRoot.position : stageRoot.position + Vector3.up * bagSize.y * 0.4f;
            float dist = Detail ? 0.9f : distance;
            float p = Detail ? 15f : pitch, y = Detail ? 0f : yaw;
            var rot = Quaternion.Euler(p, y, 0);
            var want = focus - rot * Vector3.forward * dist;
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, Mathf.Min(1f, dt * 8f));
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, Mathf.Min(1f, dt * 8f));
            // 詳細表示の間は荷物を暗くしない（照明はそのまま）
        }

        /// <summary>すぐにカメラを所定の位置へ（最初の表示で飛ばないように）</summary>
        public void SnapCamera()
        {
            var focus = stageRoot.position + Vector3.up * bagSize.y * 0.4f;
            var rot = Quaternion.Euler(pitch, yaw, 0);
            cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * distance, rot);
        }
    }
}
