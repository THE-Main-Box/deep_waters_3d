using System;
using UnityEngine;

/// <summary>Regras ordenadas de classificação, seguidas de inferência por componentes.</summary>
[Serializable]
public sealed class SonarClassifier
{
    /// <summary>Tag ou camada pode identificar uma categoria. Tags têm precedência.</summary>
    [Serializable]
    public struct Rule
    {
        [Tooltip("Tag existente. Vazio ignora a tag.")] public string Tag;
        [Tooltip("Camadas alternativas da categoria.")] public LayerMask Layers;
        [Tooltip("Categoria a armazenar.")] public SonarCategory Category;

        private string cachedTag;
        private TagHandle handle;
        private bool valid;

        internal bool Matches(Transform target)
        {
            if (string.IsNullOrEmpty(Tag)) return false;
            if (cachedTag != Tag)
            {
                cachedTag = Tag;
                // A missing custom tag should not interrupt the scan.
                try { handle = TagHandle.GetExistingTag(Tag); valid = true; }
                catch (UnityException) { valid = false; }
            }
            return valid && target.CompareTag(handle);
        }
    }

    [Tooltip("Primeiro procura tags, depois camadas. Empates seguem a ordem da lista.")]
    public Rule[] Rules = { new Rule { Tag = "Player", Category = SonarCategory.Entity } };

    /// <summary>Classifica o collider e seus pais sem consultar velocidade nem criar tags.</summary>
    public SonarCategory Classify(Collider hit)
    {
        for (var t = hit.transform; t; t = t.parent)
            for (int i = 0; i < Rules.Length; i++)
                if (Rules[i].Matches(t))
                    return Rules[i].Category;
        for (var t = hit.transform; t; t = t.parent)
            foreach (var rule in Rules)
                if ((rule.Layers.value & (1 << t.gameObject.layer)) != 0)
                    return rule.Category;

        if (hit.GetComponentInParent<CharacterController>()) return SonarCategory.Entity;
        if (hit is TerrainCollider) return SonarCategory.Terrain;
        if (hit.attachedRigidbody || hit.attachedArticulationBody) return SonarCategory.MovableObject;
        return hit.gameObject.isStatic ? SonarCategory.StaticObject : SonarCategory.Unknown;
    }
}
