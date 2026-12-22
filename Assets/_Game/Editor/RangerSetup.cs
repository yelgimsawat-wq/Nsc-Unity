using System.Linq;
using Nsc.Ranger;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools ▸ NSC ▸ Ranger ▸ Build Test Scene — ตั้งค่าโมเดลเรนเจอร์จาก Blender ให้พร้อมเล่นในคลิกเดียว:
/// FBX (ไม่มีท่า) เป็น Humanoid, prefab (RangerRagdoll + RangerSuitColor) และฉากทดสอบใหม่
/// รันซ้ำได้: เขียนทับ prefab/ฉากทดสอบของตัวเองเท่านั้น
/// </summary>
public static class RangerSetup
{
    private const string Fbx = "Assets/_Game/Art/Ranger/Ranger_NoAnim.fbx";
    private const string OutlineMat = "Assets/_Game/Art/Ranger/M_RangerOutline.mat";
    private const string PrefabPath = "Assets/_Game/Prefabs/Ranger/Ranger.prefab";
    private const string ScenePath = "Assets/_Game/Scenes/Test/RangerTest.unity";

    [MenuItem("Tools/NSC/Ranger/Build Test Scene")]
    public static void BuildAll()
    {
        // ฉากทดสอบเปิดแทนฉากปัจจุบัน — ถามเซฟก่อน ไม่งั้นงานที่ยังไม่เซฟในฉากเดิมหาย
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string report = ConfigureImporter();
        GameObject prefab = BuildPrefab();
        BuildScene(prefab);
        Debug.Log("[RangerSetup] เสร็จ: " + report);
    }

    private static string ConfigureImporter()
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        imp.animationType = ModelImporterAnimationType.Human;   // ต้องมี Humanoid avatar ไว้หากระดูกตามชื่อ
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = false;                            // ไม่มีท่าอัด — RangerRagdoll ก้าวขาเอง
        // เส้นขอบแบบใน Blender: FBX มีเปลือกนอกกลับด้าน (Solidify flip) ใช้วัสดุชื่อ "Outline"
        // → ให้เป็นสีดำไม่รับแสง ตัด back face ปกติ ก็เห็นแค่ขอบรอบตัว
        var outline = AssetDatabase.LoadAssetAtPath<Material>(OutlineMat);
        if (!outline)
        {
            outline = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_RangerOutline" };
            outline.SetColor("_BaseColor", Color.black);
            AssetDatabase.CreateAsset(outline, OutlineMat);
        }
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Outline"), outline);
        imp.SaveAndReimport();
        var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().FirstOrDefault();
        return avatar ? $"avatar human={avatar.isHuman} valid={avatar.isValid}" : "ไม่มี avatar";
    }

    private static GameObject BuildPrefab()
    {
        System.IO.Directory.CreateDirectory("Assets/_Game/Prefabs/Ranger");
        var root = new GameObject("Ranger");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx), root.transform);
        model.GetComponent<Animator>().applyRootMotion = false;
        // เท้าอยู่ต่ำกว่าจุดกำเนิดโมเดล (ใน Blender สะโพกอยู่ใต้หัว) → ยกขึ้นให้ฝ่าเท้าแตะ y = 0 ของ root
        var bounds = model.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        model.transform.localPosition = Vector3.up * -bounds.min.y;
        root.AddComponent<RangerSuitColor>();
        root.AddComponent<RangerRagdoll>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void BuildScene(GameObject prefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground"; ground.transform.localScale = new Vector3(6f, 1f, 6f);
        for (int i = 0; i < 6; i++)                // กล่องให้ชนเล่น ดูว่าตัวโยก/ล้มได้
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Box" + i;
            box.transform.position = new Vector3(-6f + i * 2.4f, 0.4f, 6f);
            box.transform.localScale = Vector3.one * 0.8f;
            box.AddComponent<Rigidbody>().mass = 0.5f;
        }
        // หลุมดำพาไปด่านบอส: กด Enter แล้วโผล่ใต้เท้าเรนเจอร์ (BlackHolePortal วาดตัวเองตอนเล่น)
        new GameObject("BlackHole", typeof(BlackHolePortal));
        var ranger = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        ranger.transform.position = Vector3.up * 0.05f;
        var cam = Camera.main;
        cam.transform.position = new Vector3(0f, 7.3f, -3.6f);   // ตรงกับ offset ของ RangerFollowCamera
        cam.gameObject.AddComponent<RangerFollowCamera>();
        var so = new SerializedObject(cam.GetComponent<RangerFollowCamera>());
        so.FindProperty("target").objectReferenceValue = ranger.GetComponent<RangerRagdoll>();
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, ScenePath);
    }
}
