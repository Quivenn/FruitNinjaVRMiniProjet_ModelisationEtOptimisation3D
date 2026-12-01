using UnityEngine;
using UnityEngine.Pool;

/// <summary>
/// Ajouté automatiquement par PoolManager sur chaque instance poolée.
/// Remplace Destroy(obj, délai) par ReleaseAfter(délai) et remet l'objet dans son état d'origine à chaque sortie du pool :
/// transform, Rigidbody (vitesses, état de sommeil), collisions, apparence (couleur des particules), effets,
/// puis données de gameplay via IPoolable (type, valeur, état de coupe, durée de vie).
/// </summary>
[DisallowMultipleComponent]
public class PooledObject : MonoBehaviour
{
    private ObjectPool<GameObject> pool;
    private bool inPool = true;
    private float releaseAt = -1f;

    // État d'origine, relevé une seule fois à la création (l'instance sort tout juste du prefab)
    private bool cached;
    private Vector3 originalScale;
    private Rigidbody rb;
    private Collider[] colliders;
    private bool[] colliderEnabled;
    private ParticleSystem[] particles;
    private ParticleSystem.MinMaxGradient[] particleStartColors;
    private TrailRenderer[] trails;
    private IPoolable[] poolables;

    public bool IsPooled => pool != null;
    public bool IsInPool => inPool;

    internal void Init(ObjectPool<GameObject> owner)
    {
        pool = owner;
        if (!cached) CacheOriginalState();
    }

    private void CacheOriginalState()
    {
        cached = true;
        originalScale = transform.localScale;
        rb = GetComponent<Rigidbody>();

        colliders = GetComponentsInChildren<Collider>(true);
        colliderEnabled = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++) colliderEnabled[i] = colliders[i].enabled;

        particles = GetComponentsInChildren<ParticleSystem>(true);
        particleStartColors = new ParticleSystem.MinMaxGradient[particles.Length];
        for (int i = 0; i < particles.Length; i++) particleStartColors[i] = particles[i].main.startColor;

        trails = GetComponentsInChildren<TrailRenderer>(true);
        poolables = GetComponentsInChildren<IPoolable>(true);
    }

    /// <summary>Ajoute un composant IPoolable ajouté après la création de l'instance (ex. SpawnedItem ajouté par le spawner).</summary>
    public void RegisterPoolable(IPoolable poolable)
    {
        if (System.Array.IndexOf(poolables, poolable) >= 0) return;
        System.Array.Resize(ref poolables, poolables.Length + 1);
        poolables[poolables.Length - 1] = poolable;
    }

    /// <summary>Remet l'objet dans le pool après <paramref name="delay"/> secondes (remplace Destroy(obj, delay)).</summary>
    public void ReleaseAfter(float delay)
    {
        releaseAt = Time.time + Mathf.Max(0f, delay);
    }

    /// <summary>Remet l'objet dans le pool immédiatement (remplace Destroy(obj)). Sans effet s'il y est déjà.</summary>
    public void Release()
    {
        if (inPool) return;
        if (pool == null) { Destroy(gameObject); return; }
        pool.Release(gameObject);   // -> OnReleased
    }

    private void Update()
    {
        if (releaseAt >= 0f && Time.time >= releaseAt)
            Release();
    }

    // Sortie du pool : placement et remise à zéro AVANT l'activation, puis relance des effets
    internal void Spawn(Vector3 position, Quaternion rotation)
    {
        inPool = false;
        releaseAt = -1f;

        transform.SetPositionAndRotation(position, rotation);
        transform.localScale = originalScale;

        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = colliderEnabled[i];

        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem.MainModule main = particles[i].main;
            main.startColor = particleStartColors[i];   // le jus a pu être teinté à l'utilisation précédente
        }

        gameObject.SetActive(true);

        if (rb != null)
        {
            // Le Rigidbody reprend la pose du transform et repart sans vitesse héritée de la vie précédente
            rb.position = position;
            rb.rotation = rotation;
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.WakeUp();
        }

        for (int i = 0; i < trails.Length; i++) trails[i].Clear();

        // Particules : on repart de zéro (aucune particule de l'utilisation précédente) puis on relance.
        // Play après Stop redémarre le système au temps 0 ; les bursts partent à la prochaine mise à jour,
        // donc une couleur réglée juste après Spawn (jus teinté) s'applique bien.
        for (int i = 0; i < particles.Length; i++)
        {
            particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles[i].Play(false);
        }

        for (int i = 0; i < poolables.Length; i++) poolables[i].OnSpawnedFromPool();
    }

    // Retour au pool : l'objet n'est pas détruit, seulement désactivé
    internal void OnReleased()
    {
        for (int i = 0; i < poolables.Length; i++) poolables[i].OnReturnedToPool();

        inPool = true;
        releaseAt = -1f;

        for (int i = 0; i < particles.Length; i++)
            particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        gameObject.SetActive(false);
    }
}
