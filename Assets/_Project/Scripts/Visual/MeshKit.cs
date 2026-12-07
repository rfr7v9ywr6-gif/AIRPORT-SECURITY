using System.Collections.Generic;
using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// 手続き的に作る形（角の丸い箱・くさび形・中が空いた箱）。同じ形はキャッシュして使い回す（メモリ・描画を軽く）。
    /// </summary>
    public static class MeshKit
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        /// <summary>角の丸い箱（size は m、radius は角の丸み m）。原点は箱の中心</summary>
        public static Mesh RoundedBox(Vector3 size, float radius, int seg = 3)
        {
            radius = Mathf.Min(radius, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.49f);
            string key = $"rb{size.x:0.###},{size.y:0.###},{size.z:0.###},{radius:0.###},{seg}";
            if (cache.TryGetValue(key, out var m)) return m;
            // 立方体を細かく分割した格子を作り、内側の箱に向けて押し出して角を丸める
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector3 half = size / 2f, inner = half - Vector3.one * radius;
            int n = seg * 2 + 1;
            float[] Coords(float h)
            {
                var c = new float[n + 1];
                for (int k = 0; k <= seg; k++) { c[k] = -h + radius * k / seg; c[n - k] = h - radius * k / seg; }
                return c;
            }
            float Abs(Vector3 axis) => Mathf.Abs(Vector3.Dot(half, axis));
            void Face(Vector3 normal, Vector3 u, Vector3 v)
            {
                int start = verts.Count;
                float hn = Abs(normal); var cu = Coords(Abs(u)); var cv = Coords(Abs(v));
                for (int j = 0; j <= n; j++)
                    for (int i = 0; i <= n; i++)
                    {
                        var p = normal * hn + u * cu[i] + v * cv[j];
                        var c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        var d = p - c;
                        var nn = d.sqrMagnitude > 1e-10f ? d.normalized : normal;
                        verts.Add(c + nn * radius); normals.Add(nn); uvs.Add(new Vector2((float)i / n, (float)j / n));
                    }
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        int k = start + j * (n + 1) + i;
                        tris.Add(k); tris.Add(k + n + 1); tris.Add(k + 1);
                        tris.Add(k + 1); tris.Add(k + n + 1); tris.Add(k + n + 2);
                    }
            }
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);
            Face(Vector3.forward, Vector3.right, Vector3.down);
            Face(Vector3.back, Vector3.right, Vector3.up);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);
            m = new Mesh { name = key };
            m.SetVertices(verts); m.SetNormals(normals); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        /// <summary>くさび形（刃物の刃）：底辺が -X 側、先端が +X 側。size は m（X＝長さ、Y＝厚み、Z＝幅）</summary>
        public static Mesh Wedge(Vector3 size)
        {
            string key = $"wd{size.x:0.###},{size.y:0.###},{size.z:0.###}";
            if (cache.TryGetValue(key, out var m)) return m;
            float hx = size.x / 2, hy = size.y / 2, hz = size.z / 2;
            var a = new Vector3(-hx, 0, -hz); var b = new Vector3(-hx, 0, hz); var c = new Vector3(hx, 0, 0);
            var up = Vector3.up * hy; var dn = Vector3.down * hy;
            var v = new List<Vector3>(); var t = new List<int>();
            void Tri(Vector3 p, Vector3 q, Vector3 r) { int s = v.Count; v.Add(p); v.Add(q); v.Add(r); t.Add(s); t.Add(s + 1); t.Add(s + 2); }
            void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s) { Tri(p, q, r); Tri(p, r, s); }
            Tri(a + up, b + up, c + up); Tri(a + dn, c + dn, b + dn);
            Quad(a + dn, b + dn, b + up, a + up); Quad(b + dn, c + dn, c + up, b + up); Quad(c + dn, a + dn, a + up, c + up);
            m = new Mesh { name = key };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        /// <summary>メッシュの部品を作る（当たり判定なし）</summary>
        public static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot;
            go.transform.localScale = scale ?? Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>基本形の部品（当たり判定なし）</summary>
        public static Transform Prim(Transform parent, string name, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.transform.localRotation = rot ?? Quaternion.identity;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }
    }

    /// <summary>色だけ違う材質を作って使い回す（元の材質＝シーンで使っている URP Lit を複製）</summary>
    public static class MaterialKit
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Material baseLit;

        public static void SetBase(Material m) { if (m != null && baseLit == null) baseLit = m; }

        public static Material Get(Color color, float smooth = 0.3f, float metal = 0f, Color? emission = null)
        {
            string key = $"{ColorUtility.ToHtmlStringRGB(color)}_{smooth:0.00}_{metal:0.00}_{(emission.HasValue ? ColorUtility.ToHtmlStringRGB(emission.Value) : "")}";
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            if (baseLit == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                baseLit = new Material(sh);
            }
            m = new Material(baseLit) { name = "Kit_" + key };
            m.SetColor("_BaseColor", color); m.color = color;
            m.SetTexture("_BaseMap", null);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            cache[key] = m;
            return m;
        }
    }
}
