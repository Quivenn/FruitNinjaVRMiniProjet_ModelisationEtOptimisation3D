using System;
using UnityEngine;

// Pilote la dissolution d'un morceau de fruit réutilisé par un pool.
[RequireComponent(typeof(Renderer))]
public class DissolvablePiece : MonoBehaviour
{
    public enum Strategy { MaterialInstance, PropertyBlock }

    // Même nom que la Reference de la propriété dans le graph
    static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

    [SerializeField] Strategy strategy = Strategy.MaterialInstance;
    [SerializeField] float duration = 0.4f;

    public event Action<DissolvablePiece> Finished; // le pool s'abonne une seule fois

    Renderer rend;
    Material[] instances;        // stratégie MaterialInstance (un morceau EzySlice a 2 sous-maillages : peau + face de coupe)
    MaterialPropertyBlock block; // stratégie PropertyBlock
    float elapsed;
    bool dissolving;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        // TODO 1 : MaterialInstance -> créer l'instance ici, une seule fois (rend.materials : une par sous-maillage).
        //          PropertyBlock    -> créer le MaterialPropertyBlock.
        if (strategy == Strategy.MaterialInstance)
            instances = rend.materials;
        else
            block = new MaterialPropertyBlock();
    }

    void OnDestroy()
    {
        if (instances == null) return;
        foreach (Material m in instances)
            if (m != null) Destroy(m);   // l'instance n'est pas libérée seule
    }

    public void ResetForReuse()
    {
        dissolving = false;
        elapsed = 0f;
        SetDissolve(0f);
    }

    public void StartDissolve()
    {
        elapsed = 0f;
        dissolving = true;
    }

    void Update()
    {
        if (!dissolving) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        SetDissolve(t * 1.05f); // au-delà de 1 : aucun pixel de bruit égal à 1 ne subsiste
        if (t >= 1f)
        {
            dissolving = false;
            Finished?.Invoke(this); // le pool désactive le morceau
        }
    }

    void SetDissolve(float value)
    {
        // TODO 2 : MaterialInstance -> écrire la valeur dans l'instance (SetFloat).
        //          PropertyBlock    -> GetPropertyBlock, SetFloat, puis SetPropertyBlock.
        if (strategy == Strategy.MaterialInstance)
        {
            foreach (Material m in instances)
                m.SetFloat(DissolveId, value);
        }
        else
        {
            rend.GetPropertyBlock(block);
            block.SetFloat(DissolveId, value);
            rend.SetPropertyBlock(block);
        }
    }
}
