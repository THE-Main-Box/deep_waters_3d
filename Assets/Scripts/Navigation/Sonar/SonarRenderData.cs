using System;
using UnityEngine;

public enum MapViewMode { Radar, Spatial, VerticalProfile = 3 }
public enum DistanceDisplayMode { Horizontal, Spatial }

/// <summary>Discos, cubos alinhados aos eixos globais ou ambos.</summary>
public enum SonarRenderMode { Points, Voxels, Hybrid }

/// <summary>Cor de identificação. O ganho escala RGB, a opacidade escala apenas o alpha.</summary>
[Serializable]
public struct SonarCategoryVisualData
{
    [Tooltip("Cor base. Alpha é multiplicado pela opacidade uma vez.")] public Color Color;
    [Range(0,1), Tooltip("Transparência da categoria.")] public float Opacity;
    [Min(0), Tooltip("Ganho RGB, inclusive acima de 1.")] public float Intensity;

    public SonarCategoryVisualData(Color color, float opacity=1, float intensity=1)
    {
        Color=color;
        Opacity=PingTiming.Opacity(opacity);
        Intensity=PingTiming.Positive(intensity);
    }
    public Color EffectiveColor => PingTiming.Tint(Color,Intensity,Opacity);
}

/// <summary>Identificação visual independente da memória.</summary>
[Serializable]
public sealed class SonarPalette
{
    public SonarCategoryVisualData Terrain = new(new Color(0.15f,0.55f,1));
    public SonarCategoryVisualData StaticObject = new(Color.gray);
    public SonarCategoryVisualData MovableObject = new(Color.green);
    public SonarCategoryVisualData Entity = new(Color.red);
    public SonarCategoryVisualData Unknown = new(Color.yellow);
    public SonarCategoryVisualData Player = new(Color.white);

    public SonarCategoryVisualData Get(SonarCategory category) => category switch
    {
        SonarCategory.Terrain => Terrain,
        SonarCategory.StaticObject => StaticObject,
        SonarCategory.MovableObject => MovableObject,
        SonarCategory.Entity => Entity,
        SonarCategory.Player => Player,
        _ => Unknown
    };
}

/// <summary>Estilo das vistas. Os campos legados são lidos uma única vez ao importar cenas antigas.</summary>
[Serializable]
public sealed class SonarRenderData : ISerializationCallbackReceiver
{
    [Serializable]
    private sealed class LegacyColors
    {
        public Color Terrain = new(0.15f,0.55f,1), StaticObject = Color.gray, MovableObject = Color.green,
            Entity = Color.red, Unknown = Color.yellow, Player = Color.white;
    }

    [SerializeField, HideInInspector]
    private LegacyColors ColorPalette;
    [SerializeField, HideInInspector] private bool migrated;
    [InspectorName("Paleta de detecção do mapa")] public SonarPalette Categories = new();

    public void OnBeforeSerialize()
    {
        if (ColorPalette == null) migrated = true;
    }

    public void OnAfterDeserialize()
    {
        if (migrated || ColorPalette == null) return;
        Categories = new SonarPalette
        {
            Terrain = new(ColorPalette.Terrain), StaticObject = new(ColorPalette.StaticObject),
            MovableObject = new(ColorPalette.MovableObject), Entity = new(ColorPalette.Entity),
            Unknown = new(ColorPalette.Unknown), Player = new(ColorPalette.Player)
        };
        migrated = true;
        ColorPalette = null;
    }

    [Header("Anel animado do ping")]
    [Tooltip("Desenhar a frente na vista superior.")] public bool ShowPingRing = true;
    [Tooltip("Cor e alpha do anel.")] public Color RingColor = Color.cyan;
    [Min(0), Tooltip("Brilho RGB.")] public float RingIntensity = 1;
    [Range(0,1), Tooltip("Multiplicador do alpha.")] public float RingOpacity = 0.85f;
    [Min(0.1f), Tooltip("Largura em pixels da textura.")] public float RingThickness = 2;
    [Tooltip("Esfera expansiva na projeção Spatial. Usa a cor do anel e o easing do ping.")] public bool ShowPingSphere = true;
    [Range(0,1), Tooltip("Opacidade adicional da esfera 3D.")] public float SphereOpacity = 0.7f;
    [Range(0,1), Tooltip("Fração suavizada da meia largura do traço.")] public float RingEdgeSoftness = 0.5f;

    [Header("Mapa")]
    [Tooltip("Projeção quando minimizado.")] public MapViewMode CompactView = MapViewMode.Radar;
    [Tooltip("Projeção quando ampliado.")] public MapViewMode ExpandedView = MapViewMode.Spatial;
    [Tooltip("Ajustar a projeção 3D para incluir a memória e o alcance inteiro sem cortar as bordas.")]
    public bool FitSpatialMap = true;
    [Tooltip("Anéis métricos nas vistas horizontais.")] public bool ShowRangeRings;
    [Min(0.01f), Tooltip("Espaçamento horizontal em metros.")] public float RangeRingInterval = 10;
    [Header("Altitude e distância")]
    [Range(0,1), Tooltip("Altura relativa: acima clareia, abaixo escurece. Zero mantém a paleta original.")]
    public float AltitudeContrast = .6f;
    [Min(.1f), Tooltip("Desnível em metros para atingir contraste máximo.")] public float AltitudeSpan = 10;
    [Range(0,.8f), Tooltip("Redução de tamanho dos ecos distantes nos dois mapas. Zero desativa.")]
    public float DistanceSizeFalloff = .45f;
    [Tooltip("Marcar altura por collider.")] public bool ShowRelativeAltitude;
    [Min(0), Tooltip("Faixa de equivalência em metros.")] public float AltitudeTolerance = 0.5f;
    [Range(0,2), Tooltip("Casas decimais da altitude.")] public int AltitudeLabelPrecision;
    [Tooltip("Símbolos acima, abaixo e na mesma altura.")] public string AboveIndicator = "▲", BelowIndicator = "▼", SameAltitudeIndicator = "—";
    [Tooltip("Acrescentar altura numérica ao símbolo.")] public bool ShowAltitudeLabels = true;
    [Tooltip("Marcar distâncias por collider.")] public bool ShowDistance;
    [Tooltip("Distância no mapa XZ ou em 3D.")] public DistanceDisplayMode DistanceDisplayMode;
    [Tooltip("Escrever a distância no marcador.")] public bool ShowDistanceLabels = true;
    [Range(0,2), Tooltip("Casas decimais da distância.")] public int DistanceLabelPrecision;
    [Range(1,16), Tooltip("Máximo de anotações visíveis.")] public int MaxMarkers = 6;
    [Tooltip("Recortar ecos por altitude relativa.")] public bool EnableAltitudeFilter;
    [Tooltip("Extremos verticais relativos em metros.")] public float MinimumRelativeAltitude = -10, MaximumRelativeAltitude = 10;
    [Tooltip("Manter ecos atenuados fora da faixa.")] public bool FadeOutsideAltitudeRange;
    [Range(0,1), Tooltip("Alpha relativo fora da faixa.")] public float OutsideAltitudeOpacity = 0.15f;
    public Vector4 AltitudeBand => !EnableAltitudeFilter ? Vector4.zero :
        new Vector4(Mathf.Min(MinimumRelativeAltitude,MaximumRelativeAltitude),
            Mathf.Max(MinimumRelativeAltitude,MaximumRelativeAltitude),FadeOutsideAltitudeRange ? OutsideAltitudeOpacity : 0,1);

    [Header("Ecos")]
    [Tooltip("Points, Voxels ou ambos na mesma malha.")] public SonarRenderMode RenderMode;
    [Tooltip("Diâmetro dos ecos em pixels da textura."), Range(1, 32)] public float PointSize = 4;
    [Tooltip("Aresta do cubo em metros."), Min(0.001f)] public float VoxelSize = 0.25f;
    [Tooltip("Comprimento da seta central em pixels da textura."), Range(4, 48)] public float PlayerSize = 8;
    [Tooltip("Ganho de brilho dos ecos."), Min(0)] public float Intensity = 1;
    [Tooltip("Opacidade dos ecos."), Range(0, 1)] public float Opacity = 1;
    [Min(0), Tooltip("Entrada do ponto em segundos. Zero é imediato.")] public float PointFadeInDuration;
    [Min(0), Tooltip("Saída nos segundos finais da memória. Zero é corte direto.")] public float PointFadeOutDuration = 1;
    [Tooltip("Habilitar transições pela idade do ponto.")] public bool FadeOverTime = true;
    [Tooltip("Atenuação por distância XZ.")] public bool FadeByHorizontalDistance;
    [Tooltip("Atenuação por diferença de altura.")] public bool FadeByAltitude;
    [Range(0,1), Tooltip("Piso da atenuação espacial combinada.")] public float MinimumSpatialOpacity = 0.25f;
    [InspectorName("Fade By Spatial Distance"), Tooltip("Atenuação por distância 3D.")] public bool FadeByDistance;
    [Tooltip("Mostrar a grade de referência apenas no minimapa.")] public bool ShowGrid = true;
}
