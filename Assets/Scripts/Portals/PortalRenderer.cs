using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Attach to the observing camera only. A bounded set of views is reused across visible gates.</summary>
[DefaultExecutionOrder(1000),DisallowMultipleComponent,RequireComponent(typeof(Camera))]
public sealed class PortalRenderer : MonoBehaviour
{
    [Header("Portal cameras")]
    public bool enableRendering=true;
    [Range(1,6)] public int maximumActivePortalCameras=2;
    [Tooltip("Maximum render width in pixels."),Range(128,2048)] public int renderResolution=768;
    [Range(.25f,1)] public float resolutionScale=.75f;
    [Min(0)] public float maximumRenderDistance=35;
    [Tooltip("Stationary view updates per second. Moving views always refresh. Zero refreshes every frame."),Range(0,120)] public float renderUpdateRate=0;
    public bool renderOnlyWhenVisible=true,renderOnlyWhenOpen=true,renderBothSides;
    public bool useObliqueClipping=true;
    [Range(0,.15f)] public float clipPlaneOffset=.015f;
    public LayerMask destinationCullingMask=~0;
    public int VisibleCount {get;private set;}
    public int RenderCount {get;private set;}
    sealed class View
    {
        public Camera camera;
        public LiquidCamera liquid;
    }
    sealed class Slot
    {
        public Matrix4x4 source, destination, projection, view;
        public MeshRenderer surface;
        public RenderTexture texture;
        public PortalComponent portal;
        public float next;
        public readonly MaterialPropertyBlock properties=new();
    }
    readonly List<Slot> slots=new();
    readonly List<View> views=new();
    readonly Plane[] planes=new Plane[6];
    readonly List<Renderer> suppressed=new(),scratch=new();
    Camera observer;
    SpatialEntity viewer;
    Mesh plane;
    Material material;
    static readonly int map=Shader.PropertyToID("_PortalMap");
    [Tooltip("Register the character carrying this camera for physical crossings when missing.")]
    public bool registerCharacter=true;

    void Awake()
    {
        // Older player prefabs can have a portal camera but no traversal component.
        if(registerCharacter && !GetComponentInParent<SpatialEntity>() &&
            GetComponentInParent<CharacterController>() is CharacterController character)
            character.gameObject.AddComponent<SpatialEntity>();
    }

    void OnEnable()
    {
        observer=GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering+=Show;
        RenderPipelineManager.endCameraRendering+=HideSurfaces;
        viewer=GetComponentInParent<SpatialEntity>();
        plane=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var shader=Resources.Load<Shader>("DeepWatersPortal");
        if(shader) material=CoreUtils.CreateEngineMaterial(shader);
    }

    void Show(ScriptableRenderContext context,Camera camera)
    {
        for(int i=0;i<slots.Count;i++) slots[i].surface.enabled=camera==observer && i<VisibleCount;
    }

    void HideSurfaces(ScriptableRenderContext context,Camera camera)
    {
        if(camera==observer) foreach(var slot in slots) slot.surface.enabled=false;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering-=Show;
        RenderPipelineManager.endCameraRendering-=HideSurfaces;
        foreach(var view in views) CoreUtils.Destroy(view.camera.gameObject);
        views.Clear();
        foreach(var slot in slots)
        {
            if(slot.surface) CoreUtils.Destroy(slot.surface.gameObject);
            CoreUtils.Destroy(slot.texture);
        }
        slots.Clear();CoreUtils.Destroy(material);
    }

    // Clip the actual rectangle against the six frustum planes. A convex quad gains at
    // most one vertex per plane, including when it covers the entire viewport.
    readonly Vector3[] polygon=new Vector3[12], clipped=new Vector3[12];
    bool IntersectsView(Transform t,Vector2 size,Vector3 p)
    {
        var x=t.right*(size.x*.5f);
        var y=t.up*(size.y*.5f);
        var source=polygon;
        var dest=clipped;
        source[0]=p-x-y;source[1]=p+x-y;source[2]=p+x+y;source[3]=p-x+y;
        int count=4;
        foreach(var plane in planes)
        {
            int next=0;
            var a=source[count-1];
            float da=plane.GetDistanceToPoint(a);
            for(int i=0;i<count;i++)
            {
                var b=source[i];
                float db=plane.GetDistanceToPoint(b);
                if((da<0)!=(db<0)) dest[next++]=Vector3.LerpUnclamped(a,b,da/(da-db));
                if(db>=0) dest[next++]=b;
                a=b;da=db;
            }
            if(next<3) return false;
            count=next;
            (source,dest)=(dest,source);
        }
        return true;
    }

    void LateUpdate()
    {
        VisibleCount=0;
        if(!material || !enableRendering || !observer.isActiveAndEnabled) return;
        GeometryUtility.CalculateFrustumPlanes(observer,planes);
        // The opening remains visible until the eye crosses it, even inside the near clip.
        if(!observer.orthographic) planes[4]=new Plane(transform.forward,transform.position);
        int limit=Mathf.Clamp(maximumActivePortalCameras,1,6);
        foreach(var gate in PortalComponent.Active)
        {
            if(gate.renderMode==PortalViewMode.Disabled || !gate.destination ||
               !gate.destination.isActiveAndEnabled || gate.destination.destination!=gate ||
               gate.destination.size!=gate.size || (renderOnlyWhenOpen && !gate.Ready) ||
               gate.sourceSpace!=(viewer?viewer.space:null)) continue;
            var t=gate.transform;
            Vector3 delta=transform.position-t.position;
            // Distance to the aperture, not its centre.
            var local=t.InverseTransformPoint(transform.position);
            float distance=new Vector3(Mathf.Max(0,Mathf.Abs(local.x)-gate.size.x*.5f),
                Mathf.Max(0,Mathf.Abs(local.y)-gate.size.y*.5f),local.z).sqrMagnitude;
            if(distance>maximumRenderDistance*maximumRenderDistance ||
                (!renderBothSides && Vector3.Dot(delta,t.forward)<=0 && distance>gate.transitionDepth*gate.transitionDepth)) continue;
            // Cull the same quad that will be drawn. At the eye plane the original
            // rectangle can be entirely behind the frustum for a frame or longer.
            var surface=t.position;
            if(Mathf.Abs(local.x)<gate.size.x*.5f && Mathf.Abs(local.y)<gate.size.y*.5f &&
                Mathf.Abs(local.z)<gate.transitionDepth)
                surface+=t.forward*Mathf.Min(0,local.z-Mathf.Min(.002f,gate.transitionDepth));
            if(renderOnlyWhenVisible && !IntersectsView(t,gate.size,surface)) continue;
            Draw(gate,VisibleCount,VisibleCount%limit,surface);
            VisibleCount++;
        }
        for(int i=VisibleCount;i<slots.Count;i++) slots[i].portal=null;
    }

    void Draw(PortalComponent gate,int index,int cameraIndex,Vector3 surfacePosition)
    {
        if(cameraIndex==views.Count)
        {
            var go=new GameObject("Portal view",typeof(Camera)){hideFlags=HideFlags.HideAndDontSave};
            var cam=go.GetComponent<Camera>();
            cam.enabled=false;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            views.Add(new View{camera=cam,liquid=go.AddComponent<LiquidCamera>()});
        }
        if(index==slots.Count)
        {
            var quad=new GameObject("Portal screen",typeof(MeshFilter),typeof(MeshRenderer)){hideFlags=HideFlags.HideAndDontSave};
            quad.GetComponent<MeshFilter>().sharedMesh=plane;
            var surface=quad.GetComponent<MeshRenderer>();
            surface.enabled=false;
            surface.sharedMaterial=material;
            surface.shadowCastingMode=ShadowCastingMode.Off;
            surface.receiveShadows=false;
            slots.Add(new Slot{surface=surface});
        }
        var slot=slots[index];
        int width=Mathf.Clamp(Mathf.RoundToInt(observer.pixelWidth*resolutionScale),64,Mathf.Clamp(renderResolution,128,2048));
        int height=Mathf.Clamp(Mathf.RoundToInt(width/observer.aspect),32,2048);
        if(!slot.texture || slot.texture.width!=width || slot.texture.height!=height)
        {

            CoreUtils.Destroy(slot.texture);
            slot.texture=new RenderTexture(width,height,24,RenderTextureFormat.Default){name="Portal destination",hideFlags=HideFlags.HideAndDontSave};
            slot.properties.SetTexture(map,slot.texture);
            slot.surface.SetPropertyBlock(slot.properties);
            slot.portal=null;
        }
        var source=gate.transform.localToWorldMatrix;
        var destination=gate.destination.transform.localToWorldMatrix;
        var projection=observer.projectionMatrix;
        var view=observer.worldToCameraMatrix;
        if(slot.portal!=gate || Time.unscaledTime>=slot.next || slot.source!=source ||
           slot.destination!=destination || slot.projection!=projection || slot.view!=view)
        {
            slot.portal=gate;
            slot.next=Time.unscaledTime+(renderUpdateRate>0?1/renderUpdateRate:0);
            slot.source=source;slot.destination=destination;slot.projection=projection;slot.view=view;
            Render(views[cameraIndex],slot,gate);
            RenderCount++;
        }
        var t=gate.transform;
        slot.surface.transform.SetPositionAndRotation(surfacePosition,t.rotation);
        slot.surface.transform.localScale=new Vector3(gate.size.x,gate.size.y,1);
        slot.surface.ResetBounds();
        var bounds=slot.surface.bounds;
        bounds.Expand(observer.nearClipPlane*2);
        slot.surface.bounds=bounds;
    }

    void Render(View view,Slot slot,PortalComponent gate)
    {
        var c=view.camera;
        c.CopyFrom(observer);
        c.enabled=false;
        c.targetTexture=slot.texture;
        c.rect=new Rect(0,0,1,1);
        c.cullingMask=observer.cullingMask & destinationCullingMask;
        c.transform.SetPositionAndRotation(gate.MapPoint(transform.position),gate.Mapping*transform.rotation);
        c.ResetWorldToCameraMatrix();
        // Preserve the observer's lens shift and aspect even when the texture was rounded.
        c.aspect=observer.aspect;
        c.projectionMatrix=observer.projectionMatrix;
        c.useOcclusionCulling=false;
        var dst=gate.destination;
        Vector3 n=dst.transform.forward;
        if(Vector3.Dot(n,c.transform.position-dst.transform.position)>gate.transitionDepth) n=-n;
        float separation=-Vector3.Dot(n,c.transform.position-dst.transform.position);
        var p=dst.transform.position+n*Mathf.Max(.0005f,Mathf.Min(clipPlaneOffset,separation*.25f));
        view.liquid.EntryPlane=new Vector4(n.x,n.y,n.z,-Vector3.Dot(n,p));
        view.liquid.PortalSpace=dst.sourceSpace;
        if(useObliqueClipping && separation>.0005f)
        {
            var clip=c.worldToCameraMatrix.inverse.transpose*view.liquid.EntryPlane;
            // Replace only clip Z. The projected XY of a point must remain identical
            // to the main view even for a grazing ray or off-centre projection.
            var projection=observer.projectionMatrix;
            var corner=projection.inverse*new Vector4(Mathf.Sign(clip.x),Mathf.Sign(clip.y),1,1);
            float denominator=Vector4.Dot(clip,corner);
            if(denominator>1e-6f)
            {
                projection.SetRow(2,clip*(2f/denominator)-projection.GetRow(3));
                c.projectionMatrix=projection;
            }
        }
        // Synchronous auxiliary render only. The observer's draw calls never include a second portal.
        try
        {
            foreach(var endpoint in PortalComponent.Active)
                if(endpoint.sourceSpace && endpoint.sourceSpace!=dst.sourceSpace) Hide(endpoint.sourceSpace);
            foreach(var entity in SpatialEntity.Active)
                if(entity.space!=dst.sourceSpace || entity==viewer) Hide(entity.transform);
            c.ResetCullingMatrix();
            c.Render();
        }
        finally
        {
            c.targetTexture=null;
            foreach(var r in suppressed) if(r) r.forceRenderingOff=false;
            suppressed.Clear();
        }
    }

    // Recompose only depth-matched apertures before drawing the local water surface.
    internal void DrawThroughWater(RasterCommandBuffer cmd,Material optics)
    {
        for(int i=0;i<VisibleCount;i++)
        {
            var slot=slots[i];
            cmd.DrawMesh(plane,slot.surface.transform.localToWorldMatrix,optics,0,2,slot.properties);
        }
    }

    void Hide(Transform t)
    {
        t.GetComponentsInChildren(false,scratch);
        foreach(var r in scratch)
        {
            if(r.forceRenderingOff) continue;
            r.forceRenderingOff=true;
            suppressed.Add(r);
        }
    }
}
