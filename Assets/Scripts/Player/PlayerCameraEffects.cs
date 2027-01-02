using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

/// <summary>Optional effects scoped to one URP game camera. No persistent Volume Profile edits.</summary>
[DisallowMultipleComponent,RequireComponent(typeof(Camera))]
public sealed class PlayerCameraEffects : MonoBehaviour
{
    [Header("General Settings")]
    public bool effectsEnabled=true;
    [Tooltip("Opt in only for an explicit target texture on this camera.")]
    public bool includeRenderTexture;
    [Header("Film Grain")]
    public bool filmGrain;
    [Range(0,1)] public float intensity=.25f,response=.8f;
    [Tooltip("URP grain pattern and size. Use a built-in Thin, Medium or Large preset.")]
    public FilmGrainLookup grainType=FilmGrainLookup.Thin1;
    [Header("Pixel Effect")]
    public bool pixelEffect;
    [Range(1,64),Tooltip("Approximate width and height of a block in render pixels. One bypasses the pass.")]
    public int pixelSize=4;
    [Tooltip("Bilinear reconstruction instead of sharp blocks.")] public bool smoothFiltering;

    Camera view;
    UniversalAdditionalCameraData data;
    PixelPass pixels;
    Volume volume;
    VolumeProfile profile;
    FilmGrain grain;
    bool restore,previousPost;
    LayerMask previousMask;

    void OnEnable()
    {
        view=GetComponent<Camera>();
        data=view.GetUniversalAdditionalCameraData();
        RenderPipelineManager.beginCameraRendering+=Begin;
        RenderPipelineManager.endCameraRendering+=End;
    }

    void Begin(ScriptableRenderContext context,Camera camera)
    {
        if(camera!=view || !effectsEnabled || camera.cameraType!=CameraType.Game ||
            data.renderType!=CameraRenderType.Base || (camera.targetTexture && !includeRenderTexture)) return;
        if(pixelEffect && pixelSize>1)
        {
            pixels??=new PixelPass();
            pixels.size=Mathf.Clamp(pixelSize,2,64);
            pixels.smooth=smoothFiltering;
            data.scriptableRenderer.EnqueuePass(pixels);
        }
        if(!filmGrain || intensity<=0 || grainType==FilmGrainLookup.Custom) return;
        if(!volume)
        {
            var go=new GameObject("Player grain"){hideFlags=HideFlags.HideAndDontSave};
            go.transform.SetParent(transform,false);
            volume=go.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=10000;
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags=HideFlags.HideAndDontSave;
            grain=profile.Add<FilmGrain>();
            volume.sharedProfile=profile;
        }
        previousPost=data.renderPostProcessing;
        previousMask=data.volumeLayerMask;
        restore=true;
        // Use an already visible layer so unrelated volumes stay excluded.
        int layer=0;
        while(layer<31 && (previousMask.value & (1<<layer))==0) layer++;
        volume.gameObject.layer=layer;
        data.volumeLayerMask=previousMask.value | (1<<layer);
        data.renderPostProcessing=true;
        grain.type.Override(grainType);
        grain.intensity.Override(intensity);
        grain.response.Override(response);
        volume.weight=1;
    }

    void End(ScriptableRenderContext context,Camera camera)
    {
        if(camera!=view || !restore) return;
        restore=false;
        if(volume) volume.weight=0;
        if(data){data.renderPostProcessing=previousPost;data.volumeLayerMask=previousMask;}
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering-=Begin;
        RenderPipelineManager.endCameraRendering-=End;
        End(default,view);
        if(volume) CoreUtils.Destroy(volume.gameObject);
        CoreUtils.Destroy(profile);
        volume=null;
        profile=null;
    }

    [ContextMenu("Restore effect defaults")]
    public void RestoreDefaults()
    {
        filmGrain=pixelEffect=smoothFiltering=includeRenderTexture=false;
        effectsEnabled=true;
        intensity=.25f;
        response=.8f;
        grainType=FilmGrainLookup.Thin1;
        pixelSize=4;
    }

    sealed class PixelPass : ScriptableRenderPass
    {
        internal int size;
        internal bool smooth;
        public PixelPass()
        {
            renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture=true;
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var resources=frame.Get<UniversalResourceData>();
            if(resources.isActiveTargetBackBuffer) return;
            var color=resources.activeColorTexture;
            var desc=graph.GetTextureDesc(color);
            desc.name="Player pixel grid";
            desc.width=Mathf.Max(1,Mathf.RoundToInt(desc.width/(float)size));
            desc.height=Mathf.Max(1,Mathf.RoundToInt(desc.height/(float)size));
            desc.msaaSamples=MSAASamples.None;
            desc.bindTextureMS=false;
            desc.clearBuffer=false;
            var small=graph.CreateTexture(desc);
            graph.AddBlitPass(color,small,Vector2.one,Vector2.zero,passName:"Pixel reduction");
            graph.AddBlitPass(small,color,Vector2.one,Vector2.zero,
                filterMode:smooth?RenderGraphUtils.BlitFilterMode.ClampBilinear:RenderGraphUtils.BlitFilterMode.ClampNearest,
                passName:"Pixel reconstruction");
        }
    }
}
