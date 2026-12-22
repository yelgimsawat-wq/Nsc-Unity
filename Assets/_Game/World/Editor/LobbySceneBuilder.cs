using System.Linq;
using Nsc.Lobby;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools ▸ NSC ▸ Lobby ▸ Build Lobby Scene — สร้างฉาก Lobby แบบกล่องเทา + prefab เรนเจอร์
/// ลงทะเบียน prefab กับ Netcode และใส่ฉากใน Build Settings
/// โมเดลจริงวางเป็นลูกของ ModelSlot แล้วปิด Placeholder (ดู Context/quests/Q-20261128-lobby-hangar)
/// </summary>
public static class LobbySceneBuilder
{
    private const string ScenePath = "Assets/_Game/Scenes/Lobby.unity";
    private const string PrefabFolder = "Assets/_Game/World/Prefabs/Lobby";
    private const string PrefabPath = "Assets/_Game/Ranger/Prefabs/LobbyRanger.prefab";
    private const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";

    [MenuItem("Tools/NSC/Lobby/Build Lobby Scene")]
    private static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Lobby", "Lobby.unity มีอยู่แล้ว สร้างทับ?", "ทับ", "ยกเลิก")) return;

        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Game/World/Prefabs", "Lobby");
        Material glow = LoadOrCreateMaterial("Lobby_Glow", new Color(0.31f, 0.85f, 1f));
        Material metal = LoadOrCreateMaterial("Lobby_Metal", new Color(0.42f, 0.45f, 0.5f));

        GameObject ranger = BuildRangerPrefab();
        if (ranger == null) return;
        BuildScene(ranger.GetComponent<NetworkObject>(), glow, metal);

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

    /// <summary>ลำแสงฟ้าโปร่งแสงแบบบวกแสง (URP Particles/Unlit additive) — alpha จาก vertex color ของกรวย</summary>
    private static Material BeamMaterial()
    {
        string path = $"{PrefabFolder}/Lobby_Beam.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.31f, 0.85f, 1f, 0.6f));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);                                         // Additive
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private const string RangerBasePath = "Assets/_Game/Ranger/Prefabs/Ranger.prefab";
    private const string ProjectorPath = "Assets/_Game/World/Art/Lobby/Prop_MissionProjector.fbx";

    /// <summary>LobbyRanger = prefab variant ของเรนเจอร์ (Ranger.prefab: โมเดล + RangerRagdoll + RangerSuitColor) + ของออนไลน์</summary>
    [MenuItem("Tools/NSC/Lobby/Rebuild Ranger Prefab")]
    private static GameObject BuildRangerPrefab()
    {
        var rangerBase = AssetDatabase.LoadAssetAtPath<GameObject>(RangerBasePath);
        if (rangerBase == null) { Debug.LogError("[Lobby] ไม่พบ " + RangerBasePath); return null; }
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/_Game/World/Prefabs", "Lobby");

        var root = (GameObject)PrefabUtility.InstantiatePrefab(rangerBase);
        root.name = "LobbyRanger";
        root.AddComponent<NetworkObject>();
        root.AddComponent<LobbyRanger>();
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

    private static void BuildScene(NetworkObject ranger, Material glow, Material metal)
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

        // ห้องนั่งเล่นจัตุรัส 28×28 สูง 12 ม. ผนัง 4 ด้าน (เรนเจอร์สูง ~3.5 ม., กล้องอยู่หลังตัวละคร)
        // ผนังหลัง (+Z) = ทีวีใหญ่บนตู้วางของ (จอเลือกชิ้นส่วน) มีประตูสองข้าง: ซ้าย = ประตูโรงเก็บหุ่น, ขวา = ห้องน้ำ (จุดเปลี่ยนสี)
        // กลาง = แผงควบคุมภารกิจ (กด E ลูกโลกลอยขึ้น = เลือกภารกิจ), โซฟาโค้งหันหน้าไปทางทีวี, ร้านฝังผนังซ้ายมุมหน้า
        // มีโมเดลจาก Blender (Lobby_Room.fbx) = วางของจริง | ไม่มี = กล่องเทาแทน
        var roomModel = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPath);
        Transform parts = Station("PartTerminal", new Vector3(0f, 0f, 12f));
        Transform colorSpot = Station("ColorStation", new Vector3(8.5f, 0f, 10.8f));   // จุดเลือกสีชุด — มีตู้เสื้อผ้าในโมเดล = ย้ายไปหน้าตู้ (ข้างล่าง)
        if (roomModel != null) PlaceRoomModel(roomModel);
        else BuildGrayRoom(parts, glow, metal);
        // แต่งตัว (เลือกสีชุด) ที่ตู้เสื้อผ้า: ตู้ของ Codex ชิดผนังขวา หน้าตู้หัน −X → ยืนหน้าบานตู้
        var wardrobe = GameObject.Find("Prop_Wardrobe_Geometry")?.GetComponent<Renderer>();
        if (wardrobe != null)
            colorSpot.position = new Vector3(wardrobe.bounds.min.x - 1.4f, 0f, wardrobe.bounds.center.z);

        // กลางห้อง: แผงควบคุมภารกิจตัวเก่า (Prop_MissionProjector ที่ Codex ปั้นไว้) วางนิ่งๆ
        // ลูกโลก+ลำแสงซ่อนอยู่ในเลนส์กลางแผง MissionGlobeLift ดันขึ้นมาตอนมีคนกด E
        Transform mission = Station("MissionHologram", new Vector3(0f, 0f, 3f));
        var projector = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectorPath);
        if (projector != null)
        {
            var console = (GameObject)PrefabUtility.InstantiatePrefab(projector, mission.GetChild(0));
            console.name = "Console";
            console.transform.localPosition = Vector3.zero;
            foreach (MeshFilter mf in console.GetComponentsInChildren<MeshFilter>())
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;   // เดินชนแผงได้
        }
        else Block(PrimitiveType.Cylinder, "Console", mission.GetChild(0), new Vector3(0f, 1.1f, 0f), new Vector3(7f, 1.1f, 7f), metal);
        // ลำแสง: MissionGlobeLift เปลี่ยน mesh เป็นกรวยจางตอนเล่น + วัสดุ additive โปร่งแสง + แสงฟ้าเรืองรอบเลนส์
        GameObject beam = Block(PrimitiveType.Cylinder, "Beam", mission.GetChild(0), new Vector3(0f, 2.5f, 0f), new Vector3(1.6f, 1f, 1.6f), BeamMaterial());
        var beamLight = new GameObject("BeamGlow").AddComponent<Light>();
        beamLight.transform.SetParent(mission.GetChild(0), false);
        beamLight.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        beamLight.type = LightType.Point;
        beamLight.color = new Color(0.31f, 0.85f, 1f);
        beamLight.range = 9f;
        beamLight.intensity = 1.5f;
        beamLight.transform.SetParent(beam.transform, true);   // เปิด/ปิดพร้อมลำแสง
        var globeModel = AssetDatabase.LoadAssetAtPath<GameObject>(GlobePath);
        GameObject globe = globeModel != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(globeModel, mission.GetChild(0))   // ลูกโลกโฮโลแกรมของจริง (Ø3, จุดหมุนกลางลูก)
            : Block(PrimitiveType.Sphere, "Globe", mission.GetChild(0), Vector3.zero, Vector3.one * 3f, glow);
        globe.name = "Globe";
        globe.transform.localPosition = new Vector3(0f, 1f, 0f);
        globe.transform.localScale = Vector3.one * 1.5f;          // Ø ~4.5 ม. ลอยต่ำเกือบชิดขอบแผง
        var lift = new SerializedObject(mission.gameObject.AddComponent<MissionGlobeLift>());
        lift.FindProperty("globe").objectReferenceValue = globe.transform;
        lift.FindProperty("beam").objectReferenceValue = beam.transform;
        lift.FindProperty("hiddenY").floatValue = 1f;       // ในตัวแผง
        lift.FindProperty("raisedY").floatValue = 5.1f;     // ศูนย์กลางลูกโลก — ก้นลูกลอยเหนือขอบแผงนิดหน่อย (แผงสูง ~2.3 ม.)
        lift.FindProperty("tableTopY").floatValue = 1.6f;   // ลำแสงเริ่มที่เลนส์กลางแผง
        lift.ApplyModifiedPropertiesWithoutUndo();

        var spawns = new Transform[4];
        for (int i = 0; i < spawns.Length; i++)
        {
            spawns[i] = new GameObject("Spawn P" + (i + 1)).transform;
            spawns[i].position = new Vector3(-4.5f + i * 3f, 0f, -9.5f);   // หลังโซฟา เดินอ้อมปลายโซฟาเข้าห้อง
        }

        var director = new GameObject("LobbyDirector");
        director.AddComponent<NetworkObject>();
        var so = new SerializedObject(director.AddComponent<LobbyDirector>());
        so.FindProperty("rangerPrefab").objectReferenceValue = ranger;
        so.FindProperty("missionGlobe").objectReferenceValue = mission;
        so.FindProperty("partTerminal").objectReferenceValue = parts;
        so.FindProperty("colorStation").objectReferenceValue = colorSpot;
        so.FindProperty("colorPreviewModel").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Ranger/Art/Ranger_NoAnim.fbx");
        so.FindProperty("lobbyCamera").objectReferenceValue = cam;
        so.FindProperty("screenZoomDistance").floatValue = 6.4f;
        so.FindProperty("missionRadius").floatValue = 5.6f;        // แผงกว้าง ~7 ม. ยืนรอบขอบแผงก็กด E ได้   // ถอยพอให้เห็นทีวี 10.4×5.85 ม. ทั้งจอ
        SerializedProperty sp = so.FindProperty("spawnPoints");
        sp.arraySize = spawns.Length;
        for (int i = 0; i < spawns.Length; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        // ตูนเฉด: ห้อง + แผงกลาง ใช้ Toon Shaders Pro (แบบเดียวกับอารีน่า) + เส้นขอบดำทั้งฉาก
        ApplyToon(GameObject.Find("LivingRoom"));
        ApplyToon(mission.GetChild(0).Find("Console")?.gameObject);
        AddToonOutline();

        new GameObject("RoomCodeBadge").AddComponent<RoomCodeBadge>();
        AddPartSelectUi();

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    private const string ModelFolder = "Assets/_Game/World/Art/Lobby/";
    private const string RoomPath = ModelFolder + "Lobby_Room.fbx";
    private const string GlobePath = ModelFolder + "Prop_HoloGlobe.fbx";

    /// <summary>
    /// ห้องจริงจาก Blender (Codex): ห้อง+ทีวี+โซฟา+ประตู+ร้าน+ของจุกจิกวางตำแหน่งจริงมาแล้วในไฟล์เดียว
    /// ปิดโต๊ะกลม (กลางห้องใช้แผงควบคุมเก่าแทน), ใส่ collider ให้ชิ้นใหญ่ — ของจุกจิกไม่ใส่ (ragdoll สะดุดของชิ้นเล็ก)
    /// </summary>
    private static void PlaceRoomModel(GameObject model)
    {
        var room = (GameObject)PrefabUtility.InstantiatePrefab(model);
        room.name = "LivingRoom";
        foreach (Transform t in room.transform)
        {
            if (t.name.StartsWith("Prop_RoundTable")) { t.gameObject.SetActive(false); continue; }
            if (t.name.StartsWith("Prop_Sofa")) StripMaterial(t.gameObject, "Rug");   // หมอนฟ้าของ Codex (วัสดุ Rug บนโซฟามีแค่หมอน) — ผู้ใช้สั่งเอาออก
            if (t.name.StartsWith("Prop_HangarDoor")) StripMaterial(t.gameObject, "Glow_Cyan");   // ป้ายรูปคนสีฟ้าบนประตูโรงเก็บหุ่น — ผู้ใช้สั่งเอาออก
            if (t.name.StartsWith("Prop_ToiletDoor") || t.name.StartsWith("Prop_HangarDoor") ||
                t.name.StartsWith("Prop_Wardrobe") || t.name.StartsWith("Prop_ShopBooth"))
                StripText(t.gameObject);   // ตัวหนังสือในโมเดล (WC, SUIT, CREW / 02, SHOP ...) — ผู้ใช้สั่งเอาออก
            if (t.name.StartsWith("Prop_Clutter") || t.name.Contains("Display") || t.name.Contains("Shutter")) continue;
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null) t.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        // ของที่ผู้ใช้วางเพิ่มเองใน Blender (หมอน ฯลฯ — tools/blender/export_lobby_extras.py) พิกัดห้องเดียวกัน วางที่ 0,0,0
        var extras = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "Prop_Extras.fbx");
        if (extras != null)
        {
            var e = (GameObject)PrefabUtility.InstantiatePrefab(extras, room.transform);
            e.name = "Prop_Extras";
            foreach (Renderer r in e.GetComponentsInChildren<Renderer>())   // ใช้วัสดุชุดเดียวกับห้องตามชื่อ (Sign = ขาว)
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i] != null ? AssetDatabase.LoadAssetAtPath<Material>(ModelFolder + "Materials/" + mats[i].name + ".mat") : null;
                    if (m != null) mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        // ห้องมีเพดาน: แดดไม่ทำเงา = ส่องทะลุเพดานให้ทั้งห้องสว่าง + โคมไฟกลางเพดาน
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) l.shadows = LightShadows.None;
        var lamp = new GameObject("CeilingLamp").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.transform.position = new Vector3(0f, 10.5f, 1f);
        lamp.range = 32f;
        lamp.intensity = 3f;
        lamp.color = new Color(1f, 0.95f, 0.88f);
    }

    private const string ToonFolder = PrefabFolder + "/Toon";

    /// <summary>เปลี่ยนวัสดุทุกชิ้นใต้ root เป็นตัว Toon (ของเรือง/จอ/โปร่งใสคงเดิม)</summary>
    private static void ApplyToon(GameObject root)
    {
        if (root == null) return;
        var cache = new System.Collections.Generic.Dictionary<Material, Material>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (!cache.TryGetValue(mats[i], out Material toon)) cache[mats[i]] = toon = ToonOf(mats[i]);
                if (toon != null) mats[i] = toon;
            }
            r.sharedMaterials = mats;
        }
    }

    /// <summary>
    /// สำเนา Toon ของวัสดุ Codex (Prefabs/Lobby/Toon/&lt;ชื่อ&gt;_Toon.mat) — สีเดิม แสงตัดเป็น 3 ขั้น (เงา / กลาง / สว่าง)
    /// ตัวเลขชุดเดียวกับ ColosseumBuilder.Toon แต่เงาไม่ดำสนิท เพราะห้องไม่มี lightmap (ได้แค่แสงรอบตัวจากท้องฟ้า)
    /// </summary>
    private static Material ToonOf(Material src)
    {
        bool glows = src.IsKeywordEnabled("_EMISSION") || src.renderQueue >= 2450 || src.name.StartsWith("Glow");
        if (glows || src.shader.name.StartsWith("Toon Shaders Pro")) return null;
        Shader toonShader = Shader.Find("Toon Shaders Pro/URP/Toon");
        if (toonShader == null) { Debug.LogWarning("[Lobby] ไม่พบ Toon Shaders Pro — ข้ามตูนเฉด"); return null; }

        if (!AssetDatabase.IsValidFolder(ToonFolder)) AssetDatabase.CreateFolder(PrefabFolder, "Toon");
        string path = $"{ToonFolder}/{src.name}_Toon.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(toonShader); AssetDatabase.CreateAsset(m, path); }
        m.shader = toonShader;

        Color baseColor = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
        float smooth = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0f;
        float metal = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
        bool shiny = metal > 0.3f || smooth > 0.6f;
        m.SetColor("_BaseColor", baseColor);
        if (src.HasProperty("_BaseMap"))
        {
            m.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
            m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
            m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap"));
        }
        bool vertexColors = src.shader.name == "Nsc/Lobby/VertexColor";   // ผนังลายดาวของ Codex เก็บสีใน vertex
        m.SetFloat("_UseVertexColors", vertexColors ? 1f : 0f);
        if (vertexColors) m.EnableKeyword("_USE_VERTEX_COLORS"); else m.DisableKeyword("_USE_VERTEX_COLORS");

        m.SetColor("_LightTint", new Color(1f, 0.98f, 0.95f));
        m.SetColor("_MiddleTint", new Color(0.72f, 0.72f, 0.78f));
        m.SetColor("_ShadowTint", new Color(0.36f, 0.36f, 0.46f));
        m.SetFloat("_UseSecondThreshold", 1f);
        m.EnableKeyword("_USE_SECOND_THRESHOLD");
        m.SetVector("_DiffuseThresholds", new Vector4(-0.02f, 0.02f, 0.42f, 0.46f));
        m.SetVector("_ShadowThresholds", new Vector4(0.35f, 0.4f, 0f, 0f));
        m.SetFloat("_ReceiveShadows", 1f);
        m.EnableKeyword("_RECEIVE_SHADOWS_ON");
        m.SetFloat("_GIStrength", 0.6f);
        m.SetColor("_RimColor", shiny ? new Color(0.35f, 0.35f, 0.4f) : Color.black);
        m.SetVector("_RimThresholds", new Vector4(0.75f, 0.77f, 0f, 0f));
        m.SetColor("_SpecularColor", shiny ? new Color(0.8f, 0.85f, 0.9f) : Color.black);
        m.SetVector("_SpecularThresholds", new Vector4(0.01f, 0.02f, 0f, 0f));
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>เส้นขอบดำแบบการ์ตูน — OutlineFeature อยู่บน PC_Renderer แล้ว วาดเฉพาะที่ Volume เปิดให้ (ชุดค่าเดียวกับอารีน่า)</summary>
    private static void AddToonOutline()
    {
        string path = $"{PrefabFolder}/Lobby_ToonVolume.asset";
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        if (!profile.TryGet(out ToonShadersPro.URP.OutlineSettings ol))
        {
            ol = profile.Add<ToonShadersPro.URP.OutlineSettings>();
            ol.name = nameof(ToonShadersPro.URP.OutlineSettings);
            AssetDatabase.AddObjectToAsset(ol, profile);
        }
        ol.active = true;
        ol.outlineType.Override(ToonShadersPro.URP.OutlineType.DepthNormalOutlines);
        ol.outlineColor.Override(new Color(0.04f, 0.04f, 0.07f, 1f));
        ol.colorSensitivity.Override(1f);
        ol.colorStrength.Override(0f);
        ol.depthSensitivity.Override(0.0006f);
        ol.depthStrength.Override(1f);
        ol.normalSensitivity.Override(0.25f);
        ol.normalStrength.Override(1f);
        ol.depthThreshold.Override(0.9f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volume = new GameObject("ToonOutline").AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    /// <summary>
    /// ลบตัวหนังสือที่ Codex ฝังในโมเดล (FONT ของ Blender → mesh วัสดุ Sign หนา ~2 ซม.)
    /// ตัวอักษร = ชิ้นต่อเนื่องในวัสดุ Sign ที่บาง (&lt; 3 ซม.) และเล็ก (&lt; 0.8 ม.) — ชิ้น Sign อื่นที่หนากว่า (มือจับ ปุ่ม แผง) คงไว้
    /// คืนจำนวนตัวอักษรที่ลบ
    /// </summary>
    private static int StripText(GameObject go)
    {
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        if (mf == null || mr == null) return 0;
        Mesh src = mf.sharedMesh;
        Material[] mats = mr.sharedMaterials;
        Vector3[] v = src.vertices;

        // รวมจุดที่ตำแหน่งเดียวกัน (FBX แยกจุดตามขอบคม) แล้วหาเกาะที่ต่อกัน
        var weld = new System.Collections.Generic.Dictionary<Vector3Int, int>();
        int[] id = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var k = Vector3Int.RoundToInt(v[i] * 1000f);
            if (!weld.TryGetValue(k, out int x)) weld[k] = x = weld.Count;
            id[i] = x;
        }
        int[] parent = new int[weld.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Root(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }

        int removed = 0;
        var subTris = new int[src.subMeshCount][];
        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] tris = src.GetTriangles(s);
            subTris[s] = tris;
            if (s >= mats.Length || mats[s] == null || !mats[s].name.StartsWith("Sign")) continue;
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = Root(id[tris[t]]);
                parent[Root(id[tris[t + 1]])] = a;
                parent[Root(id[tris[t + 2]])] = a;
            }
            var bounds = new System.Collections.Generic.Dictionary<int, Bounds>();
            for (int t = 0; t < tris.Length; t++)
            {
                int r = Root(id[tris[t]]);
                if (bounds.TryGetValue(r, out Bounds b)) { b.Encapsulate(v[tris[t]]); bounds[r] = b; }
                else bounds[r] = new Bounds(v[tris[t]], Vector3.zero);
            }
            var candidates = new System.Collections.Generic.List<(int root, Bounds b)>();
            foreach (var kv in bounds)
            {
                Vector3 size = kv.Value.size;
                float thin = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
                float wide = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                if (thin < 0.03f && wide < 0.8f && wide > 0.05f)
                    candidates.Add((kv.Key, new Bounds(go.transform.TransformPoint(kv.Value.center), size)));
            }
            // ตัวอักษรเรียงเป็นแถว: ต้องมีชิ้นบางอีกชิ้นสูงเท่ากันอยู่ติดกัน — ปุ่มกลมเดี่ยวๆ (เช่นปุ่มสีขาวบนแผงเลือกสี) ไม่ถูกลบ
            var glyphs = new System.Collections.Generic.HashSet<int>();
            foreach (var a in candidates)
                foreach (var b in candidates)
                {
                    if (a.root == b.root) continue;
                    Vector3 d = a.b.center - b.b.center;
                    if (Mathf.Abs(d.y) < 0.06f && new Vector2(d.x, d.z).magnitude < 1f) { glyphs.Add(a.root); break; }
                }
            if (glyphs.Count == 0) continue;
            removed += glyphs.Count;
            var keep = new System.Collections.Generic.List<int>(tris.Length);
            for (int t = 0; t < tris.Length; t += 3)
                if (!glyphs.Contains(Root(id[tris[t]])))
                    keep.AddRange(new[] { tris[t], tris[t + 1], tris[t + 2] });
            subTris[s] = keep.ToArray();
        }
        if (removed == 0) return 0;

        Mesh mesh = Object.Instantiate(src);
        mesh.name = src.name + "_NoText";
        for (int s = 0; s < subTris.Length; s++) mesh.SetTriangles(subTris[s], s);
        mesh.RecalculateBounds();
        string path = $"{PrefabFolder}/{mesh.name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        mf.sharedMesh = mesh;
        if (go.TryGetComponent(out MeshCollider col)) col.sharedMesh = mesh;
        return removed;
    }

    /// <summary>
    /// ตัดส่วนที่ใช้วัสดุชื่อนี้ออกจาก mesh (คัดลอกเป็น asset ใหม่ใน Prefabs/Lobby ไฟล์ FBX เดิมไม่แตะ)
    /// </summary>
    private static void StripMaterial(GameObject go, string materialName)
    {
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        if (mf == null || mr == null) return;
        Material[] mats = mr.sharedMaterials;
        int cut = System.Array.FindIndex(mats, m => m != null && m.name == materialName);
        if (cut < 0) return;

        Mesh src = mf.sharedMesh;
        Mesh mesh = Object.Instantiate(src);
        mesh.name = src.name + "_No" + materialName;
        var keepMats = new System.Collections.Generic.List<Material>();
        var keepTris = new System.Collections.Generic.List<int[]>();
        for (int i = 0; i < src.subMeshCount; i++)
        {
            if (i == cut) continue;
            keepTris.Add(src.GetTriangles(i));
            keepMats.Add(mats[Mathf.Min(i, mats.Length - 1)]);
        }
        mesh.subMeshCount = keepTris.Count;
        for (int i = 0; i < keepTris.Count; i++) mesh.SetTriangles(keepTris[i], i);
        mesh.RecalculateBounds();

        string path = $"{PrefabFolder}/{mesh.name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        mf.sharedMesh = mesh;
        mr.sharedMaterials = keepMats.ToArray();
    }

    /// <summary>ไม่มีโมเดล = กล่องเทาตามผังเดียวกัน</summary>
    private static void BuildGrayRoom(Transform parts, Material glow, Material metal)
    {
        const float half = 14f, height = 12f;
        Transform room = new GameObject("LivingRoom").transform;
        Block(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.05f, 0f), new Vector3(half * 2f, 0.1f, half * 2f), metal);
        Block(PrimitiveType.Cube, "WallBack", room, new Vector3(0f, height / 2f, half), new Vector3(half * 2f, height, 0.3f), metal);
        Block(PrimitiveType.Cube, "WallLeft", room, new Vector3(-half, height / 2f, 0f), new Vector3(0.3f, height, half * 2f), metal);
        Block(PrimitiveType.Cube, "WallRight", room, new Vector3(half, height / 2f, 0f), new Vector3(0.3f, height, half * 2f), metal);
        Block(PrimitiveType.Cube, "WallFront", room, new Vector3(0f, height / 2f, -half), new Vector3(half * 2f, height, 0.3f), metal);
        Block(PrimitiveType.Cube, "Cabinet", parts.GetChild(0), new Vector3(0f, 0.9f, 0.4f), new Vector3(11f, 1.8f, 2.2f), metal);
        Block(PrimitiveType.Cube, "Screen", parts.GetChild(0), new Vector3(0f, 5.4f, 1.3f), new Vector3(10.4f, 5.85f, 0.25f), glow);
        Block(PrimitiveType.Cube, "HangarDoor", room, new Vector3(-8.5f, 3f, 13.8f), new Vector3(3.2f, 6f, 0.2f), metal);
        Block(PrimitiveType.Cube, "ToiletDoor", room, new Vector3(8.5f, 3f, 13.8f), new Vector3(3.2f, 6f, 0.2f), glow);
        for (int i = 0; i < 5; i++)   // โซฟาโค้งรอบแผง หันหน้าไปทางแผง/ทีวี
        {
            float a = (-60f + i * 30f) * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
            Transform seg = new GameObject("Sofa" + i).transform;
            seg.SetParent(room, false);
            seg.localPosition = new Vector3(0f, 0f, 3f) + dir * 8f;
            seg.localRotation = Quaternion.LookRotation(-dir);
            Block(PrimitiveType.Cube, "Seat", seg, new Vector3(0f, 0.6f, 0f), new Vector3(3.8f, 1.2f, 2f), metal);
            Block(PrimitiveType.Cube, "Back", seg, new Vector3(0f, 1.6f, -1.1f), new Vector3(3.8f, 1.6f, 0.6f), metal);
        }
    }

    // หน้าเลือกแขนขาที่ใช้จริงอยู่ในฉาก RobotArena (ไม่ใช่ SelectPart.prefab ซึ่งยังไม่ได้แต่ง)
    private const string PartUiSourceScene = "Assets/_Game/Scenes/RobotArena.unity";

    /// <summary>
    /// หน้าเลือกแขนขาเดิม (SelectPart ในฉาก RobotArena) ก๊อปมาใส่ล็อบบี้ — ตัดของเครือข่าย/กติกาทิ้ง
    /// เหลือ UI + LobbyManager (อ่านข้อมูลจาก LobbyRanger เองเมื่ออยู่ใน Lobby)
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
        GameObject screen = GameObject.Find("Prop_TV_TV_Display") ?? GameObject.Find("PartTerminal/ModelSlot/Screen"); // จอทีวีจริง | กล่องเทา
        if (terminal == null || screen == null) { Debug.LogError("[Lobby] ไม่พบจอทีวี (Prop_TV_TV_Display / PartTerminal/ModelSlot/Screen)"); return; }
        Transform anchor = terminal.Find("ScreenUI");
        if (anchor == null) { anchor = new GameObject("ScreenUI").transform; anchor.SetParent(terminal, false); }
        Bounds b = screen.GetComponent<Renderer>().bounds;
        anchor.SetPositionAndRotation(new Vector3(b.center.x, b.center.y, b.min.z - 0.03f),
            Quaternion.LookRotation(Vector3.forward, Vector3.up));   // ผู้เล่นมองจากในห้องไปทาง +Z
        anchor.localScale = Vector3.one * (b.size.x * 0.95f / 1920f);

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
