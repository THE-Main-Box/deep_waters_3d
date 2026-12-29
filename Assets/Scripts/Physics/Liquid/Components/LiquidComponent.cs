using System.Collections.Generic;
using UnityEngine;

/// <summary>Uma instância de líquido e suas regiões subordinadas.</summary>
[DisallowMultipleComponent]
public sealed class LiquidComponent : MonoBehaviour
{
    [Tooltip("Tipo compartilhado de líquido.")] public Liquid liquid;
    [Tooltip("Permitir forças nas regiões desta instância.")] public bool canInteract = true;
    private readonly List<LiquidRegion> regions = new();
    public IReadOnlyList<LiquidRegion> Regions => regions;
    private void OnEnable() => RefreshRegions();
    private void OnTransformChildrenChanged() => RefreshRegions();

    /// <summary>Registra apenas regiões cujo proprietário mais próximo é esta instância.</summary>
    public void RegisterRegion(LiquidRegion region)
    {
        if (!region || region.GetComponentInParent<LiquidComponent>(true)!=this) return;
        if (region.Owner && region.Owner!=this) region.Owner.RemoveRegion(region);
        if (!regions.Contains(region)) regions.Add(region);
        region.Owner=this;
    }

    /// <summary>Desvincula uma região até novo registro.</summary>
    public void RemoveRegion(LiquidRegion region)
    {
        regions.Remove(region);
        if (region && region.Owner==this) region.Owner=null;
    }

    /// <summary>Reconcilia a hierarquia inclusive após mover grupos de sensores.</summary>
    public void RefreshRegions()
    {
        for (int i=regions.Count-1;i>=0;i--)
            if (!regions[i] || regions[i].GetComponentInParent<LiquidComponent>(true)!=this)
                RemoveRegion(regions[i]);
        foreach (var region in GetComponentsInChildren<LiquidRegion>(true)) RegisterRegion(region);
    }

    private void OnDestroy()
    {
        while (regions.Count>0) RemoveRegion(regions[^1]);
    }
}
