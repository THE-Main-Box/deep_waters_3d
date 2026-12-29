using System.Collections.Generic;
using UnityEngine;

/// <summary>Fonte de regiões e malha visual unitária compartilhada pelas faces livres desta instância.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(LiquidComponent))]
public sealed class LiquidRenderer : MonoBehaviour
{
    internal static readonly List<LiquidRenderer> Active = new();
    [Tooltip("Desenhar as faces livres. Não controla o volume óptico.")] public bool renderSurface = true;
    [Tooltip("Usar a cor local apenas nesta superfície.")] public bool overrideSurfaceColor;
    [Tooltip("Cor da instância quando a substituição está habilitada.")] public Color surfaceColor = new(.08f,.47f,.65f,1);
    [Range(1,254), Tooltip("Divisões por eixo em cada retângulo.")] public int resolution = 64;
    [Tooltip("Maior valor vence em sobreposições.")] public int priority;
    [Tooltip("Y global de referência se a instância inteira não tiver superfície livre.")] public float referenceHeight;
    [Tooltip("Substituição visual opcional. A física continua usando LiquidComponent.")] public Liquid visualOverride;
    [Tooltip("Desenhar sensores e níveis físicos.")] public bool showGizmos;
    private LiquidComponent owner;
    private Liquid local;
    private Mesh mesh;
    private int divisions;

    public LiquidComponent Owner => owner;
    public Liquid Visuals => local ? local : visualOverride ? visualOverride : owner.liquid;

    /// <summary>Cria uma cópia visual privada em Play Mode para editar sem gravar no asset.</summary>
    public Liquid InstanceVisuals()
    {
        if (Application.isPlaying && !local && Visuals)
        {
            local = Instantiate(Visuals);
            local.hideFlags = HideFlags.DontSave;
        }
        return local;
    }

    private void OnEnable()
    {
        owner = GetComponent<LiquidComponent>();
        if (!Active.Contains(this)) Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
        if (mesh) Destroy(mesh);
        mesh = null;
    }

    private void OnDestroy() { if (local) Destroy(local); }

    internal static bool Visible(LiquidRegion r) => r && r.isActiveAndEnabled && r.RegionCollider && r.RegionCollider.enabled;

    internal float ReferenceY()
    {
        float y = float.NegativeInfinity;
        var regions = owner.Regions;
        for (int i=0;i<regions.Count;i++)
            if (Visible(regions[i]) && regions[i].HasSurface) y = Mathf.Max(y, regions[i].SurfaceHeight);
        return float.IsFinite(y) ? y : float.IsFinite(referenceHeight) ? referenceHeight : 0;
    }

    internal Mesh SurfaceMesh()
    {
        int n = Mathf.Clamp(resolution,1,254);
        if (mesh && divisions==n) return mesh;
        if (mesh) Destroy(mesh);
        divisions = n;
        int row = n+1;
        var vertices = new Vector3[row*row];
        var indices = new int[n*n*6];
        int t=0;
        for (int z=0;z<=n;z++)
        for (int x=0;x<=n;x++)
        {
            int v = z*row+x;
            vertices[v] = new Vector3((float)x/n-.5f,0,(float)z/n-.5f);
            if (x==n || z==n) continue;
            indices[t++]=v; indices[t++]=v+row; indices[t++]=v+1;
            indices[t++]=v+1; indices[t++]=v+row; indices[t++]=v+row+1;
        }
        mesh = new Mesh { name="Liquid surface", vertices=vertices, triangles=indices };
        mesh.UploadMeshData(true);
        return mesh;
    }

    private void OnDrawGizmos()
    {
        if (!showGizmos || !owner) return;
        foreach (var r in owner.Regions)
        {
            if (!Visible(r)) continue;
            Gizmos.color=Color.cyan;
            Gizmos.matrix=r.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(r.RegionCollider.center,r.RegionCollider.size);
            if (r.HasSurface)
            {
                Gizmos.color=Color.yellow;
                var size=r.RegionCollider.size;
                Gizmos.DrawWireCube(r.RegionCollider.center+Vector3.up*size.y*.5f,new Vector3(size.x,0,size.z));
            }
            Gizmos.matrix=Matrix4x4.identity;
        }
    }
}
