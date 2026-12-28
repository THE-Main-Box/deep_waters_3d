using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Consome limites angulares de qualquer emissor. Sem raycasts, memória de mapa ou HUD.</summary>
[DisallowMultipleComponent]
public sealed class SpatialRevealComponent : MonoBehaviour
{
    private const int Width = 256;
    private const int MaxActive = 4;
    private static int activeCount;

    [Tooltip("Câmera de jogo opcional. Vazio atende as câmeras base do jogo.")]
    public Camera TargetCamera;

    private Texture2D limits;
    private Vector4[] pixels;
    private Material material;
    private SpatialRevealPass pass;
    private SpatialEmission shot;
    private readonly Color[] detectionColors = new Color[6];
    private int rings;
    private bool dirty;

    /// <summary>Um volume ativo por componente, até quatro no jogo.</summary>
    public bool IsRevealing { get; private set; }
    /// <summary>Distância da frente em metros, limitada ao alcance.</summary>
    public float CurrentRadius => IsRevealing ? shot.RadiusAt(Time.time) : 0;

    /// <summary>Inicia ou substitui o volume. As direções começam pendentes até Submit.</summary>
    /// <returns>False se o orçamento global estiver cheio ou o efeito estiver indisponível.</returns>
    public bool Begin(SpatialEmission emission, AngularSamples samples)
    {
        StopReveal();
        if (!isActiveAndEnabled || !emission.Reveal.ShowPingVisual || activeCount >= MaxActive) return false;
        if (!material)
        {
            var shader = Resources.Load<Shader>("DeepWatersReveal");
            if (!shader || !shader.isSupported || !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
                return false;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            pass = new SpatialRevealPass(material);
        }
        shot = emission;
        samples.Prepare(shot);
        rings = samples.Starts == null ? 0 : samples.Starts.Length - 1;
        // Row zero contains the start and length of each ring. Other rows store ray results.
        int rows = 1 + (2 * shot.Resolution + Width - 1) / Width;
        if (!limits || limits.height < rows)
        {
            Release(limits);
            limits = new Texture2D(Width, rows, TextureFormat.RGBAFloat, false, true)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave, name = "Spatial reveal limits"
            };
            pixels = new Vector4[Width * rows];
        }
        System.Array.Clear(pixels, Width, 2 * shot.Resolution);
        for (int i = 0; i < rings; i++)
            pixels[i] = new Vector4(samples.Starts[i], samples.Starts[i + 1] - samples.Starts[i], 0, 0);
        dirty = true;

        var config = shot.Reveal;
        material.SetTexture("_RadialLimits", limits);
        material.SetInteger("_PlaneStart", Width + shot.Resolution);
        material.SetVector("_Origin", shot.Origin);
        material.SetVector("_Axis", shot.Direction);
        material.SetVector("_Tangent", shot.Right);
        material.SetVector("_NormalAxis", shot.PlaneNormal);
        material.SetVector("_Shape", new Vector4(shot.Range, shot.EmissionAngle * 0.5f * Mathf.Deg2Rad,
            rings, shot.Resolution));
        material.SetVector("_Wave",new Vector4(config.WaveThickness,config.SurfaceTolerance,
            config.BlockRevealOnHit ? 1 : 0,0));
        IsRevealing = true;
        activeCount++;
        RenderPipelineManager.beginCameraRendering += Enqueue;
        return true;
    }

    /// <summary>Registra um raio concluído. Distância de impacto negativa representa céu livre.
    /// As duas permissões controlam apenas a iluminação das superfícies.</summary>
    public void Submit(int index, float hitDistance, float blockingDistance, bool frontVisible, bool barrierVisible,
        Vector4 plane = default, int category = -1, bool frontDetected = true, bool barrierDetected = true)
    {
        if (!IsRevealing || (uint)index >= shot.Resolution) return;
        pixels[Width + shot.Resolution + index] = plane;
        pixels[Width + index] = new Vector4(hitDistance, Mathf.Max(0.000001f, blockingDistance),
            frontVisible ? (frontDetected ? category+2 : 1) : 0, barrierVisible ? (barrierDetected ? category+2 : 1) : 0);
        dirty = true;
    }

    /// <summary>Metros autorizados nesta direção. Zero para dados ausentes ou pendentes.</summary>
    public float BlockingDistance(int index) => IsRevealing && (uint)index < shot.Resolution ? pixels[Width + index].y : 0;

    private void Update()
    {
        if (IsRevealing && Time.time-shot.StartTime >= shot.TravelTime) StopReveal();
    }

    private void Enqueue(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType != CameraType.Game || (TargetCamera && TargetCamera != camera)) return;
        if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var info) ||
            info.renderType == CameraRenderType.Overlay) return;
        if (dirty)
        {
            limits.SetPixelData(pixels, 0);
            limits.Apply(false, false);
            dirty = false;
        }
        var config = shot.Reveal;
        var style = config.PingPalette;
        float alpha = shot.OpacityAt(Time.time);
        if (alpha <= 0) return;
        var tint = PingTiming.Tint(style.PingColor,config.PingIntensity,style.PingOpacity);
        tint.a *= alpha;
        material.SetColor("_PingTint",tint);
        var palette = config.RevealPalette;
        if (config.UseDetectionPalette)
        {
            detectionColors[0]=palette.Unknown;
            detectionColors[1]=palette.Terrain;
            detectionColors[2]=palette.StaticObject;
            detectionColors[3]=palette.MovableObject;
            detectionColors[4]=palette.Entity;
            detectionColors[5]=palette.Player;
            material.SetColorArray("_DetectionColors",detectionColors);
        }
        material.SetFloat("_DetectionGain",config.UseDetectionPalette ? config.PingIntensity : -1);
        material.SetVector("_Front",new Vector4(shot.FrontAt(Time.time),
            Mathf.Min(0.5f,PingTiming.Positive(style.WaveEdgeSoftness)),
            Mathf.Max(0.1f,PingTiming.Positive(style.WaveFalloff)),0));
        info.scriptableRenderer.EnqueuePass(pass);
    }

    /// <summary>Encerra a visualização, sem apagar o mapa do equipamento.</summary>
    public void StopReveal()
    {
        if (!IsRevealing) return;
        RenderPipelineManager.beginCameraRendering -= Enqueue;
        IsRevealing = false;
        activeCount--;
    }

    private void OnDisable() => StopReveal();

    private void OnDestroy()
    {
        StopReveal();
        Release(limits);
        Release(material);
    }

    private static void Release(Object value)
    {
        if (!value) return;
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
