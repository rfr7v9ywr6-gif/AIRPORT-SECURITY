using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 旅券の顔写真。乗客の見た目の番号（写真の番号）から、離れた場所に人物を作って顔を写す。
    /// 本人と違う番号なら別人の顔になる（なりすましの確認に使う）。
    /// </summary>
    public class PortraitStage : MonoBehaviour
    {
        public const int Layer = 29;
        static readonly Vector3 Origin = new Vector3(-400f, 0f, 400f);

        Camera cam;
        GameObject person;
        int shownSeed = int.MinValue;
        public RenderTexture Texture { get; private set; }

        public static PortraitStage Create(Transform parent)
        {
            var go = new GameObject("PortraitStage");
            go.transform.SetParent(parent, false);
            return go.AddComponent<PortraitStage>();
        }

        void Awake()
        {
            Texture = new RenderTexture(240, 300, 16) { name = "Portrait", antiAliasing = 2 };
            var cg = new GameObject("PortraitCamera");
            cg.transform.SetParent(transform, false);
            cg.transform.position = Origin + new Vector3(0, 1.62f, 0.95f);
            cg.transform.rotation = Quaternion.LookRotation(new Vector3(0, -0.05f, -1f));
            cam = cg.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.86f, 0.9f, 0.95f);
            cam.fieldOfView = 17f;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 5f;
            cam.targetTexture = Texture;
            cam.enabled = false;
            var l = new GameObject("PortraitLight").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.position = Origin + new Vector3(0.4f, 1.9f, 1.2f);
            l.type = LightType.Point; l.range = 4f; l.intensity = 2.2f; l.cullingMask = 1 << Layer;
        }

        void OnDestroy() { if (Texture != null) Texture.Release(); }

        /// <summary>写真の番号の顔を写す</summary>
        public void Show(int seed)
        {
            cam.enabled = true;
            if (seed == shownSeed && person != null) return;
            if (person != null) Destroy(person);
            shownSeed = seed;
            var cat = PassengerManager.Instance != null ? PassengerManager.Instance.Catalog : null;
            if (cat == null) return;
            person = new GameObject("PortraitPerson");
            person.transform.SetParent(transform, false);
            person.transform.position = Origin;
            person.transform.rotation = Quaternion.Euler(0, 0, 0);
            var body = person.AddComponent<PassengerBody>();
            body.Build(cat, seed);
            body.Animate(0f, 0f);
            foreach (var t in person.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            // 顔の高さに合わせる（体格で頭の高さが変わる）
            float top = 0f;
            foreach (var r in person.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            cam.transform.position = new Vector3(Origin.x, top - 0.17f, Origin.z + 0.95f);
        }

        public void Hide() { if (cam != null) cam.enabled = false; }
    }
}
