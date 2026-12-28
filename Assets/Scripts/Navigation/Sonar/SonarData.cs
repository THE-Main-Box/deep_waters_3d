using System;
using UnityEngine;

/// <summary>Parâmetros de aquisição e memória de um emissor, em metros e segundos.</summary>
[Serializable]
public sealed class SonarData
{
    [Header("Emissão")]
    [Tooltip("Raio máximo em metros."), Min(0.01f)] public float Range = 30f;
    [Tooltip("Direções por ping completo."), Range(1, 65536)] public int Resolution = 512;
    [Tooltip("Orçamento de consultas por frame, independente da resolução."), Min(1)] public int RaysPerFrame = 64;
    [Tooltip("Intervalo mínimo entre inícios automáticos, em segundos."), Min(0.01f)] public float PingInterval = 1;
    [Tooltip("Iniciar automaticamente quando o emissor estiver livre.")] public bool AutoPing;
    [Tooltip("Apagar os ecos anteriores somente ao iniciar um novo ping aceito.")] public bool ClearMemoryOnPing = true;
    [Tooltip("Camadas físicas consultadas. Triggers são ignorados.")] public LayerMask DetectionMask = ~0;
    [Tooltip("Variar a orientação entre varreduras.")] public bool RotateSamplesPerPing = true;
    [Tooltip("Ignorar os colliders da hierarquia emissora.")] public bool IgnoreSelf = true;

    [Header("Memória espacial")]
    [Tooltip("Aresta da célula em metros. Mudar limpa a memória."), Min(0.001f)] public float CellSize = 0.25f;
    [Tooltip("Número máximo de células ocupadas."), Min(1)] public int MaxPoints = 10000;
    [Tooltip("Segundos de memória para terreno, fixos e desconhecidos."), Min(0.01f)] public float StaticPointLifetime = 30;
    [Tooltip("Segundos de memória para móveis e entidades."), Min(0.01f)] public float DynamicPointLifetime = 2;
    [Tooltip("Substituir e renovar uma célula ocupada com o último impacto.")] public bool RefreshExistingPoints = true;

    /// <summary>Aplica limites seguros antes de emitir ou atualizar a memória.</summary>
    public void Validate()
    {
        Resolution = Mathf.Clamp(Resolution, 1, 65536);
        RaysPerFrame = Mathf.Clamp(RaysPerFrame, 1, 65536);
        MaxPoints = Mathf.Clamp(MaxPoints, 1, 250000);
        Range = Positive(Range, 30);
        CellSize = Mathf.Max(0.001f, float.IsFinite(CellSize) ? CellSize : 0.25f);
        PingInterval = Positive(PingInterval, 1);
        StaticPointLifetime = Positive(StaticPointLifetime, 30);
        DynamicPointLifetime = Positive(DynamicPointLifetime, 2);
    }

    private static float Positive(float value, float fallback) =>
        float.IsFinite(value) ? Mathf.Max(0.01f, value) : fallback;
}
