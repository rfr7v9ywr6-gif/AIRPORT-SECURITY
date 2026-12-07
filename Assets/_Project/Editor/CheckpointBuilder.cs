using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity.EditorTools
{
    /// <summary>
    /// Phase 1 の検査所（第1保安検査場・研修用）を組み立てる。メニュー「Airport Security > Rebuild Checkpoint」またはコマンドラインから実行。
    /// 調整用データ（PlayerConfig・InputBindings）は無いときだけ作り、Inspector で調整した値は上書きしない。
    /// 【仮モデル】建物・設備はプリミティブの組み合わせ。正式な3Dモデルへの差し替えは Phase 7。
    /// </summary>
    public static partial class CheckpointBuilder
    {
        const string Root = "Assets/_Project";
        public const string ScenePath = Root + "/Scenes/Checkpoint.unity";
        /// <summary>シーンの作りを変えたら上げる（古いシーンはエディタが自動で作り直す）</summary>
        public const int Version = 23; // 23：ベルトを速く / 22：角丸めは標準の箱だけ / 21：椅子の背もたれの当たり判定 / 20：追加の 3D 素材（Fab）で家具・小物の見た目を良くした
        const string DataDir = Root + "/Data";
        const string MatDir = Root + "/Materials";

        static Dictionary<string, Material> m;
        static PhysicsMaterial slippery, frictionless;

        [MenuItem("Airport Security/Rebuild Checkpoint")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        public static void RebuildAndOpen()
        {
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        public static void BuildFromCommandLine()
        {
            Build();
            Debug.Log("[AirportSecurity] Checkpoint built: " + ScenePath);
        }

        // =====================================================================

        static void Build()
        {
            foreach (var d in new[] { DataDir, MatDir, Root + "/Scenes" }) EnsureFolder(d);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PlayerSettings.productName = "AIRPORT SECURITY";

            var playerConfig = LoadOrCreate<PlayerConfig>(DataDir + "/PlayerConfig.asset");
            var bindings = LoadOrCreate<InputBindings>(DataDir + "/InputBindings.asset");
            var xrayConfig = LoadOrCreate<XRayConfig>(DataDir + "/XRayConfig.asset");
            var catalog = LoadOrCreate<BaggageCatalog>(DataDir + "/BaggageCatalog.asset");
            CreateMaterials();
            DefaultContent.Create(catalog);
            catalog.bagColors = new[]
            {
                Mat("Bag_Navy", new Color(0.12f, 0.17f, 0.3f), 0.5f), Mat("Bag_Red", new Color(0.62f, 0.12f, 0.12f), 0.5f),
                Mat("Bag_Silver", new Color(0.7f, 0.72f, 0.75f), 0.7f, 0.5f), Mat("Bag_Black", new Color(0.08f, 0.08f, 0.09f), 0.4f),
                Mat("Bag_Green", new Color(0.2f, 0.4f, 0.28f), 0.4f), Mat("Bag_Orange", new Color(0.85f, 0.45f, 0.12f), 0.5f),
                Mat("Bag_Purple", new Color(0.35f, 0.2f, 0.45f), 0.5f), Mat("Bag_Beige", new Color(0.72f, 0.64f, 0.5f), 0.3f),
            };
            catalog.metal = m["Steel"]; catalog.darkPlastic = m["Black"]; catalog.trayPlastic = m["Tray"];
            catalog.cardboard = Mat("Cardboard", new Color(0.66f, 0.5f, 0.32f), 0.15f);
            catalog.tape = Mat("Tape", new Color(0.82f, 0.72f, 0.5f), 0.4f);
            catalog.labelPaper = Mat("LabelPaper", new Color(0.95f, 0.95f, 0.92f), 0.2f);
            // 内装の質感（手続き的に作ったテクスチャ）
            TextureFactory.ApplyAll(m, catalog.cardboard);
            var passengerCatalog = LoadOrCreate<PassengerCatalog>(DataDir + "/PassengerCatalog.asset");
            DefaultContent.CreatePassengers(passengerCatalog, catalog);
            passengerCatalog.skins = new[]
            {
                Mat("Skin_1", new Color(0.96f, 0.8f, 0.68f), 0.3f), Mat("Skin_2", new Color(0.87f, 0.68f, 0.52f), 0.3f),
                Mat("Skin_3", new Color(0.66f, 0.47f, 0.33f), 0.3f), Mat("Skin_4", new Color(0.42f, 0.29f, 0.2f), 0.3f),
            };
            passengerCatalog.clothes = new[]
            {
                Mat("Cloth_Navy", new Color(0.13f, 0.18f, 0.32f), 0.1f), Mat("Cloth_Gray", new Color(0.45f, 0.46f, 0.48f), 0.1f),
                Mat("Cloth_White", new Color(0.86f, 0.86f, 0.84f), 0.1f), Mat("Cloth_Red", new Color(0.62f, 0.15f, 0.15f), 0.1f),
                Mat("Cloth_Green", new Color(0.22f, 0.4f, 0.26f), 0.1f), Mat("Cloth_Beige", new Color(0.72f, 0.64f, 0.48f), 0.1f),
                Mat("Cloth_Black", new Color(0.08f, 0.08f, 0.09f), 0.1f), Mat("Cloth_Blue", new Color(0.25f, 0.45f, 0.75f), 0.1f),
                Mat("Cloth_Yellow", new Color(0.85f, 0.7f, 0.2f), 0.1f), Mat("Cloth_Denim", new Color(0.2f, 0.28f, 0.42f), 0.15f),
            };
            passengerCatalog.hair = new[]
            {
                Mat("Hair_Black", new Color(0.05f, 0.04f, 0.04f), 0.3f), Mat("Hair_Brown", new Color(0.3f, 0.18f, 0.1f), 0.3f),
                Mat("Hair_Blonde", new Color(0.8f, 0.66f, 0.38f), 0.3f), Mat("Hair_Gray", new Color(0.6f, 0.6f, 0.6f), 0.3f),
            };
            passengerCatalog.shoes = m["Black"];
            EditorUtility.SetDirty(passengerCatalog);
            var rules = LoadOrCreate<RuleSet>(DataDir + "/RuleSet_Japan.asset");
            if (string.IsNullOrEmpty(rules.summary))
            {
                rules.countryName = "日本";
                rules.summary = "肉製品・果物・植物などは申告が必要（未申告は没収、申告ありは検疫所へ）。100万円相当を超える現金・貴金属は申告が必要（未申告は税関の担当へ）。" +
                                "刃物などの危険物は没収。薬物・銃器・爆発物の疑い・偽造書類は警備へ。保護対象の動植物・生きた動物は専門機関へ。";
                EditorUtility.SetDirty(rules);
            }
            var judgmentConfig = LoadOrCreate<JudgmentConfig>(DataDir + "/JudgmentConfig.asset");
            var manualCatalog = LoadOrCreate<ManualCatalog>(DataDir + "/ManualCatalog.asset");
            ManualContent.Create(manualCatalog, catalog, rules);
            var progressConfig = LoadOrCreate<ProgressConfig>(DataDir + "/ProgressConfig.asset");
            var eventConfig = LoadOrCreate<EventConfig>(DataDir + "/EventConfig.asset");
            DefaultContent.CreateProgress(progressConfig);
            DefaultContent.CreateStory(progressConfig);
            var growth = LoadOrCreate<GrowthCatalog>(DataDir + "/GrowthCatalog.asset");
            DefaultContent.CreateGrowth(growth);
            var uniform = Mat("Uniform_Navy", new Color(0.1f, 0.14f, 0.26f), 0.2f);
            EditorUtility.SetDirty(catalog);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.75f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.57f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.3f, 0.32f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            var world = new GameObject("Checkpoint").transform;
            BuildHall(world);
            BuildLights(world);
            BuildVolume(world);

            var lane1 = BuildActiveLane(world);
            BuildClosedLane(world);
            BuildQueue(world);
            var door = BuildSecondaryRoom(world);
            BuildInterviewRoom(world);
            BuildBaggageCarts(world);
            BuildFacilityZones(world);
            BuildStaffArea(world);
            BuildAirside(world);
            BuildInteriorDetails(world);
            BuildArrivalHallDetails(world);

            // ---------- 管理 ----------
            var systems = new GameObject("GameSystems");
            systems.AddComponent<SceneVersion>().version = Version;
            systems.AddComponent<AudioManager>();
            var baggageManager = systems.AddComponent<BaggageManager>();
            baggageManager.Setup(catalog, xrayConfig, null); // Phase 3 からは乗客が荷物を持って来る
            systems.AddComponent<JudgmentManager>().Setup(rules, judgmentConfig);
            systems.AddComponent<PassengerManager>().Setup(passengerCatalog);
            systems.AddComponent<ProgressManager>().Setup(progressConfig, playerConfig);
            systems.AddComponent<ShiftManager>();
            systems.AddComponent<ManualManager>().Setup(manualCatalog, rules);
            systems.AddComponent<EvidenceManager>();
            systems.AddComponent<MessageCenter>();
            systems.AddComponent<StoryManager>();
            systems.AddComponent<TutorialManager>();
            var spots = new List<Transform>();
            foreach (var p in new[] { new Vector3(-4.6f, 0.01f, 5.8f), new Vector3(-1.0f, 0.01f, 7.6f), new Vector3(-7.6f, 0.01f, -6.2f), new Vector3(2.2f, 0.01f, -8.0f), new Vector3(6.4f, 0.01f, -4.6f) })
            {
                var t = new GameObject("SuspiciousSpot").transform;
                t.SetParent(systems.transform, false);
                t.position = p;
                spots.Add(t);
            }
            systems.AddComponent<EventManager>().Setup(eventConfig, spots.ToArray());
            var cargoParts = BuildCargoArea(world);
            systems.AddComponent<CargoManager>().Setup(cargoParts.belt, cargoParts.machine, cargoParts.spawn);
            systems.AddComponent<FacilityManager>().Setup(growth);
            systems.AddComponent<EquipmentManager>().Setup(growth);
            systems.AddComponent<StaffManager>().Setup(growth, passengerCatalog, uniform);
            BuildDogUnit(world, uniform);

            // ---------- プレイヤー ----------
            var playerGo = new GameObject("Player");
            playerGo.transform.position = L.PlayerStart;
            playerGo.transform.rotation = Quaternion.Euler(0f, L.PlayerStartYaw, 0f);
            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = playerConfig.height; cc.radius = playerConfig.radius; cc.center = new Vector3(0, playerConfig.height * 0.5f, 0);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerGo.transform, false);
            camGo.transform.localPosition = new Vector3(0f, playerConfig.eyeHeight, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 80f; cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.6f, 0.7f, 0.8f);
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var pcam = camGo.AddComponent<PlayerCamera>();
            Set(pcam, "config", playerConfig);
            Set(pcam, "body", playerGo.transform);
            var controller = playerGo.AddComponent<PlayerController>();
            Set(controller, "config", playerConfig);
            Set(controller, "playerCamera", pcam);
            var hold = new GameObject("HoldPoint").transform;
            hold.SetParent(camGo.transform, false);
            hold.localPosition = new Vector3(0.05f, -0.45f, 0.75f);
            var carry = playerGo.AddComponent<PlayerCarry>();
            carry.Setup(hold, camGo.transform);
            var interaction = playerGo.AddComponent<PlayerInteraction>();
            Set(interaction, "carry", carry);
            Set(interaction, "config", playerConfig);
            Set(interaction, "cameraTransform", camGo.transform);
            var input = playerGo.AddComponent<PlayerInputReader>();
            Set(input, "bindings", bindings);
            Set(input, "controller", controller);
            Set(input, "playerCamera", pcam);
            Set(input, "interaction", interaction);

            var gm = systems.AddComponent<GameManager>();
            Set(gm, "player", controller);
            Set(gm, "interaction", interaction);
            Set(gm, "xray", lane1.xray);
            Set(gm, "belt", lane1.belt);
            Set(gm, "gate", lane1.gate);
            Set(gm, "secondaryDoor", door);

            // ---------- UI ----------
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            var ui = new GameObject("UI");
            Set(ui.AddComponent<HUDController>(), "game", gm);
            Set(ui.AddComponent<InfoPanelUI>(), "game", gm);
            Set(ui.AddComponent<TalkUI>(), "game", gm);
            Set(ui.AddComponent<CargoUI>(), "game", gm);
            Set(ui.AddComponent<ShiftResultUI>(), "game", gm);
            Set(ui.AddComponent<ManualUI>(), "game", gm);
            Set(ui.AddComponent<TutorialUI>(), "game", gm);
            Set(ui.AddComponent<InspectUI>(), "game", gm);
            var xui = ui.AddComponent<XRayScreenUI>();
            Set(xui, "game", gm);
            Set(xui, "monitor", Object.FindAnyObjectByType<XRayMonitor>());
            Set(ui.AddComponent<TerminalUI>(), "game", gm);
            Set(ui.AddComponent<PauseMenuUI>(), "game", gm);
            Set(ui.AddComponent<CaseFileUI>(), "game", gm);
            Set(ui.AddComponent<EndingUI>(), "game", gm);
            Set(ui.AddComponent<TitleScreenUI>(), "game", gm);
            ui.AddComponent<SettingsUI>();
            var applier = ui.AddComponent<SettingsApplier>();
            var sunLight = GameObject.Find("Sun");
            applier.Setup(sunLight != null ? sunLight.GetComponent<Light>() : null, Object.FindAnyObjectByType<PlayerCamera>().GetComponent<Camera>());
            EditorUtility.SetDirty(applier);

            DressWithGraphicsAssets(world); // 追加の 3D 素材で見た目だけ差し替える（CheckpointBuilder.Dressing.cs）
            Optimize(world);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        // =====================================================================
        // マテリアル
        // =====================================================================

        static void CreateMaterials()
        {
            m = new Dictionary<string, Material>
            {
                ["Floor"] = Mat("Floor_Terrazzo", new Color(0.66f, 0.65f, 0.63f), 0.75f),
                ["FloorDark"] = Mat("Floor_Queue", new Color(0.2f, 0.25f, 0.32f), 0.2f),
                ["FloorAir"] = Mat("Floor_Airside", new Color(0.62f, 0.6f, 0.56f), 0.7f),
                ["Wall"] = Mat("Wall_White", new Color(0.88f, 0.88f, 0.87f), 0.3f),
                ["WallPanel"] = Mat("Wall_Panel", new Color(0.55f, 0.6f, 0.66f), 0.4f),
                ["Ceiling"] = Mat("Ceiling", new Color(0.86f, 0.87f, 0.88f), 0.1f),
                ["CeilLight"] = Mat("Ceiling_Light", Color.white, 0.5f, 0f, new Color(1f, 0.98f, 0.94f) * 2.2f),
                ["Glass"] = Mat("Window_Sky", new Color(0.62f, 0.78f, 0.92f), 0.95f, 0f, new Color(0.55f, 0.72f, 0.9f) * 1.6f),
                ["Mullion"] = Mat("Window_Mullion", new Color(0.3f, 0.32f, 0.35f), 0.6f, 0.8f),
                ["Column"] = Mat("Column", new Color(0.92f, 0.92f, 0.92f), 0.5f),
                ["Steel"] = Mat("Steel", new Color(0.75f, 0.77f, 0.8f), 0.8f, 0.9f),
                ["SteelDark"] = Mat("Steel_Dark", new Color(0.35f, 0.37f, 0.4f), 0.6f, 0.8f),
                ["Machine"] = Mat("XRay_Body", new Color(0.82f, 0.85f, 0.88f), 0.55f),
                ["MachineTop"] = Mat("XRay_Top", new Color(0.28f, 0.33f, 0.4f), 0.5f),
                ["MachineStripe"] = Mat("XRay_Stripe", new Color(0.1f, 0.42f, 0.78f), 0.5f),
                ["Tunnel"] = Mat("XRay_Tunnel", new Color(0.12f, 0.13f, 0.15f), 0.3f),
                ["Curtain"] = Mat("XRay_Curtain", new Color(0.18f, 0.2f, 0.22f), 0.2f),
                ["Rubber"] = Mat("Belt_Rubber", new Color(0.1f, 0.1f, 0.11f), 0.25f),
                ["BeltStripe"] = Mat("Belt_Stripe", new Color(0.22f, 0.22f, 0.24f), 0.25f),
                ["Roller"] = Mat("Roller", new Color(0.7f, 0.72f, 0.75f), 0.8f, 0.9f),
                ["Tray"] = Mat("Tray_Gray", new Color(0.42f, 0.45f, 0.5f), 0.35f),
                ["Desk"] = Mat("Desk_Top", new Color(0.32f, 0.34f, 0.37f), 0.45f),
                ["DeskLight"] = Mat("Desk_Light", new Color(0.82f, 0.8f, 0.75f), 0.4f),
                ["Black"] = Mat("Plastic_Black", new Color(0.06f, 0.06f, 0.07f), 0.5f),
                ["Chair"] = Mat("Chair_Fabric", new Color(0.12f, 0.14f, 0.18f), 0.1f),
                ["ScreenOff"] = Mat("Screen_Off", new Color(0.02f, 0.02f, 0.025f), 0.9f),
                ["ScreenOn"] = Mat("Screen_On", new Color(0.02f, 0.05f, 0.1f), 0.9f, 0f, new Color(0.03f, 0.08f, 0.16f)),
                ["ScreenPC"] = Mat("Screen_PC", new Color(0.05f, 0.12f, 0.22f), 0.9f, 0f, new Color(0.06f, 0.16f, 0.3f)),
                ["LampOff"] = Mat("Lamp_Off", new Color(0.18f, 0.19f, 0.2f), 0.7f),
                ["LampGreen"] = Mat("Lamp_Green", new Color(0.2f, 0.9f, 0.3f), 0.7f, 0f, new Color(0.2f, 1f, 0.35f) * 2.5f),
                ["LampAmber"] = Mat("Lamp_Amber", new Color(1f, 0.7f, 0.1f), 0.7f, 0f, new Color(1f, 0.6f, 0.1f) * 2.5f),
                ["LampRed"] = Mat("Lamp_Red", new Color(0.9f, 0.15f, 0.1f), 0.7f, 0f, new Color(1f, 0.15f, 0.1f) * 2.5f),
                ["ButtonGreen"] = Mat("Button_Green", new Color(0.1f, 0.55f, 0.2f), 0.6f),
                ["SwitchRed"] = Mat("Switch_Red", new Color(0.75f, 0.12f, 0.1f), 0.6f),
                ["Sign"] = Mat("Sign_Navy", new Color(0.05f, 0.1f, 0.2f), 0.4f, 0f, new Color(0.02f, 0.05f, 0.1f)),
                ["SignYellow"] = Mat("Sign_Yellow", new Color(0.98f, 0.8f, 0.1f), 0.4f, 0f, new Color(0.5f, 0.4f, 0.05f)),
                ["SignRed"] = Mat("Sign_Red", new Color(0.7f, 0.08f, 0.08f), 0.4f, 0f, new Color(0.35f, 0.03f, 0.03f)),
                ["FloorYellow"] = Mat("Floor_Yellow", new Color(0.95f, 0.78f, 0.1f), 0.5f),
                ["Tensa"] = Mat("Tensa_Blue", new Color(0.12f, 0.3f, 0.7f), 0.3f),
                ["Door"] = Mat("Door_Panel", new Color(0.62f, 0.66f, 0.7f), 0.5f),
                ["Locker"] = Mat("Locker", new Color(0.45f, 0.52f, 0.58f), 0.5f, 0.3f),
                ["Bench"] = Mat("Bench", new Color(0.25f, 0.4f, 0.55f), 0.4f),
                ["Whiteboard"] = Mat("Whiteboard", new Color(0.95f, 0.95f, 0.95f), 0.8f),
                ["Plant"] = Mat("Plant", new Color(0.18f, 0.42f, 0.2f), 0.2f),
            };
            slippery = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MatDir + "/Slippery.physicMaterial");
            if (slippery == null)
            {
                slippery = new PhysicsMaterial("Slippery") { dynamicFriction = 0.04f, staticFriction = 0.04f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f };
                AssetDatabase.CreateAsset(slippery, MatDir + "/Slippery.physicMaterial");
            }
            frictionless = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MatDir + "/BeltSurface.physicMaterial");
            if (frictionless == null)
            {
                frictionless = new PhysicsMaterial("BeltSurface") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f };
                AssetDatabase.CreateAsset(frictionless, MatDir + "/BeltSurface.physicMaterial");
            }
        }

        // =====================================================================
        // 建物
        // =====================================================================

        static void BuildHall(Transform world)
        {
            float hx = L.HallHalfX, hz = L.HallHalfZ, h = L.HallHeight;
            var hall = Group(world, "Hall");
            // 床：柄の入った赤いカーペット（入国・税関の検査場のイメージ）
            var carpet = Mat("Floor_CarpetRed", new Color(0.95f, 0.95f, 0.95f), 0.08f);
            TextureFactory.ApplyRedCarpet(carpet);
            m["CarpetRed"] = carpet;
            Box(hall, "Floor", new Vector3(0, -0.05f, 0), new Vector3(hx * 2 + 0.4f, 0.1f, hz * 2 + 0.4f), carpet, true);
            Box(hall, "Floor_Airside", new Vector3(0, 0.002f, 7.5f), new Vector3(hx * 2, 0.004f, 5f), m["FloorAir"], false);
            var ceil = Box(hall, "Ceiling", new Vector3(0, h + 0.05f, 0), new Vector3(hx * 2 + 0.4f, 0.1f, hz * 2 + 0.4f), m["Ceiling"], false);
            ceil.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            m["Ceiling"].SetColor("_BaseColor", new Color(0.97f, 0.94f, 0.9f));
            EditorUtility.SetDirty(m["Ceiling"]);
            // 天井：丸いダウンライトを規則正しく並べる（大きな照明と小さな照明）
            var down = Mat("DownLight", new Color(1f, 0.98f, 0.94f), 0.5f, 0f, new Color(1f, 0.97f, 0.9f) * 2.2f);
            var rim = Mat("DownLightRim", new Color(0.85f, 0.84f, 0.82f), 0.6f, 0.3f);
            for (float x = -10.8f; x <= 10.9f; x += 2.4f)
                for (float z = -9f; z <= 9.1f; z += 2.25f)
                {
                    bool big = Mathf.RoundToInt((x + 10.8f) / 2.4f) % 2 == 0 && Mathf.RoundToInt((z + 9f) / 2.25f) % 2 == 0;
                    float d = big ? 0.95f : 0.42f;
                    var r = Cyl(hall, "DownLightRim", new Vector3(x, h - 0.006f, z), new Vector3(d + 0.08f, 0.006f, d + 0.08f), rim);
                    var l = Cyl(hall, "DownLight", new Vector3(x, h - 0.014f, z), new Vector3(d, 0.006f, d), down);
                    r.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    l.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

            float t = 0.3f;
            float ex0 = L.EntranceX0, ex1 = L.EntranceX1, eh = L.EntranceHeight;
            float wl = -hx - 0.3f, wr = hx + 0.3f;
            Box(hall, "WallSouthL", new Vector3((wl + ex0) / 2, h / 2, -hz - t / 2), new Vector3(ex0 - wl, h, t), m["Wall"], true);
            Box(hall, "WallSouthR", new Vector3((ex1 + wr) / 2, h / 2, -hz - t / 2), new Vector3(wr - ex1, h, t), m["Wall"], true);
            Box(hall, "WallSouthHeader", new Vector3((ex0 + ex1) / 2, (eh + h) / 2, -hz - t / 2), new Vector3(ex1 - ex0, h - eh, t), m["Wall"], true);
            Box(hall, "WallWest", new Vector3(-hx - t / 2, h / 2, 0), new Vector3(t, h, hz * 2 + 0.6f), m["Wall"], true);
            Box(hall, "WallEast", new Vector3(hx + t / 2, h / 2, 0), new Vector3(t, h, hz * 2 + 0.6f), m["Wall"], true);
            Box(hall, "WallSouth_PanelL", new Vector3((-hx + ex0) / 2, 1.1f, -hz + 0.01f), new Vector3(ex0 + hx, 2.2f, 0.02f), m["WallPanel"], false);
            Box(hall, "WallSouth_PanelR", new Vector3((ex1 + hx) / 2, 1.1f, -hz + 0.01f), new Vector3(hx - ex1, 2.2f, 0.02f), m["WallPanel"], false);
            BuildPassage(hall, ex0, ex1, -hz, -1, 3.4f, "<b>到着口</b>  ENTRANCE", "手荷物受取所より  FROM BAGGAGE CLAIM");
            Box(hall, "WallWest_Panel", new Vector3(-hx + 0.01f, 1.1f, 0), new Vector3(0.02f, 2.2f, hz * 2), m["WallPanel"], false);

            // 北：搭乗口側のガラス壁
            float x0 = L.ExitX0, x1 = L.ExitX1;
            foreach (var (a, b) in new[] { (wl, x0), (x1, wr) })
            {
                Box(hall, "WallNorth_Base", new Vector3((a + b) / 2, 0.2f, hz + t / 2), new Vector3(b - a, 0.4f, t), m["Mullion"], true);
                var glass = Box(hall, "WallNorth_Glass", new Vector3((a + b) / 2, h / 2, hz + t / 2 + 0.05f), new Vector3(b - a, h, 0.05f), m["Glass"], true);
                glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            var gh = Box(hall, "WallNorth_GlassHeader", new Vector3((x0 + x1) / 2, (eh + h) / 2, hz + t / 2 + 0.05f), new Vector3(x1 - x0, h - eh, 0.05f), m["Glass"], true);
            gh.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            BuildPassage(hall, x0, x1, hz, 1, 3.0f, "<b>出口</b>  EXIT", "到着ロビーへ  TO ARRIVAL LOBBY");
            for (float x = -hx; x <= hx + 0.1f; x += 2f)
                Box(hall, "Mullion", new Vector3(x, h / 2, hz + 0.05f), new Vector3(0.08f, h, 0.1f), m["Mullion"], false);
            Box(hall, "Transom", new Vector3(0, 2.8f, hz + 0.05f), new Vector3(hx * 2, 0.08f, 0.1f), m["Mullion"], false);

            // 柱
            foreach (var c in new[] { new Vector2(-7f, -7f), new Vector2(-7f, 7f), new Vector2(6f, -7f), new Vector2(1f, 8.6f) })
            {
                Box(hall, "Column", new Vector3(c.x, h / 2, c.y), new Vector3(0.6f, h, 0.6f), m["Column"], true);
                Box(hall, "ColumnBase", new Vector3(c.x, 0.1f, c.y), new Vector3(0.66f, 0.2f, 0.66f), m["SteelDark"], false);
            }

            // 案内表示
            SignPanel(hall, "Sign_Departures", new Vector3(-5.6f, 3.6f, -hz + 0.05f), Quaternion.Euler(0, 180, 0), new Vector2(5f, 0.9f), m["Sign"],
                "<b>国際線到着</b>  ARRIVALS", 0.42f, Color.white);
        }

        /// <summary>
        /// 箱の角をわずかに丸める（ハイライトが入り、作り物らしさが減る）。
        /// 箱の大きさごとに単位空間の角丸メッシュを作り、Meshes/Bevels.asset にまとめて保存する（同じ大きさは共有）。
        /// </summary>
        static void Bevel(Transform world)
        {
            const string path = Root + "/Meshes/Bevels.asset";
            EnsureFolder(Root + "/Meshes");
            AssetDatabase.DeleteAsset(path);
            var holder = new Mesh { name = "BevelsRoot" };
            AssetDatabase.CreateAsset(holder, path);
            var made = new Dictionary<string, Mesh>();
            int count = 0;
            foreach (var mf in world.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.sharedMesh.name != "Cube" || AssetDatabase.GetAssetPath(mf.sharedMesh) != "Library/unity default resources") continue; // Unity 標準の箱だけ（追加素材の「Cube」という名前のメッシュは対象外）
                var s = mf.transform.lossyScale; s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                float mn = Mathf.Min(s.x, Mathf.Min(s.y, s.z)), mx = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
                if (mn < 0.03f || mx > 8f) continue;
                var q = new Vector3(Mathf.Round(s.x * 200f) / 200f, Mathf.Round(s.y * 200f) / 200f, Mathf.Round(s.z * 200f) / 200f);
                float r = Mathf.Clamp(mn * 0.12f, 0.004f, 0.018f);
                string key = $"{q.x:0.###}x{q.y:0.###}x{q.z:0.###}";
                if (!made.TryGetValue(key, out var mesh))
                {
                    var src = MeshKit.RoundedBox(q, r, 2);
                    var v = src.vertices; var n = src.normals;
                    for (int i = 0; i < v.Length; i++)
                    {
                        v[i] = new Vector3(v[i].x / q.x, v[i].y / q.y, v[i].z / q.z);
                        n[i] = new Vector3(n[i].x * q.x, n[i].y * q.y, n[i].z * q.z).normalized;
                    }
                    mesh = new Mesh { name = "Bevel_" + key };
                    mesh.vertices = v; mesh.normals = n; mesh.uv = src.uv; mesh.triangles = src.triangles;
                    mesh.RecalculateBounds(); mesh.RecalculateTangents();
                    AssetDatabase.AddObjectToAsset(mesh, holder);
                    made[key] = mesh;
                }
                mf.sharedMesh = mesh;
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[AirportSecurity] Bevel: {count} boxes, {made.Count} meshes");
        }

        /// <summary>
        /// 描画の負荷を下げる（Phase 7）：動かない建物・備品をまとめて描画（静的バッチ）し、小物は影を落とさない。
        /// 動く物（スクリプト・物理を持つ物とその子）は対象にしない。
        /// </summary>
        static void Optimize(Transform world)
        {
            Bevel(world);
            int batched = 0, noShadow = 0;
            foreach (var r in world.GetComponentsInChildren<MeshRenderer>(true))
            {
                var size = r.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < 0.3f && r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On)
                { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; noShadow++; }
                bool moving = false;
                for (var t = r.transform; t != null && t != world; t = t.parent)
                    if (t.GetComponent<Rigidbody>() != null || t.GetComponent<MonoBehaviour>() != null || t.GetComponent<Canvas>() != null) { moving = true; break; }
                if (moving) continue;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
                batched++;
            }
            Debug.Log($"[AirportSecurity] Optimize: static {batched}, no-shadow {noShadow}");
        }

        /// <summary>
        /// 内装の仕上げ：巾木・天井の梁と空調の吹き出し口・到着便の案内表示・広告の電飾・時計・観葉植物。
        /// 通路をふさがないよう、壁と天井と四隅だけに置く（当たり判定なし）。
        /// </summary>
        static void BuildInteriorDetails(Transform world)
        {
            float hx = L.HallHalfX, hz = L.HallHalfZ, h = L.HallHeight;
            var g = Group(world, "Interior");
            var dark = m["SteelDark"];
            // 巾木
            Box(g, "Baseboard_S", new Vector3(0, 0.06f, -hz + 0.035f), new Vector3(hx * 2, 0.12f, 0.03f), dark, false);
            Box(g, "Baseboard_W", new Vector3(-hx + 0.035f, 0.06f, 0), new Vector3(0.03f, 0.12f, hz * 2), dark, false);
            Box(g, "Baseboard_E", new Vector3(hx - 0.035f, 0.06f, 0), new Vector3(0.03f, 0.12f, hz * 2), dark, false);
            // 天井の梁と空調の吹き出し口
            for (float x = -8f; x <= 8.1f; x += 8f)
                Box(g, "CeilingBeam", new Vector3(x, h - 0.2f, 0), new Vector3(0.35f, 0.4f, hz * 2), m["Column"], false);
            var vent = Mat("Ceiling_Vent", new Color(0.55f, 0.57f, 0.6f), 0.3f, 0.4f);
            for (float x = -10f; x <= 10.1f; x += 4f)
                for (float z = -6f; z <= 6.1f; z += 4f)
                {
                    Box(g, "Vent", new Vector3(x, h - 0.012f, z), new Vector3(0.6f, 0.02f, 0.6f), vent, false);
                    for (int i = -2; i <= 2; i++) Box(g, "VentSlot", new Vector3(x + i * 0.1f, h - 0.024f, z), new Vector3(0.03f, 0.01f, 0.5f), dark, false);
                }
            // 到着便の案内表示（南の壁）
            var fids = Mat("FIDS_Screen", new Color(0.02f, 0.04f, 0.1f), 0.8f, 0f, new Color(0.02f, 0.05f, 0.14f));
            Box(g, "FIDS_Frame", new Vector3(5.5f, 3.5f, -hz + 0.06f), new Vector3(4.2f, 1.9f, 0.08f), m["Black"], false);
            SignPanel(g, "FIDS", new Vector3(5.5f, 3.5f, -hz + 0.11f), Quaternion.Euler(0, 180, 0), new Vector2(4f, 1.7f), fids,
                "<color=#FFD34D><b>到着便　ARRIVALS</b></color>\nJL 042　ロンドン　　　　<color=#80F29A>着陸済</color>\nNH 812　シンガポール　　<color=#80F29A>着陸済</color>\nJL 006　ニューヨーク　　<color=#FFB060>遅延</color>\nNH 110　ロサンゼルス　　定刻", 0.2f, Color.white);
            // 広告の電飾（西と東の壁の高い位置）
            var adA = Mat("Ad_Welcome", new Color(0.1f, 0.3f, 0.55f), 0.6f, 0f, new Color(0.12f, 0.35f, 0.7f) * 0.9f);
            var adB = Mat("Ad_Travel", new Color(0.55f, 0.18f, 0.2f), 0.6f, 0f, new Color(0.7f, 0.2f, 0.25f) * 0.8f);
            SignPanel(g, "Ad_West", new Vector3(-hx + 0.08f, 3.9f, 5f), Quaternion.Euler(0, -90, 0), new Vector2(3.2f, 1.4f), adA, "<b>日本へようこそ</b>\n<size=24>WELCOME TO JAPAN</size>", 0.32f, Color.white);
            SignPanel(g, "Ad_East", new Vector3(hx - 0.08f, 3.9f, -3f), Quaternion.Euler(0, 90, 0), new Vector2(3.2f, 1.4f), adB, "<b>免税店はこちら</b>\n<size=24>DUTY FREE →</size>", 0.32f, Color.white);
            // 時計
            var face = Mat("Clock_Face", new Color(0.96f, 0.96f, 0.94f), 0.4f);
            var c = Cyl(g, "Clock", new Vector3(-9f, 3.6f, -hz + 0.08f), new Vector3(0.7f, 0.03f, 0.7f), face);
            c.localRotation = Quaternion.Euler(90, 0, 0);
            var rim = Cyl(g, "ClockRim", new Vector3(-9f, 3.6f, -hz + 0.065f), new Vector3(0.76f, 0.025f, 0.76f), dark);
            rim.localRotation = Quaternion.Euler(90, 0, 0);
            var hand1 = Box(g, "ClockHand", new Vector3(-9f, 3.68f, -hz + 0.11f), new Vector3(0.025f, 0.2f, 0.01f), m["Black"], false);
            var hand2 = Box(g, "ClockHand", new Vector3(-8.92f, 3.6f, -hz + 0.115f), new Vector3(0.16f, 0.02f, 0.01f), m["Black"], false);
            // 観葉植物（四隅）
            var pot = Mat("Planter", new Color(0.18f, 0.19f, 0.21f), 0.4f);
            var leaf = Mat("Plant_Leaf", new Color(0.2f, 0.45f, 0.22f), 0.35f);
            foreach (var p in new[] { new Vector3(-hx + 0.6f, 0, -hz + 0.6f), new Vector3(hx - 0.6f, 0, -hz + 0.6f) })
            {
                Cyl(g, "Pot", p + new Vector3(0, 0.3f, 0), new Vector3(0.6f, 0.3f, 0.6f), pot);
                SolidVolume(g, "PlantCollider", p + new Vector3(0, 0.9f, 0), new Vector3(0.7f, 1.8f, 0.7f)); // 植物を通り抜けない
                var rng = new System.Random((int)(p.x * 10));
                for (int i = 0; i < 7; i++)
                {
                    var off = new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * 0.4f;
                    var lf = Sphere(g, "Leaves", p + off + new Vector3(0, 0.8f + (float)rng.NextDouble() * 0.8f, 0), Vector3.one * (0.35f + (float)rng.NextDouble() * 0.25f), leaf);
                }
            }
        }

        /// <summary>見えない当たり判定だけの箱（植物・立て看板など、形が複雑な物を通り抜けないように）</summary>
        static void SolidVolume(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
        }

        static Transform Sphere(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static void BuildLights(Transform world)
        {
            var g = Group(world, "Lights");
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(g, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48f, 205f, 0f);
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;
            void P(string n, Vector3 pos, float intensity, float range, Color? c = null)
            {
                var l = new GameObject(n).AddComponent<Light>();
                l.transform.SetParent(g, false);
                l.transform.position = pos;
                l.type = LightType.Point;
                l.color = c ?? new Color(1f, 0.97f, 0.92f);
                l.intensity = intensity;
                l.range = range;
                l.shadows = LightShadows.None;
            }
            P("Light_Lane1", new Vector3(L.Lane1X, 4.6f, -0.5f), 14f, 13f);
            P("Light_Lane2", new Vector3(L.Lane2X + 0.5f, 4.6f, -0.5f), 10f, 12f);
            P("Light_Staff", new Vector3(-9f, 4.6f, -3f), 10f, 12f);
            P("Light_Airside", new Vector3(0f, 4.6f, 6.5f), 10f, 13f);
            P("Light_Landside", new Vector3(0f, 4.6f, -7f), 10f, 13f);
            P("Light_Room", new Vector3((L.RoomX0 + L.RoomX1) / 2, L.RoomHeight - 0.3f, (L.RoomZ0 + L.RoomZ1) / 2), 6f, 7f);
            // 天井照明の補助光（Forward+ なので数が増えても重くなりにくい）：ムラの少ない明るさに
            foreach (var x in new[] { -6f, 6f })
                foreach (var z in new[] { -4f, 4f })
                    P("Light_Fill", new Vector3(x, 5.4f, z), 3.5f, 9f, new Color(1f, 0.98f, 0.95f));
            // 床・金属の映り込み（起動時に一度だけ描く）
            var probe = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(g, false);
            probe.transform.position = new Vector3(0, 2.5f, 0);
            probe.size = new Vector3(L.HallHalfX * 2f, L.HallHeight, L.HallHalfZ * 2f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.boxProjection = true;
            probe.cullingMask = ~(1 << InspectStage.Layer);
        }

        static void BuildVolume(Transform world)
        {
            string path = Root + "/Data/PostProcess.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.0f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.6f);
                var tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.Neutral);
                var color = profile.Add<ColorAdjustments>(true);
                color.postExposure.Override(-0.1f); color.contrast.Override(8f); color.saturation.Override(-5f);
                var vig = profile.Add<Vignette>(true);
                vig.intensity.Override(0.18f);
                foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
                EditorUtility.SetDirty(profile);
            }
            // 画質の調整（既にある設定も毎回この値にそろえる）：映画的な階調・光のにじみ・色温度・周辺減光
            T Get<T>() where T : VolumeComponent { if (!profile.TryGet<T>(out var c)) { c = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(c, profile); } c.active = true; return c; }
            var tm = Get<Tonemapping>(); tm.mode.Override(TonemappingMode.ACES);
            var bl = Get<Bloom>(); bl.threshold.Override(1.05f); bl.intensity.Override(0.4f); bl.scatter.Override(0.7f); bl.highQualityFiltering.Override(true);
            // 空港らしい清潔感：わずかに明るく、白を中立に近づけ、彩度を少し抑える（赤いじゅうたんは残す）
            var ca = Get<ColorAdjustments>(); ca.postExposure.Override(0.12f); ca.contrast.Override(11f); ca.saturation.Override(-3f);
            var wb = Get<WhiteBalance>(); wb.temperature.Override(-2f); wb.tint.Override(0f);
            var vg = Get<Vignette>(); vg.intensity.Override(0.22f); vg.smoothness.Override(0.45f);
            var smh = Get<ShadowsMidtonesHighlights>(); smh.shadows.Override(new Vector4(0.98f, 0.99f, 1.04f, 0f)); smh.highlights.Override(new Vector4(1.03f, 1.0f, 0.97f, 0f));
            EditorUtility.SetDirty(profile);
            var go = new GameObject("PostProcess");
            go.transform.SetParent(world, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.sharedProfile = profile;
        }

        // =====================================================================
        // 検査レーン
        // =====================================================================

        struct Lane { public XRayMachine xray; public ConveyorBelt belt; public MetalDetectorGate gate; }

        static Lane BuildActiveLane(Transform world)
        {
            var lane = Group(world, "Lane1");
            float x = L.Lane1X;
            var lanes = new Lane();

            BuildLoadingTable(lane, x);
            var xray = BuildXRay(lane, x, true);
            lanes.xray = xray;
            lanes.belt = BuildBelt(lane, x, xray);
            BuildExitTable(lane, x);
            for (int i = 0; i < L.TrayStartZ.Length; i++) BuildTray(lane, new Vector3(x, L.BeltTop + 0.002f, L.TrayStartZ[i]), i);
            BuildOperatorDesk(lane, x, xray, lanes.belt);
            lanes.gate = BuildGate(lane, L.Gate1X, true);

            // 荷物を置く側のベルト操作ボタン
            Box(lane, "LoadButtonPedestal", new Vector3(L.LoadButtonPos.x, 0.45f, L.LoadButtonPos.z), new Vector3(0.18f, 0.9f, 0.18f), m["SteelDark"], true);
            BuildBeltButton(lane, L.LoadButtonPos, Quaternion.Euler(0, 90, 0), lanes.belt, "ベルト操作ボタン（荷物置き場）");

            // レーン番号
            SignPanel(lane, "Sign_Lane1", new Vector3(x + 0.6f, 2.9f, -2.2f), Quaternion.identity, new Vector2(1.6f, 0.55f), m["Sign"], "<b>1</b>  レーン", 0.3f, Color.white);
            Box(lane, "Sign_Lane1_Wire", new Vector3(x + 0.6f, 4.5f, -2.2f), new Vector3(0.02f, 3.0f, 0.02f), m["SteelDark"], false);
            // 停止線
            Box(lane, "StopLine", new Vector3(-0.55f, 0.006f, -1.6f), new Vector3(1.6f, 0.008f, 0.1f), m["FloorYellow"], false);
            FloorText(lane, "StopText", new Vector3(-0.55f, 0.012f, -2.0f), "ここでお待ちください\nPLEASE WAIT HERE", 0.11f, new Vector2(1.6f, 0.5f), new Color(0.95f, 0.8f, 0.15f));
            return lanes;
        }

        static void BuildClosedLane(Transform world)
        {
            var lane = Group(world, "Lane2_Closed");
            float x = L.Lane2X;
            BuildLoadingTable(lane, x);
            BuildXRay(lane, x, false);
            // 動かないベルト
            float len = L.BeltEndZ - L.BeltStartZ, cz = (L.BeltStartZ + L.BeltEndZ) / 2;
            Box(lane, "Belt", new Vector3(x, L.BeltTop - 0.05f, cz), new Vector3(0.62f, 0.1f, len), m["Rubber"], true);
            BeltFrame(lane, x, L.BeltStartZ, L.BeltEndZ);
            BuildExitTable(lane, x);
            Box(lane, "Desk", new Vector3(x - 1.4f, 0.74f, 0.6f), new Vector3(0.7f, 0.04f, 1.6f), m["Desk"], true);
            Box(lane, "DeskBody", new Vector3(x - 1.4f, 0.36f, 0.6f), new Vector3(0.66f, 0.72f, 1.56f), m["SteelDark"], true);
            BuildGate(lane, L.Gate2X, false);
            Box(lane, "Sign_Lane2_Wire", new Vector3(x + 0.6f, 4.5f, -2.2f), new Vector3(0.02f, 3.0f, 0.02f), m["SteelDark"], false);
            var closed = Group(lane, "Lane2_ClosedDecor");
            closed.gameObject.AddComponent<FacilityVisual>().Setup("lane2", false);
            SignPanel(closed, "Sign_Lane2", new Vector3(x + 0.6f, 2.9f, -2.2f), Quaternion.identity, new Vector2(2.4f, 0.55f), m["SignRed"], "<b>2</b>  閉鎖中 CLOSED", 0.2f, Color.white);
            // 入口をふさぐベルトパーティション
            Tensa(closed, new Vector3(x - 0.9f, 0, -2.6f), new Vector3(Mathf.Min(x + 1.8f, L.Gate2X + 0.9f), 0, -2.6f));
            SignStand(closed, new Vector3(x + 0.4f, 0, -2.9f), "このレーンは\n閉鎖中です\n<size=36>LANE CLOSED</size>", m["SignRed"]);
            var open = Group(lane, "Lane2_OpenDecor");
            open.gameObject.AddComponent<FacilityVisual>().Setup("lane2", true);
            SignPanel(open, "Sign_Lane2_Open", new Vector3(x + 0.6f, 2.9f, -2.2f), Quaternion.identity, new Vector2(1.6f, 0.55f), m["Sign"], "<b>2</b>  レーン", 0.3f, Color.white);
            Box(open, "Lane2_Lamp", new Vector3(L.Gate2X, 2.36f, -0.2f), new Vector3(0.5f, 0.04f, 0.08f), m["LampGreen"], false);
        }

        static void BuildLoadingTable(Transform lane, float x)
        {
            float len = L.BeltStartZ - L.LoadStartZ, cz = (L.BeltStartZ + L.LoadStartZ) / 2;
            var top = Box(lane, "LoadingTable", new Vector3(x, L.BeltTop - 0.03f, cz), new Vector3(0.7f, 0.06f, len), m["Steel"], true);
            top.GetComponent<Collider>().sharedMaterial = slippery;
            top.gameObject.AddComponent<PlacementSurface>().Setup(true, true);
            Box(lane, "LoadingTable_Body", new Vector3(x, (L.BeltTop - 0.06f) / 2, cz), new Vector3(0.62f, L.BeltTop - 0.06f, len - 0.1f), m["SteelDark"], true);
            Box(lane, "LoadingTable_Rail", new Vector3(x + 0.37f, L.BeltTop + 0.03f, cz), new Vector3(0.04f, 0.06f, len), m["Steel"], true);
        }

        static XRayMachine BuildXRay(Transform lane, float x, bool active)
        {
            var root = new GameObject(active ? "XRayMachine" : "XRayMachine_Offline").transform;
            root.SetParent(lane, false);
            root.position = new Vector3(x, 0f, 0f);
            float hl = L.XRayHalfLength, len = hl * 2f;
            float tunnelBottom = 0.68f, tunnelTop = 1.36f, top = 1.78f;
            Box(root, "Base", new Vector3(0, tunnelBottom / 2, 0), new Vector3(1.2f, tunnelBottom, len), m["Machine"], true);
            var sideL = Box(root, "SideWest", new Vector3(-0.475f, (tunnelBottom + tunnelTop) / 2, 0), new Vector3(0.25f, tunnelTop - tunnelBottom, len), m["Machine"], true);
            var sideR = Box(root, "SideEast", new Vector3(0.475f, (tunnelBottom + tunnelTop) / 2, 0), new Vector3(0.25f, tunnelTop - tunnelBottom, len), m["Machine"], true);
            var roof = Box(root, "Top", new Vector3(0, (tunnelTop + top) / 2, 0), new Vector3(1.2f, top - tunnelTop, len), m["MachineTop"], true);
            Box(root, "TunnelLiner", new Vector3(0, tunnelTop - 0.01f, 0), new Vector3(0.7f, 0.02f, len), m["Tunnel"], false);
            Box(root, "StripeWest", new Vector3(-0.603f, 1.15f, 0), new Vector3(0.01f, 0.08f, len), m["MachineStripe"], false);
            Box(root, "StripeEast", new Vector3(0.603f, 1.15f, 0), new Vector3(0.01f, 0.08f, len), m["MachineStripe"], false);
            // 遮へいカーテン（荷物は通り抜ける）
            foreach (float cz in new[] { -hl + 0.02f, hl - 0.02f })
                for (int i = 0; i < 6; i++)
                    Box(root, "Curtain", new Vector3(-0.29f + i * 0.116f, (tunnelTop + 0.82f) / 2, cz), new Vector3(0.11f, tunnelTop - 0.82f, 0.008f), m["Curtain"], false);
            // 入口・出口の枠
            foreach (float cz in new[] { -hl, hl })
            {
                Box(root, "Frame", new Vector3(0, tunnelTop + 0.03f, cz), new Vector3(0.74f, 0.06f, 0.04f), m["MachineStripe"], false);
            }
            // 製品らしい細部：台座の陰・パネルの継ぎ目・通気口・非常停止ボタン
            Box(root, "Plinth", new Vector3(0, 0.04f, 0), new Vector3(1.17f, 0.08f, len - 0.06f), m["SteelDark"], false);
            foreach (float sx in new[] { -0.6035f, 0.6035f })
            {
                for (float sz = -hl + 0.55f; sz < hl - 0.3f; sz += 0.62f)
                    Box(root, "Seam", new Vector3(sx, (top + 0.08f) / 2, sz), new Vector3(0.006f, top - 0.1f, 0.01f), m["SteelDark"], false);
                for (int i = 0; i < 7; i++)
                    Box(root, "Vent", new Vector3(sx, 0.28f + i * 0.045f, hl - 0.45f), new Vector3(0.008f, 0.018f, 0.36f), m["SteelDark"], false);
            }
            var estop = new GameObject("EmergencyStop").transform;
            estop.SetParent(root, false);
            estop.localPosition = new Vector3(-0.61f, 1.22f, -hl + 0.25f);
            estop.localRotation = Quaternion.Euler(0, 0, 90);
            Cyl(estop, "Ring", Vector3.zero, new Vector3(0.09f, 0.008f, 0.09f), m["MachineStripe"]);
            Cyl(estop, "Button", new Vector3(0, 0.02f, 0), new Vector3(0.06f, 0.02f, 0.06f), m["LampRed"]);
            Label(root, "ModelName", new Vector3(-0.61f, 1.55f, -0.2f), Quaternion.Euler(0, 90, 0), active ? "<b>AS-1000</b>  X-RAY" : "AS-1000", 0.09f, new Vector2(1.2f, 0.2f), Color.white);
            Label(root, "Warning", new Vector3(-0.61f, 1.0f, -0.65f), Quaternion.Euler(0, 90, 0), "<color=#FFD21A>⚠</color> X線注意", 0.06f, new Vector2(0.5f, 0.12f), new Color(1f, 0.85f, 0.2f));

            if (!active) return null;

            var scan = new GameObject("ScanArea").transform;
            scan.SetParent(root, false);
            scan.localPosition = new Vector3(0, (L.BeltTop + tunnelTop) / 2 + 0.02f, 0);
            scan.localScale = new Vector3(0.68f, tunnelTop - L.BeltTop - 0.04f, len - 0.1f);

            // 表示灯：上部の回転灯（検査中に点滅）と、操作員側の状態ランプ
            var beacon = Cyl(root, "Beacon", new Vector3(0.42f, top + 0.06f, -0.75f), new Vector3(0.1f, 0.06f, 0.1f), m["LampOff"]);
            var beaconLamp = beacon.gameObject.AddComponent<IndicatorLamp>();
            beaconLamp.Setup(new[] { beacon.GetComponent<Renderer>() }, m["LampOff"], m["LampGreen"], m["LampAmber"], m["LampRed"]);
            var status = Box(root, "StatusLamp", new Vector3(-0.605f, 1.3f, -0.8f), new Vector3(0.01f, 0.05f, 0.05f), m["LampOff"], false);
            var statusLamp = status.gameObject.AddComponent<IndicatorLamp>();
            statusLamp.Setup(new[] { status.GetComponent<Renderer>() }, m["LampOff"], m["LampGreen"], m["LampAmber"], m["LampRed"]);

            var xr = root.gameObject.AddComponent<XRayMachine>();
            xr.Setup(scan, statusLamp, beaconLamp);
            var panelT = new GameObject("RepairPanel").transform;
            panelT.SetParent(root, false);
            panelT.localPosition = new Vector3(-0.42f, 1.0f, -hl - 0.03f);
            var pbox = Box(panelT, "Panel", Vector3.zero, new Vector3(0.28f, 0.22f, 0.04f), m["MachineTop"], true);
            var plampT = Box(panelT, "Lamp", new Vector3(0.08f, 0.06f, -0.025f), new Vector3(0.04f, 0.04f, 0.01f), m["LampGreen"], false);
            var plamp = plampT.gameObject.AddComponent<IndicatorLamp>();
            plamp.Setup(new[] { plampT.GetComponent<Renderer>() }, m["LampOff"], m["LampGreen"], m["LampAmber"], m["LampRed"]);
            Label(panelT, "Caption", new Vector3(-0.03f, -0.02f, -0.025f), Quaternion.identity, "点検パネル", 0.04f, new Vector2(0.2f, 0.06f), Color.white);
            var rp = panelT.gameObject.AddComponent<RepairPanel>();
            rp.Configure("X線検査装置の点検パネル", pbox.GetComponent<Renderer>());
            rp.Setup(xr, plamp);
            return xr;
        }

        static void BeltFrame(Transform lane, float x, float z0, float z1)
        {
            float len = z1 - z0, cz = (z0 + z1) / 2;
            Box(lane, "BeltRailWest", new Vector3(x - 0.335f, L.BeltTop, cz), new Vector3(0.05f, 0.1f, len), m["Steel"], true).GetComponent<Collider>().sharedMaterial = slippery;
            Box(lane, "BeltRailEast", new Vector3(x + 0.335f, L.BeltTop, cz), new Vector3(0.05f, 0.1f, len), m["Steel"], true).GetComponent<Collider>().sharedMaterial = slippery;
            for (float z = z0 + 0.2f; z < z1; z += 1.4f)
            {
                if (Mathf.Abs(z) < L.XRayHalfLength + 0.1f) continue;
                Box(lane, "BeltLeg", new Vector3(x - 0.3f, (L.BeltTop - 0.1f) / 2, z), new Vector3(0.05f, L.BeltTop - 0.1f, 0.05f), m["SteelDark"], true);
                Box(lane, "BeltLeg", new Vector3(x + 0.3f, (L.BeltTop - 0.1f) / 2, z), new Vector3(0.05f, L.BeltTop - 0.1f, 0.05f), m["SteelDark"], true);
            }
        }

        static ConveyorBelt BuildBelt(Transform lane, float x, XRayMachine xray)
        {
            float len = L.BeltEndZ - L.BeltStartZ, cz = (L.BeltStartZ + L.BeltEndZ) / 2;
            var go = new GameObject("ConveyorBelt");
            go.transform.SetParent(lane, false);
            go.transform.position = new Vector3(x, L.BeltTop - 0.05f, cz);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.62f, 0.1f, len);
            col.sharedMaterial = frictionless;
            Box(go.transform, "Rubber", Vector3.zero, new Vector3(0.62f, 0.1f, len), m["Rubber"], false);
            const float spacing = 0.25f;
            int count = Mathf.FloorToInt(len / spacing);
            var stripes = new Transform[count];
            for (int i = 0; i < count; i++)
                stripes[i] = Box(go.transform, "Stripe", new Vector3(0, 0.051f, -count * spacing / 2 + i * spacing), new Vector3(0.6f, 0.002f, 0.035f), m["BeltStripe"], false);
            BeltFrame(lane, x, L.BeltStartZ, L.BeltEndZ);
            go.AddComponent<PlacementSurface>().Setup(true, true);
            var belt = go.AddComponent<ConveyorBelt>();
            belt.Setup(xray, stripes, spacing);
            return belt;
        }

        static void BuildExitTable(Transform lane, float x)
        {
            float z0 = L.BeltEndZ, z1 = L.ExitEndZ, len = z1 - z0, cz = (z0 + z1) / 2;
            var top = new GameObject("ExitRollerTable");
            top.transform.SetParent(lane, false);
            top.transform.position = new Vector3(x, L.BeltTop - 0.035f, cz);
            var col = top.AddComponent<BoxCollider>();
            col.size = new Vector3(0.62f, 0.06f, len);
            col.sharedMaterial = slippery;
            top.AddComponent<PlacementSurface>().Setup(true, true);
            for (float z = -len / 2 + 0.06f; z < len / 2; z += 0.12f)
            {
                var r = Cyl(top.transform, "Roller", new Vector3(0, 0.0f, z), new Vector3(0.05f, 0.3f, 0.05f), m["Roller"]);
                r.localRotation = Quaternion.Euler(0, 0, 90);
            }
            Box(lane, "ExitRailWest", new Vector3(x - 0.335f, L.BeltTop, cz), new Vector3(0.05f, 0.1f, len), m["Steel"], true);
            Box(lane, "ExitRailEast", new Vector3(x + 0.335f, L.BeltTop, cz), new Vector3(0.05f, 0.1f, len), m["Steel"], true);
            Box(lane, "ExitStop", new Vector3(x, L.BeltTop + 0.05f, z1 + 0.03f), new Vector3(0.72f, 0.14f, 0.06f), m["Steel"], true);
            Box(lane, "ExitBody", new Vector3(x, (L.BeltTop - 0.1f) / 2, cz), new Vector3(0.56f, L.BeltTop - 0.1f, len - 0.1f), m["SteelDark"], true);
        }

        static void BuildTray(Transform lane, Vector3 pos, int index)
        {
            var root = new GameObject("Tray_" + index);
            root.transform.SetParent(lane, false);
            root.transform.position = pos;
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.52f, 0.08f, 0.4f);
            col.center = new Vector3(0, 0.04f, 0);
            Box(root.transform, "Bottom", new Vector3(0, 0.006f, 0), new Vector3(0.52f, 0.012f, 0.4f), m["Tray"], false);
            Box(root.transform, "WallN", new Vector3(0, 0.04f, 0.195f), new Vector3(0.52f, 0.08f, 0.01f), m["Tray"], false);
            Box(root.transform, "WallS", new Vector3(0, 0.04f, -0.195f), new Vector3(0.52f, 0.08f, 0.01f), m["Tray"], false);
            Box(root.transform, "WallE", new Vector3(0.255f, 0.04f, 0), new Vector3(0.01f, 0.08f, 0.4f), m["Tray"], false);
            Box(root.transform, "WallW", new Vector3(-0.255f, 0.04f, 0), new Vector3(0.01f, 0.08f, 0.4f), m["Tray"], false);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var bag = root.AddComponent<Baggage>();
            bag.MarkAsTray();
            bag.Configure("検査用トレイ", root.GetComponentsInChildren<Renderer>());
        }

        static void BuildOperatorDesk(Transform lane, float x, XRayMachine xray, ConveyorBelt belt)
        {
            var desk = Group(lane, "OperatorDesk");
            float dx = -3.4f, z0 = -0.25f, z1 = 1.45f, cz = (z0 + z1) / 2, h = 0.76f;
            Box(desk, "Top", new Vector3(dx, h - 0.02f, cz), new Vector3(0.7f, 0.04f, z1 - z0), m["Desk"], true);
            Box(desk, "Body", new Vector3(dx + 0.15f, (h - 0.04f) / 2, cz), new Vector3(0.4f, h - 0.04f, z1 - z0 - 0.04f), m["SteelDark"], true);

            // X線モニター
            var mon = new GameObject("XRayMonitor").transform;
            mon.SetParent(desk, false);
            mon.position = L.MonitorPos;
            Box(mon, "Stand", new Vector3(0.05f, -0.3f, 0), new Vector3(0.05f, 0.24f, 0.08f), m["Black"], false);
            Box(mon, "Foot", new Vector3(0.05f, -0.44f, 0), new Vector3(0.22f, 0.02f, 0.28f), m["Black"], false);
            var bezel = Box(mon, "Bezel", Vector3.zero, new Vector3(0.04f, 0.46f, 0.76f), m["Black"], true);
            var screen = Box(mon, "Screen", new Vector3(-0.021f, 0, 0), new Vector3(0.002f, 0.42f, 0.72f), m["ScreenOff"], false);
            var text = Label(mon, "ScreenText", new Vector3(-0.024f, 0, -0.235f), Quaternion.Euler(0, 90, 0), "", 0.026f, new Vector2(0.23f, 0.38f), Color.white, TextAnchor.UpperLeft);
            var imgGo = new GameObject("ScreenImage");
            imgGo.transform.SetParent(mon, false);
            imgGo.transform.localPosition = new Vector3(-0.0235f, 0, 0.12f);
            imgGo.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var screenImage = imgGo.AddComponent<WorldImage>();
            screenImage.Setup(new Vector2(0.46f, 0.38f));
            var display = mon.gameObject.AddComponent<XRayDisplay>();
            display.Setup(xray, AssetDatabase.LoadAssetAtPath<XRayConfig>(DataDir + "/XRayConfig.asset"));
            var view = new GameObject("ViewPoint").transform;
            view.SetParent(mon, false);
            view.localPosition = new Vector3(-0.47f, 0f, 0f);
            view.localRotation = Quaternion.Euler(0, 90, 0);
            var monitor = mon.gameObject.AddComponent<XRayMonitor>();
            monitor.Configure("X線モニター", bezel.GetComponent<Renderer>());
            monitor.Setup(xray, belt, display, screen.GetComponent<Renderer>(), m["ScreenOff"], m["ScreenOn"], text, screenImage, view);

            // 操作卓：電源スイッチとベルト操作ボタン
            Box(desk, "ControlPanel", new Vector3(-3.55f, h + 0.03f, 0.18f), new Vector3(0.26f, 0.06f, 0.5f), m["MachineTop"], false);
            var sw = new GameObject("XRayPowerSwitch").transform;
            sw.SetParent(desk, false);
            sw.position = L.PowerSwitchPos;
            var swBase = Box(sw, "Base", Vector3.zero, new Vector3(0.12f, 0.03f, 0.1f), m["Black"], true);
            var lever = new GameObject("Lever").transform;
            lever.SetParent(sw, false);
            lever.localPosition = new Vector3(0, 0.015f, 0);
            var leverMesh = Box(lever, "Handle", new Vector3(0, 0.04f, 0), new Vector3(0.03f, 0.08f, 0.03f), m["SwitchRed"], false);
            Label(sw, "Caption", new Vector3(-0.075f, 0.01f, 0), Quaternion.Euler(90, 90, 0), "X線 電源", 0.025f, new Vector2(0.14f, 0.04f), Color.white);
            var power = sw.gameObject.AddComponent<PowerSwitch>();
            power.Configure("X線検査装置の電源", swBase.GetComponent<Renderer>(), leverMesh.GetComponent<Renderer>());
            power.Setup(xray, lever);

            BuildBeltButton(desk, L.BeltButtonPos, Quaternion.identity, belt, "ベルト操作ボタン");

            Box(desk, "Keyboard", new Vector3(-3.55f, h + 0.01f, 0.85f), new Vector3(0.16f, 0.02f, 0.42f), m["Black"], false);
            // 椅子
            var chair = Group(desk, "Chair");
            Box(chair, "Seat", new Vector3(-4.35f, 0.47f, 1.15f), new Vector3(0.48f, 0.08f, 0.48f), m["Chair"], true);
            Box(chair, "Back", new Vector3(-4.6f, 0.82f, 1.15f), new Vector3(0.06f, 0.6f, 0.46f), m["Chair"], true);
            Cyl(chair, "Post", new Vector3(-4.35f, 0.22f, 1.15f), new Vector3(0.06f, 0.22f, 0.06f), m["SteelDark"]);
            Box(chair, "Foot", new Vector3(-4.35f, 0.03f, 1.15f), new Vector3(0.5f, 0.04f, 0.5f), m["SteelDark"], false);
        }

        static void BuildBeltButton(Transform parent, Vector3 pos, Quaternion rot, ConveyorBelt belt, string name)
        {
            var root = new GameObject("ConveyorButton").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = rot;
            var b = Box(root, "Base", Vector3.zero, new Vector3(0.12f, 0.03f, 0.12f), m["Black"], true);
            var cap = Cyl(root, "Cap", new Vector3(0, 0.012f, 0), new Vector3(0.06f, 0.012f, 0.06f), m["ButtonGreen"]);
            var lampT = Cyl(root, "Lamp", new Vector3(0.04f, 0.018f, 0.04f), new Vector3(0.018f, 0.004f, 0.018f), m["LampOff"]);
            var lamp = lampT.gameObject.AddComponent<IndicatorLamp>();
            lamp.Setup(new[] { lampT.GetComponent<Renderer>() }, m["LampOff"], m["LampGreen"], m["LampAmber"], m["LampRed"]);
            var btn = root.gameObject.AddComponent<ConveyorButton>();
            btn.Configure(name, b.GetComponent<Renderer>(), cap.GetComponent<Renderer>());
            btn.Setup(belt, lamp, cap);
        }

        static MetalDetectorGate BuildGate(Transform lane, float x, bool active)
        {
            var root = new GameObject(active ? "MetalDetectorGate" : "MetalDetectorGate_Offline").transform;
            root.SetParent(lane, false);
            root.position = new Vector3(x, 0, 0);
            Box(root, "PostWest", new Vector3(-0.47f, 1.1f, 0), new Vector3(0.12f, 2.2f, 0.6f), m["Machine"], true);
            Box(root, "PostEast", new Vector3(0.47f, 1.1f, 0), new Vector3(0.12f, 2.2f, 0.6f), m["Machine"], true);
            Box(root, "Beam", new Vector3(0, 2.27f, 0), new Vector3(1.06f, 0.15f, 0.6f), m["MachineTop"], true);
            Box(root, "StripeW", new Vector3(-0.47f, 1.1f, -0.301f), new Vector3(0.12f, 2.2f, 0.004f), m["MachineStripe"], false);
            Box(root, "StripeE", new Vector3(0.47f, 1.1f, -0.301f), new Vector3(0.12f, 2.2f, 0.004f), m["MachineStripe"], false);
            Box(root, "Mat", new Vector3(0, 0.006f, 0), new Vector3(0.82f, 0.01f, 1.4f), m["Black"], false);
            var lampT = Box(root, "Lamp", new Vector3(0, 2.36f, -0.2f), new Vector3(0.5f, 0.04f, 0.08f), m["LampOff"], false);
            if (!active) return null;

            var lamp = lampT.gameObject.AddComponent<IndicatorLamp>();
            lamp.Setup(new[] { lampT.GetComponent<Renderer>() }, m["LampOff"], m["LampGreen"], m["LampAmber"], m["LampRed"]);
            var area = new GameObject("DetectArea").transform;
            area.SetParent(root, false);
            area.localPosition = new Vector3(0, 1.0f, 0);
            area.localScale = new Vector3(0.8f, 2.0f, 0.5f);
            var gate = root.gameObject.AddComponent<MetalDetectorGate>();
            gate.Setup(area, lamp);

            // 電源スイッチ（東側の柱の外）
            var sw = new GameObject("GatePowerSwitch").transform;
            sw.SetParent(root, false);
            sw.position = L.GateSwitchPos;
            sw.rotation = Quaternion.Euler(0, 0, -90);
            var b = Box(sw, "Base", Vector3.zero, new Vector3(0.14f, 0.04f, 0.14f), m["Black"], true);
            var lever = new GameObject("Lever").transform;
            lever.SetParent(sw, false);
            lever.localPosition = new Vector3(0, 0.02f, 0);
            var handle = Box(lever, "Handle", new Vector3(0, 0.04f, 0), new Vector3(0.03f, 0.08f, 0.03f), m["SwitchRed"], false);
            var power = sw.gameObject.AddComponent<PowerSwitch>();
            power.Configure("金属探知ゲートの電源", b.GetComponent<Renderer>(), handle.GetComponent<Renderer>());
            power.Setup(gate, lever);
            return gate;
        }

        static void BuildQueue(Transform world)
        {
            var q = Group(world, "Queue");
            // ベルトの仕切り（青いベルトのポール）
            m["Tensa"].SetColor("_BaseColor", new Color(0.08f, 0.22f, 0.7f));
            EditorUtility.SetDirty(m["Tensa"]);
            Tensa(q, new Vector3(0.45f, 0, -8.5f), new Vector3(0.45f, 0, -1.9f));
            Tensa(q, new Vector3(-1.55f, 0, -8.5f), new Vector3(-1.55f, 0, -6.0f));
            Tensa(q, new Vector3(-2.7f, 0, -9.3f), new Vector3(-2.7f, 0, -6.8f));
            Tensa(q, new Vector3(-2.7f, 0, -9.3f), new Vector3(-1.85f, 0, -9.3f));
            SignStand(q, new Vector3(1.4f, 0, -8.6f), "税関検査\n<size=36>CUSTOMS</size>", m["Sign"]);
            BuildBigSign(world);
        }

        // =====================================================================
        // 二次検査室・職員エリア・搭乗口側
        // =====================================================================

        static SwingDoor BuildSecondaryRoom(Transform world)
        {
            var room = Group(world, "SecondaryRoom");
            float x0 = L.RoomX0, x1 = L.RoomX1, z0 = L.RoomZ0, z1 = L.RoomZ1, h = L.RoomHeight, t = 0.15f;
            float dz0 = L.DoorHinge.z, dz1 = L.DoorHinge.z + L.DoorWidth;
            Box(room, "WallWestA", new Vector3(x0, h / 2, (z0 + dz0) / 2), new Vector3(t, h, dz0 - z0), m["Wall"], true);
            Box(room, "WallWestB", new Vector3(x0, h / 2, (dz1 + z1) / 2), new Vector3(t, h, z1 - dz1), m["Wall"], true);
            Box(room, "WallWestHeader", new Vector3(x0, (2.2f + h) / 2, (dz0 + dz1) / 2), new Vector3(t, h - 2.2f, dz1 - dz0), m["Wall"], true);
            Box(room, "WallSouth", new Vector3((x0 + x1) / 2, h / 2, z0), new Vector3(x1 - x0 + t, h, t), m["Wall"], true);
            Box(room, "WallNorth", new Vector3((x0 + x1) / 2, h / 2, z1), new Vector3(x1 - x0 + t, h, t), m["Wall"], true);
            Box(room, "WallEast", new Vector3(x1, h / 2, (z0 + z1) / 2), new Vector3(t, h, z1 - z0), m["Wall"], true);
            var rc = Box(room, "RoomCeiling", new Vector3((x0 + x1) / 2, h + 0.03f, (z0 + z1) / 2), new Vector3(x1 - x0 + t, 0.06f, z1 - z0 + t), m["Ceiling"], false);
            rc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(room, "RoomLight", new Vector3((x0 + x1) / 2, h - 0.01f, (z0 + z1) / 2), new Vector3(1.6f, 0.02f, 0.5f), m["CeilLight"], false);
            Box(room, "WallStripe", new Vector3(x0 - 0.08f, 1.0f, (z0 + dz0) / 2), new Vector3(0.01f, 0.12f, dz0 - z0), m["MachineStripe"], false);
            Box(room, "DoorFrame", new Vector3(x0 - 0.08f, 2.23f, (dz0 + dz1) / 2), new Vector3(0.02f, 0.06f, dz1 - dz0 + 0.1f), m["SteelDark"], false);

            // ドア（蝶番を中心に部屋の内側へ開く）
            var hinge = new GameObject("SecondaryDoor").transform;
            hinge.SetParent(room, false);
            hinge.position = L.DoorHinge;
            var panel = Box(hinge, "Panel", new Vector3(0, 1.08f, L.DoorWidth / 2), new Vector3(0.05f, 2.16f, L.DoorWidth - 0.04f), m["Door"], true);
            Box(hinge, "Handle", new Vector3(-0.05f, 1.0f, L.DoorWidth - 0.12f), new Vector3(0.04f, 0.03f, 0.14f), m["Steel"], false);
            Box(hinge, "Window", new Vector3(-0.027f, 1.55f, L.DoorWidth / 2), new Vector3(0.005f, 0.4f, 0.3f), m["Glass"], false);
            var door = hinge.gameObject.AddComponent<SwingDoor>();
            door.Configure("二次検査室のドア", panel.GetComponent<Renderer>());
            door.Setup(hinge, 95f);

            SignPanel(room, "Sign_Secondary", new Vector3(x0 - 0.09f, 2.62f, (dz0 + dz1) / 2 + 0.4f), Quaternion.Euler(0, 90, 0), new Vector2(2.4f, 0.5f), m["Sign"],
                "<b>二次検査室</b>  SECONDARY INSPECTION", 0.15f, Color.white);
            Label(room, "StaffOnly", new Vector3(x0 - 0.1f, 1.6f, dz0 - 0.5f), Quaternion.Euler(0, 90, 0), "<color=#FFD21A>関係者以外立入禁止</color>\nSTAFF ONLY", 0.08f, new Vector2(0.8f, 0.3f), Color.white);

            // 室内：検査台・棚・椅子
            float cx = (x0 + x1) / 2 + 0.3f, cz = (z0 + z1) / 2;
            Box(room, "InspectionTable", new Vector3(cx, 0.86f, cz), new Vector3(1.0f, 0.04f, 1.8f), m["Steel"], true);
            var inspTable = room.Find("InspectionTable").gameObject;
            inspTable.AddComponent<PlacementSurface>().Setup(true, true);
            inspTable.AddComponent<SecondaryInspectionTable>();
            Box(room, "InspectionTableBody", new Vector3(cx, 0.42f, cz), new Vector3(0.9f, 0.84f, 1.7f), m["SteelDark"], true);
            Box(room, "Shelf", new Vector3(x1 - 0.3f, 1.0f, cz), new Vector3(0.4f, 2.0f, 2.0f), m["Locker"], true);
            for (int i = 0; i < 4; i++) Box(room, "ShelfBoard", new Vector3(x1 - 0.52f, 0.35f + i * 0.45f, cz), new Vector3(0.02f, 0.02f, 1.96f), m["SteelDark"], false);
            Box(room, "Chair", new Vector3(cx - 1.1f, 0.45f, cz + 1.4f), new Vector3(0.45f, 0.08f, 0.45f), m["Chair"], true);
            Box(room, "SampleBox", new Vector3(x1 - 0.3f, 2.12f, cz - 0.5f), new Vector3(0.36f, 0.24f, 0.5f), m["Tray"], false);
            Label(room, "TableSign", new Vector3(cx, 0.885f, cz - 0.7f), Quaternion.Euler(90, 0, 0), "二次検査台", 0.06f, new Vector2(0.8f, 0.12f), new Color(0.2f, 0.25f, 0.3f));
            return door;
        }

        /// <summary>別室（問診室）：二次検査室の北。机と椅子が向かい合う落ち着いた部屋</summary>
        static void BuildInterviewRoom(Transform world)
        {
            var room = Group(world, "InterviewRoom");
            float x0 = L.InterviewX0, x1 = L.InterviewX1, z0 = L.InterviewZ0, z1 = L.InterviewZ1, h = L.RoomHeight, t = 0.15f;
            float dz0 = L.InterviewDoorZ0, dz1 = L.InterviewDoorZ1;
            Box(room, "WallWestA", new Vector3(x0, h / 2, (z0 + dz0) / 2), new Vector3(t, h, dz0 - z0), m["Wall"], true);
            Box(room, "WallWestB", new Vector3(x0, h / 2, (dz1 + z1) / 2), new Vector3(t, h, z1 - dz1), m["Wall"], true);
            Box(room, "WallWestHeader", new Vector3(x0, (2.2f + h) / 2, (dz0 + dz1) / 2), new Vector3(t, h - 2.2f, dz1 - dz0), m["Wall"], true);
            Box(room, "WallSouth", new Vector3((x0 + x1) / 2, h / 2, z0), new Vector3(x1 - x0 + t, h, t), m["Wall"], true);
            Box(room, "WallEast", new Vector3(x1, h / 2, (z0 + z1) / 2), new Vector3(t, h, z1 - z0), m["Wall"], true);
            Box(room, "RoomCeiling", new Vector3((x0 + x1) / 2, h + 0.03f, (z0 + z1) / 2), new Vector3(x1 - x0 + t, 0.06f, z1 - z0 + t), m["Ceiling"], false);
            Box(room, "RoomLight", new Vector3((x0 + x1) / 2, h - 0.01f, (z0 + z1) / 2), new Vector3(1.4f, 0.02f, 0.45f), m["CeilLight"], false);
            Box(room, "Carpet", new Vector3((x0 + x1) / 2 + 0.2f, 0.006f, (z0 + z1) / 2), new Vector3(x1 - x0 - 0.8f, 0.006f, z1 - z0 - 0.5f), m.ContainsKey("Carpet") ? m["Carpet"] : m["FloorDark"], false);
            Box(room, "DoorFrame", new Vector3(x0 - 0.08f, 2.23f, (dz0 + dz1) / 2), new Vector3(0.02f, 0.06f, dz1 - dz0 + 0.1f), m["SteelDark"], false);
            SignPanel(room, "Sign_Interview", new Vector3(x0 - 0.09f, 2.62f, (dz0 + dz1) / 2), Quaternion.Euler(0, 90, 0), new Vector2(1.6f, 0.4f), m["Sign"], "<b>別室</b>  INTERVIEW", 0.17f, Color.white);
            // 机と椅子（乗客は東側、職員は西側）
            var tp = L.InterviewTable;
            Box(room, "Table", new Vector3(tp.x, 0.74f, tp.z), new Vector3(1.2f, 0.04f, 0.8f), m["DeskLight"], true);
            Box(room, "TableLeg", new Vector3(tp.x, 0.36f, tp.z), new Vector3(0.12f, 0.72f, 0.12f), m["SteelDark"], true);
            foreach (var (pos, back) in new[] { (L.InterviewSeat, 0.24f), (L.InterviewOfficerSeat, -0.24f) })
            {
                Box(room, "ChairSeat", new Vector3(pos.x, 0.44f, pos.z), new Vector3(0.46f, 0.06f, 0.46f), m["Chair"], false);
                Box(room, "ChairBack", new Vector3(pos.x + back, 0.72f, pos.z), new Vector3(0.05f, 0.5f, 0.44f), m["Chair"], true);
                Box(room, "ChairLeg", new Vector3(pos.x, 0.21f, pos.z), new Vector3(0.06f, 0.42f, 0.06f), m["SteelDark"], false);
            }
            Box(room, "Folder", new Vector3(tp.x - 0.25f, 0.765f, tp.z + 0.1f), new Vector3(0.24f, 0.01f, 0.32f), m["Tray"], false);
            Box(room, "WaterCup", new Vector3(tp.x + 0.3f, 0.8f, tp.z - 0.2f), new Vector3(0.06f, 0.08f, 0.06f), m["Steel"], false);
            Box(room, "Cabinet", new Vector3(x1 - 0.35f, 0.55f, z1 - 0.45f), new Vector3(0.5f, 1.1f, 0.6f), m["Locker"], true);
            Label(room, "RoomNotice", new Vector3(x1 - 0.09f, 1.6f, (z0 + z1) / 2), Quaternion.Euler(0, 90, 0), "<b>別室での問診について</b>\n・座って落ち着いて話を聞きます\n・身体の確認は専門職員が行います\n・案内されたこと自体は違反を意味しません", 0.06f, new Vector2(1.6f, 0.6f), new Color(0.15f, 0.2f, 0.35f), TextAnchor.UpperLeft);
            Box(room, "NoticeBoard", new Vector3(x1 - 0.07f, 1.6f, (z0 + z1) / 2), new Vector3(0.02f, 0.7f, 1.7f), m["Whiteboard"], false);
            var lg = new GameObject("Light_Interview");
            lg.transform.SetParent(room, false);
            lg.transform.position = new Vector3((x0 + x1) / 2, h - 0.3f, (z0 + z1) / 2);
            var li = lg.AddComponent<Light>();
            li.type = LightType.Point; li.range = 5f; li.intensity = 5f; li.color = new Color(1f, 0.95f, 0.88f);
        }

        // =====================================================================
        // 入国・税関検査場らしい内装（入口・出口の通路、大型の案内看板、レーンの表示、ブース）
        // =====================================================================

        /// <summary>壁の開口部の外側に通路を作る（自動ドアは開いた状態）。outDir：外側の向き（+1 北／−1 南）</summary>
        static void BuildPassage(Transform parent, float xa, float xb, float innerZ, int outDir, float depth, string insideSign, string farSign)
        {
            var g = Group(parent, outDir < 0 ? "Entrance" : "Exit");
            float eh = L.EntranceHeight, w = xb - xa, cx = (xa + xb) / 2;
            float z0 = innerZ + outDir * 0.3f, z1 = innerZ + outDir * (0.3f + depth), cz = (z0 + z1) / 2;
            Box(g, "PassageFloor", new Vector3(cx, -0.05f, cz), new Vector3(w + 0.6f, 0.1f, depth + 0.1f), m["Floor"], true);
            Box(g, "PassageWallW", new Vector3(xa - 0.15f, (eh + 0.4f) / 2, cz), new Vector3(0.3f, eh + 0.4f, depth), m["Wall"], true);
            Box(g, "PassageWallE", new Vector3(xb + 0.15f, (eh + 0.4f) / 2, cz), new Vector3(0.3f, eh + 0.4f, depth), m["Wall"], true);
            Box(g, "PassageCeiling", new Vector3(cx, eh + 0.05f, cz), new Vector3(w + 0.6f, 0.1f, depth), m["Ceiling"], false);
            var glow = Mat("PassageGlow", new Color(0.95f, 0.96f, 0.98f), 0.3f, 0f, new Color(0.9f, 0.93f, 0.98f) * 1.3f);
            Box(g, "PassageEnd", new Vector3(cx, eh / 2, z1 + outDir * 0.05f), new Vector3(w + 0.6f, eh + 0.2f, 0.1f), glow, true);
            // 自動ドア（開いた状態で左右に寄っている）
            var door = Mat("AutoDoorGlass", new Color(0.78f, 0.86f, 0.9f), 0.95f, 0.1f);
            var frame = m["SteelDark"];
            foreach (var x in new[] { xa + 0.22f, xb - 0.22f })
            {
                Box(g, "AutoDoor", new Vector3(x, eh / 2 - 0.05f, z0 + outDir * 0.15f), new Vector3(0.42f, eh - 0.15f, 0.03f), door, false);
                Box(g, "AutoDoorFrame", new Vector3(x, eh - 0.1f, z0 + outDir * 0.15f), new Vector3(0.44f, 0.06f, 0.05f), frame, false);
            }
            Box(g, "DoorHeader", new Vector3(cx, eh - 0.05f, innerZ + outDir * 0.02f), new Vector3(w + 0.2f, 0.12f, 0.12f), frame, false);
            var light = new GameObject("PassageLight").AddComponent<Light>();
            light.transform.SetParent(g, false);
            light.transform.position = new Vector3(cx, eh - 0.3f, cz);
            light.type = LightType.Point; light.range = 4f; light.intensity = 3f;
            // 開口部の上の案内（検査場の内側から読める向き）
            var rot = outDir < 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            SignPanel(g, "Sign_Passage", new Vector3(cx, eh + 0.45f, innerZ - outDir * 0.08f), rot, new Vector2(w + 1.4f, 0.55f), m["SignYellow"], insideSign, 0.24f, new Color(0.05f, 0.05f, 0.08f));
            Label(g, "FarSign", new Vector3(cx, eh - 0.45f, z1 - outDir * 0.02f), outDir < 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity, farSign, 0.14f, new Vector2(w, 0.4f), new Color(0.2f, 0.25f, 0.35f));
        }

        /// <summary>天井から吊るした大型の案内看板（ピクトグラム・検査名・提出書類）とデジタル時計</summary>
        static void BuildBigSign(Transform world)
        {
            var root = new GameObject("Sign_Customs").transform;
            root.SetParent(world, false);
            root.position = new Vector3(0.6f, 4.1f, -6.6f);
            var navy = Mat("SignNavy", new Color(0.05f, 0.1f, 0.25f), 0.4f, 0f, new Color(0.04f, 0.08f, 0.2f));
            var white = Mat("SignWhite", Color.white, 0.3f, 0f, Color.white * 1.6f);
            var backlit = Mat("SignBacklit", new Color(0.9f, 0.97f, 1f), 0.3f, 0f, new Color(0.75f, 0.9f, 1f) * 1.5f);
            var backBlue = Mat("SignBacklitBlue", new Color(0.62f, 0.84f, 0.98f), 0.3f, 0f, new Color(0.45f, 0.72f, 0.95f) * 1.4f);
            Box(root, "Frame", new Vector3(0, 0, 0.08f), new Vector3(11.0f, 1.8f, 0.22f), m["SteelDark"], false);
            // ピクトグラム（書類を確認する係員）
            Box(root, "IconPanel", new Vector3(-4.65f, 0, -0.04f), new Vector3(1.55f, 1.55f, 0.04f), navy, false);
            Box(root, "IconHead", new Vector3(-4.75f, 0.33f, -0.07f), new Vector3(0.3f, 0.3f, 0.02f), white, false);
            Box(root, "IconCap", new Vector3(-4.75f, 0.52f, -0.07f), new Vector3(0.42f, 0.1f, 0.02f), white, false);
            Box(root, "IconBody", new Vector3(-4.75f, -0.25f, -0.07f), new Vector3(0.6f, 0.72f, 0.02f), white, false);
            Box(root, "IconArm", new Vector3(-5.1f, 0.08f, -0.07f), new Vector3(0.14f, 0.42f, 0.02f), white, false).localRotation = Quaternion.Euler(0, 0, -25f);
            Box(root, "IconDoc", new Vector3(-5.25f, 0.35f, -0.075f), new Vector3(0.22f, 0.3f, 0.02f), white, false);
            Box(root, "IconDocLine", new Vector3(-5.25f, 0.35f, -0.09f), new Vector3(0.14f, 0.03f, 0.01f), navy, false);
            // 検査名
            Box(root, "TitlePanel", new Vector3(-1.75f, 0, -0.04f), new Vector3(4.1f, 1.55f, 0.04f), backlit, false);
            Label(root, "Title", new Vector3(-1.75f, 0, -0.07f), Quaternion.identity, "<b>税関検査</b>\n<size=50>Customs</size>\n<size=34>税关检查　세관검사</size>", 0.3f, new Vector2(4.0f, 1.5f), new Color(0.05f, 0.1f, 0.25f));
            // 提出する書類
            Box(root, "InfoPanel", new Vector3(2.75f, 0, -0.04f), new Vector3(4.8f, 1.55f, 0.04f), backBlue, false);
            Label(root, "Info", new Vector3(2.75f, 0, -0.07f), Quaternion.identity,
                "<b>この検査場では次のものを提出してください。</b>\n1.パスポート（旅券）　2.携帯品・別送品申告書\n<size=22>Please present the following documents.\n1.Passport　2.Customs Declaration Form</size>", 0.13f, new Vector2(4.6f, 1.45f), new Color(0.05f, 0.1f, 0.25f), TextAnchor.MiddleLeft);
            foreach (var x in new[] { -4.0f, 4.0f }) Box(root, "Hanger", new Vector3(x, 1.0f, 0.08f), new Vector3(0.06f, 0.3f, 0.06f), m["SteelDark"], false);
            foreach (var x in new[] { -4.0f, 4.0f }) Cyl(root, "HangerPole", new Vector3(x, 1.5f, 0.08f), new Vector3(0.05f, 0.45f, 0.05f), m["Steel"]);
            // デジタル時計
            var clock = new GameObject("DigitalClock").transform;
            clock.SetParent(root, false);
            clock.localPosition = new Vector3(6.3f, -0.15f, 0.05f);
            Box(clock, "Body", Vector3.zero, new Vector3(1.15f, 0.48f, 0.16f), m["Black"], false);
            Label(clock, "Time", new Vector3(0, 0, -0.085f), Quaternion.identity, "10:17", 0.3f, new Vector2(1.1f, 0.45f), new Color(0.92f, 0.95f, 1f));
            Cyl(clock, "Pole", new Vector3(0, 0.9f, 0), new Vector3(0.04f, 0.65f, 0.04f), m["Steel"]);
            clock.gameObject.AddComponent<DigitalClock>();
        }

        /// <summary>レーンの番号表示・モニター・閉鎖中のブース・優先レーンの案内・壁の光の帯</summary>
        static void BuildArrivalHallDetails(Transform world)
        {
            var g = Group(world, "ArrivalHall");
            var black = Mat("HeaderBlack", new Color(0.04f, 0.04f, 0.05f), 0.5f);
            var green = Mat("HeaderGreen", new Color(0.75f, 0.85f, 0.2f), 0.4f, 0f, new Color(0.6f, 0.75f, 0.1f) * 1.2f);
            var blueLbl = Mat("HeaderBlue", new Color(0.2f, 0.5f, 0.9f), 0.4f, 0f, new Color(0.15f, 0.4f, 0.85f) * 1.2f);
            var screen = Mat("ScreenBlue", new Color(0.1f, 0.3f, 0.6f), 0.8f, 0f, new Color(0.1f, 0.3f, 0.65f) * 1.3f);
            void Header(Vector3 pos, string left, string right, string label, Material lblMat)
            {
                var h = new GameObject("LaneHeader").transform; h.SetParent(g, false); h.position = pos;
                Box(h, "Bar", Vector3.zero, new Vector3(2.7f, 0.42f, 0.12f), black, false);
                Label(h, "Left", new Vector3(-1.12f, 0, -0.065f), Quaternion.identity, $"<b>{left}</b>", 0.26f, new Vector2(0.4f, 0.4f), Color.white);
                Label(h, "Right", new Vector3(1.12f, 0, -0.065f), Quaternion.identity, $"<b>{right}</b>", 0.26f, new Vector2(0.4f, 0.4f), Color.white);
                Box(h, "Label", new Vector3(0, 0, -0.065f), new Vector3(1.6f, 0.34f, 0.01f), lblMat, false);
                Label(h, "LabelText", new Vector3(0, 0, -0.075f), Quaternion.identity, label, 0.11f, new Vector2(1.55f, 0.32f), new Color(0.05f, 0.05f, 0.08f));
                foreach (var x in new[] { -1.0f, 1.0f }) Cyl(h, "Pole", new Vector3(x, 1.2f, 0), new Vector3(0.03f, 1.0f, 0.03f), m["Steel"]);
            }

            // レーンの上のモニター
            void Monitor(Vector3 pos, string text)
            {
                var mo = new GameObject("HallMonitor").transform; mo.SetParent(g, false); mo.position = pos;
                Box(mo, "Body", Vector3.zero, new Vector3(1.3f, 0.6f, 0.08f), black, false);
                Box(mo, "Screen", new Vector3(0, 0, -0.045f), new Vector3(1.2f, 0.52f, 0.01f), screen, false);
                Label(mo, "Text", new Vector3(0, 0, -0.055f), Quaternion.identity, text, 0.1f, new Vector2(1.15f, 0.5f), Color.white);
                Cyl(mo, "Pole", new Vector3(0, 1.0f, 0), new Vector3(0.03f, 0.7f, 0.03f), m["Steel"]);
            }
            Monitor(new Vector3(-4.6f, 3.6f, -3.2f), "<b>到着便のご案内</b>\nARRIVALS\nSK702  到着済み");
            Monitor(new Vector3(5.0f, 3.6f, -3.2f), "<b>税関検査</b>\n申告書をご用意ください\nPlease prepare your form");
            // 閉鎖中のブース（番号付き）
            var white = m["DeskLight"];
            var glass = Mat("BoothGlass", new Color(0.82f, 0.9f, 0.94f), 0.95f, 0.05f);
            for (int i = 0; i < 2; i++)
            {
                float bx = 5.6f + i * 1.4f, bz = -9.2f;
                Box(g, "BoothCounter", new Vector3(bx, 0.55f, bz), new Vector3(1.2f, 1.1f, 0.6f), white, true);
                Box(g, "BoothTop", new Vector3(bx, 1.12f, bz), new Vector3(1.26f, 0.04f, 0.66f), m["SteelDark"], false);
                Box(g, "BoothGlass", new Vector3(bx, 1.55f, bz + 0.05f), new Vector3(1.1f, 0.8f, 0.02f), glass, true);
                Box(g, "BoothMonitor", new Vector3(bx + 0.3f, 1.3f, bz + 0.18f), new Vector3(0.36f, 0.26f, 0.04f), m["Black"], false);
                SignPanel(g, "BoothClosed", new Vector3(bx, 0.85f, bz - 0.32f), Quaternion.identity, new Vector2(0.7f, 0.22f), m["SwitchRed"], "<b>Closed</b>　休止中", 0.1f, Color.white);
                Header(new Vector3(bx, 2.55f, bz + 0.1f), $"{5 + i * 2}", $"{6 + i * 2}", "<b>税関検査</b>\nCUSTOMS", green);
            }
            // 優先レーンの案内
            var purple = Mat("PriorityPurple", new Color(0.55f, 0.15f, 0.45f), 0.4f, 0f, new Color(0.4f, 0.08f, 0.32f));
            Cyl(g, "PriorityPole", new Vector3(4.75f, 0.9f, -8.3f), new Vector3(0.05f, 0.9f, 0.05f), m["Steel"]);
            SolidVolume(g, "PrioritySignCollider", new Vector3(4.75f, 1.0f, -8.31f), new Vector3(0.78f, 2.0f, 0.3f)); // 立て看板を通り抜けない
            Cyl(g, "PriorityBase", new Vector3(4.75f, 0.015f, -8.3f), new Vector3(0.35f, 0.015f, 0.35f), m["SteelDark"]);
            SignPanel(g, "Sign_Priority", new Vector3(4.75f, 1.55f, -8.33f), Quaternion.identity, new Vector2(0.75f, 1.0f), purple,
                "<b>優先レーン</b>\n<size=60>Priority Lane</size>\n<size=50>車いすの方・妊娠中の方\n小さなお子様連れの方</size>", 0.09f, Color.white);
            // 壁の光の帯（明るい奥の壁）
            var strip = Mat("LightStrip", new Color(1f, 0.98f, 0.94f), 0.5f, 0f, new Color(1f, 0.96f, 0.88f) * 1.8f);
            float hx = L.HallHalfX, hz = L.HallHalfZ;
            Box(g, "StripSouthL", new Vector3((-hx + L.EntranceX0) / 2, 2.75f, -hz + 0.03f), new Vector3(L.EntranceX0 + hx - 0.4f, 0.08f, 0.02f), strip, false);
            Box(g, "StripSouthR", new Vector3((L.EntranceX1 + hx) / 2, 2.75f, -hz + 0.03f), new Vector3(hx - L.EntranceX1 - 0.4f, 0.08f, 0.02f), strip, false);
            Box(g, "StripEast", new Vector3(hx - 0.03f, 2.75f, -5f), new Vector3(0.02f, 0.08f, 9f), strip, false);
            foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildBaggageCarts(Transform world)
        {
            var g = Group(world, "BaggageCarts");
            Transform Cart(string name, Vector3 pos, Material panel)
            {
                var root = new GameObject(name).transform;
                root.SetParent(g, false);
                root.position = pos;
                var deck = Box(root, "Deck", new Vector3(0, 0.6f, 0), new Vector3(0.8f, 0.05f, 0.55f), m["Steel"], true);
                Box(root, "Body", new Vector3(0, 0.32f, 0), new Vector3(0.74f, 0.5f, 0.5f), panel, true);
                Box(root, "Handle", new Vector3(-0.42f, 0.9f, 0), new Vector3(0.03f, 0.6f, 0.5f), m["SteelDark"], false);
                foreach (var p in new[] { new Vector3(-0.3f, 0.04f, 0.2f), new Vector3(0.3f, 0.04f, 0.2f), new Vector3(-0.3f, 0.04f, -0.2f), new Vector3(0.3f, 0.04f, -0.2f) })
                    Cyl(root, "Wheel", p, new Vector3(0.08f, 0.03f, 0.08f), m["Black"]).localRotation = Quaternion.Euler(90, 0, 0);
                return root;
            }
            // 研修用の荷物（検査データから荷物を受け取る）
            var disp = Cart("BaggageDispenser", L.DispenserPos, m["MachineStripe"]);
            for (int i = 0; i < 3; i++)
                Box(disp, "Bag", new Vector3(-0.15f + i * 0.17f, 0.75f + (i % 2) * 0.02f, 0), new Vector3(0.15f, 0.26f, 0.42f), i == 1 ? m["SwitchRed"] : m["Chair"], false);
            var d = disp.gameObject.AddComponent<BaggageDispenser>();
            d.Configure("研修用の荷物（検査データ）", disp.GetComponentsInChildren<Renderer>());
            SignStand(g, L.DispenserPos + new Vector3(-0.2f, 0, -0.55f), "研修用の荷物\n<size=34>TRAINING BAGS</size>", m["Sign"]);
            // 検査済み荷物の回収カート
            var ret = Cart("BaggageReturn", L.ReturnCartPos, m["ButtonGreen"]);
            var r = ret.gameObject.AddComponent<BaggageReturn>();
            r.Configure("検査済み荷物の回収カート", ret.GetComponentsInChildren<Renderer>());
            SignStand(g, L.ReturnCartPos + new Vector3(-0.2f, 0, 0.55f), "検査済み荷物\n回収\n<size=34>RETURN</size>", m["Sign"]);
        }

        /// <summary>施設の拡張場所：建てると施設が現れ、建てるまでは「拡張予定地」を表示する</summary>
        static void BuildFacilityZones(Transform world)
        {
            var g = Group(world, "Facilities");
            Transform Zone(string id, string name, Vector3 center, Vector2 size, float signYaw)
            {
                var built = Group(g, "Facility_" + id);
                built.gameObject.AddComponent<FacilityVisual>().Setup(id, true);
                var plan = Group(g, "Planned_" + id);
                plan.gameObject.AddComponent<FacilityVisual>().Setup(id, false);
                float hx = size.x / 2f, hz = size.y / 2f;
                Box(plan, "LineN", center + new Vector3(0, 0.006f, hz), new Vector3(size.x, 0.008f, 0.06f), m["FloorYellow"], false);
                Box(plan, "LineS", center + new Vector3(0, 0.006f, -hz), new Vector3(size.x, 0.008f, 0.06f), m["FloorYellow"], false);
                Box(plan, "LineE", center + new Vector3(hx, 0.006f, 0), new Vector3(0.06f, 0.008f, size.y), m["FloorYellow"], false);
                Box(plan, "LineW", center + new Vector3(-hx, 0.006f, 0), new Vector3(0.06f, 0.008f, size.y), m["FloorYellow"], false);
                FloorText(plan, "PlanText", center + new Vector3(0, 0.012f, 0), $"拡張予定地\n{name}", 0.22f, size * 0.9f, new Color(0.95f, 0.8f, 0.15f));
                SignPanel(built, "Sign", center + new Vector3(0, 2.6f, 0), Quaternion.Euler(0, signYaw, 0), new Vector2(2.4f, 0.45f), m["Sign"], $"<b>{name}</b>", 0.2f, Color.white);
                return built;
            }
            // スタッフルーム（北西）
            var staff = Zone("staffroom", "スタッフルーム", new Vector3(-10f, 0, 4.7f), new Vector2(3.0f, 2.2f), -90f);
            Box(staff, "Table", new Vector3(-10.2f, 0.72f, 4.7f), new Vector3(1.6f, 0.04f, 0.9f), m["DeskLight"], true);
            Box(staff, "TableLeg", new Vector3(-10.2f, 0.35f, 4.7f), new Vector3(0.1f, 0.7f, 0.1f), m["SteelDark"], false);
            foreach (var cz in new[] { 4.0f, 5.4f }) Box(staff, "Chair", new Vector3(-10.2f, 0.45f, cz), new Vector3(0.45f, 0.08f, 0.45f), m["Chair"], true);
            Box(staff, "CoffeeMachine", new Vector3(-11.7f, 0.9f, 5.4f), new Vector3(0.4f, 0.6f, 0.4f), m["Black"], true);
            Box(staff, "Counter", new Vector3(-11.7f, 0.45f, 5.0f), new Vector3(0.5f, 0.9f, 1.2f), m["Locker"], true);
            // 検疫検査室（北西の奥）
            var q = Zone("quarantine_room", "検疫検査室", new Vector3(-9.9f, 0, 8.0f), new Vector2(3.4f, 3.2f), -90f);
            Box(q, "WallS", new Vector3(-10.4f, 1.2f, 6.4f), new Vector3(2.4f, 2.4f, 0.12f), m["Wall"], true);
            Box(q, "WallE", new Vector3(-8.2f, 1.2f, 8.6f), new Vector3(0.12f, 2.4f, 2.0f), m["Wall"], true);
            Box(q, "Stripe", new Vector3(-8.13f, 1.0f, 8.6f), new Vector3(0.01f, 0.12f, 2.0f), m["ButtonGreen"], false);
            Box(q, "Table", new Vector3(-10.6f, 0.86f, 8.4f), new Vector3(1.6f, 0.04f, 0.8f), m["Steel"], true);
            Box(q, "TableBody", new Vector3(-10.6f, 0.42f, 8.4f), new Vector3(1.5f, 0.84f, 0.7f), m["SteelDark"], true);
            Box(q, "Bin", new Vector3(-11.6f, 0.4f, 7.2f), new Vector3(0.5f, 0.8f, 0.5f), m["ButtonGreen"], true);
            // 犬舎（南西）
            var k = Zone("kennel", "犬舎（探知犬ユニット）", new Vector3(-10.4f, 0, -8.6f), new Vector2(2.6f, 2.0f), -90f);
            Box(k, "House", new Vector3(-10.8f, 0.45f, -8.8f), new Vector3(1.0f, 0.9f, 0.9f), m["Locker"], true);
            Box(k, "Roof", new Vector3(-10.8f, 1.0f, -8.8f), new Vector3(1.15f, 0.08f, 1.0f), m["SwitchRed"], false);
            Box(k, "Door", new Vector3(-10.29f, 0.35f, -8.8f), new Vector3(0.02f, 0.5f, 0.4f), m["Black"], false);
            Cyl(k, "Bowl", new Vector3(-9.8f, 0.04f, -8.2f), new Vector3(0.3f, 0.04f, 0.3f), m["Steel"]);
            // 設備管理室（北側）
            var mt = Zone("maintenance_room", "設備管理室", new Vector3(-4.6f, 0, 8.6f), new Vector2(3.0f, 1.8f), 180f);
            Box(mt, "Rack", new Vector3(-5.6f, 0.9f, 9.3f), new Vector3(0.9f, 1.8f, 0.45f), m["Locker"], true);
            Box(mt, "Bench", new Vector3(-4.1f, 0.45f, 9.2f), new Vector3(1.4f, 0.9f, 0.6f), m["SteelDark"], true);
            Box(mt, "Toolbox", new Vector3(-4.1f, 0.98f, 9.2f), new Vector3(0.5f, 0.16f, 0.25f), m["SwitchRed"], false);
            Box(mt, "SparePart", new Vector3(-3.6f, 0.98f, 9.15f), new Vector3(0.3f, 0.16f, 0.3f), m["Machine"], false);
            // 情報分析室（南東）
            var a = Zone("analysis_room", "情報分析室", new Vector3(9.6f, 0, -8.2f), new Vector2(3.6f, 2.6f), 90f);
            Box(a, "Desk", new Vector3(10.6f, 0.74f, -8.2f), new Vector3(0.8f, 0.04f, 2.4f), m["Desk"], true);
            Box(a, "DeskBody", new Vector3(10.75f, 0.36f, -8.2f), new Vector3(0.5f, 0.72f, 2.3f), m["SteelDark"], true);
            for (int i = 0; i < 3; i++)
            {
                Box(a, "Monitor", new Vector3(10.8f, 1.1f, -9.0f + i * 0.8f), new Vector3(0.04f, 0.42f, 0.7f), m["Black"], false);
                Box(a, "Screen", new Vector3(10.775f, 1.1f, -9.0f + i * 0.8f), new Vector3(0.002f, 0.38f, 0.66f), m["ScreenPC"], false);
            }
            Box(a, "Server", new Vector3(11.6f, 1.0f, -9.3f), new Vector3(0.6f, 2.0f, 0.7f), m["Black"], true);
        }

        /// <summary>大型貨物検査エリア（東）：大型X線ゲート・床のコンベア・モニター・貨物検査端末。施設を建てると現れる</summary>
        static (ConveyorBelt belt, XRayMachine machine, Transform spawn) BuildCargoArea(Transform world)
        {
            var g = Group(world, "CargoArea");
            var built = Group(g, "Facility_cargo_area");
            built.gameObject.AddComponent<FacilityVisual>().Setup("cargo_area", true);
            var plan = Group(g, "Planned_cargo_area");
            plan.gameObject.AddComponent<FacilityVisual>().Setup("cargo_area", false);
            Vector3 center = new Vector3(9.4f, 0, -2.9f);
            foreach (var (pos, size) in new[] { (new Vector3(9.4f, 0.006f, 0.5f), new Vector3(4.0f, 0.008f, 0.06f)), (new Vector3(9.4f, 0.006f, -6.3f), new Vector3(4.0f, 0.008f, 0.06f)), (new Vector3(7.4f, 0.006f, -2.9f), new Vector3(0.06f, 0.008f, 6.8f)), (new Vector3(11.4f, 0.006f, -2.9f), new Vector3(0.06f, 0.008f, 6.8f)) })
                Box(plan, "Line", pos, size, m["FloorYellow"], false);
            FloorText(plan, "PlanText", center + new Vector3(0, 0.012f, 0), "拡張予定地\n大型貨物検査エリア", 0.3f, new Vector2(3.6f, 2f), new Color(0.95f, 0.8f, 0.15f));

            float bx = 9.6f, z0 = -6.2f, z1 = 0.3f, top = 0.5f;
            Box(built, "Floor", new Vector3(9.4f, 0.004f, -2.9f), new Vector3(4.0f, 0.006f, 6.8f), m["FloorDark"], false);
            // 大型X線ゲート
            var gate = new GameObject("CargoXRay").transform;
            gate.SetParent(built, false);
            gate.position = new Vector3(bx, 0, -3.0f);
            Box(gate, "PostW", new Vector3(-0.85f, 1.2f, 0), new Vector3(0.3f, 2.4f, 0.9f), m["Machine"], true);
            Box(gate, "PostE", new Vector3(0.85f, 1.2f, 0), new Vector3(0.3f, 2.4f, 0.9f), m["Machine"], true);
            Box(gate, "Beam", new Vector3(0, 2.55f, 0), new Vector3(2.0f, 0.4f, 0.9f), m["MachineTop"], true);
            Box(gate, "Stripe", new Vector3(0, 2.55f, -0.46f), new Vector3(2.0f, 0.1f, 0.01f), m["MachineStripe"], false);
            Label(gate, "Name", new Vector3(0, 2.55f, -0.47f), Quaternion.identity, "<b>CARGO X-RAY</b>", 0.16f, new Vector2(1.8f, 0.3f), Color.white);
            foreach (float cz in new[] { -0.45f, 0.45f })
                for (int i = 0; i < 8; i++) Box(gate, "Curtain", new Vector3(-0.63f + i * 0.18f, 1.35f, cz), new Vector3(0.17f, 1.7f, 0.01f), m["Curtain"], false);
            var scan = new GameObject("ScanArea").transform;
            scan.SetParent(gate, false);
            scan.localPosition = new Vector3(0, top + 0.5f, 0);
            scan.localScale = new Vector3(1.3f, 0.9f, 2.8f);
            var beacon = Cyl(gate, "Beacon", new Vector3(0.7f, 2.82f, -0.3f), new Vector3(0.14f, 0.07f, 0.14f), m["LampOff"]);
            var bl = beacon.gameObject.AddComponent<IndicatorLamp>();
            bl.Setup(new[] { beacon.GetComponent<Renderer>() }, m["LampOff"], m["LampGreen"], m["LampAmber"], m["LampRed"]);
            var status = Box(gate, "Status", new Vector3(-1.005f, 1.6f, -0.3f), new Vector3(0.01f, 0.06f, 0.06f), m["LampOff"], false);
            var sl = status.gameObject.AddComponent<IndicatorLamp>();
            sl.Setup(new[] { status.GetComponent<Renderer>() }, m["LampOff"], m["LampGreen"], m["LampAmber"], m["LampRed"]);
            var machine = gate.gameObject.AddComponent<XRayMachine>();
            machine.Setup(scan, sl, bl);
            // 床のコンベア
            var bgo = new GameObject("CargoBelt");
            bgo.transform.SetParent(built, false);
            bgo.transform.position = new Vector3(bx, top - 0.05f, (z0 + z1) / 2f);
            var bcol = bgo.AddComponent<BoxCollider>();
            bcol.size = new Vector3(1.1f, 0.1f, z1 - z0);
            bcol.sharedMaterial = frictionless;
            Box(bgo.transform, "Rubber", Vector3.zero, new Vector3(1.1f, 0.1f, z1 - z0), m["Rubber"], false);
            Box(bgo.transform, "Base", new Vector3(0, -0.22f, 0), new Vector3(1.0f, 0.35f, z1 - z0), m["SteelDark"], false);
            int count = Mathf.FloorToInt((z1 - z0) / 0.3f);
            var stripes = new Transform[count];
            for (int i = 0; i < count; i++) stripes[i] = Box(bgo.transform, "Stripe", new Vector3(0, 0.051f, -count * 0.15f + i * 0.3f), new Vector3(1.08f, 0.002f, 0.05f), m["BeltStripe"], false);
            Box(built, "RailW", new Vector3(bx - 0.6f, top + 0.05f, (z0 + z1) / 2f), new Vector3(0.06f, 0.2f, z1 - z0), m["Steel"], true).GetComponent<Collider>().sharedMaterial = slippery;
            Box(built, "RailE", new Vector3(bx + 0.6f, top + 0.05f, (z0 + z1) / 2f), new Vector3(0.06f, 0.2f, z1 - z0), m["Steel"], true).GetComponent<Collider>().sharedMaterial = slippery;
            Box(built, "EndStop", new Vector3(bx, top + 0.15f, z1 + 0.05f), new Vector3(1.26f, 0.3f, 0.1f), m["SignYellow"], true);
            var belt = bgo.AddComponent<ConveyorBelt>();
            belt.Setup(machine, stripes, 0.3f);
            belt.Speed = 0.6f; // 大型貨物のベルト（テンポ改善で 0.4 → 0.6）
            var spawn = new GameObject("CargoSpawn").transform;
            spawn.SetParent(built, false);
            spawn.position = new Vector3(bx, top + 0.003f, z0 + 0.65f);
            // 操作卓：モニター・電源・コンベアのボタン・貨物検査端末
            float dx = 7.95f;
            Box(built, "Desk", new Vector3(dx, 0.74f, -2.0f), new Vector3(0.7f, 0.04f, 2.6f), m["Desk"], true);
            Box(built, "DeskBody", new Vector3(dx + 0.15f, 0.36f, -2.0f), new Vector3(0.4f, 0.72f, 2.5f), m["SteelDark"], true);
            var mon = new GameObject("CargoMonitor").transform;
            mon.SetParent(built, false);
            mon.position = new Vector3(dx + 0.2f, 1.22f, -2.6f);
            Box(mon, "Stand", new Vector3(0.05f, -0.3f, 0), new Vector3(0.05f, 0.24f, 0.08f), m["Black"], false);
            var bezel = Box(mon, "Bezel", Vector3.zero, new Vector3(0.04f, 0.46f, 0.76f), m["Black"], true);
            var screen = Box(mon, "Screen", new Vector3(-0.021f, 0, 0), new Vector3(0.002f, 0.42f, 0.72f), m["ScreenOff"], false);
            var text = Label(mon, "ScreenText", new Vector3(-0.024f, 0, -0.235f), Quaternion.Euler(0, 90, 0), "", 0.026f, new Vector2(0.23f, 0.38f), Color.white, TextAnchor.UpperLeft);
            var imgGo = new GameObject("ScreenImage");
            imgGo.transform.SetParent(mon, false);
            imgGo.transform.localPosition = new Vector3(-0.0235f, 0, 0.12f);
            imgGo.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var wimg = imgGo.AddComponent<WorldImage>();
            wimg.Setup(new Vector2(0.46f, 0.38f));
            var view = new GameObject("ViewPoint").transform;
            view.SetParent(mon, false);
            view.localPosition = new Vector3(-0.47f, 0f, 0f);
            view.localRotation = Quaternion.Euler(0, 90, 0);
            var display = mon.gameObject.AddComponent<XRayDisplay>();
            display.Setup(machine, AssetDatabase.LoadAssetAtPath<XRayConfig>(DataDir + "/XRayConfig.asset"));
            var monitor = mon.gameObject.AddComponent<XRayMonitor>();
            monitor.Configure("大型貨物X線モニター", bezel.GetComponent<Renderer>());
            monitor.Setup(machine, belt, display, screen.GetComponent<Renderer>(), m["ScreenOff"], m["ScreenOn"], text, wimg, view);
            var sw = new GameObject("CargoPowerSwitch").transform;
            sw.SetParent(built, false);
            sw.position = new Vector3(dx - 0.15f, 0.79f, -1.65f);
            var swBase = Box(sw, "Base", Vector3.zero, new Vector3(0.12f, 0.03f, 0.1f), m["Black"], true);
            var lever = new GameObject("Lever").transform;
            lever.SetParent(sw, false);
            lever.localPosition = new Vector3(0, 0.015f, 0);
            var handle = Box(lever, "Handle", new Vector3(0, 0.04f, 0), new Vector3(0.03f, 0.08f, 0.03f), m["SwitchRed"], false);
            var power = sw.gameObject.AddComponent<PowerSwitch>();
            power.Configure("大型X線ゲートの電源", swBase.GetComponent<Renderer>(), handle.GetComponent<Renderer>());
            power.Setup(machine, lever);
            BuildBeltButton(built, new Vector3(dx - 0.15f, 0.79f, -1.35f), Quaternion.identity, belt, "コンベア操作ボタン");
            var pc = new GameObject("CargoTerminal").transform;
            pc.SetParent(built, false);
            pc.position = new Vector3(dx + 0.2f, 1.05f, -1.0f);
            var pbezel = Box(pc, "Bezel", Vector3.zero, new Vector3(0.04f, 0.36f, 0.58f), m["Black"], true);
            Box(pc, "Screen", new Vector3(-0.021f, 0, 0), new Vector3(0.002f, 0.32f, 0.54f), m["ScreenPC"], false);
            Label(pc, "ScreenText", new Vector3(-0.024f, 0, 0), Quaternion.Euler(0, 90, 0), "<b>CARGO TERMINAL</b>\n<size=30>［E］貨物の申告と判断</size>", 0.035f, new Vector2(0.5f, 0.28f), new Color(0.75f, 0.9f, 1f));
            Box(pc, "Stand", new Vector3(0.03f, -0.22f, 0), new Vector3(0.05f, 0.1f, 0.08f), m["Black"], false);
            var term = pc.gameObject.AddComponent<CargoTerminal>();
            term.Configure("貨物検査端末", pbezel.GetComponent<Renderer>());
            SignPanel(built, "Sign", new Vector3(9.4f, 3.2f, -6.6f), Quaternion.identity, new Vector2(3.6f, 0.5f), m["Sign"], "<b>大型貨物検査エリア</b>  CARGO INSPECTION", 0.2f, Color.white);
            return (belt, machine, spawn);
        }

        /// <summary>警察犬とハンドラー（雇用し、犬舎があると現れる）</summary>
        static void BuildDogUnit(Transform world, Material uniform)
        {
            var root = new GameObject("DogUnit").transform;
            root.SetParent(world, false);
            root.position = L.DogPos;
            root.rotation = Quaternion.Euler(0, -90f, 0);
            var vis = Group(root, "Visual");
            var dog = Group(vis, "Dog");
            var brown = Mat("Dog_Brown", new Color(0.45f, 0.3f, 0.16f), 0.3f);
            var dark = Mat("Dog_Dark", new Color(0.12f, 0.09f, 0.07f), 0.3f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(dog, false);
            body.transform.localPosition = new Vector3(0, 0.42f, 0);
            body.transform.localRotation = Quaternion.Euler(90, 0, 0);
            body.transform.localScale = new Vector3(0.24f, 0.33f, 0.26f);
            body.GetComponent<Renderer>().sharedMaterial = brown;
            var tan = Mat("Dog_Tan", new Color(0.62f, 0.44f, 0.24f), 0.3f);
            var black = Mat("Dog_Nose", new Color(0.03f, 0.03f, 0.03f), 0.8f);
            Transform Caps(Transform par, string n, Vector3 pos, Vector3 rot, Vector3 sc, Material mat)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = n; g.transform.SetParent(par, false);
                g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(rot); g.transform.localScale = sc;
                g.GetComponent<Renderer>().sharedMaterial = mat;
                return g.transform;
            }
            // シェパード風：鞍形の黒い背・胸・首・頭・口吻・立ち耳
            Caps(dog, "Saddle", new Vector3(0, 0.5f, -0.04f), new Vector3(90, 0, 0), new Vector3(0.2f, 0.27f, 0.12f), dark);
            Sphere(dog, "Chest", new Vector3(0, 0.44f, 0.2f), new Vector3(0.25f, 0.27f, 0.25f), tan);
            Caps(dog, "Neck", new Vector3(0, 0.58f, 0.3f), new Vector3(35, 0, 0), new Vector3(0.14f, 0.12f, 0.14f), brown);
            var headT = Group(dog, "HeadGroup");
            headT.localPosition = new Vector3(0, 0.68f, 0.38f);
            Sphere(headT, "Head", Vector3.zero, new Vector3(0.17f, 0.15f, 0.19f), brown);
            Caps(headT, "Muzzle", new Vector3(0, -0.025f, 0.11f), new Vector3(90, 0, 0), new Vector3(0.085f, 0.08f, 0.075f), dark);
            Sphere(headT, "Nose", new Vector3(0, -0.01f, 0.185f), new Vector3(0.035f, 0.03f, 0.03f), black);
            Sphere(headT, "EyeL", new Vector3(-0.045f, 0.025f, 0.08f), new Vector3(0.022f, 0.022f, 0.015f), black);
            Sphere(headT, "EyeR", new Vector3(0.045f, 0.025f, 0.08f), new Vector3(0.022f, 0.022f, 0.015f), black);
            Box(headT, "EarL", new Vector3(-0.05f, 0.1f, -0.02f), new Vector3(0.05f, 0.09f, 0.015f), dark, false).localRotation = Quaternion.Euler(0, 0, 18);
            Box(headT, "EarR", new Vector3(0.05f, 0.1f, -0.02f), new Vector3(0.05f, 0.09f, 0.015f), dark, false).localRotation = Quaternion.Euler(0, 0, -18);
            foreach (var p in new[] { new Vector3(-0.075f, 0.17f, 0.2f), new Vector3(0.075f, 0.17f, 0.2f), new Vector3(-0.075f, 0.17f, -0.22f), new Vector3(0.075f, 0.17f, -0.22f) })
            {
                Caps(dog, "Leg", p, Vector3.zero, new Vector3(0.065f, 0.17f, 0.065f), p.z > 0 ? tan : brown);
                Sphere(dog, "Paw", new Vector3(p.x, 0.025f, p.z + 0.025f), new Vector3(0.07f, 0.045f, 0.09f), tan);
            }
            var tail = new GameObject("Tail").transform;
            tail.SetParent(dog, false);
            tail.localPosition = new Vector3(0, 0.5f, -0.3f);
            Caps(tail, "TailMesh", new Vector3(0, -0.08f, -0.08f), new Vector3(-50, 0, 0), new Vector3(0.05f, 0.13f, 0.05f), dark);
            Box(dog, "Vest", new Vector3(0, 0.47f, 0.02f), new Vector3(0.265f, 0.13f, 0.2f), m["ButtonGreen"], false);
            Label(dog, "VestLabel", new Vector3(0.135f, 0.47f, 0.02f), Quaternion.Euler(0, -90, 0), "<b>K-9</b>", 0.05f, new Vector2(0.18f, 0.08f), Color.white);
            dog.localPosition = new Vector3(0, 0, 0.2f);
            // ハンドラー（制服の職員）
            var handler = new GameObject("Handler");
            handler.transform.SetParent(vis, false);
            handler.transform.localPosition = new Vector3(0.6f, 0, 0.1f);
            var unit = root.gameObject.AddComponent<DogUnit>();
            unit.Setup(vis, dog, tail);
            var hb = handler.AddComponent<DogHandlerVisual>();
            hb.Setup(uniform);
            vis.gameObject.SetActive(false);
        }

        static void BuildStaffArea(Transform world)
        {
            var g = Group(world, "StaffArea");
            float wx = -L.HallHalfX;
            // 業務端末の机
            var tp = L.TerminalPos;
            Box(g, "TerminalDesk", new Vector3(wx + 0.7f, 0.74f, tp.z), new Vector3(1.0f, 0.04f, 1.8f), m["DeskLight"], true);
            Box(g, "TerminalDeskBody", new Vector3(wx + 0.45f, 0.36f, tp.z), new Vector3(0.5f, 0.72f, 1.76f), m["SteelDark"], true);
            var pc = new GameObject("TerminalPC").transform;
            pc.SetParent(g, false);
            pc.position = tp;
            var bezel = Box(pc, "Bezel", Vector3.zero, new Vector3(0.04f, 0.36f, 0.58f), m["Black"], true);
            Box(pc, "Screen", new Vector3(0.021f, 0, 0), new Vector3(0.002f, 0.32f, 0.54f), m["ScreenPC"], false);
            Label(pc, "ScreenText", new Vector3(0.024f, 0, 0), Quaternion.Euler(0, -90, 0),
                "<b>SECURITY TERMINAL</b>\n<size=30>職員ログイン済み\n［E］で業務端末を開く</size>", 0.035f, new Vector2(0.5f, 0.28f), new Color(0.75f, 0.9f, 1f));
            Box(pc, "Stand", new Vector3(-0.03f, -0.22f, 0), new Vector3(0.05f, 0.1f, 0.08f), m["Black"], false);
            Box(pc, "Foot", new Vector3(-0.03f, -0.27f, 0), new Vector3(0.2f, 0.02f, 0.24f), m["Black"], false);
            Box(g, "PCKeyboard", new Vector3(tp.x + 0.35f, 0.77f, tp.z), new Vector3(0.16f, 0.02f, 0.44f), m["Black"], false);
            Box(g, "PCTower", new Vector3(wx + 0.4f, 0.98f, tp.z - 0.65f), new Vector3(0.4f, 0.44f, 0.2f), m["Black"], false);
            var terminal = pc.gameObject.AddComponent<TerminalPC>();
            terminal.Configure("業務端末（パソコン）", bezel.GetComponent<Renderer>());
            Box(g, "TerminalChair", new Vector3(wx + 1.5f, 0.47f, tp.z + 1.1f), new Vector3(0.48f, 0.08f, 0.48f), m["Chair"], true);

            // ホワイトボード
            Box(g, "Whiteboard", new Vector3(wx + 0.03f, 1.6f, -1.4f), new Vector3(0.03f, 1.1f, 2.0f), m["Whiteboard"], false);
            Label(g, "WhiteboardText", new Vector3(wx + 0.05f, 1.6f, -1.4f), Quaternion.Euler(0, -90, 0),
                "<b>本日の業務</b>\n・新人研修：検査レーンの設備確認\n・X線装置の起動 → ベルト稼働\n・金属探知ゲートの動作確認\n・二次検査室の確認\n\n<color=#C03030>安全第一！ 確認・報告を徹底</color>",
                0.07f, new Vector2(1.9f, 1.0f), new Color(0.15f, 0.2f, 0.35f), TextAnchor.UpperLeft);
            // ロッカー
            for (int i = 0; i < 4; i++)
            {
                Box(g, "Locker", new Vector3(wx + 0.3f, 0.95f, 1.0f + i * 0.62f), new Vector3(0.55f, 1.9f, 0.58f), m["Locker"], true);
                Box(g, "LockerLine", new Vector3(wx + 0.58f, 1.5f, 1.0f + i * 0.62f), new Vector3(0.005f, 0.2f, 0.02f), m["SteelDark"], false);
            }
            SignPanel(g, "Sign_Staff", new Vector3(wx + 0.05f, 3.0f, -3.0f), Quaternion.Euler(0, -90, 0), new Vector2(2.6f, 0.5f), m["Sign"], "<b>職員エリア</b>  STAFF", 0.22f, Color.white);
            // 観葉植物
            Cyl(g, "Pot", new Vector3(-7.8f, 0.25f, -8.8f), new Vector3(0.45f, 0.25f, 0.45f), m["SteelDark"]);
            SolidVolume(g, "PlantCollider", new Vector3(-7.8f, 0.75f, -8.8f), new Vector3(0.8f, 1.5f, 0.8f));
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(leaf.GetComponent<Collider>());
            leaf.transform.SetParent(g, false);
            leaf.transform.position = new Vector3(-7.8f, 0.95f, -8.8f);
            leaf.transform.localScale = new Vector3(0.8f, 1.0f, 0.8f);
            leaf.GetComponent<Renderer>().sharedMaterial = m["Plant"];
        }

        static void BuildAirside(Transform world)
        {
            var g = Group(world, "Airside");
            for (int i = 0; i < 3; i++)
            {
                float bx = -6f + i * 2.4f;
                Box(g, "Bench", new Vector3(bx, 0.45f, 6.6f), new Vector3(2.0f, 0.08f, 0.55f), m["Bench"], true);
                Box(g, "BenchLegs", new Vector3(bx, 0.22f, 6.6f), new Vector3(1.8f, 0.44f, 0.08f), m["SteelDark"], true);
            }
            SignPanel(g, "Sign_Gates", new Vector3(0f, 3.4f, 8.0f), Quaternion.identity, new Vector2(4.5f, 0.8f), m["SignYellow"],
                "<b>到着ロビー・出口</b>  EXIT →", 0.3f, new Color(0.05f, 0.05f, 0.08f));
            Box(g, "Sign_Gates_Wire", new Vector3(0f, 4.9f, 8.0f), new Vector3(0.02f, 2.2f, 0.02f), m["SteelDark"], false);
            SignStand(g, new Vector3(-3.2f, 0, 5.2f), "お荷物の\nお取り忘れに\nご注意ください", m["Sign"]);
        }

        // =====================================================================
        // 部品
        // =====================================================================

        static void Tensa(Transform parent, Vector3 a, Vector3 b)
        {
            float dist = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(dist / 1.6f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                Cyl(parent, "Post", new Vector3(p.x, 0.48f, p.z), new Vector3(0.06f, 0.48f, 0.06f), m["Steel"]);
                Cyl(parent, "PostBase", new Vector3(p.x, 0.015f, p.z), new Vector3(0.32f, 0.015f, 0.32f), m["SteelDark"]);
            }
            var mid = (a + b) / 2;
            var tape = Box(parent, "Tape", new Vector3(mid.x, 0.88f, mid.z), new Vector3(0.012f, 0.05f, dist), m["Tensa"], false);
            tape.rotation = Quaternion.LookRotation(b - a);
            // 通り抜けられないように見えない壁を置く
            var wall = new GameObject("TensaBlocker");
            wall.transform.SetParent(parent, false);
            wall.transform.position = new Vector3(mid.x, 0.5f, mid.z);
            wall.transform.rotation = Quaternion.LookRotation(b - a);
            wall.AddComponent<BoxCollider>().size = new Vector3(0.1f, 1.0f, dist);
        }

        static void SignStand(Transform parent, Vector3 pos, string text, Material panel)
        {
            var root = new GameObject("SignStand").transform;
            root.SetParent(parent, false);
            root.position = pos;
            Cyl(root, "Pole", new Vector3(0, 0.6f, 0), new Vector3(0.04f, 0.6f, 0.04f), m["Steel"]);
            Cyl(root, "Base", new Vector3(0, 0.015f, 0), new Vector3(0.36f, 0.015f, 0.36f), m["SteelDark"]);
            Box(root, "Panel", new Vector3(0, 1.35f, 0), new Vector3(0.6f, 0.5f, 0.03f), panel, true);
            Label(root, "Text", new Vector3(0, 1.35f, -0.017f), Quaternion.identity, text, 0.06f, new Vector2(0.56f, 0.46f), Color.white);
        }

        static void SignPanel(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size, Material mat, string text, float textHeight, Color textColor)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = rot;
            var p = Box(root, "Panel", Vector3.zero, new Vector3(size.x, size.y, 0.06f), mat, false);
            p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Label(root, "Text", new Vector3(0, 0, -0.035f), Quaternion.identity, text, textHeight, size * 0.95f, textColor);
        }

        static void FloorText(Transform parent, string name, Vector3 pos, string text, float height, Vector2 size, Color color)
        {
            Label(parent, name, pos, Quaternion.Euler(90, 0, 0), text, height, size, color);
        }

        static WorldLabel Label(Transform parent, string name, Vector3 localPos, Quaternion localRot, string text, float height, Vector2 size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var l = go.AddComponent<WorldLabel>();
            l.Setup(text, height, size, color, align);
            return l;
        }

        static Transform Group(Transform parent, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Transform Cyl(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static Material Mat(string name, Color color, float smooth, float metal = 0f, Color? emission = null)
        {
            string path = MatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) throw new System.Exception($"[AirportSecurity] {target.GetType().Name}.{field} が見つかりません");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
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
