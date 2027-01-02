using System;
using System.Collections.Generic;
using UnityEngine;

public readonly struct WorldProp
{
    public readonly string id;
    public readonly AssetDefinition asset;
    public readonly Vector2Int cell;
    public readonly int variant;
    public readonly GameObject instance;
    public Vector3 Position=>instance.transform.position;
    public bool HasTag(string tag)=>Array.IndexOf(asset.tags,tag)>=0;
    internal WorldProp(string id,AssetDefinition asset,Vector2Int cell,int variant,GameObject instance)
    {
        this.id=id;this.asset=asset;this.cell=cell;this.variant=variant;this.instance=instance;
    }
}

public sealed partial class WorldLoader
{
    readonly List<WorldProp> props=new();
    readonly Dictionary<Vector2Int,GameObject> propRoots=new();
    readonly PropVariants variants=new();
    public IReadOnlyList<WorldProp> Props=>props;

    public PropStatistics Statistics {get;private set;}=new();

    public void ClearProps()
    {
        foreach(var root in propRoots.Values)
            if(root){root.SetActive(false);Release(root);}
        propRoots.Clear();
        props.Clear();
        Statistics=new();
        variants.Clear(Release);
    }

    public void RegenerateProps()
    {
        if(loaded==null) throw new InvalidOperationException("Generate terrain first.");
        if(!loaded.Profile.generateProps){ClearProps();return;}
        var distribution=new PropDistribution(this,loaded);
        for(int z=0;z<grid.GetLength(1);z++)
        for(int x=0;x<grid.GetLength(0);x++) distribution.Collect(new(x,z));
        var accepted=distribution.Resolve();
        ClearProps();
        Statistics=distribution.Statistics;
        try
        {
            foreach(var item in accepted)
            {
                if(!propRoots.TryGetValue(item.cell,out var root))
                {
                    root=new GameObject("Environmental props");
                    root.SetActive(false);
                    propRoots.Add(item.cell,root);
                    root.transform.SetParent(grid[item.cell.x,item.cell.y].transform,false);
                    if(!Application.isPlaying) root.hideFlags=HideFlags.HideAndDontSave;
                }
                var go=variants.Create(item.asset,item.variant,root.transform);
                var t=go.transform;
                t.SetPositionAndRotation(item.position,item.rotation*t.localRotation);
                t.localScale=Vector3.Scale(t.localScale,item.asset.scale)*item.scale;
                go.SetActive(true);
                props.Add(new WorldProp($"{item.cell.x}:{item.cell.y}:{item.index}",item.asset,item.cell,item.variant,go));
            }
            foreach(var root in propRoots.Values) root.SetActive(true);
        }
        catch {ClearProps();throw;}
    }
}
