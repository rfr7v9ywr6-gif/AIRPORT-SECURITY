using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AirportSecurity.Graphics.EditorTools
{
    /// <summary>
    /// 追加した無料アセット（Fab）を URP で使える形に整える（GRAPHICS QUALITY IMPROVEMENT・PHASE 4）。
    /// ・テクスチャの読み込み設定（最大サイズ・法線マップ・色空間）
    /// ・URP Lit マテリアルを作る（Metallic と Roughness から URP 用のマスク画像を作る）
    /// ・実寸に合わせたプレハブを Assets/Graphics/Prefabs に作る（シーンには置かない）
    /// 既存のシーン・プレハブ・マテリアル・スクリプトには触れない。何度実行しても同じ結果になる。
    /// メニュー：AIRPORT SECURITY / Graphics / Setup Imported Assets
    /// </summary>
    public static class GraphicsAssetSetup
    {
        const string Root = "Assets/Graphics";
        const int MaxTexture = 1024; // M3・メモリ 8GB を考えて 1024 に抑える

        /// <summary>1 つのテクスチャセット（マテリアル 1 つ分）。channel は R=0 G=1 B=2 A=3</summary>
        class TexSet
        {
            public string Name, Base, Normal, Metal, Rough, AO, Opacity;
            public int MetalCh = 0, RoughCh = 0, AOCh = 0;
            public float Metallic = 0f, Smoothness = 0.5f; // マップがないときの値
            public bool Cutout;
            public string MatchMaterial; // FBX 内のマテリアル名にこの文字が含まれていたら使う（null = すべて）
        }

        class Recipe
        {
            public string Name, Folder, Model, Category;
            public float TargetHeight = -1f, TargetWidth = -1f; // どちらかに合わせて拡大縮小（メートル）
            public List<TexSet> Sets = new List<TexSet>();
        }

        static List<Recipe> Recipes()
        {
            string F(string a) => Root + "/Furniture/" + a;
            string P(string a) => Root + "/Props/" + a;
            var list = new List<Recipe>
            {
                new Recipe { Name = "WaitingChair", Folder = F("WaitingChair"), Model = "WaitingChair.fbx", Category = "Furniture", TargetHeight = 0.85f,
                    Sets = { new TexSet { Name = "WaitingChair", Base = "BaseColor.png", Normal = "Normal.png", Metal = "Metallic.png", Rough = "Roughness.png" } } },
                new Recipe { Name = "OfficeChair", Folder = F("OfficeChair"), Model = "OfficeChair.fbx", Category = "Furniture", TargetHeight = 1.05f,
                    Sets = { new TexSet { Name = "OfficeChair", Base = "DefaultMaterial_Base_color.png", Normal = "DefaultMaterial_Normal_OpenGL.png", Metal = "DefaultMaterial_Metallic.png", Rough = "DefaultMaterial_Roughness.png", AO = "DefaultMaterial_Mixed_AO.png" } } },
                new Recipe { Name = "ExecutiveChair", Folder = F("ExecutiveChair"), Model = "ExecutiveChair.fbx", Category = "Furniture", TargetHeight = 1.15f },
                new Recipe { Name = "OfficeTable", Folder = F("OfficeTable"), Model = "OfficeTable.fbx", Category = "Furniture", TargetHeight = 0.75f,
                    Sets = { new TexSet { Name = "OfficeTable_Wood", Base = "Wood023_2K_Color.png", Normal = "Wood023_2K_NormalGL.png", Rough = "Wood023_2K_Roughness.png", MatchMaterial = "Main_table" } } },
                new Recipe { Name = "Monitor", Folder = P("Monitor"), Model = "Monitor.fbx", Category = "Props", TargetWidth = 0.62f,
                    Sets = { new TexSet { Name = "Monitor", Base = "Material_Base_Color.png", Normal = "Material_Normal.png", Metal = "Material_Metallic.png", Rough = "Material_Roughness.png", AO = "Material_Mixed_AO.png" } } },
                new Recipe { Name = "Keyboard", Folder = P("Keyboard"), Model = "Keyboard.fbx", Category = "Props", TargetWidth = 0.44f },
                new Recipe { Name = "OfficeSuitcase", Folder = P("OfficeSuitcase"), Model = "OfficeSuitcase.fbx", Category = "Props", TargetWidth = 0.45f,
                    Sets = { new TexSet { Name = "OfficeSuitcase", Base = "Koper_DefaultMaterial_BaseColor.1001.png", Normal = "Koper_DefaultMaterial_Normal.1001.png", Metal = "Koper_DefaultMaterial_Metallic.1001.png", Rough = "Koper_DefaultMaterial_Roughness.1001.png" } } },
                new Recipe { Name = "SteamerSuitcase", Folder = P("SteamerSuitcase"), Model = "SteamerSuitcase.fbx", Category = "Props", TargetWidth = 0.8f,
                    Sets = {
                        new TexSet { Name = "SteamerSuitcase_Parts", Base = "T_SteamerSuitcase_Parts_BaseColor.png", Normal = "T_SteamerSuitcase_Parts_Normal.png", Metal = "T_SteamerSuitcase_Parts_Metallic.png", Rough = "T_SteamerSuitcase_Parts_Roughness.png", MatchMaterial = "Parts" },
                        new TexSet { Name = "SteamerSuitcase", Base = "T_SteamerSuitcase_BaseColor.png", Normal = "T_SteamerSuitcase_Normal.png", Metal = "T_SteamerSuitcase_Metallic.png", Rough = "T_SteamerSuitcase_Roughness.png", MatchMaterial = "M_SteamerSuitcase" } } },
                new Recipe { Name = "PothosPlant", Folder = P("PothosPlant"), Model = "Pothos.fbx", Category = "Props", TargetHeight = 0.9f,
                    Sets = {
                        new TexSet { Name = "Pothos_Pot", Base = "POT02_WOODLEGS_Base_Color.png", Rough = "POT02_WOODLEGS_Roughness.png", MatchMaterial = "WOODEN_LEGS" },
                        new TexSet { Name = "Pothos_Leaves", Base = "POTHOS_DIFFUSE.jpeg", Normal = "POTHOS_NORMAL.jpeg", Rough = "POTHOS_ROUGHNESS.jpeg", Opacity = "POTHOS_OPACITY.jpeg", Cutout = true } } },
                new Recipe { Name = "PottedPlantsKit", Folder = P("PottedPlants"), Model = "PlantsKit.fbx", Category = "Props",
                    Sets = { new TexSet { Name = "PottedPlants", Base = "Low_Poly_Plant_PottedPlants_BaseColor.png", Normal = "Low_Poly_Plant_PottedPlants_Normal.png", Rough = "Low_Poly_Plant_PottedPlants_Roughness.png" } } },
                new Recipe { Name = "TrashCan_Street", Folder = P("TrashCan"), Model = "TrashCan.fbx", Category = "Props", TargetHeight = 1.0f,
                    Sets = { new TexSet { Name = "TrashCan_Street", Base = "Trash_Can_uhrgdbffa_High_4K_BaseColor.jpg", Normal = "Trash_Can_uhrgdbffa_High_4K_Normal.jpg", Metal = "Trash_Can_uhrgdbffa_High_4K_Metalness.jpg", Rough = "Trash_Can_uhrgdbffa_High_4K_Roughness.jpg", AO = "Trash_Can_uhrgdbffa_High_4K_AO.jpg" } } },
                new Recipe { Name = "SteelTrashCan", Folder = P("SteelTrashCan"), Model = "SteelTrashCan.fbx", Category = "Props", TargetHeight = 1.0f,
                    Sets = {
                        new TexSet { Name = "SteelTrashCan_Gloss", Base = "Metal_gloss_BaseColor.png", Normal = "Metal_gloss_Normal.jpg", Metal = "Metal_gloss_Metallic.jpg", Rough = "Metal_gloss_Roughness.jpg", MatchMaterial = "gloss" },
                        new TexSet { Name = "SteelTrashCan_Matte", Base = "Metal_mat_BaseColor.png", Normal = "Metal_mat_Normal.jpg", Metal = "Metal_mat_Metallic.jpg", Rough = "Metal_mat_Roughness.jpg", MatchMaterial = "mat" } } },
                new Recipe { Name = "RecessedLight", Folder = Root + "/Environment/RecessedLight", Model = "RecessedLight.fbx", Category = "Environment", TargetWidth = 0.2f },
            };
            // スーツケース 5 色（1 つのモデル、テクスチャ違い）：Occlusion(R) Roughness(G) Metallic(B) がまとめられた画像
            foreach (var (v, file) in new[] { ("Acid", "Acid"), ("Worn", "Worn"), ("YellowOld", "YellowOld"), ("CarbonFiber", "CarbonFiber"), ("BlueGloss", "BlueGloss") })
                list.Add(new Recipe { Name = "Suitcase_" + v, Folder = P("SuitcasePack"), Model = "Suitcase.fbx", Category = "Props", TargetHeight = 0.7f,
                    Sets = { new TexSet { Name = "Suitcase_" + v, Base = $"T_Suitcase_{file}_BaseColor.png", Normal = $"T_Suitcase_{file}_Normal.png",
                        AO = $"T_Suitcase_{file}_OcclusionRoughnessMetallic.png", AOCh = 0, Rough = $"T_Suitcase_{file}_OcclusionRoughnessMetallic.png", RoughCh = 1,
                        Metal = $"T_Suitcase_{file}_OcclusionRoughnessMetallic.png", MetalCh = 2 } } });
            return list;
        }

        [MenuItem("AIRPORT SECURITY/Graphics/Setup Imported Assets")]
        public static void Setup()
        {
            int mats = 0, prefabs = 0;
            var report = new List<string>();
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Root + "/Textures/Generated");
            AssetDatabase.Refresh();
            ConfigureTextures();
            foreach (var r in Recipes())
            {
                try
                {
                    var modelPath = r.Folder + "/" + r.Model;
                    ConfigureModel(modelPath);
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                    if (model == null) { report.Add($"× {r.Name}: モデルが読み込めない {modelPath}"); continue; }
                    var built = r.Sets.Select(s => (set: s, mat: BuildMaterial(r, s))).ToList();
                    mats += built.Count;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    go.name = r.Name;
                    int tris = 0, slots = 0;
                    foreach (var rend in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var shared = rend.sharedMaterials;
                        for (int i = 0; i < shared.Length; i++)
                        {
                            slots++;
                            var orig = shared[i] != null ? shared[i].name : "";
                            var hit = built.FirstOrDefault(b => b.set.MatchMaterial != null && orig.IndexOf(b.set.MatchMaterial, StringComparison.OrdinalIgnoreCase) >= 0);
                            if (hit.mat == null) hit = built.FirstOrDefault(b => b.set.MatchMaterial == null);
                            if (hit.mat != null) shared[i] = hit.mat; // 一致しない（色だけの）マテリアルは FBX のものをそのまま使う
                        }
                        rend.sharedMaterials = shared;
                        var mf = rend.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                    }
                    // 実寸に合わせる（足元を原点に、中央をそろえる）
                    var root = new GameObject(r.Name);
                    go.transform.SetParent(root.transform, false);
                    var b0 = Bounds(go);
                    float scale = 1f;
                    if (r.TargetHeight > 0f && b0.size.y > 1e-4f) scale = r.TargetHeight / b0.size.y;
                    else if (r.TargetWidth > 0f) scale = r.TargetWidth / Mathf.Max(b0.size.x, b0.size.z, 1e-4f);
                    go.transform.localScale *= scale;
                    var b1 = Bounds(go);
                    go.transform.localPosition -= new Vector3(b1.center.x, b1.min.y, b1.center.z);
                    var b2 = Bounds(go);
                    // 当たり判定（配置したときに通り抜けない。ゲームの処理には使わない）
                    var box = root.AddComponent<BoxCollider>();
                    box.center = b2.center; box.size = b2.size;
                    foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
                    var path = $"{Root}/Prefabs/{r.Category}_{r.Name}.prefab";
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    UnityEngine.Object.DestroyImmediate(root);
                    prefabs++;
                    report.Add($"○ {r.Name}: 三角形 {tris:N0}・マテリアル枠 {slots}・大きさ {b2.size.x:F2}×{b2.size.y:F2}×{b2.size.z:F2} m（倍率 {scale:G3}）");
                }
                catch (Exception e) { report.Add($"× {r.Name}: {e.Message}"); Debug.LogException(e); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Graphics] マテリアル {mats}・プレハブ {prefabs}\n" + string.Join("\n", report));
        }

        /// <summary>
        /// 確認用：Prefabs のプレハブを 1 枚の一覧画像に撮る（照明・床は一時的な空のシーンに置く。保存しない）。
        /// コマンドライン：-executeMethod ...RenderPreviewSheetFromCommandLine -previewOut /path/sheet.png
        /// </summary>
        public static void RenderPreviewSheet(string outPath)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).ToList();
            const int tile = 400; int cols = 5, rows = Mathf.CeilToInt(prefabs.Count / (float)cols);
            var sheet = new Texture2D(cols * tile, rows * tile, TextureFormat.RGB24, false);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.6f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 5f;
            var fm = new Material(Shader.Find("Universal Render Pipeline/Lit")); fm.SetColor("_BaseColor", new Color(0.78f, 0.78f, 0.76f)); floor.GetComponent<Renderer>().sharedMaterial = fm;
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.86f, 0.88f, 0.9f); cam.fieldOfView = 30f;
            var rt = new RenderTexture(tile, tile, 24); cam.targetTexture = rt;
            var read = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            for (int i = 0; i < prefabs.Count; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabs[i]));
                var b = Bounds(go);
                float rad = b.extents.magnitude;
                cam.transform.position = b.center + new Vector3(0.75f, 0.5f, -1f).normalized * rad / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 200f;
                cam.Render(); cam.Render();
                RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, tile, tile), 0, 0); read.Apply(); RenderTexture.active = null;
                int cx = i % cols, cy = rows - 1 - i / cols;
                sheet.SetPixels(cx * tile, cy * tile, tile, tile, read.GetPixels());
                UnityEngine.Object.DestroyImmediate(go);
            }
            sheet.Apply();
            File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            Debug.Log("[Graphics] preview sheet: " + outPath + "\n" + string.Join("\n", prefabs.Select((p, i) => $"{i + 1}: {Path.GetFileNameWithoutExtension(p)}")));
        }

        public static void RenderPreviewSheetFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(args, "-previewOut");
            RenderPreviewSheet(k >= 0 ? args[k + 1] : Path.GetFullPath("GraphicsPreview.png"));
            EditorApplication.Exit(0);
        }

        /// <summary>確認用：検査場のシーンで、差し替えた物を 1 つずつ撮って一覧にする（シーンは保存しない）</summary>
        public static void RenderSceneViewsFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(args, "-previewOut");
            var outPath = k >= 0 ? args[k + 1] : Path.GetFullPath("SceneViews.png");
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Checkpoint.unity");
            var targets = new List<(string name, int index, float dist, float up)>
            {
                ("WaitingBench", 0, 3.2f, 1.0f), ("OfficeChair", 0, 2.0f, 1.0f), ("OfficeChair", 1, 2.0f, 1.0f), ("OfficeChair", 2, 2.0f, 1.0f),
                ("OfficeChair", 3, 2.4f, 1.0f), ("PottedPlant", 0, 2.6f, 0.6f), ("PottedPlant", 2, 2.6f, 0.6f), ("Keyboard", 0, 1.2f, 0.7f),
                ("Monitor", 0, 1.6f, 0.4f), ("TrashCan", 0, 2.4f, 0.6f), ("LostLuggage", 0, 2.0f, 1.0f), ("DownLightFixture", 20, 2.5f, -1.2f),
            };
            const int tile = 480; int cols = 4, rows = Mathf.CeilToInt(targets.Count / (float)cols);
            var sheet = new Texture2D(cols * tile, rows * tile, TextureFormat.RGB24, false);
            var cam = new GameObject("PreviewCam").AddComponent<Camera>(); cam.fieldOfView = 55f; cam.nearClipPlane = 0.05f;
            var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = true;
            var rt = new RenderTexture(tile, tile, 24); cam.targetTexture = rt;
            var read = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            for (int i = 0; i < targets.Count; i++)
            {
                var (name, index, dist, up) = targets[i];
                var found = all.Where(t => t.name == name).OrderBy(t => t.position.x * 100 + t.position.z).ToList();
                if (index >= found.Count) continue;
                var tgt = found[index];
                foreach (var a in tgt.GetComponentsInParent<Transform>(true)) a.gameObject.SetActive(true);
                var b = Bounds(tgt.gameObject);
                var toHall = new Vector3(-b.center.x, 0f, -b.center.z); if (toHall.sqrMagnitude < 0.01f) toHall = Vector3.back;
                cam.transform.position = b.center + toHall.normalized * dist + Vector3.up * up;
                cam.transform.LookAt(b.center);
                cam.Render(); cam.Render();
                RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, tile, tile), 0, 0); read.Apply(); RenderTexture.active = null;
                sheet.SetPixels((i % cols) * tile, (rows - 1 - i / cols) * tile, tile, tile, read.GetPixels());
            }
            sheet.Apply();
            File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            Debug.Log("[Graphics] scene views: " + outPath);
            EditorApplication.Exit(0);
        }

        public static void SetupFromCommandLine()
        {
            Setup();
            EditorApplication.Exit(0);
        }

        // ---------- テクスチャ ----------
        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                var n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool normal = n.Contains("normal") && !n.Contains("bump");
                bool data = n.Contains("rough") || n.Contains("metal") || n.Contains("_ao") || n.Contains("mixed_ao") || n.Contains("occlusion") || n.Contains("opacity") || n.Contains("mask");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !(normal || data);
                ti.maxTextureSize = MaxTexture;
                ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
        }

        static void ConfigureModel(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) return;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; // 色だけのマテリアルは FBX のものを使う
            mi.SaveAndReimport();
        }

        // ---------- マテリアル ----------
        static Material BuildMaterial(Recipe r, TexSet s)
        {
            var path = $"{Root}/Materials/{s.Name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            string T(string f) => f == null ? null : r.Folder + "/Textures/" + f;
            var baseTex = s.Opacity != null ? PackBaseAlpha(s.Name, T(s.Base), T(s.Opacity)) : AssetDatabase.LoadAssetAtPath<Texture2D>(T(s.Base));
            mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", Color.white);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(T(s.Normal));
            mat.SetTexture("_BumpMap", nrm);
            mat.SetFloat("_BumpScale", 1f);
            if (nrm != null) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
            if (s.Metal != null || s.Rough != null)
            {
                var mask = PackMetalSmooth(s.Name, T(s.Metal), s.MetalCh, T(s.Rough), s.RoughCh);
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f); // メタリック画像の A
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_Metallic", s.Metallic);
                mat.SetFloat("_Smoothness", s.Smoothness);
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (s.AO != null)
            {
                var ao = s.AOCh == 0 && !s.AO.Contains("OcclusionRoughnessMetallic") ? AssetDatabase.LoadAssetAtPath<Texture2D>(T(s.AO)) : PackChannelToGray(s.Name + "_AO", T(s.AO), s.AOCh);
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            else { mat.SetTexture("_OcclusionMap", null); mat.DisableKeyword("_OCCLUSIONMAP"); }
            mat.SetFloat("_AlphaClip", s.Cutout ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.5f);
            if (s.Cutout) { mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 0f); mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest; }
            else { mat.DisableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 2f); mat.renderQueue = -1; }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>元の画像ファイルを直接読み込む（読み込み設定を変えずに画素を読む）</summary>
        static Color[] ReadPixels(string assetPath, int size)
        {
            if (assetPath == null || !File.Exists(assetPath)) return null;
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            src.LoadImage(File.ReadAllBytes(assetPath));
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = src.GetPixelBilinear((x + 0.5f) / size, (y + 0.5f) / size);
            UnityEngine.Object.DestroyImmediate(src);
            return px;
        }

        static Texture2D SaveGenerated(string name, Color[] px, int size, bool srgb)
        {
            var path = $"{Root}/Textures/Generated/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, !srgb);
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.sRGBTexture = srgb; ti.maxTextureSize = MaxTexture; ti.alphaIsTransparency = srgb; ti.mipmapEnabled = true;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>URP Lit 用：R = メタリック、A = なめらかさ（1 − ラフネス）</summary>
        static Texture2D PackMetalSmooth(string name, string metal, int metalCh, string rough, int roughCh)
        {
            const int size = MaxTexture;
            var m = ReadPixels(metal, size); var r = ReadPixels(rough, size);
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                float mv = m != null ? m[i][metalCh] : 0f;
                float sv = r != null ? 1f - r[i][roughCh] : 0.5f;
                px[i] = new Color(mv, mv, mv, sv);
            }
            return SaveGenerated(name + "_MetalSmooth", px, size, false);
        }

        static Texture2D PackChannelToGray(string name, string src, int ch)
        {
            const int size = MaxTexture;
            var s = ReadPixels(src, size);
            var px = s.Select(c => new Color(c[ch], c[ch], c[ch], 1f)).ToArray();
            return SaveGenerated(name, px, size, false);
        }

        /// <summary>葉のように切り抜く素材：色の画像の A に不透明度を入れる</summary>
        static Texture2D PackBaseAlpha(string name, string baseTex, string opacity)
        {
            const int size = MaxTexture;
            var b = ReadPixels(baseTex, size); var o = ReadPixels(opacity, size);
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) { var c = b[i]; c.a = o != null ? o[i].r : 1f; px[i] = c; }
            return SaveGenerated(name + "_BaseAlpha", px, size, true);
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
