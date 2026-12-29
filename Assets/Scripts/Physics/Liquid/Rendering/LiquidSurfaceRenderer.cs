using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Atlas de alturas da câmera. Apenas grids visíveis alterados são copiados.</summary>
internal sealed class LiquidSurfaceRenderer
{
    private readonly LiquidSurface[] previous;
    private readonly int[] revisions;
    private readonly Vector4[] rects;
    private Texture2D atlas;
    private float[] pixels;

    internal LiquidSurfaceRenderer(int capacity)
    {
        previous=new LiquidSurface[capacity];
        revisions=new int[capacity];
        rects=new Vector4[capacity];
    }

    internal void Release()
    {
        CoreUtils.Destroy(atlas);
        atlas=null;
        pixels=null;
        Array.Clear(previous,0,previous.Length);
    }

    internal void Bind(Material material,LiquidSurface[] surfaces,int count)
    {
        int width=0,height=0;
        for(int i=0;i<count;i++)
        {
            var s=surfaces[i];
            if (!s) continue;
            width=Math.Max(width,s.Width);
            height+=s.Rows;
        }
        CoreUtils.SetKeyword(material,"LIQUID_DYNAMIC",height>0);
        if (height==0) return;
        bool resize=!atlas || atlas.width<width || atlas.height<height;
        if (resize)
        {
            Release();
            atlas=new Texture2D(width,height,TextureFormat.RFloat,false,true)
            {
                name="Liquid heights", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear,
                hideFlags=HideFlags.HideAndDontSave
            };
            pixels=new float[width*height];
        }
        Array.Clear(previous,count,previous.Length-count);
        int row=0;
        bool changed=false;
        for (int i=0;i<count;i++)
        {
            var s=surfaces[i];
            if (!s) { rects[i]=Vector4.zero; previous[i]=null; continue; }
            var rect=new Vector4(.5f/atlas.width,(row+.5f)/atlas.height,
                (s.Width-1f)/atlas.width,(s.Rows-1f)/atlas.height);
            if (previous[i]!=s || revisions[i]!=s.Revision || rects[i]!=rect)
            {
                for (int z=0;z<s.Rows;z++)
                    Array.Copy(s.Heights,z*s.Width,pixels,(row+z)*atlas.width,s.Width);
                changed=true;
                previous[i]=s;
                revisions[i]=s.Revision;
                rects[i]=rect;
            }
            row+=s.Rows;
        }
        if (changed)
        {
            atlas.SetPixelData(pixels,0);
            atlas.Apply(false,false);
        }
        material.SetTexture("_LiquidHeights",atlas);
        material.SetVectorArray("_HeightRect",rects);
        material.SetVector("_HeightTexel",new Vector4(1f/atlas.width,1f/atlas.height,0,0));
    }
}
