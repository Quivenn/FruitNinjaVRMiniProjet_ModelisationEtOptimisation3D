using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Part 2, Tasks 3 et 4 : réglages reproductibles depuis le menu Tools > Part 2.
///  1. Variantes FX PCVR / Quest (prefab variants des effets de la Part 1).
///  2. Variantes du décor PCVR / Quest (prefab créé depuis l'objet ENVIRONMENT de MainScene).
///  3. Groupes Addressables, adresses, labels, PlatformAssetLoader dans la scène.
///  4. Génération du contenu Addressables pour la plateforme active.
/// Ordre : 1 → 2 → 3 (MainScene ouverte), sauvegarder la scène, puis 4 ou un build du player.
/// </summary>
public static class Part2Setup
{
    const string VariantFolder = "Assets/Prefabs/Platform";

    const string JuiceBase = "Assets/Prefabs/FruitJuiceFX.prefab";
    const string ExplosionBase = "Assets/Particles/Explosion.prefab";

    // Adresses = clé + "_" + plateforme (voir PlatformAssetLoader)
    const string JuiceKey = "FX_FruitJuice";
    const string ExplosionKey = "FX_BombExplosion";
    const string DecorKey = "Decor_Environment";

    public const string LabelPCVR = "PCVR";
    public const string LabelQuest = "Quest";

    static string VariantPath(string key, string platform) => $"{VariantFolder}/{key}_{platform}.prefab";

    // ------------------------------------------------------------------ 1. FX

    [MenuItem("Tools/Part 2/1. Créer les variantes FX PCVR et Quest")]
    public static void CreateFXVariants()
    {
        EnsureFolder(VariantFolder);

        // PCVR : variante sans modification = qualité de référence de la Part 1
        CreateVariant(JuiceBase, VariantPath(JuiceKey, LabelPCVR), null);
        CreateVariant(ExplosionBase, VariantPath(ExplosionKey, LabelPCVR), null);

        // Quest : moins de particules, durée de vie plus courte, modules coûteux coupés
        CreateVariant(JuiceBase, VariantPath(JuiceKey, LabelQuest), ReduceForQuest);
        CreateVariant(ExplosionBase, VariantPath(ExplosionKey, LabelQuest), ReduceForQuest);

        AssetDatabase.SaveAssets();
        Debug.Log("[Part2] Variantes FX créées dans " + VariantFolder);
    }

    static void CreateVariant(string basePath, string outPath, Action<GameObject> modify)
    {
        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
        if (basePrefab == null) { Debug.LogError("[Part2] Prefab introuvable : " + basePath); return; }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        try
        {
            modify?.Invoke(instance);
            PrefabUtility.SaveAsPrefabAsset(instance, outPath);   // instance d'un prefab -> Prefab Variant
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    const float QuestParticleFactor = 0.4f;   // 40 % des particules
    const float QuestLifetimeFactor = 0.7f;   // vie 30 % plus courte : moins de surfaces transparentes superposées

    static void ReduceForQuest(GameObject root)
    {
        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.maxParticles = Mathf.Max(1, Mathf.RoundToInt(main.maxParticles * QuestParticleFactor));
            main.startLifetimeMultiplier *= QuestLifetimeFactor;

            var emission = ps.emission;
            emission.rateOverTimeMultiplier *= QuestParticleFactor;
            emission.rateOverDistanceMultiplier *= QuestParticleFactor;
            var bursts = new ParticleSystem.Burst[emission.burstCount];
            emission.GetBursts(bursts);
            for (int i = 0; i < bursts.Length; i++)
                bursts[i].count = Scale(bursts[i].count, QuestParticleFactor);
            emission.SetBursts(bursts);

            var collision = ps.collision; collision.enabled = false;
            var lights = ps.lights; lights.enabled = false;
            var trails = ps.trails; trails.enabled = false;
            var noise = ps.noise; noise.enabled = false;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }
    }

    static ParticleSystem.MinMaxCurve Scale(ParticleSystem.MinMaxCurve c, float f)
    {
        switch (c.mode)
        {
            case ParticleSystemCurveMode.Constant:
                c.constant = Mathf.Max(1f, Mathf.Round(c.constant * f));
                break;
            case ParticleSystemCurveMode.TwoConstants:
                c.constantMin = Mathf.Max(1f, Mathf.Round(c.constantMin * f));
                c.constantMax = Mathf.Max(1f, Mathf.Round(c.constantMax * f));
                break;
            default:
                c.curveMultiplier *= f;
                break;
        }
        return c;
    }

    // ------------------------------------------------------------------ 2. Décor

    // Petits éléments nombreux : beaucoup de draw calls et de surdessin pour peu d'effet visuel sur Quest
    static readonly string[] QuestClutter = { "Grass", "Flowers", "Mushroom", "Branch" };

    [MenuItem("Tools/Part 2/2. Créer les variantes du décor PCVR et Quest (MainScene ouverte)")]
    public static void CreateDecorVariants()
    {
        GameObject env = GameObject.Find("ENVIRONMENT");
        if (env == null)
        {
            Debug.LogError("[Part2] Objet ENVIRONMENT introuvable dans la scène ouverte (déjà converti ?).");
            return;
        }
        EnsureFolder(VariantFolder);

        // PCVR : le décor tel qu'il est dans la scène
        string pcvrPath = VariantPath(DecorKey, LabelPCVR);
        GameObject pcvrPrefab = PrefabUtility.SaveAsPrefabAsset(env, pcvrPath);

        // Quest : copie allégée (les fruits, sabres et règles ne sont pas dans ENVIRONMENT : le gameplay est identique)
        var quest = (GameObject)PrefabUtility.InstantiatePrefab(pcvrPrefab);
        int removed = 0, renderers = 0;
        try
        {
            PrefabUtility.UnpackPrefabInstance(quest, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

            var toRemove = new List<GameObject>();
            foreach (Transform t in quest.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                if (go == quest || !PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                string n = source != null ? source.name : go.name;
                foreach (string c in QuestClutter)
                    if (n.StartsWith(c, StringComparison.OrdinalIgnoreCase)) { toRemove.Add(go); break; }
            }
            foreach (GameObject go in toRemove) Object.DestroyImmediate(go);
            removed = toRemove.Count;

            // Pas d'ombres projetées par le décor sur Quest (coûteuses en bande passante sur GPU mobile)
            foreach (Renderer r in quest.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                renderers++;
            }
            foreach (Terrain terrain in quest.GetComponentsInChildren<Terrain>(true))
            {
                terrain.heightmapPixelError = Mathf.Max(terrain.heightmapPixelError, 15f);
                terrain.basemapDistance = Mathf.Min(terrain.basemapDistance, 30f);
                terrain.detailObjectDistance = Mathf.Min(terrain.detailObjectDistance, 30f);
                terrain.shadowCastingMode = ShadowCastingMode.Off;
            }

            PrefabUtility.SaveAsPrefabAsset(quest, VariantPath(DecorKey, LabelQuest));
        }
        finally
        {
            Object.DestroyImmediate(quest);
        }

        // Le décor sort de la scène : il sera chargé par Addressables dans la variante de la plateforme
        Undo.DestroyObjectImmediate(env);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log($"[Part2] Décor : {pcvrPath} créé ; variante Quest sans {removed} éléments de détail, ombres coupées sur {renderers} renderers. "
                  + "ENVIRONMENT retiré de la scène : sauvegardez la scène (Ctrl+S).");
    }

    // ------------------------------------------------------------------ 3. Addressables

    [MenuItem("Tools/Part 2/3. Configurer les groupes Addressables (MainScene ouverte)")]
    public static void ConfigureAddressables()
    {
        AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        settings.AddLabel(LabelPCVR);
        settings.AddLabel(LabelQuest);
        settings.AddLabel("FX");
        settings.AddLabel("Decor");

        AddressableAssetGroup fxPC = GetOrCreateGroup(settings, "FX_PCVR");
        AddressableAssetGroup fxQuest = GetOrCreateGroup(settings, "FX_Quest");
        AddressableAssetGroup decorPC = GetOrCreateGroup(settings, "Decor_PCVR");
        AddressableAssetGroup decorQuest = GetOrCreateGroup(settings, "Decor_Quest");

        int count = 0;
        count += AddEntry(settings, fxPC, JuiceKey, LabelPCVR, "FX");
        count += AddEntry(settings, fxPC, ExplosionKey, LabelPCVR, "FX");
        count += AddEntry(settings, fxQuest, JuiceKey, LabelQuest, "FX");
        count += AddEntry(settings, fxQuest, ExplosionKey, LabelQuest, "FX");
        count += AddEntry(settings, decorPC, DecorKey, LabelPCVR, "Decor");
        count += AddEntry(settings, decorQuest, DecorKey, LabelQuest, "Decor");

        // Contenu généré automatiquement à chaque build du player, après le filtrage par plateforme ci-dessous
        settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
        ApplyPlatformFilter(EditorUserBuildSettings.activeBuildTarget);
        AssetDatabase.SaveAssets();

        SetupScene();
        Debug.Log($"[Part2] Addressables : {count} entrées dans FX_PCVR, FX_Quest, Decor_PCVR, Decor_Quest.");
    }

    static AddressableAssetGroup GetOrCreateGroup(AddressableAssetSettings settings, string name)
    {
        AddressableAssetGroup group = settings.FindGroup(name);
        if (group == null)
            group = settings.CreateGroup(name, false, false, true, null,
                typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));

        var schema = group.GetSchema<BundledAssetGroupSchema>();
        schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
        schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kLocalBuildPath);
        schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kLocalLoadPath);
        EditorUtility.SetDirty(schema);
        return group;
    }

    static int AddEntry(AddressableAssetSettings settings, AddressableAssetGroup group, string key, string platform, string kindLabel)
    {
        string path = VariantPath(key, platform);
        string guid = AssetDatabase.AssetPathToGUID(path);
        if (string.IsNullOrEmpty(guid))
        {
            Debug.LogError($"[Part2] {path} introuvable : lancez d'abord les étapes 1 et 2.");
            return 0;
        }
        AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group, false, false);
        entry.address = $"{key}_{platform}";
        entry.SetLabel(platform, true, true, false);
        entry.SetLabel(kindLabel, true, true, false);
        settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, entry, true);
        return 1;
    }

    static void SetupScene()
    {
        // Un seul loader dans la scène
        var loader = Object.FindAnyObjectByType<PlatformAssetLoader>(FindObjectsInactive.Include);
        if (loader == null)
        {
            var go = new GameObject("PlatformAssetLoader");
            Undo.RegisterCreatedObjectUndo(go, "Part2 loader");
            loader = go.AddComponent<PlatformAssetLoader>();
        }

        // Le PoolManager est posé dans la scène (sinon il est créé au premier appel)
        if (Object.FindAnyObjectByType<PoolManager>(FindObjectsInactive.Include) == null)
        {
            var go = new GameObject("PoolManager");
            Undo.RegisterCreatedObjectUndo(go, "Part2 pool manager");
            go.AddComponent<PoolManager>();
        }

        // Les sabres ne référencent plus les FX : sinon la scène les chargerait en mémoire avec elle,
        // dans leur version d'origine, en plus de la variante Addressables.
        foreach (var so in Object.FindObjectsByType<SlideObject>(FindObjectsInactive.Include))
        {
            Undo.RecordObject(so, "Part2 FX refs");
            so.fruitJuiceFXPrefab = null;
            so.explosionVFX = null;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Part2] Scène : PlatformAssetLoader et PoolManager présents, références directes aux FX retirées des sabres. Sauvegardez la scène.");
    }

    // ------------------------------------------------------------------ 4. Filtrage par plateforme et build

    /// <summary>
    /// Le nom d'un groupe ne filtre rien : on décide ici quels groupes entrent dans le contenu du build
    /// (Include In Build), selon la cible. PCVR : FX_PCVR + Decor_PCVR ; Android : FX_Quest + Decor_Quest.
    /// </summary>
    public static void ApplyPlatformFilter(BuildTarget target)
    {
        AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null) return;

        bool quest = target == BuildTarget.Android;
        foreach (AddressableAssetGroup group in settings.groups)
        {
            if (group == null) continue;
            var schema = group.GetSchema<BundledAssetGroupSchema>();
            if (schema == null) continue;

            bool isPC = group.Name.EndsWith("_" + LabelPCVR);
            bool isQuest = group.Name.EndsWith("_" + LabelQuest);
            if (!isPC && !isQuest) continue;

            bool include = quest ? isQuest : isPC;
            if (schema.IncludeInBuild != include)
            {
                schema.IncludeInBuild = include;
                EditorUtility.SetDirty(schema);
            }
        }
        Debug.Log($"[Part2] Contenu Addressables pour {target} : groupes *_{(quest ? LabelQuest : LabelPCVR)} inclus, les autres exclus.");
    }

    [MenuItem("Tools/Part 2/4. Générer le contenu Addressables (plateforme active)")]
    public static void BuildContentForActiveTarget()
    {
        ApplyPlatformFilter(EditorUserBuildSettings.activeBuildTarget);
        AssetDatabase.SaveAssets();
        AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
        if (!string.IsNullOrEmpty(result.Error))
            Debug.LogError("[Part2] Échec de la génération Addressables : " + result.Error);
        else
            Debug.Log($"[Part2] Contenu Addressables généré pour {EditorUserBuildSettings.activeBuildTarget} en {result.Duration:F1} s.");
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}

/// <summary>
/// Avant chaque build du player : filtre les groupes selon la cible, AVANT que Addressables
/// ne génère son contenu (son propre BuildPlayerProcessor a un callbackOrder plus élevé).
/// </summary>
public class Part2AddressablesPlatformFilter : BuildPlayerProcessor
{
    public override int callbackOrder => -100;

    public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
    {
        Part2Setup.ApplyPlatformFilter(buildPlayerContext.BuildPlayerOptions.target);
        AssetDatabase.SaveAssets();
    }
}
