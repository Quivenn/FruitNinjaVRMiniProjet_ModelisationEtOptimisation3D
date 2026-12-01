using UnityEngine;

/// <summary>
/// Données de gameplay d'un objet lancé (fruit, fruit bonus, bombe), remises à zéro à chaque sortie du pool.
/// Ajouté par le spawner. Garantit qu'un objet n'est résolu (compté ou pénalisé) qu'une seule fois,
/// même s'il est touché par les deux sabres dans le même pas physique.
/// </summary>
[DisallowMultipleComponent]
public class SpawnedItem : MonoBehaviour, IPoolable
{
    public enum Kind { Fruit, GoldenFruit, Bomb }

    public Kind kind;
    public int points;

    /// <summary>Vrai dès qu'un sabre a coupé le fruit ou fait exploser la bombe.</summary>
    public bool Resolved { get; private set; }

    /// <summary>Numéro de sortie du pool : distingue deux vies successives de la même instance.</summary>
    public int Generation { get; private set; }

    public void Setup(Kind itemKind, int itemPoints)
    {
        kind = itemKind;
        points = itemPoints;
    }

    /// <summary>Renvoie vrai une seule fois par vie de l'objet : le premier sabre gagne, les autres sont ignorés.</summary>
    public bool TryResolve()
    {
        if (Resolved) return false;
        Resolved = true;
        return true;
    }

    public void OnSpawnedFromPool()
    {
        Resolved = false;
        Generation++;
    }

    public void OnReturnedToPool()
    {
        Resolved = true;   // un objet inactif ne peut plus être compté
    }
}
