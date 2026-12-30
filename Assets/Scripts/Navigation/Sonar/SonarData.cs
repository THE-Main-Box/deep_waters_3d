using System;
using UnityEngine;

/// <summary>Referencial usado para construir o eixo do ping.</summary>
public enum DirectionMode { LocalDirection, OriginForward, LocalEulerAngles, WorldDirection, TargetTransform }

/// <summary>Parâmetros de aquisição e memória de um emissor, em metros e segundos.</summary>
[Serializable]
public sealed class SonarData
{
    [Header("Emissão")]
    [Tooltip("Raio máximo em metros."), Min(0.01f)] public float Range = 30f;
    [Tooltip("Direções principais por ping. Menos direções aumentam o espaçamento, mantendo o mesmo alcance e abertura."), Range(1, 65536)] public int Resolution = 512;
    [Tooltip("Orçamento de consultas por frame, independente da resolução."), Min(1)] public int RaysPerFrame = 64;
    [Tooltip("Intervalo mínimo entre inícios automáticos, em segundos."), Min(0.01f)] public float PingInterval = 1;
    [Tooltip("Iniciar automaticamente quando o emissor estiver livre.")] public bool AutoPing;
    [Tooltip("Apagar os ecos anteriores somente ao iniciar um novo ping aceito.")] public bool ClearMemoryOnPing = true;
    [Tooltip("Camadas detectáveis. Blocking Mask controla os bloqueadores. Triggers são ignorados.")] public LayerMask DetectionMask = ~0;
    /// <summary>Limita o mapa ao primeiro impacto válido. Desligado, registra os ecos até Range.</summary>
    [Tooltip("Desligue para mapear objetos atrás de paredes no próximo ping. Ligado grava só o primeiro eco. Block Reveal On Hit controla apenas a onda visual.")]
    public bool StopOnHit = true;
    [Tooltip("Variar a orientação entre varreduras.")] public bool RotateSamplesPerPing = true;
    [Tooltip("Ignorar os colliders da hierarquia emissora.")] public bool IgnoreSelf = true;

    [Header("Eco do terreno")]
    [Tooltip("Depois de atingir Terrain, detalhar o relevo próximo com raios adicionais no mesmo orçamento por frame.")]
    public bool TerrainEcho;
    [Tooltip("Com Terrain Echo ligado e Stop On Hit desligado, distribuir os pontos pelo TerrainCollider atingido na esfera ou dentro do cone 3D.")]
    public bool WideTerrainEcho = true;
    [Tooltip("Aumentar a área de cada eco quando os raios estão mais afastados, até Terrain Echo Radius. Desligue para usar o raio fixo.")]
    public bool AdaptiveTerrainEcho = true;
    [Min(.01f), Tooltip("Raio máximo em metros ao redor de cada impacto de terreno.")] public float TerrainEchoRadius = 3;
    [Range(1, 16384), Tooltip("Máximo de consultas extras por ping, dividido entre os impactos de terreno.")]
    public int TerrainEchoBudget = 2048;

    [Header("Origem e formato")]
    [Tooltip("Transform de emissão. Vazio usa o próprio sonar.")] public Transform PingOrigin;
    [Tooltip("Deslocamento em metros nos eixos da origem, sem escala.")] public Vector3 LocalOriginOffset;
    [Tooltip("Concentra todos os raios no cone.")] public bool DirectionalPing;
    [Tooltip("Origem da orientação, por exemplo a câmera. Vazio usa Ping Origin.")] public Transform DirectionReference;
    [Tooltip("Define como interpretar o eixo da emissão.")] public DirectionMode DirectionMode;
    [Tooltip("Pitch X (positivo para baixo), yaw Y e roll Z em graus.")] public Vector3 LocalEulerAngles;
    [Tooltip("Vetor absoluto no mundo.")] public Vector3 WorldDirection = Vector3.forward;
    [Tooltip("Alvo observado no instante do disparo.")] public Transform TargetTransform;
    [Tooltip("Eixo central local. Vetor nulo usa +Z.")] public Vector3 LocalDirection = Vector3.forward;
    [Tooltip("Abertura total em graus."), Range(0.1f, 360)] public float EmissionAngle = 60;
    [Tooltip("Camadas bloqueadoras, mesmo quando excluídas da detecção.")] public LayerMask BlockingMask = ~0;
    [Header("Onda no ambiente")]
    [InspectorName("Ping visual"), Tooltip("Configuração da frente sobre a geometria.")]
    public SpatialRevealData Reveal = SpatialRevealData.Default;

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
        TerrainEchoRadius = Positive(TerrainEchoRadius, 3);
        TerrainEchoBudget = Mathf.Clamp(TerrainEchoBudget, 1, 16384);
        EmissionAngle = float.IsFinite(EmissionAngle) ? Mathf.Clamp(EmissionAngle, 0.1f, 360) : 60;
        Reveal.Validate();
        CellSize = Mathf.Max(0.001f, float.IsFinite(CellSize) ? CellSize : 0.25f);
        PingInterval = Positive(PingInterval, 1);
        StaticPointLifetime = Positive(StaticPointLifetime, 30);
        DynamicPointLifetime = Positive(DynamicPointLifetime, 2);
    }

    private static float Positive(float value, float fallback) =>
        float.IsFinite(value) ? Mathf.Max(0.01f, value) : fallback;
}
