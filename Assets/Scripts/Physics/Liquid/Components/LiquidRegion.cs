using System.Collections.Generic;
using UnityEngine;

/// <summary>Volume físico com superfície horizontal opcional. O registro dispensa eventos de trigger.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public sealed class LiquidRegion : MonoBehaviour
{
    internal static readonly List<LiquidRegion> Active = new();
    [SerializeField, Tooltip("Permitir efeitos nesta região.")] private bool canInteract=true;
    [SerializeField, Tooltip("O topo representa uma superfície livre horizontal.")] private bool hasSurface=true;
    [SerializeField, Tooltip("Corrente em m/s, coordenadas mundiais.")] private Vector3 flowVelocity;
    [Tooltip("Desenhar volume e superfície.")] public bool showGizmos;
    private BoxCollider sensor;

    public LiquidComponent Owner { get; internal set; }
    public bool CanInteract { get=>canInteract; set=>canInteract=value; }
    public bool HasSurface { get=>hasSurface; set=>hasSurface=value; }
    public Vector3 FlowVelocity { get=>Liquid.Finite(flowVelocity); set=>flowVelocity=Liquid.Finite(value); }
    public BoxCollider RegionCollider => sensor ? sensor : sensor=GetComponent<BoxCollider>();
    public Bounds Bounds => RegionCollider.bounds;
    /// <summary>Y global ou NaN quando não há superfície livre.</summary>
    public float SurfaceHeight => hasSurface ? Bounds.max.y : float.NaN;
    internal LiquidSurface Surface { get; set; }
    public LiquidSurface DynamicSurface => Surface && Surface.Active ? Surface : null;
    /// <summary>Altura local em Y global. SurfaceHeight permanece o nível de repouso.</summary>
    public float SurfaceHeightAt(Vector3 world) => SurfaceHeight+(DynamicSurface ? Surface.DisplacementAt(world) : 0);
    internal bool Available => Owner && Owner.isActiveAndEnabled && Owner.liquid && RegionCollider && sensor.enabled;

    private void Reset() => RegionCollider.isTrigger=true;
    private void OnValidate() => flowVelocity=Liquid.Finite(flowVelocity);
    private void OnEnable()
    {
        Reset();
        if (!Active.Contains(this)) Active.Add(this);
        OnTransformParentChanged();
    }
    private void OnTransformParentChanged()
    {
        if (Owner) Owner.RemoveRegion(this);
        GetComponentInParent<LiquidComponent>(true)?.RegisterRegion(this);
    }
    private void OnDisable() => Active.Remove(this);
    private void OnDestroy() { if (Owner) Owner.RemoveRegion(this); }

    private void OnDrawGizmos()
    {
        if (!showGizmos || !RegionCollider) return;
        Gizmos.color=Color.cyan;
        Gizmos.matrix=transform.localToWorldMatrix;
        Gizmos.DrawWireCube(sensor.center,sensor.size);
        Gizmos.matrix=Matrix4x4.identity;
        if (!hasSurface) return;
        Gizmos.color=Color.blue;
        var b=Bounds;
        Gizmos.DrawWireCube(new Vector3(b.center.x,b.max.y,b.center.z),new Vector3(b.size.x,0,b.size.z));
    }
}
