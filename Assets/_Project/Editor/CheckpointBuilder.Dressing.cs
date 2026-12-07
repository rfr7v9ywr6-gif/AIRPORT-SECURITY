using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using L = AirportSecurity.CheckpointLayout;

namespace AirportSecurity.EditorTools
{
    /// <summary>
    /// 追加した無料の 3D 素材（Fab。Assets/Graphics/Prefabs）で、検査場の家具・小物の見た目を良くする（GRAPHICS PHASE 6）。
    /// ・差し替えるのは見た目だけ。元の箱形の当たり判定は残し、表示だけを消す（歩ける範囲・乗客の通り道・操作は変わらない）
    /// ・操作に使う物（X 線のモニター・業務端末の画面・研修用荷物の棚・別室の椅子）は差し替えない
    /// ・素材のプレハブが見つからなければ、何もしない（今の見た目のまま）
    /// 素材のライセンスと作者：Assets/Graphics/Documentation/LICENSES.md
    /// </summary>
    public static partial class CheckpointBuilder
    {
        const string GraphicsPrefabs = "Assets/Graphics/Prefabs/";

        static GameObject GfxPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(GraphicsPrefabs + name + ".prefab");

        /// <summary>
        /// 素材のプレハブを置く。プレハブの足元が原点・正面は +Z（GraphicsAssetSetup で作った形）。
        /// keepCollider=false のときは、素材の当たり判定を外す（元の箱の当たり判定を使う）
        /// </summary>
        static Transform PlaceGfx(GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale = 1f, bool keepCollider = false, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name ?? prefab.name;
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = go.transform.localScale * scale;
            if (!keepCollider) foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return go.transform;
        }

        static void HideRenderer(Transform t)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        static IEnumerable<Transform> Named(Transform root, string name) =>
            root == null ? Enumerable.Empty<Transform>() : root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToList();

        static Transform Child(Transform world, string path) => world.Find(path);

        static void DressWithGraphicsAssets(Transform world)
        {
            var bench = GfxPrefab("Furniture_WaitingChair");
            var chair = GfxPrefab("Furniture_OfficeChair");
            var plant = GfxPrefab("Props_PothosPlant");
            var keyboard = GfxPrefab("Props_Keyboard");
            var monitor = GfxPrefab("Props_Monitor");
            var downLight = GfxPrefab("Environment_RecessedLight");
            var trash = GfxPrefab("Props_SteelTrashCan");
            var steamer = GfxPrefab("Props_SteamerSuitcase");
            var briefcase = GfxPrefab("Props_OfficeSuitcase");
            var suitcase = GfxPrefab("Props_Suitcase_BlueGloss");
            if (bench == null && chair == null && plant == null) { Debug.Log("[AirportSecurity] Graphics: 追加素材が見つからないため、家具は今の見た目のまま"); return; }
            int n = 0;

            // 1) 制限区域側の待合ベンチ（3 台）
            var airside = Child(world, "Airside");
            if (bench != null && airside != null)
            {
                foreach (var b in Named(airside, "Bench"))
                {
                    var p = b.position;
                    PlaceGfx(bench, airside, new Vector3(p.x, 0f, p.z), 180f, 1f, false, "WaitingBench");
                    HideRenderer(b); n++;
                }
                foreach (var b in Named(airside, "BenchLegs")) HideRenderer(b);
            }

            var chairs = new List<Vector3>();
            // 2) 椅子：X 線の操作席・業務端末・二次検査室・スタッフルーム
            if (chair != null)
            {
                var opChair = world.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Chair" && t.parent != null && t.parent.name == "OperatorDesk");
                if (opChair != null)
                {
                    var seat = opChair.Find("Seat");
                    var p = seat != null ? seat.position : opChair.position;
                    PlaceGfx(chair, opChair, new Vector3(p.x, 0f, p.z), -90f, 1f, false, "OfficeChair"); // 机（東）を向く（素材の正面は -Z）
                    HideRenderer(opChair.Find("Seat")); HideRenderer(opChair.Find("Back")); n++;
                }
                foreach (var t in Named(Child(world, "StaffArea"), "TerminalChair"))
                { PlaceGfx(chair, t.parent, new Vector3(t.position.x, 0f, t.position.z), 90f, 1f, true, "OfficeChair"); HideRenderer(t); n++; chairs.Add(t.position); } // 業務端末（西の壁）を向く
                foreach (var t in Named(Child(world, "SecondaryRoom"), "Chair"))
                { PlaceGfx(chair, t.parent, new Vector3(t.position.x, 0f, t.position.z), -90f, 1f, true, "OfficeChair"); HideRenderer(t); n++; chairs.Add(t.position); } // 元の当たり判定は座面だけなので、背もたれまで素材の当たり判定を使う
                foreach (var t in world.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Chair" && t.parent != null && t.parent.name.Contains("staffroom")).ToList())
                {
                    float yaw = t.position.z < 4.7f ? 180f : 0f; // 机をはさんで向かい合う（素材の正面は -Z）
                    chairs.Add(t.position);
                    PlaceGfx(chair, t.parent, new Vector3(t.position.x, 0f, t.position.z), yaw, 1f, true, "OfficeChair"); HideRenderer(t); n++;
                }
            }

            // 3) 観葉植物（検査場の隅・職員エリア）。当たり判定は元の PlantCollider
            if (plant != null)
            {
                var interior = Child(world, "Interior");
                foreach (var pot in Named(interior, "Pot"))
                { PlaceGfx(plant, interior, new Vector3(pot.position.x, 0f, pot.position.z), 30f, 1.45f, false, "PottedPlant"); HideRenderer(pot); n++; }
                foreach (var lf in Named(interior, "Leaves")) HideRenderer(lf);
                var staff = Child(world, "StaffArea");
                foreach (var pot in Named(staff, "Pot"))
                { PlaceGfx(plant, staff, new Vector3(pot.position.x, 0f, pot.position.z), 0f, 1.3f, false, "PottedPlant"); HideRenderer(pot); n++; }
                foreach (var lf in Named(staff, "Sphere")) HideRenderer(lf);
            }

            // 4) 業務端末のキーボード・入国審査ブースのモニター（画面に字が出る物は差し替えない）
            if (keyboard != null)
                foreach (var k in Named(Child(world, "StaffArea"), "PCKeyboard"))
                { PlaceGfx(keyboard, k.parent, k.position - new Vector3(0f, 0.01f, 0f), -90f, 1f, false, "Keyboard"); HideRenderer(k); n++; }
            if (monitor != null)
                foreach (var mo in Named(Child(world, "ArrivalHall"), "BoothMonitor"))
                { PlaceGfx(monitor, mo.parent, mo.position - new Vector3(0f, 0.15f, 0f), 180f, 0.62f, false, "Monitor"); HideRenderer(mo); n++; }

            // 5) 天井のダウンライト：光る面は残し、縁を本物の照明器具の形にする（光源は増やさない）
            if (downLight != null)
            {
                var hall = Child(world, "Hall");
                int lights = 0;
                foreach (var rim in Named(hall, "DownLightRim"))
                {
                    float d = rim.localScale.x; // 縁の直径
                    var t = PlaceGfx(downLight, hall, new Vector3(rim.position.x, L.HallHeight - 0.012f, rim.position.z), 0f, d / 0.2f, false, "DownLightFixture");
                    foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    HideRenderer(rim); lights++;
                }
                n += lights;
            }

            // 6) ゴミ箱（新しく置く。壁ぎわで、通路と列をふさがない場所。当たり判定あり）
            if (trash != null)
            {
                var interior = Child(world, "Interior");
                // 制限区域側の待合ベンチの西の端（四隅は犬小屋・机があるので避ける）
                var air = Child(world, "Airside");
                if (air != null) { PlaceGfx(trash, air, new Vector3(-7.55f, 0f, 6.6f), 0f, 0.85f, true, "TrashCan"); n++; }
            }

            // 7) スタッフルームの机の上：忘れ物・預かり荷物の飾り（当たり判定あり）
            var staffTable = world.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Table" && t.parent != null && t.parent.name.Contains("staffroom"));
            if (staffTable != null)
            {
                float top = staffTable.position.y + staffTable.localScale.y / 2f;
                var tp = staffTable.position;
                if (steamer != null) { PlaceGfx(steamer, staffTable.parent, new Vector3(tp.x - 0.1f, top, tp.z + 0.35f), 90f, 0.7f, true, "LostLuggage"); n++; }
                if (briefcase != null) { PlaceGfx(briefcase, staffTable.parent, new Vector3(tp.x + 0.15f, top, tp.z - 0.4f), 75f, 1f, true, "LostLuggage"); n++; }
            }
            if (suitcase != null)
            {
                var staffArea = Child(world, "StaffArea");
                var locker = Named(staffArea, "Locker").OrderBy(t => t.position.z).LastOrDefault();
                if (locker != null) { PlaceGfx(suitcase, staffArea, new Vector3(locker.position.x + 0.55f, 0f, locker.position.z + 0.75f), -90f, 1f, true, "LostLuggage"); n++; }
            }
            Debug.Log($"[AirportSecurity] Graphics: 追加素材で {n} か所の見た目を良くした（椅子 {string.Join(" ", chairs.Select(c => c.ToString("F1")))}）");
        }
    }
}
