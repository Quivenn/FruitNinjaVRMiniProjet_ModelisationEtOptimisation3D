using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Part 3, Tasks 1 et 2 : applique en une fois les réglages manuels du sujet.
// À lancer une seule fois avec MainScene ouverte, puis ce fichier peut être supprimé.
public static class Part3Setup
{
    const string BombLayerName = "Bomb";

    [MenuItem("Tools/Part 3/Setup Tasks 1-2 (open scene)")]
    public static void Run()
    {
        var bombMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Bomb_Readable.mat");
        var bonusMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Bonus_Readable.mat");
        var xrayMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_XRay_Silhouette.mat");
        if (bombMat == null || bonusMat == null || xrayMat == null)
        {
            Debug.LogError("[Part3] Matériaux introuvables dans Assets/Materials.");
            return;
        }

        // Task 2.1 : Layer Bomb
        int bombLayer = EnsureLayer(BombLayerName);
        if (bombLayer < 0) return;

        // Task 1.2 / 1.7 / 2.1 : objets modèles utilisés par le spawner
        var spawner = Object.FindAnyObjectByType<FruitSpawnerManager>(FindObjectsInactive.Include);
        if (spawner == null || spawner.bombPrefab == null || spawner.goldenFruitPrefab == null)
        {
            Debug.LogError("[Part3] FruitSpawnerManager, bombPrefab ou goldenFruitPrefab introuvable dans la scène ouverte.");
            return;
        }
        foreach (var r in spawner.bombPrefab.GetComponentsInChildren<Renderer>(true))
        {
            Undo.RecordObject(r, "Part3 bomb material");
            r.sharedMaterial = bombMat;
        }
        foreach (var t in spawner.bombPrefab.GetComponentsInChildren<Transform>(true))   // « Yes, change children »
        {
            Undo.RecordObject(t.gameObject, "Part3 bomb layer");
            t.gameObject.layer = bombLayer;
        }
        foreach (var r in spawner.goldenFruitPrefab.GetComponentsInChildren<Renderer>(true))
        {
            Undo.RecordObject(r, "Part3 bonus material");
            r.sharedMaterial = bonusMat;
        }

        // Conséquence de la Layer Bomb : le sabre doit toujours détecter les bombes
        foreach (var so in Object.FindObjectsByType<SlideObject>(FindObjectsInactive.Include))
        {
            Undo.RecordObject(so, "Part3 sliceable layer");
            so.sliceableLayer |= 1 << bombLayer;
        }
        EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);

        // Task 2.3 et 2.5 : Renderer Feature BombXRay sur le Renderer PC et Android
        AddBombXRay("Assets/Settings/PC_Renderer.asset", xrayMat, bombLayer);
        AddBombXRay("Assets/Settings/Mobile_Renderer.asset", xrayMat, bombLayer);

        Debug.Log("[Part3] Terminé. Sauvegardez la scène (Ctrl+S).");
    }

    static int EnsureLayer(string name)
    {
        int existing = LayerMask.NameToLayer(name);
        if (existing >= 0) return existing;

        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");
        for (int i = 6; i < layers.arraySize; i++)
        {
            var p = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(p.stringValue))
            {
                p.stringValue = name;
                tagManager.ApplyModifiedProperties();
                Debug.Log($"[Part3] Layer '{name}' créée (index {i}).");
                return i;
            }
        }
        Debug.LogError("[Part3] Aucun emplacement de Layer libre.");
        return -1;
    }

    static void AddBombXRay(string rendererPath, Material xrayMat, int bombLayer)
    {
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
        if (data == null) { Debug.LogError($"[Part3] Renderer introuvable : {rendererPath}"); return; }
        foreach (var f in data.rendererFeatures)
            if (f != null && f.name == "BombXRay") { Debug.Log($"[Part3] BombXRay déjà présent sur {rendererPath}"); return; }

        var feature = ScriptableObject.CreateInstance<RenderObjects>();
        feature.name = "BombXRay";
        var s = feature.settings;
        s.passTag = "BombXRay";
        s.Event = RenderPassEvent.AfterRenderingOpaques;
        s.filterSettings.RenderQueueType = RenderQueueType.Opaque;
        s.filterSettings.LayerMask = 1 << bombLayer;
        s.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Material;
        s.overrideMaterial = xrayMat;
        s.overrideMaterialPassIndex = 0;
        s.overrideDepthState = true;
        s.enableWrite = false;
        s.depthCompareFunction = CompareFunction.Greater;

        // Même procédure que le bouton « Add Renderer Feature »
        AssetDatabase.AddObjectToAsset(feature, data);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
        var so = new SerializedObject(data);
        var list = so.FindProperty("m_RendererFeatures");
        var map = so.FindProperty("m_RendererFeatureMap");
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
        map.arraySize++;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Part3] BombXRay ajouté sur {rendererPath}");
    }
}
