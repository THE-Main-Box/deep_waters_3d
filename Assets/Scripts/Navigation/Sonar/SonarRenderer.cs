using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Projeta uma única malha de ecos em textura isolada. Não cria objetos visíveis na cena.</summary>
[RequireComponent(typeof(SonarComponent)), DisallowMultipleComponent]
public sealed class SonarRenderer : MonoBehaviour
{
    [Tooltip("Estilo e paleta comuns ao mapa e à vista 3D.")] public SonarRenderData Visual = new();

    private readonly List<Vector3> vertices = new();
    private readonly List<Vector4> attributes = new();
    private float latestArrival, storedRadius;
    private Vector3 storedCenter;
    internal float MapRange => lastMap.x;
    private readonly List<Vector4> offsets = new();
    private static readonly int[] Cube = { 0,2,1,1,2,3, 4,5,6,5,7,6, 0,1,4,1,5,4,
        2,6,3,3,6,7, 0,4,2,2,4,6, 1,3,5,3,7,5 };
    private SonarRenderMode builtMode;
    private Vector4 lastStyle, lastDepthCues;
    private readonly List<int> indices = new();
    private readonly Color[] palette = new Color[6];
    private readonly Vector2[] corners = { new(-1,-1), new(-1,1), new(1,1), new(1,-1) };
    private SonarComponent sonar;
    private Vector4 lastBand, lastModulation, lastFades;
    private float lastRings;
    private bool ringVisible;
    private readonly SonarCategoryVisualData?[] overrides = new SonarCategoryVisualData?[6];

    /// <summary>Consulta a configuração base ou a substituição desta instância, sem os fades.</summary>
    public SonarCategoryVisualData GetCategoryVisualData(SonarCategory category) =>
        overrides[(int)category] ?? Visual.Categories.Get(category);

    /// <summary>Substitui só a categoria desta instância até ResetCategoryVisualData.</summary>
    public void SetCategoryVisualData(SonarCategory category, SonarCategoryVisualData value) =>
        overrides[(int)category] = new SonarCategoryVisualData(value.Color,value.Opacity,value.Intensity);

    /// <summary>Volta a acompanhar os campos do Inspector para esta categoria.</summary>
    public void ResetCategoryVisualData(SonarCategory category) => overrides[(int)category] = null;

    /// <summary>Altera o RGBA de uma categoria localmente.</summary>
    public void SetCategoryColor(SonarCategory category, Color color)
    {
        var data=GetCategoryVisualData(category);
        data.Color=color;
        SetCategoryVisualData(category,data);
    }

    /// <summary>Altera somente a opacidade (0 a 1).</summary>
    public void SetCategoryOpacity(SonarCategory category, float opacity)
    {
        var data=GetCategoryVisualData(category);
        data.Opacity=opacity;
        SetCategoryVisualData(category,data);
    }

    /// <summary>Altera somente o ganho de brilho RGB.</summary>
    public void SetCategoryIntensity(SonarCategory category, float intensity)
    {
        var data=GetCategoryVisualData(category);
        data.Intensity=intensity;
        SetCategoryVisualData(category,data);
    }

    internal Color ColorFor(SonarCategory category) => GetCategoryVisualData(category).EffectiveColor;
    internal Vector2 Project(Vector3 world)
    {
        var p = Quaternion.Inverse(lastView)*(world-lastCenter)/lastMap.x;
        float scale = lastLens.x>0 ? lastLens.y/Mathf.Max(0.01f,lastLens.x+p.z) : 1;
        return new Vector2(p.x,p.y)*scale;
    }
    private Mesh mesh;
    private Material material;
    private CommandBuffer commands;
    private RenderTexture image;
    private int version = -1;
    private Vector3 lastCenter, lastHeading;
    private Quaternion lastView;
    private Vector4 lastMap, lastAge, lastLens;
    private Color lastPlayer;

    private void OnEnable()
    {
        sonar = GetComponent<SonarComponent>();
        var shader = Resources.Load<Shader>("DeepWatersSonar");
        if (!shader || !shader.isSupported)
        {
            Debug.LogError("Shader DeepWatersSonar indisponível.", this);
            enabled = false;
            return;
        }
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        mesh = new Mesh { name = "Sonar echoes", indexFormat = IndexFormat.UInt32 };
        mesh.MarkDynamic();
        commands = new CommandBuffer { name = "Sonar HUD" };
        version = -1;
    }

    private void OnDisable()
    {
        commands?.Release();
        commands = null;
        Release(image);
        Release(mesh);
        ringVisible = false;
        Release(material);
        image = null;
    }

    private static void Release(Object obj)
    {
        if (!obj) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    private void Build(SonarGrid grid)
    {
        vertices.Clear();
        attributes.Clear();
        indices.Clear();
        offsets.Clear();
        latestArrival = float.NegativeInfinity;
        storedCenter = sonar.CurrentPing.Id == 0 ? transform.position : sonar.PingOrigin;
        storedRadius = 0;
        builtMode = Visual.RenderMode;
        foreach (var node in grid.Nodes)
        {
            var p = node.Value;
            storedRadius = Mathf.Max(storedRadius,(p.Position-storedCenter).sqrMagnitude);
            latestArrival = Mathf.Max(latestArrival,p.VisibleFrom);
            int start = vertices.Count;
            if (builtMode != SonarRenderMode.Points)
            {
                for (int k = 0; k < 8; k++)
                {
                    vertices.Add(p.Position);
                    offsets.Add(new Vector4((k & 1)-0.5f, ((k >> 1) & 1)-0.5f, (k >> 2)-0.5f,p.RevealDelay));
                    attributes.Add(new Vector4(0, p.Intensity, p.DetectionTime, (int)p.Category));
                }
                foreach (int i in Cube) indices.Add(start + i);
                start += 8;
            }
            if (builtMode == SonarRenderMode.Voxels) continue;
            foreach (var c in corners)
            {
                vertices.Add(p.Position);
                offsets.Add(new Vector4(0,0,0,p.RevealDelay));
                attributes.Add(new Vector4(c.x * p.Intensity, c.y * p.Intensity, p.DetectionTime, (int)p.Category));
            }
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
            indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
        }
        if (vertices.Count == 0) latestArrival = 0;
        storedRadius = Mathf.Sqrt(storedRadius);
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, attributes);
        mesh.SetUVs(1, offsets);
        mesh.SetTriangles(indices, 0, false);
        version = grid.Version;
    }

    /// <summary>Atualiza e retorna a textura do renderer. A propriedade da textura permanece no componente.</summary>
    /// <param name="resolution">Lado em pixels, de 64 a 1024.</param>
    /// <param name="expanded">Seleciona Expanded View ou Compact View.</param>
    /// <param name="relative">Alinha o topo do mapa compacto à frente horizontal do emissor.</param>
    /// <param name="angles">Inclinação e azimute da vista expandida, em graus.</param>
    /// <param name="distance">Distância orbital em múltiplos do alcance.</param>
    /// <param name="fov">Campo vertical em graus.</param>
    public RenderTexture Render(int resolution, bool expanded, bool relative, Vector2 angles,
        float distance = 1.45f, float fov = 76f)
    {
        if (!isActiveAndEnabled || !material) return null;
        resolution = Mathf.Clamp(resolution, 64, 1024);
        bool changed = !image || image.width != resolution || !image.IsCreated();
        if (changed)
        {
            Release(image);
            image = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.ARGB32)
                { name = "Sonar HUD", wrapMode = TextureWrapMode.Clamp };
            image.Create();
        }
        if (version != sonar.Grid.Version || builtMode != Visual.RenderMode)
        {
            Build(sonar.Grid);
            changed = true;
        }

        Transform observer = sonar.SelfRoot ? sonar.SelfRoot : transform;
        Vector3 forward = Vector3.ProjectOnPlane(observer.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        float yaw = relative ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : 0;
        var mode = expanded ? Visual.ExpandedView : Visual.CompactView;
        expanded = mode == MapViewMode.Spatial;
        bool profile = mode == MapViewMode.VerticalProfile;
        bool horizontal = !expanded && !profile;
        var view = expanded ? Quaternion.Euler(angles.x, angles.y, 0) :
            profile ? Quaternion.Euler(0, Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg-90,0) : Quaternion.Euler(90,yaw,0);
        var band = Visual.AltitudeBand;
        float rings = horizontal && Visual.ShowRangeRings ? Mathf.Max(0.01f,Visual.RangeRingInterval) : 0;
        changed |= !lastBand.Equals(band) || rings!=lastRings;
        Vector3 right = view * Vector3.right, up = view * Vector3.up;
        var lens = expanded ? new Vector4(Mathf.Max(1.05f, distance),
            1f / Mathf.Tan(Mathf.Clamp(fov, 35, 110) * Mathf.Deg2Rad * 0.5f), 0, 0) : Vector4.zero;
        var data = sonar.Data;
        var player = ColorFor(SonarCategory.Player);
        for (int i=0; i<palette.Length; i++)
        {
            Color color = ColorFor((SonarCategory)i);
            changed |= !palette[i].Equals(color);
            palette[i] = color;
        }
        float extent = sonar.DisplayRange;
        if (expanded && Visual.FitSpatialMap)
        {
            if (vertices.Count>0) extent = Mathf.Max(extent,storedRadius + Vector3.Distance(observer.position,storedCenter));
            // Para uma esfera unitária o raio projetado é focal / sqrt(distância² - 1).
            lens.x = Mathf.Max(lens.x, Mathf.Sqrt(1 + lens.y*lens.y / (.95f*.95f)));
        }
        var map = new Vector4(extent, Visual.PointSize / resolution, Visual.Opacity, horizontal && Visual.ShowGrid ? 1 : 0);
        var style = new Vector4(Mathf.Clamp(Visual.PlayerSize, 4, resolution * 0.25f) * 2f / resolution,
            Mathf.Max(0.001f, Visual.VoxelSize), Mathf.Max(0, Visual.Intensity), horizontal ? 0 : 1);
        bool fading = Visual.FadeOverTime && vertices.Count > 0 &&
            (Visual.PointFadeInDuration > 0 || Visual.PointFadeOutDuration > 0);
        var age = new Vector4(fading ? Time.time : Mathf.Min(Time.time,latestArrival), fading ? data.StaticPointLifetime : 0,
            fading ? data.DynamicPointLifetime : 0,0);
        var fades = new Vector4(PingTiming.Positive(Visual.PointFadeInDuration), PingTiming.Positive(Visual.PointFadeOutDuration),0,0);
        var modulation = new Vector4(Visual.FadeByHorizontalDistance ? 1 : 0, Visual.FadeByDistance ? 1 : 0,
            Visual.FadeByAltitude ? 1 : 0, PingTiming.Opacity(Visual.MinimumSpatialOpacity));
        var cues = new Vector4(Mathf.Clamp01(Visual.AltitudeContrast), Mathf.Max(.1f, Visual.AltitudeSpan),
            Mathf.Max(0,Visual.AltitudeTolerance), Mathf.Clamp(Visual.DistanceSizeFalloff,0,.8f));
        changed |= !lastDepthCues.Equals(cues);
        var shot = sonar.CurrentPing;
        float ringAlpha = sonar.PulseActive && (horizontal && Visual.ShowPingRing || expanded && Visual.ShowPingSphere)
            ? shot.OpacityAt(Time.time) : 0;
        if (!changed && !ringVisible && ringAlpha<=0 && lastStyle.Equals(style) && lastLens.Equals(lens) &&
            lastCenter.Equals(observer.position) && lastView.Equals(view) && lastHeading.Equals(forward) &&
            lastAge.Equals(age) && lastMap.Equals(map) && lastPlayer.Equals(player) &&
            lastFades.Equals(fades) && lastModulation.Equals(modulation)) return image;

        ringVisible = ringAlpha>0;
        if (ringVisible)
        {
            var offset = shot.Origin-observer.position;
            var tint = PingTiming.Tint(Visual.RingColor,Visual.RingIntensity,Visual.RingOpacity);
            tint.a *= ringAlpha * (expanded ? PingTiming.Opacity(Visual.SphereOpacity) : 1);
            material.SetVector("_SphereOrigin",offset/map.x);
            material.SetVector("_SphereAxis",shot.Direction);
            material.SetColor("_RingTint",tint);
            material.SetVector("_Pulse",new Vector4(Vector3.Dot(offset,right),Vector3.Dot(offset,up),
                shot.RadiusAt(Time.time),Mathf.Max(0.1f,PingTiming.Positive(Visual.RingThickness))*map.x/resolution));
            material.SetVector("_Cone",new Vector4(Vector3.Dot(shot.Direction,right),Vector3.Dot(shot.Direction,up),
                Mathf.Cos(shot.EmissionAngle*Mathf.Deg2Rad*0.5f),PingTiming.Opacity(Visual.RingEdgeSoftness)));
        }
        material.SetVector("_DepthCues",lastDepthCues=cues);
        material.SetVector("_Fades",lastFades=fades);
        material.SetVector("_Modulation",lastModulation=modulation);
        lastBand = band;
        lastRings = rings;
        material.SetVector("_Band",band);
        material.SetFloat("_Rings",rings);
        lastStyle = style;
        material.SetVector("_Style", style);
        lastLens = lens;
        lastView = view;
        lastHeading = forward;
        lastCenter = observer.position;
        lastMap = map;
        lastAge = age;
        lastPlayer = player;
        material.SetColorArray("_Palette", palette);
        material.SetColor("_Player",player);
        material.SetVector("_Center", lastCenter);
        material.SetVector("_Right", right);
        material.SetVector("_Up", up);
        material.SetVector("_Heading", new Vector4(Vector3.Dot(forward, right), Vector3.Dot(forward, up), 0, 0));
        material.SetVector("_Lens", lens);
        material.SetVector("_Map", map);
        material.SetVector("_Age", age);

        commands.Clear();
        commands.SetRenderTarget(image);
        commands.ClearRenderTarget(false, true, new Color(0.008f, 0.027f, 0.047f, 1));
        if (ringVisible) commands.DrawProcedural(Matrix4x4.identity, material, 2, MeshTopology.Triangles, 3);
        if (vertices.Count > 0) commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);
        commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3);
        Graphics.ExecuteCommandBuffer(commands);
        return image;
    }
}
