using UnityEngine;

/// <summary>
/// Fait tourner un fruit : couple aléatoire initial s'il a un Rigidbody, sinon rotation manuelle.
/// Avec le pooling, le couple est réappliqué à chaque sortie du pool (Start n'est appelé qu'une fois).
/// </summary>
public class FruitRotation : MonoBehaviour, IPoolable
{
    [Header("Vitesse de rotation")]
    public float rotationSpeed = 180f; // degrés/seconde

    private Rigidbody rb;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            // La physique gère la rotation : un couple aléatoire suffit, Update devient inutile.
            ApplyRandomTorque();
            enabled = false;
        }
    }

    private void ApplyRandomTorque()
    {
        Vector3 randomTorque = Random.insideUnitSphere * (rotationSpeed * 0.1f);
        rb.AddTorque(randomTorque, ForceMode.VelocityChange);
    }

    public void OnSpawnedFromPool()
    {
        // Première sortie : Start s'en charge juste après. Sorties suivantes : rb déjà connu.
        if (rb != null) ApplyRandomTorque();
    }

    public void OnReturnedToPool() { }

    private void Update()
    {
        // Pas de Rigidbody : rotation manuelle
        Vector3 randomAxis = new Vector3(
            Mathf.Sin(Time.time * 1.3f),
            1f,
            Mathf.Cos(Time.time * 0.8f)
        ).normalized;

        transform.Rotate(randomAxis * rotationSpeed * Time.deltaTime, Space.Self);
    }
}
