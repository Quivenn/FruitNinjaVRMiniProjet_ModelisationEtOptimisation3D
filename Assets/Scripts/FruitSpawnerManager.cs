using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Lance des fruits, des fruits dorés (bonus) et des bombes depuis les points de spawn.
/// Garde la liste des objets lancés pour pouvoir les nettoyer sans parcourir toute la scène.
/// </summary>
public class FruitSpawnerManager : MonoBehaviour
{
    [Header("Spawners")]
    public Transform[] spawners;

    [Header("Objets à lancer")]
    public GameObject[] fruitPrefabs;
    public GameObject bombPrefab;
    public GameObject goldenFruitPrefab;

    [Header("Paramètres de spawn")]
    [Range(0f, 1f)]
    public float bombSpawnChance = 0.15f;
    [Range(0f, 1f)]
    public float goldenFruitChance = 0.10f;
    public float spawnInterval = 1.5f;
    public float launchForce = 4f;
    public float minRandomDelay = 0.3f;
    [Tooltip("Durée de vie (s) d'un objet lancé avant son retour automatique au pool.")]
    public float objectLifetime = 1.5f;

    [Header("Pooling (instances créées au chargement)")]
    [Tooltip("Une vague = 1 à 3 objets toutes les ~1,5 s, durée de vie 1,5 s : au plus ~6 objets en vol, répartis sur 10 fruits. "
           + "2 instances par fruit couvrent le cas courant ; le pool en crée une de plus si besoin.")]
    public int prewarmPerFruit = 2;
    public int prewarmGolden = 2;
    public int prewarmBombs = 2;

    [Header("Score")]
    public int fruitPoints = 1;
    public int goldenFruitPoints = 5;

    // Objets actuellement en vol (fruits, fruits dorés et bombes). Type et valeur sont portés par SpawnedItem.
    private readonly List<SpawnedItem> activeObjects = new List<SpawnedItem>();

    // Un objet rendu au pool est désactivé : il ne fait plus partie des objets en vol
    private static readonly Predicate<SpawnedItem> IsInactive = o => o == null || !o.gameObject.activeInHierarchy;

    private Coroutine spawnRoutine;
    private readonly WaitForSeconds groupDelay = new WaitForSeconds(0.2f);

    private void Start()
    {
        PoolManager pools = PoolManager.Instance;
        if (fruitPrefabs != null)
            foreach (GameObject fruit in fruitPrefabs)
                pools.Prewarm(fruit, prewarmPerFruit);
        pools.Prewarm(goldenFruitPrefab, prewarmGolden);
        pools.Prewarm(bombPrefab, prewarmBombs);
    }

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval + Random.Range(-minRandomDelay, minRandomDelay));

            // 1 à 3 objets par vague
            int objectsToSpawn = Random.Range(1, 4);
            for (int i = 0; i < objectsToSpawn; i++)
            {
                SpawnRandomObject();
                yield return groupDelay;
            }
        }
    }

    private void SpawnRandomObject()
    {
        if (spawners == null || spawners.Length == 0) return;

        Transform spawner = spawners[Random.Range(0, spawners.Length)];
        if (spawner == null) return;

        // Un seul tirage : [0, bomb[ = bombe, [bomb, bomb+golden[ = fruit doré, sinon fruit normal.
        // (Avant, le choix de la bombe était toujours écrasé : aucune bombe n'apparaissait.)
        GameObject prefabToSpawn = null;
        SpawnedItem.Kind kind = SpawnedItem.Kind.Fruit;
        float roll = Random.value;

        if (bombPrefab != null && roll < bombSpawnChance)
        {
            prefabToSpawn = bombPrefab;
            kind = SpawnedItem.Kind.Bomb;
        }
        else if (goldenFruitPrefab != null && roll < bombSpawnChance + goldenFruitChance)
        {
            prefabToSpawn = goldenFruitPrefab;
            kind = SpawnedItem.Kind.GoldenFruit;
        }
        else if (fruitPrefabs != null && fruitPrefabs.Length > 0)
        {
            prefabToSpawn = fruitPrefabs[Random.Range(0, fruitPrefabs.Length)];
        }

        if (prefabToSpawn == null) return;

        Vector3 spawnPos = spawner.position;
        spawnPos.y += 0.5f;

        // Réutilise une instance inactive du même modèle, ou en crée une si aucune n'est libre
        GameObject obj = PoolManager.Instance.Spawn(prefabToSpawn, spawnPos, Quaternion.identity);
        PooledObject pooled = obj.GetComponent<PooledObject>();
        pooled.ReleaseAfter(objectLifetime);   // sortie de la zone de jeu : retour au pool

        // Données de gameplay de cette vie de l'objet : type, valeur, état de résolution
        if (!obj.TryGetComponent(out SpawnedItem item))
        {
            item = obj.AddComponent<SpawnedItem>();
            pooled.RegisterPoolable(item);
            item.OnSpawnedFromPool();
        }
        int points = kind == SpawnedItem.Kind.GoldenFruit ? goldenFruitPoints
                   : kind == SpawnedItem.Kind.Fruit ? fruitPoints : 0;
        item.Setup(kind, points);

        PruneInactive();
        activeObjects.Add(item);

        Rigidbody rb = obj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // Direction verticale avec très légère déviation
            Vector3 launchDir = Vector3.up + new Vector3(Random.Range(-0.1f, 0.1f), 0f, Random.Range(-0.1f, 0.1f));
            rb.AddForce(launchDir.normalized * launchForce, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 3f, ForceMode.VelocityChange);
        }
    }

    /// <summary>Points rapportés par la coupe de cet objet (fruit doré = bonus).</summary>
    public int GetPointsFor(GameObject fruit)
    {
        if (fruit != null && fruit.TryGetComponent(out SpawnedItem item))
            return item.points;
        return fruitPoints;
    }

    /// <summary>Rend au pool les objets en vol. Les bombes n'y retournent que si includeBombs est vrai.</summary>
    public void ClearActiveObjects(bool includeBombs)
    {
        for (int i = activeObjects.Count - 1; i >= 0; i--)
        {
            SpawnedItem obj = activeObjects[i];
            if (IsInactive(obj))
            {
                activeObjects.RemoveAt(i);
                continue;
            }

            if (!includeBombs && obj.kind == SpawnedItem.Kind.Bomb)
                continue;

            activeObjects.RemoveAt(i);
            PoolManager.Release(obj.gameObject);
        }
    }

    private void PruneInactive()
    {
        activeObjects.RemoveAll(IsInactive);
    }

    public void StartSpawning()
    {
        if (spawnRoutine == null)
            spawnRoutine = StartCoroutine(SpawnRoutine());
    }

    public void StopSpawning()
    {
        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }
    }
}
