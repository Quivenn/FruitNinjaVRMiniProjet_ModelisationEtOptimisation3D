using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Pool;

/// <summary>
/// Un pool (UnityEngine.Pool.ObjectPool) par modèle : fruits, fruit bonus, bombe, effets de coupe et d'explosion.
/// Spawn remplace Instantiate ; PooledObject.Release / ReleaseAfter remplacent Destroy.
///
/// Deux sorties distinctes :
///  - retour au pool (Release) : l'objet est désactivé et gardé pour être réutilisé ;
///  - destruction définitive (DestroyPool / OnDestroy) : toutes les instances d'un modèle sont détruites,
///    quand ce modèle n'est plus utilisé (fin de scène, retour au menu, libération d'un prefab Addressables).
/// </summary>
public class PoolManager : MonoBehaviour
{
    [Tooltip("Nombre maximal d'objets inactifs gardés par modèle. Au-delà, un objet rendu est détruit.")]
    public int maxSizePerPool = 32;

    /// <summary>Compteurs par modèle, pour vérifier le pooling et alimenter le rapport (Task 5).</summary>
    public class PoolStats
    {
        public string name;
        public int created;     // instances créées (Instantiate)
        public int spawns;      // sorties du pool (créations + réutilisations)
        public int destroyed;   // instances détruites (pool plein ou destruction définitive)
        public int Reused => spawns - created;
    }

    private class Entry
    {
        public ObjectPool<GameObject> pool;
        public PoolStats stats;
        public readonly List<GameObject> all = new List<GameObject>();   // actives + inactives
    }

    private static PoolManager instance;
    private readonly Dictionary<GameObject, Entry> pools = new Dictionary<GameObject, Entry>();
    private readonly List<GameObject> prewarmBuffer = new List<GameObject>();

    public static bool HasInstance => instance != null;

    public static PoolManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<PoolManager>();
                if (instance == null)
                    instance = new GameObject("PoolManager").AddComponent<PoolManager>();
            }
            return instance;
        }
    }

    private void OnDestroy()
    {
        // Fin de la scène : destruction définitive de toutes les instances encore gardées
        DestroyAllPools();
        if (instance == this) instance = null;
    }

    private Entry GetEntry(GameObject template)
    {
        if (pools.TryGetValue(template, out Entry entry))
            return entry;

        entry = new Entry { stats = new PoolStats { name = template.name } };
        Entry e = entry;
        entry.pool = new ObjectPool<GameObject>(
            createFunc: () =>
            {
                GameObject go = Instantiate(template, transform);
                go.name = template.name;
                go.SetActive(false);
                PooledObject po = go.GetComponent<PooledObject>();
                if (po == null) po = go.AddComponent<PooledObject>();
                po.Init(e.pool);
                e.all.Add(go);
                e.stats.created++;
                return go;
            },
            actionOnGet: null,   // activé par Spawn, après le placement
            actionOnRelease: go => go.GetComponent<PooledObject>().OnReleased(),
            actionOnDestroy: go =>
            {
                e.all.Remove(go);
                e.stats.destroyed++;
                Destroy(go);
            },
            collectionCheck: false,
            defaultCapacity: 8,
            maxSize: maxSizePerPool);

        pools.Add(template, entry);
        return entry;
    }

    /// <summary>Remplace Instantiate(template, position, rotation) : réutilise une instance inactive si possible.</summary>
    public GameObject Spawn(GameObject template, Vector3 position, Quaternion rotation)
    {
        Entry entry = GetEntry(template);
        GameObject go = entry.pool.Get();
        entry.stats.spawns++;
        go.GetComponent<PooledObject>().Spawn(position, rotation);
        return go;
    }

    /// <summary>Crée à l'avance les instances manquantes pour en avoir <paramref name="count"/> inactives (au chargement).</summary>
    public void Prewarm(GameObject template, int count)
    {
        if (template == null || count <= 0) return;
        Entry entry = GetEntry(template);
        int missing = count - entry.pool.CountInactive;
        prewarmBuffer.Clear();
        for (int i = 0; i < missing; i++) prewarmBuffer.Add(entry.pool.Get());
        foreach (GameObject go in prewarmBuffer) entry.pool.Release(go);
        prewarmBuffer.Clear();
    }

    /// <summary>Remplace Destroy(go) : rend l'objet à son pool, ou le détruit s'il n'est pas poolé.</summary>
    public static void Release(GameObject go)
    {
        if (go == null) return;
        PooledObject po = go.GetComponent<PooledObject>();
        if (po != null && po.IsPooled) po.Release();
        else Destroy(go);
    }

    /// <summary>
    /// Destruction définitive de toutes les instances (actives et inactives) d'un modèle.
    /// À appeler avant de libérer le prefab chargé par Addressables dont elles dépendent.
    /// </summary>
    public void DestroyPool(GameObject template)
    {
        if (template == null || !pools.TryGetValue(template, out Entry entry)) return;
        DestroyEntry(entry);
        pools.Remove(template);
    }

    public void DestroyAllPools()
    {
        foreach (Entry entry in pools.Values) DestroyEntry(entry);
        pools.Clear();
    }

    private static void DestroyEntry(Entry entry)
    {
        // 1) instances inactives : Clear appelle actionOnDestroy sur chacune (retirée de entry.all)
        entry.pool.Clear();

        // 2) instances encore actives (en vol, effet en cours) : détachées du pool puis détruites
        foreach (GameObject go in entry.all)
        {
            if (go == null) continue;
            PooledObject po = go.GetComponent<PooledObject>();
            if (po != null) po.Init(null);
            entry.stats.destroyed++;
            Destroy(go);
        }
        entry.all.Clear();
    }

    public int CountActive(GameObject template) =>
        template != null && pools.TryGetValue(template, out Entry e) ? e.pool.CountActive : 0;

    public int CountInactive(GameObject template) =>
        template != null && pools.TryGetValue(template, out Entry e) ? e.pool.CountInactive : 0;

    /// <summary>Résumé lisible : instances actives / inactives, créations et réutilisations par modèle.</summary>
    public string BuildReport()
    {
        var sb = new StringBuilder("[Pool] modèle : actives / inactives | créées / sorties / réutilisées / détruites\n");
        int totalCreated = 0, totalSpawns = 0;
        foreach (Entry e in pools.Values)
        {
            sb.Append("  ").Append(e.stats.name).Append(" : ")
              .Append(e.pool.CountActive).Append(" / ").Append(e.pool.CountInactive).Append(" | ")
              .Append(e.stats.created).Append(" / ").Append(e.stats.spawns).Append(" / ")
              .Append(e.stats.Reused).Append(" / ").Append(e.stats.destroyed).Append('\n');
            totalCreated += e.stats.created;
            totalSpawns += e.stats.spawns;
        }
        sb.Append("  TOTAL : ").Append(totalCreated).Append(" créations pour ").Append(totalSpawns).Append(" sorties");
        return sb.ToString();
    }
}
