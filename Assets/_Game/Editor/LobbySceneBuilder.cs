using System.Linq;
using Nsc.Lobby;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools ▸ NSC ▸ Lobby ▸ Build Lobby Scene — สร้างฉาก Lobby แบบกล่องเทา + prefab นักบิน
/// ลงทะเบียน prefab กับ Netcode และใส่ฉากใน Build Settings
/// โมเดลจริงวางเป็นลูกของ ModelSlot แล้วปิด Placeholder (ดู Context/quests/Q-20261128-lobby-hangar)
/// </summary>
public static class LobbySceneBuilder
{
    private const string ScenePath = "Assets/_Game/Scenes/new/Lobby.unity";
    private const string PrefabFolder = "Assets/_Game/Prefabs/Lobby";
    private const string PrefabPath = PrefabFolder + "/LobbyPilot.prefab";
    private const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";

    [MenuItem("Tools/NSC/Lobby/Build Lobby Scene")]
    private static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Lobby", "Lobby.unity มีอยู่แล้ว สร้างทับ?", "ทับ", "ยกเลิก")) return;

        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "Lobby");
        Material glow = LoadOrCreateMaterial("Lobby_Glow", new Color(0.31f, 0.85f, 1f));
        Material metal = LoadOrCreateMaterial("Lobby_Metal", new Color(0.42f, 0.45f, 0.5f));

        GameObject pilot = BuildPilotPrefab();
        if (pilot == null) return;
        BuildScene(pilot.GetComponent<NetworkObject>(), glow, metal);

        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.All(s => s.path != ScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        Debug.Log("[Lobby] Built " + ScenePath);
    }

    private static Material LoadOrCreateMaterial(string name, Color color)
    {
        string path = $"{PrefabFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private const string PilotBasePath = "Assets/_Game/Prefabs/Pilot/Pilot.prefab";

    /// <summary>LobbyPilot = prefab variant ของนักบิน (Pilot.prefab: โมเดล + PilotRagdoll + PilotSuitColor) + ของออนไลน์</summary>
    [MenuItem("Tools/NSC/Lobby/Rebuild Pilot Prefab")]
    private static GameObject BuildPilotPrefab()
    {
        var pilotBase = AssetDatabase.LoadAssetAtPath<GameObject>(PilotBasePath);
        if (pilotBase == null) { Debug.LogError("[Lobby] ไม่พบ " + PilotBasePath); return null; }
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "Lobby");

        var root = (GameObject)PrefabUtility.InstantiatePrefab(pilotBase);
        root.name = "LobbyPilot";
        root.AddComponent<NetworkObject>();
        root.AddComponent<LobbyPilot>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Register(prefab);
        return prefab;
    }

    private static void Register(GameObject prefab)
    {
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
        if (list == null) { Debug.LogError("[Lobby] ไม่พบ " + PrefabListPath); return; }
        if (list.Contains(prefab)) return;
        list.Add(new NetworkPrefab { Prefab = prefab });
        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
    }

    private static void BuildScene(NetworkObject pilot, Material glow, Material metal)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath); // NetworkObject ในฉากสร้าง GlobalObjectIdHash ได้เมื่อฉากมี path แล้วเท่านั้น

        // กล้องของ player prefab เดิม (PlayerCam) ยังเรนเดอร์อยู่ข้างใต้ — depth สูงกว่าเพื่อทับ และไม่มี AudioListener ซ้ำ
        Camera cam = Object.FindFirstObjectByType<Camera>();
        cam.name = "LobbyCamera";
        cam.tag = "Untagged";
        cam.depth = 50f;
        cam.transform.SetPositionAndRotation(new Vector3(0f, 5f, -11f), Quaternion.Euler(15f, 0f, 0f));
        Object.DestroyImmediate(cam.GetComponent<AudioListener>());

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // ห้องนั่งเล่นจัตุรัส 28×28 สูง 12 ม. ผนัง 4 ด้าน (นักบินสูง ~3.5 ม., กล้องอยู่หลังตัวละคร)
        // ผนังหลัง (+Z) = ทีวีใหญ่บนตู้วางของ (จอเลือกชิ้นส่วน) มีประตูสองข้าง: ซ้าย = ประตูโรงเก็บหุ่น, ขวา = ห้องน้ำ (จุดเปลี่ยนสี)
        // กลาง = โต๊ะกลมซ่อนลูกโลก (กด E ลอยขึ้น = เลือกภารกิจ), โซฟาโค้งหันหน้าไปทางทีวี — กล่องเทาไว้ก่อน รอโมเดลจาก Blender
        const float half = 14f, height = 12f;
        Transform room = new GameObject("LivingRoom").transform;
        Block(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.05f, 0f), new Vector3(half * 2f, 0.1f, half * 2f), metal);
        Block(PrimitiveType.Cube, "WallBack", room, new Vector3(0f, height / 2f, half), new Vector3(half * 2f, height, 0.3f), metal);
        Block(PrimitiveType.Cube, "WallLeft", room, new Vector3(-half, height / 2f, 0f), new Vector3(0.3f, height, half * 2f), metal);
        Block(PrimitiveType.Cube, "WallRight", room, new Vector3(half, height / 2f, 0f), new Vector3(0.3f, height, half * 2f), metal);
        Block(PrimitiveType.Cube, "WallFront", room, new Vector3(0f, height / 2f, -half), new Vector3(half * 2f, height, 0.3f), metal);

        // ทีวี = จอเลือกชิ้นส่วน (ผิวจอหันเข้าห้อง −Z)
        Transform parts = Station("PartTerminal", new Vector3(0f, 0f, 12f));
        Block(PrimitiveType.Cube, "Cabinet", parts.GetChild(0), new Vector3(0f, 0.9f, 0.4f), new Vector3(11f, 1.8f, 2.2f), metal);
        Block(PrimitiveType.Cube, "Screen", parts.GetChild(0), new Vector3(0f, 5.4f, 1.3f), new Vector3(10.4f, 5.85f, 0.25f), glow);

        // ประตูสองข้างทีวี
        Transform hangarDoor = Station("HangarDoor", new Vector3(-8.5f, 0f, 13.8f));
        Block(PrimitiveType.Cube, "Door", hangarDoor.GetChild(0), new Vector3(0f, 3f, 0f), new Vector3(3.2f, 6f, 0.2f), metal);
        Block(PrimitiveType.Cube, "Sign", hangarDoor.GetChild(0), new Vector3(0f, 3.8f, -0.12f), new Vector3(1.1f, 1.1f, 0.03f), glow);
        Transform toilet = Station("ToiletBooth", new Vector3(8.5f, 0f, 13.8f));
        Block(PrimitiveType.Cube, "Door", toilet.GetChild(0), new Vector3(0f, 3f, 0f), new Vector3(3.2f, 6f, 0.2f), glow);
        Transform colorSpot = Station("ColorStation", new Vector3(8.5f, 0f, 10.8f));   // ยืนหน้าประตูห้องน้ำกด E เลือกสีชุด

        // โต๊ะกลม: ลูกโลก+ลำแสงซ่อนอยู่ใต้ผิวโต๊ะ MissionGlobeLift ดันขึ้นมาตอนมีคนกด E
        Transform mission = Station("MissionHologram", new Vector3(0f, 0f, 3f));
        Block(PrimitiveType.Cylinder, "Table", mission.GetChild(0), new Vector3(0f, 0.31f, 0f), new Vector3(5f, 0.31f, 5f), metal);
        Block(PrimitiveType.Cylinder, "Hatch", mission.GetChild(0), new Vector3(0f, 0.625f, 0f), new Vector3(3.2f, 0.01f, 3.2f), glow);
        GameObject beam = Block(PrimitiveType.Cylinder, "Beam", mission.GetChild(0), new Vector3(0f, 2.5f, 0f), new Vector3(0.6f, 1f, 0.6f), glow);
        GameObject globe = Block(PrimitiveType.Sphere, "Globe", mission.GetChild(0), new Vector3(0f, -1.6f, 0f), Vector3.one * 3f, glow);
        var lift = new SerializedObject(mission.gameObject.AddComponent<MissionGlobeLift>());
        lift.FindProperty("globe").objectReferenceValue = globe.transform;
        lift.FindProperty("beam").objectReferenceValue = beam.transform;
        lift.ApplyModifiedPropertiesWithoutUndo();

        // โซฟาโค้งรอบโต๊ะด้านหน้าห้อง หันหน้าไปทางโต๊ะ/ทีวี (5 ท่อน ±60°)
        Transform lounge = Station("Lounge", new Vector3(0f, 0f, 3f));
        for (int i = 0; i < 5; i++)
        {
            float a = (-60f + i * 30f) * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
            Transform seg = new GameObject("Sofa" + i).transform;
            seg.SetParent(lounge.GetChild(0), false);
            seg.localPosition = dir * 7f;
            seg.localRotation = Quaternion.LookRotation(-dir);
            Block(PrimitiveType.Cube, "Seat", seg, new Vector3(0f, 0.6f, 0f), new Vector3(3.8f, 1.2f, 2f), metal);
            Block(PrimitiveType.Cube, "Back", seg, new Vector3(0f, 1.6f, -1.1f), new Vector3(3.8f, 1.6f, 0.6f), metal);
        }

        var spawns = new Transform[4];
        for (int i = 0; i < spawns.Length; i++)
        {
            spawns[i] = new GameObject("Spawn P" + (i + 1)).transform;
            spawns[i].position = new Vector3(-4.5f + i * 3f, 0f, -9.5f);   // หลังโซฟา เดินอ้อมปลายโซฟาเข้าห้อง
        }

        var director = new GameObject("LobbyDirector");
        director.AddComponent<NetworkObject>();
        var so = new SerializedObject(director.AddComponent<LobbyDirector>());
        so.FindProperty("pilotPrefab").objectReferenceValue = pilot;
        so.FindProperty("missionGlobe").objectReferenceValue = mission;
        so.FindProperty("partTerminal").objectReferenceValue = parts;
        so.FindProperty("colorStation").objectReferenceValue = colorSpot;
        so.FindProperty("colorPreviewModel").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Pilot/Pilot_NoAnim.fbx");
        so.FindProperty("lobbyCamera").objectReferenceValue = cam;
        so.FindProperty("screenZoomDistance").floatValue = 6.4f;   // ถอยพอให้เห็นทีวี 10.4×5.85 ม. ทั้งจอ
        SerializedProperty sp = so.FindProperty("spawnPoints");
        sp.arraySize = spawns.Length;
        for (int i = 0; i < spawns.Length; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        new GameObject("RoomCodeBadge").AddComponent<RoomCodeBadge>();
        AddPartSelectUi();

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    // หน้าเลือกแขนขาที่ใช้จริงอยู่ในฉาก RobotArena (ไม่ใช่ SelectPart.prefab ซึ่งยังไม่ได้แต่ง)
    private const string PartUiSourceScene = "Assets/_Game/Scenes/new/RobotArena.unity";

    /// <summary>
    /// หน้าเลือกแขนขาเดิม (SelectPart ในฉาก RobotArena) ก๊อปมาใส่ล็อบบี้ — ตัดของเครือข่าย/กติกาทิ้ง
    /// เหลือ UI + LobbyManager (อ่านข้อมูลจาก LobbyPilot เองเมื่ออยู่ใน Lobby)
    /// แก้หน้าตาที่ RobotArena แล้วเปิดฉาก Lobby รันเมนูนี้ซ้ำ
    /// </summary>
    [MenuItem("Tools/NSC/Lobby/Add Part Select UI")]
    private static void AddPartSelectUi()
    {
        var lobby = SceneManager.GetActiveScene();
        var old = GameObject.Find("PartSelectUI");
        if (old != null) Object.DestroyImmediate(old);

        var arena = EditorSceneManager.OpenScene(PartUiSourceScene, OpenSceneMode.Additive);
        LobbyManager source = null;
        foreach (GameObject root in arena.GetRootGameObjects())
            if ((source = root.GetComponentInChildren<LobbyManager>(true)) != null) break;
        if (source == null)
        {
            Debug.LogError("[Lobby] ไม่พบ LobbyManager ใน " + PartUiSourceScene);
            EditorSceneManager.CloseScene(arena, true);
            return;
        }

        GameObject ui = Object.Instantiate(source.gameObject);
        ui.name = "PartSelectUI";
        SceneManager.MoveGameObjectToScene(ui, lobby);
        EditorSceneManager.CloseScene(arena, true);

        Object.DestroyImmediate(ui.GetComponent<Nsc.Match.LimbControlBinder>()); // ผูกกล้อง/คอนโทรลตอนเริ่มแมตช์ — ล็อบบี้ไม่มี
        foreach (NetworkBehaviour nb in ui.GetComponents<NetworkBehaviour>()) Object.DestroyImmediate(nb);
        Object.DestroyImmediate(ui.GetComponent<NetworkObject>());

        // แปะบนจอทีวีของจุดเลือกชิ้นส่วน (World Space) — LobbyDirector ย้าย UI มาตามจุด PartTerminal/ScreenUI ตอนเริ่ม
        // (ทีวีบนผนังหลัง ผิวจอหันเข้าห้อง −Z, UI 1920×1080 กว้างเท่าจอ) เปลี่ยนโมเดลจอแล้วขยับแค่ ScreenUI
        Transform terminal = GameObject.Find("PartTerminal")?.transform;
        Transform screen = GameObject.Find("PartTerminal/ModelSlot/Screen")?.transform;
        if (terminal == null || screen == null) { Debug.LogError("[Lobby] ไม่พบ PartTerminal/ModelSlot/Screen"); return; }
        Transform anchor = terminal.Find("ScreenUI");
        if (anchor == null) { anchor = new GameObject("ScreenUI").transform; anchor.SetParent(terminal, false); }
        anchor.SetPositionAndRotation(screen.position - Vector3.forward * (screen.lossyScale.z * 0.5f + 0.02f),
            Quaternion.LookRotation(Vector3.forward, Vector3.up));   // ผู้เล่นมองจากในห้องไปทาง +Z
        anchor.localScale = Vector3.one * (screen.lossyScale.x * 0.95f / 1920f);

        ui.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)ui.transform).sizeDelta = new Vector2(1920f, 1080f);
        EditorSceneManager.MarkSceneDirty(lobby);
    }

    /// <summary>จุดใช้งานในห้อง: รากไว้อ้างตำแหน่งในโค้ด + ลูก ModelSlot ไว้วางโมเดลจริง</summary>
    private static Transform Station(string name, Vector3 pos)
    {
        Transform root = new GameObject(name).transform;
        root.position = pos;
        new GameObject("ModelSlot").transform.SetParent(root, false);
        return root;
    }

    private static GameObject Block(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (name == "Globe" || name == "Beam" || name == "Hatch")
            Object.DestroyImmediate(go.GetComponent<Collider>()); // โฮโลแกรมทะลุได้
        return go;
    }
}
