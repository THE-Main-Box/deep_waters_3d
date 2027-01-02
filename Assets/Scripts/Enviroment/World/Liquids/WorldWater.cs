using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class WorldGenerator
{
    public sealed class WaterBox
    {
        public Bounds bounds;
        public WaterVolume settings;
        public bool surface;
        public float reference;
    }

    public List<WaterBox> WaterBoxes()
    {
        var boxes=new List<WaterBox>();
        for(int z=0;z<Dimensions.y;z++)
        for(int x=0;x<Dimensions.x;x++)
        foreach(var v in Water(new(x,z)))
        {
            if(v==null || v.Problem()!=null) throw new InvalidOperationException($"Invalid water at {x},{z}: {v?.Problem()}");
            var r=v.footprint;
            var b=new Bounds();
            b.SetMinMax(new((x+r.xMin)*TileSize.x,v.levels.x,(z+r.yMin)*TileSize.z),
                        new((x+r.xMax)*TileSize.x,v.levels.y,(z+r.yMax)*TileSize.z));
            foreach(var item in boxes)
            {
                var overlap=Vector3.Min(item.bounds.max,b.max)-Vector3.Max(item.bounds.min,b.min);
                if(overlap.x>0 && overlap.y>0 && overlap.z>0)
                    throw new InvalidOperationException($"Overlapping liquid volumes at {x},{z}.");
            }
            boxes.Add(new WaterBox{bounds=b,settings=v,surface=v.freeSurface,reference=profile.seaLevel});
        }
        // Split a lower top along the footprint of any upper volume. Covered parts
        // stay physical and optical but cannot render or simulate an internal surface.
        for(int i=0;i<boxes.Count;i++)
        {
            var box=boxes[i];
            if(!box.surface) continue;
            var a=box.bounds.min;var b=box.bounds.max;
            for(int j=0;j<boxes.Count;j++)
            {
                var upper=boxes[j].bounds;
                if(upper.min.y!=b.y) continue;
                var lo=Vector3.Max(a,upper.min);var hi=Vector3.Min(b,upper.max);
                if(hi.x<=lo.x || hi.z<=lo.z) continue;
                void Add(float x0,float x1,float z0,float z1)
                {
                    if(x1<=x0 || z1<=z0) return;
                    var bounds=new Bounds();
                    bounds.SetMinMax(new(x0,a.y,z0),new(x1,b.y,z1));
                    boxes.Add(new WaterBox{bounds=bounds,settings=box.settings,surface=true,reference=box.reference});
                }
                Add(a.x,lo.x,a.z,b.z);Add(hi.x,b.x,a.z,b.z);
                Add(lo.x,hi.x,a.z,lo.z);Add(lo.x,hi.x,hi.z,b.z);
                box.bounds.SetMinMax(new(lo.x,a.y,lo.z),new(hi.x,b.y,hi.z));
                box.surface=false;
                break;
            }
        }
        // Merge identical rectangular neighbours to minimize collider and camera slots.
        foreach(int axis in new[]{0,2})
        for(int i=0;i<boxes.Count;i++)
        {
            var a=boxes[i];
            for(int j=i+1;j<boxes.Count;j++)
            {
                var b=boxes[j];
                var s=a.settings;var t=b.settings;
                if(a.surface!=b.surface || s.liquid!=t.liquid || s.visualOverride!=t.visualOverride ||
                   s.flow!=t.flow || s.dynamicSurface!=t.dynamicSurface || s.renderSurface!=t.renderSurface ||
                   s.resolution!=t.resolution || s.blendWidth!=t.blendWidth) continue;
                int cross=2-axis;
                if(a.bounds.min.y!=b.bounds.min.y || a.bounds.max.y!=b.bounds.max.y ||
                   a.bounds.min[cross]!=b.bounds.min[cross] || a.bounds.max[cross]!=b.bounds.max[cross] ||
                   a.bounds.max[axis]!=b.bounds.min[axis]) continue;
                a.bounds.Encapsulate(b.bounds);
                boxes.RemoveAt(j--);
            }
        }
        return boxes;
    }
}

public sealed partial class WorldLoader
{
    readonly List<LiquidRegion> water=new();
    public IReadOnlyList<LiquidRegion> Regions=>water;

    void LoadWater(WorldGenerator source,Vector3 origin,Scene scene)
    {
        var boxes=source.WaterBoxes();
        foreach(var box in boxes)
        {
            var settings=box.settings;
            var go=new GameObject("World water");
            go.SetActive(false);
            SceneManager.MoveGameObjectToScene(go,scene);
            if(!Application.isPlaying) go.hideFlags=HideFlags.HideAndDontSave;
            go.transform.position=origin+box.bounds.center;
            var region=go.AddComponent<LiquidRegion>();
            water.Add(region);
            var physics=go.AddComponent<LiquidComponent>();
            physics.liquid=settings.liquid;
            region.RegionCollider.size=box.bounds.size;
            region.RegionCollider.isTrigger=true;
            region.HasSurface=box.surface;
            region.FlowVelocity=settings.flow;
            var renderer=go.AddComponent<LiquidRenderer>();
            renderer.resolution=settings.resolution;
            renderer.renderSurface=settings.renderSurface && box.surface;
            renderer.referenceHeight=origin.y+box.reference;
            renderer.visualOverride=settings.visualOverride;
            if(box.surface && settings.dynamicSurface)
            {
                var surface=go.AddComponent<LiquidSurface>();
                surface.ResolutionX=surface.ResolutionZ=settings.resolution;
            }
            go.SetActive(true);
        }
        for(int i=0;i<boxes.Count;i++)
        for(int j=0;j<boxes.Count;j++)
        {
            if(i==j) continue;
            var a=boxes[i];var b=boxes[j];
            float width=Mathf.Min(a.settings.blendWidth,b.settings.blendWidth);
            if(width<=0 || !a.bounds.Intersects(b.bounds)) continue;
            var overlap=Vector3.Min(a.bounds.max,b.bounds.max)-Vector3.Max(a.bounds.min,b.bounds.min);
            if(overlap.y<=0 || overlap.x<=0 && overlap.z<=0) continue;
            var neighbor=b.bounds;
            neighbor.center+=origin;
            water[i].AddOpticalNeighbor(neighbor,b.settings.visualOverride?b.settings.visualOverride:b.settings.liquid,width);
        }
    }

    void ClearWater()
    {
        foreach(var region in water)
            if(region) {region.gameObject.SetActive(false);Release(region.gameObject);}
        water.Clear();
    }
}
