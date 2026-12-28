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
    private readonly List<int> indices = new();
    private readonly Color[] palette = new Color[5];
    private readonly Vector2[] corners = { new(-1,-1), new(-1,1), new(1,1), new(1,-1) };
    private SonarComponent sonar;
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
        foreach (var p in grid.Points)
        {
            int start = vertices.Count;
            // The sign of each corner encodes its quadrant. Magnitude stores intensity.
            foreach (var c in corners)
            {
                vertices.Add(p.Position);
                attributes.Add(new Vector4(c.x * p.Intensity, c.y * p.Intensity, p.DetectionTime, (int)p.Category));
            }
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
            indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, attributes);
        mesh.SetTriangles(indices, 0, false);
        version = grid.Version;
    }

    /// <summary>Atualiza e retorna a textura do renderer. A propriedade da textura permanece no componente.</summary>
    /// <param name="resolution">Lado em pixels, de 64 a 1024.</param>
    /// <param name="expanded">Usa perspectiva orbital na vista expandida.</param>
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
        if (version != sonar.Grid.Version)
        {
            Build(sonar.Grid);
            changed = true;
        }

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        float yaw = relative ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : 0;
        var view = expanded ? Quaternion.Euler(angles.x, angles.y, 0) : Quaternion.Euler(90, yaw, 0);
        Vector3 right = view * Vector3.right, up = view * Vector3.up;
        var lens = expanded ? new Vector4(Mathf.Max(1.05f, distance),
            1f / Mathf.Tan(Mathf.Clamp(fov, 35, 110) * Mathf.Deg2Rad * 0.5f), 0, 0) : Vector4.zero;
        var data = sonar.Data;
        var colors = Visual.ColorPalette;
        var map = new Vector4(data.Range, Visual.PointSize / resolution, Visual.Opacity, !expanded && Visual.ShowGrid ? 1 : 0);
        bool fading = Visual.FadeOverTime && vertices.Count > 0;
        var age = new Vector4(fading ? Time.time : 0, fading ? data.StaticPointLifetime : 0,
            fading ? data.DynamicPointLifetime : 0, Visual.FadeByDistance ? 1 : 0);

        // Reuse the completed texture when neither the observer nor the visible data changed.
        if (!changed && lastLens.Equals(lens) && lastCenter.Equals(transform.position) && lastView.Equals(view) &&
            lastHeading.Equals(forward) && lastAge.Equals(age) && lastMap.Equals(map) &&
            lastPlayer.Equals(colors.Player) && palette[0].Equals(colors.Unknown) &&
            palette[1].Equals(colors.Terrain) && palette[2].Equals(colors.StaticObject) &&
            palette[3].Equals(colors.MovableObject) && palette[4].Equals(colors.Entity))
            return image;

        lastLens = lens;
        lastView = view;
        lastHeading = forward;
        lastCenter = transform.position;
        lastMap = map;
        lastAge = age;
        lastPlayer = colors.Player;
        palette[0] = colors.Unknown;
        palette[1] = colors.Terrain;
        palette[2] = colors.StaticObject;
        palette[3] = colors.MovableObject;
        palette[4] = colors.Entity;
        material.SetColorArray("_Palette", palette);
        material.SetColor("_Player", colors.Player);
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
        if (vertices.Count > 0) commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);
        if (!expanded) commands.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3);
        Graphics.ExecuteCommandBuffer(commands);
        return image;
    }
}
