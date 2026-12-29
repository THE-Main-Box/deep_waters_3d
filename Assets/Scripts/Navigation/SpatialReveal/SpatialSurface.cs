using UnityEngine;

/// <summary>Restrição local opcional, aplicada após as máscaras de camada. O componente mais próximo prevalece.</summary>
[DisallowMultipleComponent]
public sealed class SpatialSurface : MonoBehaviour
{
    [Tooltip("Substituir classificação automática inclusive por Unknown.")] public bool OverrideCategory;
    [Tooltip("Classe explícita do collider ou de seus filhos.")] public SonarCategory CategoryOverride;
    [Tooltip("Pode gerar um ponto de detecção.")] public bool Detectable = true;
    [Tooltip("Barreira para a onda visual e para a detecção com Stop On Hit ligado.")] public bool BlocksReveal = true;
    [Tooltip("Permite que o shader realce esta superfície amostrada.")] public bool ReceivesReveal = true;
}
