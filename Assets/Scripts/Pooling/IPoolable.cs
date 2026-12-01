/// <summary>
/// À implémenter par les composants qui gardent un état de gameplay sur un objet poolé
/// (état de coupe, valeur, durée de vie...). PooledObject les appelle à chaque sortie et à chaque retour.
/// </summary>
public interface IPoolable
{
    /// <summary>Appelé juste après la sortie du pool, une fois l'objet placé et activé.</summary>
    void OnSpawnedFromPool();

    /// <summary>Appelé juste avant la désactivation de l'objet rendu au pool.</summary>
    void OnReturnedToPool();
}
