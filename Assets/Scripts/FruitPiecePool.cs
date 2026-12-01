using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pool des morceaux de fruits coupés (prefab FruitPiece avec DissolvablePiece).
/// Prérempli au chargement : c'est à ce moment que Awake crée les instances de matériau.
/// </summary>
public class FruitPiecePool : MonoBehaviour
{
    public DissolvablePiece piecePrefab;
    public int prewarmCount = 24;

    private readonly Stack<DissolvablePiece> available = new Stack<DissolvablePiece>();

    private void Awake()
    {
        for (int i = 0; i < prewarmCount; i++)
            available.Push(CreatePiece());
    }

    private DissolvablePiece CreatePiece()
    {
        DissolvablePiece piece = Instantiate(piecePrefab, transform);   // Awake du morceau ici

        // TODO 3 : à la création d'un morceau (préremplissage), une seule fois :
        piece.Finished += ReleasePiece; // ReleasePiece remet le morceau dans le pool

        piece.gameObject.SetActive(false);
        return piece;
    }

    public DissolvablePiece Get()
    {
        DissolvablePiece piece = available.Count > 0 ? available.Pop() : CreatePiece();

        // À chaque sortie du pool : activer d'abord, puis remettre à zéro
        piece.gameObject.SetActive(true);
        piece.ResetForReuse();
        return piece;
    }

    private void ReleasePiece(DissolvablePiece piece)
    {
        // Le maillage est créé par EzySlice à chaque coupe : on le libère
        MeshFilter mf = piece.GetComponent<MeshFilter>();
        if (mf.sharedMesh != null)
        {
            Destroy(mf.sharedMesh);
            mf.sharedMesh = null;
        }
        piece.gameObject.SetActive(false);
        available.Push(piece);
    }
}
