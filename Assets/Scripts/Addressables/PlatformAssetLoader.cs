using System.Collections;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

/// <summary>
/// Charge, via Addressables, les variantes adaptées à la plateforme :
///  - les deux effets (jus de fruit, explosion de bombe), qui alimentent ensuite les pools ;
///  - le décor (Task 4), instancié une fois dans la scène.
///
/// Cycle de vie explicite :
///  1. Start : détection de la plateforme, chargements asynchrones, attente du succès ;
///  2. succès : préremplissage des pools avec les prefabs chargés ; échec : le jeu reste jouable, sans l'effet ;
///  3. OnDestroy (fin de scène, retour au menu) : destruction des clones (pools, décor) PUIS libération des handles.
///     Les handles restent tenus tant que des clones existent, même inactifs dans un pool.
///
/// Adresses : "{clé}_{PCVR|Quest}", ex. FX_FruitJuice_Quest. Les groupes Addressables (FX_PCVR, FX_Quest, Decor_PCVR,
/// Decor_Quest) ne filtrent rien à eux seuls : c'est ce script qui choisit l'adresse à charger, et le script
/// d'éditeur Part2Setup qui choisit les groupes inclus dans le contenu du build.
/// </summary>
public class PlatformAssetLoader : MonoBehaviour
{
    public enum Platform { Auto, PCVR, Quest }

    public static PlatformAssetLoader Instance { get; private set; }

    [Tooltip("Auto : Quest sur Android (build ou éditeur avec la cible Android active), PCVR sinon. Forcer une valeur sert aux tests dans l'éditeur.")]
    public Platform platform = Platform.Auto;

    [Header("Adresses (sans le suffixe de plateforme)")]
    public string juiceFXKey = "FX_FruitJuice";
    public string explosionFXKey = "FX_BombExplosion";
    public string decorKey = "Decor_Environment";

    [Header("Pools d'effets (instances créées après le chargement)")]
    [Tooltip("Deux sabres et des vagues de 1 à 3 fruits : jusqu'à ~6 jus visibles en même temps (durée ~1,5 s).")]
    public int prewarmJuiceFX = 6;
    [Tooltip("Une bombe touchée à la fois en pratique ; 2 couvrent le fruit de départ + une bombe.")]
    public int prewarmExplosionFX = 2;

    [Header("Décor (Task 4)")]
    public bool loadDecor = true;
    public Transform decorParent;

    [Header("Tests")]
    [Tooltip("Charge une adresse inexistante pour vérifier le comportement en cas d'échec.")]
    public bool simulateLoadFailure;

    public Platform ResolvedPlatform { get; private set; }
    public bool IsReady { get; private set; }
    public bool HasFailures { get; private set; }
    public GameObject JuiceFX { get; private set; }
    public GameObject ExplosionFX { get; private set; }

    private AsyncOperationHandle<GameObject> juiceHandle;
    private AsyncOperationHandle<GameObject> explosionHandle;
    private AsyncOperationHandle<GameObject> decorHandle;
    private GameObject decorInstance;

    private void Awake()
    {
        Instance = this;
        ResolvedPlatform = platform != Platform.Auto ? platform : DetectPlatform();
    }

    private static Platform DetectPlatform()
    {
#if UNITY_ANDROID
        return Platform.Quest;   // build Android (Quest autonome), ou éditeur avec la cible Android active
#else
        return Platform.PCVR;    // build Windows (PCVR), ou éditeur avec la cible Windows active
#endif
    }

    private string Address(string key)
    {
        string address = key + "_" + (ResolvedPlatform == Platform.Quest ? "Quest" : "PCVR");
        return simulateLoadFailure ? address + "_MISSING" : address;
    }

    private IEnumerator Start()
    {
        float t0 = Time.realtimeSinceStartup;
        Debug.Log($"[Addressables] Plateforme : {ResolvedPlatform} ({Application.platform})");

        // Les deux effets sont demandés en même temps, puis on attend la fin des deux chargements
        juiceHandle = Addressables.LoadAssetAsync<GameObject>(Address(juiceFXKey));
        explosionHandle = Addressables.LoadAssetAsync<GameObject>(Address(explosionFXKey));
        yield return juiceHandle;
        yield return explosionHandle;

        JuiceFX = CheckLoaded(juiceHandle, juiceFXKey);
        ExplosionFX = CheckLoaded(explosionHandle, explosionFXKey);

        // Les pools sont remplis avec les prefabs chargés : aucune instanciation pendant la partie
        PoolManager.Instance.Prewarm(JuiceFX, prewarmJuiceFX);
        PoolManager.Instance.Prewarm(ExplosionFX, prewarmExplosionFX);
        Debug.Log($"[Addressables] FX chargés et pools préremplis en {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");

        if (loadDecor)
        {
            decorHandle = Addressables.LoadAssetAsync<GameObject>(Address(decorKey));
            yield return decorHandle;
            GameObject decorPrefab = CheckLoaded(decorHandle, decorKey);
            if (decorPrefab != null)
                decorInstance = Instantiate(decorPrefab, decorParent);
        }

        IsReady = true;
        Debug.Log($"[Addressables] Chargement terminé en {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms"
                  + (HasFailures ? " avec des échecs (voir erreurs ci-dessus)." : "."));
    }

    private GameObject CheckLoaded(AsyncOperationHandle<GameObject> handle, string key)
    {
        if (handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null)
        {
            Debug.Log($"[Addressables] Chargé : {Address(key)} -> {handle.Result.name}");
            return handle.Result;
        }

        // Échec : on le signale, le jeu continue sans cette ressource (les coupes et le score fonctionnent)
        HasFailures = true;
        Debug.LogError($"[Addressables] Échec du chargement de '{Address(key)}' : {handle.OperationException?.Message}. "
                       + "Le jeu continue sans cette ressource. Vérifiez que le contenu Addressables a été généré pour cette plateforme.");
        return null;
    }

    private void OnDestroy()
    {
        // 1) détruire les clones qui dépendent des prefabs chargés (actifs et inactifs dans les pools)
        if (PoolManager.HasInstance)
        {
            PoolManager.Instance.DestroyPool(JuiceFX);
            PoolManager.Instance.DestroyPool(ExplosionFX);
        }
        if (decorInstance != null) Destroy(decorInstance);

        // 2) libérer ensuite les handles (le compteur de références des bundles redescend à 0)
        ReleaseHandle(ref juiceHandle);
        ReleaseHandle(ref explosionHandle);
        ReleaseHandle(ref decorHandle);
        JuiceFX = ExplosionFX = null;
        IsReady = false;

        if (Instance == this) Instance = null;
        Debug.Log("[Addressables] Ressources libérées.");
    }

    private static void ReleaseHandle(ref AsyncOperationHandle<GameObject> handle)
    {
        if (handle.IsValid()) Addressables.Release(handle);   // aussi pour un handle en échec
        handle = default;
    }
}
