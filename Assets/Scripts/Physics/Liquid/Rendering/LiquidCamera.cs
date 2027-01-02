using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

/// <summary>Estado do observador e passe URP exclusivo desta câmera de jogo.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Camera))]
public sealed class LiquidCamera : MonoBehaviour
{
    [Min(0), Tooltip("Margem em metros para trocar o estado junto à superfície.")] public float hysteresis = .04f;
    [Tooltip("Exibir região, profundidade e parâmetros em Play Mode.")] public bool showDebug;
    public bool IsUnderwater => CurrentRegion;
    public bool NearSurface { get; private set; }
    public LiquidRegion CurrentRegion { get; private set; }
    public Liquid CurrentLiquid => CurrentRegion && CurrentRegion.Owner ? CurrentRegion.Owner.liquid : null;
    public float CameraDepth { get; private set; }
    public float SurfaceHeight { get; private set; }
    public int VisibleRegionCount => count;

    // Nonzero only on the destination camera. Start transmission at the aperture.
    internal Vector4 EntryPlane;
    internal Transform PortalSpace;
    internal bool ExteriorFeed;
    private const int Limit=16;
    private readonly LiquidSurface[] surfaces=new LiquidSurface[Limit];
    private readonly LiquidSurfaceRenderer surfaceRenderer=new(Limit);
    private readonly Plane[] planes = new Plane[6];
    private readonly Vector4[] centers=new Vector4[Limit], boxes=new Vector4[Limit], axes=new Vector4[Limit],
        optics=new Vector4[Limit], fog=new Vector4[Limit], tint=new Vector4[Limit];
    private readonly Matrix4x4[] matrices=new Matrix4x4[Limit];
    private readonly MaterialPropertyBlock[] properties=new MaterialPropertyBlock[Limit];
    private readonly Mesh[] meshes=new Mesh[Limit];
    private PortalRenderer portals;
    private SpatialEntity observer;
    private Camera view;
    private UniversalAdditionalCameraData cameraData;
    private Material material;
    private LiquidPass pass;
    private Liquid currentVisual;
    private int count;
    private bool volume, refract, initialized, overflow;

    private void OnEnable()
    {
        view=GetComponent<Camera>();
        portals=GetComponent<PortalRenderer>();
        observer=GetComponentInParent<SpatialEntity>();
        cameraData=view.GetUniversalAdditionalCameraData();
        var shader=Resources.Load<Shader>("DeepWatersLiquid");
        if (!shader) { Debug.LogError("DeepWatersLiquid shader missing",this); return; }
        material=CoreUtils.CreateEngineMaterial(shader);
        pass=new LiquidPass(this);
        RenderPipelineManager.beginCameraRendering+=Render;
    }

    // PortalRenderer may register a character after this camera's OnEnable.
    private void Start() => observer=GetComponentInParent<SpatialEntity>();

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering-=Render;
        surfaceRenderer.Release();
        CoreUtils.Destroy(material);
        CurrentRegion=null;
        NearSurface=initialized=false;
        SurfaceHeight=CameraDepth=count=0;
    }

    private void Render(ScriptableRenderContext context, Camera camera)
    {
        if (camera!=view || camera.cameraType!=CameraType.Game || cameraData.renderType!=CameraRenderType.Base) return;
        Refresh();
        if (count==0) return;
        CoreUtils.SetKeyword(material,"LIQUID_MULTIPLE",count>1);
        surfaceRenderer.Bind(material,surfaces,count);
        material.SetInt("_RegionCount",count);
        material.SetVector("_EntryPlane",EntryPlane);
        material.SetVectorArray("_CenterY",centers);
        material.SetVectorArray("_Box",boxes);
        material.SetVectorArray("_Axis",axes);
        material.SetVectorArray("_Optics",optics);
        material.SetVectorArray("_WaterFog",fog);
        material.SetVectorArray("_Tint",tint);
        pass.ConfigureInput(ScriptableRenderPassInput.Depth |
            (refract ? ScriptableRenderPassInput.Color : ScriptableRenderPassInput.None));
        cameraData.scriptableRenderer.EnqueuePass(pass);
    }

    /// <summary>Atualiza o estado mesmo antes do primeiro desenho, sem consultas de física.</summary>
    public void Refresh()
    {
        GeometryUtility.CalculateFrustumPlanes(view,planes);
        Vector3 eye=view.transform.position;
        float margin=Liquid.NonNegative(hysteresis);
        var previous=CurrentRegion;
        CurrentRegion=null;
        NearSurface=volume=refract=false;
        CameraDepth=SurfaceHeight=0;
        count=0;
        bool exceeded=false;
        // The virtual camera belongs to the destination, the player camera to its current space.
        var space=EntryPlane!=Vector4.zero ? PortalSpace : observer ? observer.space : null;
        var active=LiquidRenderer.Active;
        // Ordenação estável e sem alocações. Empates preservam a ordem de registro.
        for (int i=1;i<active.Count;i++)
        {
            var item=active[i];
            int j=i;
            while (j>0 && active[j-1].priority<item.priority) { active[j]=active[j-1]; j--; }
            active[j]=item;
        }
        for (int i=0;i<active.Count;i++)
        {
            var source=active[i];
            if (!source.Owner || (view.cullingMask & (1<<source.gameObject.layer))==0) continue;
            if(space ? !source.transform.IsChildOf(space) :
                (ExteriorFeed || observer || EntryPlane!=Vector4.zero) && source.TryGetComponent<MoonpoolComponent>(out _)) continue;
            var v=source.Visuals;
            if (!v) continue;
            float reference=source.ReferenceY();
            var regions=source.Owner.Regions;
            for (int j=0;j<regions.Count;j++)
            {
                var region=regions[j];
                if (!LiquidRenderer.Visible(region)) continue;
                var box=region.RegionCollider;
                var b=box.bounds;
                var scale=box.transform.lossyScale;
                var size=Vector3.Scale(box.size,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
                if (Mathf.Min(size.x,size.y)<=0 || size.z<=0) continue;
                var rotation=Quaternion.Euler(0,box.transform.eulerAngles.y,0);
                var delta=Quaternion.Inverse(rotation)*(eye-b.center);
                var surface=region.DynamicSurface;
                float y=region.HasSurface ? region.SurfaceHeight : reference;
                float top=b.max.y+(surface ? surface.DisplacementAt(eye) : 0);
                bool column=Mathf.Abs(delta.x)<=size.x*.5f && Mathf.Abs(delta.z)<=size.z*.5f && eye.y>=b.min.y;
                bool near=column && region.HasSurface && Mathf.Abs(eye.y-top)<=margin;
                NearSurface|=near;
                bool inside=near && initialized ? previous==region : eye.y<=top;
                if (!CurrentRegion && column && inside)
                {
                    CurrentRegion=region;
                    currentVisual=v;
                    SurfaceHeight=surface ? top : y;
                    CameraDepth=Mathf.Max(0,SurfaceHeight-eye.y);
                }
                bool face=source.renderSurface && region.HasSurface;
                if (surface) b.Expand(Vector3.up*(2*surface.Limit));
                else if (face && v.enableVisualWaves) b.Expand(Vector3.up*(2*Liquid.NonNegative(v.waveAmplitude)));
                if (!(column && eye.y<=top) && !GeometryUtility.TestPlanesAABB(planes,b)) continue;
                bool local=region.UseLocalOptics();
                bool optical=local || v.enableDepthDarkening || v.enableUnderwaterFog || v.enableWaterTint || v.enableLightAbsorption;
                if (!face && !optical) continue;
                if (count>=Limit) { exceeded=true; continue; }
                surfaces[count]=surface;
                volume|=optical;
                var right=rotation*Vector3.right;
                centers[count]=new Vector4(b.center.x,b.center.y,b.center.z,y);
                boxes[count]=new Vector4(size.x*.5f,size.y*.5f,size.z*.5f,i);
                axes[count]=new Vector4(right.x,right.z,face?1:0,0);
                optics[count]=new Vector4(
                    Liquid.NonNegative(local ? region.depthDarkening : v.enableDepthDarkening ? v.depthDarkening : 0),
                    Mathf.Clamp01(Liquid.NonNegative(local ? region.minimumLight : v.minimumLight)),
                    Liquid.NonNegative(local ? region.lightAbsorption : v.enableLightAbsorption ? v.lightAbsorption : 0),0);
                fog[count]=local ? Rgb(region.underwaterFogColor,region.underwaterFogDensity)
                    : Rgb(v.underwaterFogColor,v.enableUnderwaterFog?v.underwaterFogDensity:0);
                tint[count]=local ? Rgb(region.waterTint,Mathf.Min(1,region.waterTintIntensity))
                    : Rgb(v.waterTint,v.enableWaterTint?Mathf.Min(1,v.waterTintIntensity):0);
                if(!local && region.opticalNeighbors!=null && column)
                {
                    float sum=1;
                    foreach(var adjacent in region.opticalNeighbors)
                    {
                        var other=adjacent.visual;
                        float weight=Mathf.SmoothStep(1,0,Mathf.Sqrt(adjacent.bounds.SqrDistance(eye))/adjacent.width);
                        if(weight<=0 || !other) continue;
                        fog[count]+=Rgb(other.underwaterFogColor,other.enableUnderwaterFog?other.underwaterFogDensity:0)*weight;
                        tint[count]+=Rgb(other.waterTint,other.enableWaterTint?other.waterTintIntensity:0)*weight;
                        sum+=weight;
                    }
                    fog[count]/=sum;
                    tint[count]/=sum;
                }
                meshes[count]=null;
                if (face) PrepareFace(source,v,new Vector3(b.center.x,y,b.center.z),rotation,size);
                count++;
            }
        }
        if (exceeded && !overflow) Debug.LogWarning("LiquidCamera: limite de 16 regiões visíveis.",this);
        overflow=exceeded;
        initialized=true;
    }

    private static Vector4 Rgb(Color color,float alpha)
    {
        for (int i=0;i<3;i++) color[i]=Mathf.Clamp01(Liquid.NonNegative(color[i]));
        if (QualitySettings.activeColorSpace==ColorSpace.Linear) color=color.linear;
        return new Vector4(color.r,color.g,color.b,Liquid.NonNegative(alpha));
    }

    private void PrepareFace(LiquidRenderer source,Liquid v,Vector3 center,Quaternion rotation,Vector3 size)
    {
        meshes[count]=source.SurfaceMesh();
        matrices[count]=Matrix4x4.TRS(center,rotation,new Vector3(size.x,1,size.z));
        var block=properties[count]??=new MaterialPropertyBlock();
        float refraction=v.enableRefraction?Mathf.Min(.1f,Liquid.NonNegative(v.refractionIntensity)):0;
        refract|=refraction>0;
        block.SetInt("_RegionIndex",count);
        var color=source.overrideSurfaceColor ? source.surfaceColor : v.baseColor;
        block.SetVector("_Surface",Rgb(color,Mathf.Clamp01(Liquid.NonNegative(color.a))*Mathf.Clamp01(Liquid.NonNegative(v.surfaceOpacity))));
        block.SetVector("_Glint",new Vector4(v.enableReflection?Liquid.NonNegative(v.reflectionIntensity):0,
            Liquid.NonNegative(v.specularIntensity),refraction,0));
        var dir=v.waveDirection;
        dir=float.IsFinite(dir.sqrMagnitude) && dir.sqrMagnitude>1e-8f ? dir.normalized : Vector2.right;
        // Vertex displacement needs several mesh samples per cycle. Shorter waves remain in shading.
        float spacing=Mathf.Max(size.x,size.z)/Mathf.Clamp(source.resolution,1,254);
        block.SetVector("_WaveDir",new Vector4(dir.x,dir.y,spacing,0));
        block.SetVector("_Waves",new Vector4(!surfaces[count] && v.enableVisualWaves?Liquid.NonNegative(v.waveAmplitude):0,
            Liquid.NonNegative(v.waveFrequency),Liquid.NonNegative(v.waveSpeed),Liquid.NonNegative(v.normalStrength)));
    }

    private void OnGUI()
    {
        if (!showDebug || Event.current.type!=EventType.Repaint) return;
        string info=$"Regiões visíveis {count}";
        if (CurrentRegion)
        {
            bool local=CurrentRegion.overrideOptics;
            float density=local ? CurrentRegion.underwaterFogDensity : currentVisual.enableUnderwaterFog ? currentVisual.underwaterFogDensity : 0;
            float dark=local ? CurrentRegion.depthDarkening : currentVisual.enableDepthDarkening ? currentVisual.depthDarkening : 0;
            float absorption=local ? CurrentRegion.lightAbsorption : currentVisual.enableLightAbsorption ? currentVisual.lightAbsorption : 0;
            info=$"{(local ? "Local" : currentVisual.name)}   Gradiente {dark:G3}   Absorção {absorption:G3}   Névoa {density:G3}";
        }
        GUI.Box(new Rect(12,80,420,54),$"{(CurrentRegion ? CurrentRegion.name : "Ar")}   Y {SurfaceHeight:F2}   Prof. {CameraDepth:F2} m   Próxima {NearSurface}\n{info}");
    }

    private sealed class LiquidPass : ScriptableRenderPass
    {
        private sealed class Data { public LiquidCamera Camera; }
        private readonly LiquidCamera owner;
        internal LiquidPass(LiquidCamera camera)
        {
            owner=camera;
            renderPassEvent=RenderPassEvent.BeforeRenderingTransparents;
        }

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var r=frame.Get<UniversalResourceData>();
            if (!r.cameraDepthTexture.IsValid()) return;
            using var builder=graph.AddRasterRenderPass<Data>("Liquid optics",out var data);
            data.Camera=owner;
            builder.SetRenderAttachmentDepth(r.activeDepthTexture,AccessFlags.Read);
            builder.UseTexture(r.cameraDepthTexture,AccessFlags.Read);
            if (owner.refract && r.cameraOpaqueTexture.IsValid()) builder.UseTexture(r.cameraOpaqueTexture,AccessFlags.Read);
            builder.SetRenderAttachment(r.activeColorTexture,0,AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (Data data,RasterGraphContext ctx)=>
            {
                var c=data.Camera;
                if (c.volume) ctx.cmd.DrawProcedural(Matrix4x4.identity,c.material,0,MeshTopology.Triangles,3);
                if(c.volume && c.portals && c.portals.isActiveAndEnabled)
                    c.portals.DrawThroughWater(ctx.cmd,c.material);
                for (int i=c.count-1;i>=0;i--)
                    if (c.meshes[i]) ctx.cmd.DrawMesh(c.meshes[i],c.matrices[i],c.material,0,1,c.properties[i]);
            });
        }
    }
}
