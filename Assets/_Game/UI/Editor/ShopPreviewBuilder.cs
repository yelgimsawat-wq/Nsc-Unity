using System.Collections.Generic;
using Nsc.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ShopPreviewBuilder
{
    const string DataPath = "Assets/_Game/UI/Data/Shop";
    const string PrefabPath = "Assets/_Game/UI/Prefabs/Shop/MovesetShop.prefab";
    const string ScenePath = "Assets/_Game/Scenes/Test/ShopPreview.unity";

    [MenuItem("NSC/Shop/Create Preview Assets")]
    public static void CreateAssets()
    {
        var definitions = new List<MoveDefinition>();
        AddMove(definitions, "grapple_knee", "GRAPPLE KNEE", "Co-op arm and leg move.", MovePart.Leg, 160);
        AddMove(definitions, "demo_heel_drop", "DEMO HEEL DROP", "Sample leg move; replace when gameplay data is ready.", MovePart.Leg, 240);
        AddMove(definitions, "demo_pulse_kick", "DEMO PULSE KICK", "Sample leg move; replace when gameplay data is ready.", MovePart.Leg, 320);
        AddMove(definitions, "demo_hook_combo", "DEMO HOOK COMBO", "Sample arm move; replace when gameplay data is ready.", MovePart.Arm, 180);
        AddMove(definitions, "demo_lockdown", "DEMO LOCKDOWN", "Sample arm move; replace when gameplay data is ready.", MovePart.Arm, 260);
        var catalog = AssetDatabase.LoadAssetAtPath<MoveCatalog>(DataPath + "/MoveCatalog.asset");
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<MoveCatalog>();
            AssetDatabase.CreateAsset(catalog, DataPath + "/MoveCatalog.asset");
        }
        catalog.SetPreviewMoves(definitions);
        EditorUtility.SetDirty(catalog);

        const string portraitPath = "Assets/_Game/UI/Art/Shop/Shopkeeper.png";
        var importer = AssetImporter.GetAtPath(portraitPath) as TextureImporter;
        if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.SaveAndReimport();
        }

        var go = new GameObject("MovesetShop", typeof(RectTransform), typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster), typeof(MovesetShopUI));
        var ui = go.GetComponent<MovesetShopUI>();
        var so = new SerializedObject(ui);
        so.FindProperty("catalog").objectReferenceValue = catalog;
        so.FindProperty("shopkeeper").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(portraitPath);
        const string panelPath = "Assets/_Game/UI/Art/Shop/CutPanel.png";
        var panelImporter = AssetImporter.GetAtPath(panelPath) as TextureImporter;
        if (panelImporter != null && (panelImporter.textureType != TextureImporterType.Sprite || panelImporter.spriteImportMode != SpriteImportMode.Single || panelImporter.spriteBorder.x != 24))
        {
            panelImporter.textureType = TextureImporterType.Sprite;
            panelImporter.spriteImportMode = SpriteImportMode.Single;
            panelImporter.spriteBorder = new Vector4(24, 24, 24, 24);
            panelImporter.SaveAndReimport();
        }
        so.FindProperty("cutPanel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(panelPath);
        so.FindProperty("displayFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/UI/Fonts/Oswald/Oswald-Regular SDF.asset");
        so.FindProperty("bodyFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/UI/Fonts/Inter/Inter-Bold SDF.asset");
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        Debug.Log("Shop preview assets created: " + PrefabPath);
    }

    [MenuItem("NSC/Shop/Create Preview Scene")]
    public static void CreateScene()
    {
        CreateAssets();
        var previous = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            PrefabUtility.InstantiatePrefab(prefab, scene);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camera.tag = "MainCamera";
            SceneManager.MoveGameObjectToScene(camera, scene);
            var light = new GameObject("Directional Light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            SceneManager.MoveGameObjectToScene(light, scene);
            var eventSystem = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            SceneManager.MoveGameObjectToScene(eventSystem, scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(previous);
        }
        Debug.Log("Shop preview scene created: " + ScenePath);
    }

    static void AddMove(List<MoveDefinition> definitions, string id, string title, string detail, MovePart part, int price)
    {
        var path = DataPath + "/" + id + ".asset";
        var move = AssetDatabase.LoadAssetAtPath<MoveDefinition>(path);
        if (move == null)
        {
            move = ScriptableObject.CreateInstance<MoveDefinition>();
            AssetDatabase.CreateAsset(move, path);
        }
        move.SetPreviewData(id, title, detail, part, price);
        EditorUtility.SetDirty(move);
        definitions.Add(move);
    }
}
