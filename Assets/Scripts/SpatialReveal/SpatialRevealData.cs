using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Transições em segundos, compartilhadas pela onda e pelo anel.</summary>
public static class PingTiming
{
    internal static float Positive(float value) => float.IsFinite(value) ? Mathf.Max(0,value) : 0;
    internal static float Opacity(float value) => Mathf.Min(1,Positive(value));

    /// <summary>Normaliza fades longos proporcionalmente. O fim da duração exclui o efeito.</summary>
    public static float Envelope(float elapsed, float duration, float fadeIn, float fadeOut)
    {
        duration = Positive(duration);
        if (!float.IsFinite(elapsed) || elapsed < 0 || elapsed >= duration) return 0;
        fadeIn = Positive(fadeIn);
        fadeOut = Positive(fadeOut);
        double total = (double)fadeIn + fadeOut;
        if (total > duration)
        {
            fadeIn = (float)(duration * (fadeIn / total));
            fadeOut = duration - fadeIn;
        }
        if (elapsed < fadeIn) return Mathf.SmoothStep(0,1,elapsed / fadeIn);
        if (duration - elapsed < fadeOut) return Mathf.SmoothStep(0,1,(duration - elapsed) / fadeOut);
        return 1;
    }

    internal static Color Tint(Color color, float intensity, float opacity)
    {
        float gain = Positive(intensity);
        return new Color(Positive(color.r)*gain, Positive(color.g)*gain, Positive(color.b)*gain,
            Opacity(color.a)*Opacity(opacity));
    }
}

/// <summary>Cor e perfil radial da frente sobre geometria opaca.</summary>
[Serializable]
public sealed class PingPalette
{
    [Tooltip("Cor da onda. Alpha multiplica Ping Opacity uma vez.")] public Color PingColor = Color.white;
    [Range(0,1), Tooltip("Opacidade da onda.")] public float PingOpacity = 1;
    [Range(0,0.5f), Tooltip("Suavização da borda de chegada, como fração da largura.")] public float WaveEdgeSoftness = 0.08f;
    [Min(0.1f), Tooltip("Expoente do decaimento radial atrás da frente.")] public float WaveFalloff = 1;
}

/// <summary>Cores dos contatos físicos na passagem da frente.</summary>
[Serializable]
public sealed class DetectionPalette
{
    public Color Terrain = new(0.15f,0.55f,1);
    public Color StaticObject = Color.gray;
    public Color MovableObject = Color.green;
    public Color Entity = Color.red;
    public Color Unknown = Color.yellow;
    public Color Player = Color.white;
}

/// <summary>Onda transitória do mundo. A velocidade também orienta o anel do mapa.</summary>
[Serializable]
public struct SpatialRevealData
{
    [FormerlySerializedAs("RevealEnabled"), Tooltip("Mostrar a onda no mundo.")] public bool ShowPingVisual;
    [Min(0.01f), Tooltip("Velocidade da onda, do anel e da revelação dos ecos em m/s.")] public float PropagationSpeed;
    [InspectorName("Ease In (s)"), Min(0), Tooltip("Entrada suave da onda, anel e esfera. Zero desativa.")] public float PingFadeInDuration;
    [InspectorName("Ease Out (s)"), Min(0), Tooltip("Saída suave da onda, anel e esfera. Zero desativa.")] public float PingFadeOutDuration;
    [FormerlySerializedAs("WaveIntensity"), Min(0), Tooltip("Ganho RGB da onda.")] public float PingIntensity;
    [Min(0.01f), Tooltip("Largura radial da frente em metros.")] public float WaveThickness;
    [Tooltip("Cor, opacidade e perfil.")] public PingPalette PingPalette;
    [Tooltip("Colorir o contato pela categoria durante a passagem da onda.")] public bool UseDetectionPalette;
    [InspectorName("Paleta de detecção no mundo")] public DetectionPalette RevealPalette;
    [Tooltip("Limitar a onda pela barreira mais próxima.")] public bool BlockRevealOnHit;
    [Min(0), Tooltip("Folga em metros na superfície bloqueadora.")] public float SurfaceTolerance;

    public static SpatialRevealData Default => new()
    {
        ShowPingVisual=true, PropagationSpeed=24, PingFadeInDuration=0.05f,
        PingFadeOutDuration=0.25f, PingIntensity=1.4f, WaveThickness=1.5f,
        PingPalette=new(), UseDetectionPalette=true, RevealPalette=new(), BlockRevealOnHit=true, SurfaceTolerance=0.12f
    };

    internal void Validate()
    {
        PropagationSpeed = Mathf.Max(0.01f,PingTiming.Positive(PropagationSpeed));
        WaveThickness = Mathf.Max(0.01f,PingTiming.Positive(WaveThickness));
        PingFadeInDuration = PingTiming.Positive(PingFadeInDuration);
        PingFadeOutDuration = PingTiming.Positive(PingFadeOutDuration);
        PingIntensity = PingTiming.Positive(PingIntensity);
        SurfaceTolerance = PingTiming.Positive(SurfaceTolerance);
        PingPalette ??= new();
        RevealPalette ??= new();
    }
}
