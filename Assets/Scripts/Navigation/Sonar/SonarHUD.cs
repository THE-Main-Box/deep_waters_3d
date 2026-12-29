using UnityEngine;
using UnityEngine.UI;

/// <summary>Cria um Canvas temporário sem câmera de cena e exibe uma vista por vez.</summary>
[RequireComponent(typeof(SonarRenderer)), DisallowMultipleComponent]
public sealed class SonarHUD : MonoBehaviour
{
    [Header("Mapa compacto")]
    [Tooltip("Lado do mapa compacto em pixels."), Min(96)] public float Size = 256;
    [Tooltip("Margens esquerda e superior em pixels.")] public Vector2 ScreenPosition = new(20, 20);
    [Tooltip("Girar o mapa para manter a frente do emissor no topo. Desligado mantém +Z acima.")]
    public bool RelativeOrientation;
    [Header("Vista 3D")]
    [Tooltip("Inclinação e azimute fixos caso não exista câmera.")] public Vector2 ViewAngles = new(35, 35);
    [Tooltip("Câmera de referência. Vazio procura a câmera do portador.")]
    public Transform ViewReference;
    [Tooltip("Elevação adicional da órbita, em graus."), Range(0, 60)] public float OrbitPitch = 18;
    [Tooltip("Distância da câmera virtual em múltiplos do alcance."), Range(1.05f, 3)] public float OrbitDistance = 1.45f;
    [Tooltip("Campo de visão vertical em graus."), Range(35, 110)] public float FieldOfView = 76;
    private Transform observer;
    [Tooltip("Fração do menor lado da tela."), Range(0.3f, 1)] public float ExpandedSize = 0.8f;
    [Header("Exibição")]
    [Tooltip("Opacidade do HUD inteiro."), Range(0, 1)] public float Opacity = 0.95f;
    [Tooltip("Lado da textura, em pixels, independente dos raios."), Range(64, 1024)] public int RenderResolution = 256;
    [Tooltip("Mostrar o sonar.")] public bool Visible = true;
    [Tooltip("Usar tamanho ampliado e a projeção de Expanded View.")] public bool Expanded;

    /// <summary>Altera a projeção da vista atual sem alterar o tamanho ou emitir um ping.</summary>
    public MapViewMode ViewMode
    {
        get
        {
            if (!display) display = GetComponent<SonarRenderer>();
            return Expanded ? display.Visual.ExpandedView : display.Visual.CompactView;
        }
        set
        {
            if (!display) display = GetComponent<SonarRenderer>();
            if (Expanded) display.Visual.ExpandedView = value;
            else display.Visual.CompactView = value;
            nextRefresh = nextLabels = 0;
        }
    }

    private readonly Text[] markers = new Text[16];
    private readonly Vector2[] occupied = new Vector2[16];
    private readonly SonarPoint[] nearest = new SonarPoint[16];
    private float nextLabels;
    private int used;
    private SonarComponent sonar;
    private SonarRenderer display;
    private Canvas canvas;
    private CanvasGroup group;
    private RawImage map;
    private Text label;
    private float nextRefresh;
    private int lastPercent = -1, lastId;
    private float lastRange, lastAngle;
    private bool lastDirectional;
    private bool lastActive, lastStop;
    private int lastPenetrating;

    private void OnEnable()
    {
        sonar = GetComponent<SonarComponent>();
        display = GetComponent<SonarRenderer>();
        var owner = sonar.SelfRoot ? sonar.SelfRoot : transform.root;
        var camera = owner.GetComponentInChildren<Camera>();
        observer = camera ? camera.transform : null;
        var root = new GameObject("Sonar HUD", typeof(Canvas), typeof(CanvasGroup)) { hideFlags = HideFlags.DontSave };
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        group = root.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        map = new GameObject("Ecos", typeof(RawImage)).GetComponent<RawImage>();
        map.transform.SetParent(root.transform, false);
        map.raycastTarget = false;
        label = new GameObject("Estado", typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(map.transform, false);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 15;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMaxSize = 15;
        label.resizeTextMinSize = 8;
        label.raycastTarget = false;
        var rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.pivot = new Vector2(0.5f, 1);
        rect.sizeDelta = new Vector2(0, 40);
        rect.anchoredPosition = Vector2.zero;
        lastPercent = -1;
        nextRefresh = nextLabels = 0;
    }

    private void OnDisable()
    {
        if (!canvas) return;
        canvas.enabled = false;
        if (Application.isPlaying) Destroy(canvas.gameObject);
        else DestroyImmediate(canvas.gameObject);
    }

    /// <summary>Alterna a visibilidade sem interromper a aquisição.</summary>
    public void ToggleVisibility() => Visible = !Visible;
    /// <summary>Alterna entre as duas configurações de vista sobre a mesma memória.</summary>
    public void ToggleExpanded()
    {
        Expanded = !Expanded;
        nextRefresh = nextLabels = 0;
    }

    private void LateUpdate()
    {
        canvas.enabled = Visible && display.isActiveAndEnabled;
        if (!canvas.enabled || (!Expanded && !sonar.PulseActive && Time.unscaledTime < nextRefresh)) return;
        nextRefresh = Time.unscaledTime + 0.05f;

        group.alpha = Mathf.Clamp01(Opacity);
        var rect = map.rectTransform;
        float side = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height - 44));
        float size = Expanded ? side * ExpandedSize : Mathf.Clamp(Size, 1, side);
        rect.anchorMin = rect.anchorMax = rect.pivot = Expanded ? Vector2.one * 0.5f : Vector2.up;
        rect.sizeDelta = Vector2.one * size;
        rect.anchoredPosition = Expanded ? Vector2.up * 20 :
            new Vector2(Mathf.Clamp(ScreenPosition.x, 0, Screen.width - size),
                -Mathf.Clamp(ScreenPosition.y, 0, Mathf.Max(0, Screen.height - size - 44)));
        var angles = ViewAngles;
        var reference = ViewReference ? ViewReference : observer;
        if (Expanded && reference)
        {
            var euler = reference.eulerAngles;
            angles = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(0, euler.x) + OrbitPitch, -89, 89), euler.y);
        }
        map.texture = display.Render(RenderResolution, Expanded, RelativeOrientation, angles, OrbitDistance, FieldOfView);

        UpdateLabels(size);
        int progress = Mathf.RoundToInt(sonar.PingProgress * 100);
        var shot = sonar.CurrentPing;
        float range = sonar.DisplayRange;
        bool directional = shot.Id == 0 ? sonar.Data.DirectionalPing : shot.DirectionalPing;
        float angle = shot.Id == 0 ? sonar.Data.EmissionAngle : shot.EmissionAngle;
        bool stop = shot.Id == 0 ? sonar.Data.StopOnHit : sonar.StopOnHit;
        if (lastStop == stop && lastPenetrating == sonar.PenetratingRays &&
            lastId == shot.Id && lastPercent == progress && lastRange == range && lastActive == sonar.IsPinging &&
            lastDirectional == directional && lastAngle == angle) return;
        lastStop = stop;
        lastPenetrating = sonar.PenetratingRays;
        lastId = shot.Id;
        lastPercent = progress;
        lastRange = range;
        lastActive = sonar.IsPinging;
        lastAngle = angle;
        lastDirectional = directional;
        string state = lastActive ? (sonar.RaysProcessed == shot.Resolution ? "ECO" : "PING") : shot.Id == 0 ? "PRONTO" :
            sonar.RaysRemaining == 0 ? "CONCLUÍDO" : "CANCELADO";
        string mode = directional ? $"Direcional {angle:0.#}°" : "Omnidirecional";
        string echoes = stop ? "1º eco" : $"Multi · {lastPenetrating} além";
        label.text = $"{range:0.##} m   {state}   {progress}%\n{mode}   {echoes}";
    }

    private void UpdateLabels(float size)
    {
        var style = display.Visual;
        bool objects = style.ShowRelativeAltitude || style.ShowDistance;
        if (!objects && used==0) return;
        if (Time.unscaledTime<nextLabels && sonar.Grid.Count>0) return;
        nextLabels=Time.unscaledTime+0.2f;
        int limit=Mathf.Clamp(style.MaxMarkers,1,markers.Length);
        int previous=used;
        used=0;
        Vector3 center=(sonar.SelfRoot ? sonar.SelfRoot : transform).position;
        if (objects)
        {
            int count=0;
            var band=style.AltitudeBand;
            float range=sonar.DisplayRange;
            foreach (var node in sonar.Grid.Nodes)
            {
                var p=node.Value;
                if (Time.time < p.VisibleFrom) continue;
                if (p.Category==SonarCategory.Terrain || p.SourceId.Equals(default(EntityId))) continue;
                var delta=p.Position-center;
                if (delta.sqrMagnitude>range*range || (band.w>0 && (delta.y<band.x || delta.y>band.y))) continue;
                int index=0;
                while (index<count && !nearest[index].SourceId.Equals(p.SourceId)) index++;
                if (index==count && count==limit)
                {
                    index=0;
                    for (int j=1;j<count;j++)
                        if ((nearest[j].Position-center).sqrMagnitude>(nearest[index].Position-center).sqrMagnitude) index=j;
                }
                if (index<count && (nearest[index].Position-center).sqrMagnitude<=delta.sqrMagnitude) continue;
                nearest[index]=p;
                count=Mathf.Max(index+1,count);
            }
            for (int i=0;i<count;i++)
            {
                var point=nearest[i];
                if (!Place(point.Position,size,out var text)) continue;
                Vector3 d=point.Position-center;
                string value="";
                if (style.ShowRelativeAltitude)
                {
                    bool same=Mathf.Abs(d.y)<=style.AltitudeTolerance;
                    value=same ? style.SameAltitudeIndicator : d.y>0 ? style.AboveIndicator : style.BelowIndicator;
                    if (style.ShowAltitudeLabels)
                        value+=(d.y>0 && !same ? "+" : "")+Number(same ? 0 : d.y,style.AltitudeLabelPrecision)+"m";
                }
                if (style.ShowDistance)
                {
                    bool spatial=style.DistanceDisplayMode==DistanceDisplayMode.Spatial;
                    float distance=spatial ? d.magnitude : new Vector2(d.x,d.z).magnitude;
                    value+=style.ShowDistanceLabels ? (spatial ? " 3D " : " XZ ")+Number(distance,style.DistanceLabelPrecision)+"m" : " •";
                }
                text.color=display.ColorFor(point.Category);
                text.text=value;
            }
        }
        for (int i=used;i<previous;i++) if (markers[i]) markers[i].enabled=false;
    }

    private static string Number(float v,int precision) => v.ToString(precision==0 ? "F0" : precision==1 ? "F1" : "F2");

    private bool Place(Vector3 world,float size,out Text text)
    {
        text=null;
        var pos=display.Project(world)*size*0.5f;
        if (Mathf.Abs(pos.x)>size/2 || Mathf.Abs(pos.y)>size/2 || size<110) return false;
        pos.x=Mathf.Clamp(pos.x,50-size/2,size/2-50);
        pos.y=Mathf.Clamp(pos.y+(pos.y>=0 ? 14 : -14),10-size/2,size/2-10);
        for (int i=0;i<used;i++)
            if (Mathf.Abs(occupied[i].x-pos.x)<100 && Mathf.Abs(occupied[i].y-pos.y)<18) return false;
        if (!markers[used])
        {
            var item=new GameObject("Sonar annotation",typeof(Text)).GetComponent<Text>();
            item.transform.SetParent(map.transform,false);
            item.rectTransform.sizeDelta=new Vector2(100,18);
            item.alignment=TextAnchor.MiddleCenter;
            item.font=label.font;
            item.resizeTextForBestFit=true;
            item.resizeTextMaxSize=13;
            item.resizeTextMinSize=8;
            item.raycastTarget=false;
            markers[used]=item;
        }
        text=markers[used];
        text.enabled=true;
        text.rectTransform.anchoredPosition=pos;
        occupied[used++]=pos;
        return true;
    }
}
