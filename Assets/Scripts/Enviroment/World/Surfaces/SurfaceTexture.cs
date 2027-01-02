using System;
using UnityEngine;

public enum SurfacePattern { Sand, Rock, Sediment }

/// <summary>Periodic colour texture for reusable TerrainLayer and ordinary mesh assets.</summary>
[Serializable]
public sealed class SurfaceTexture
{
    public SurfacePattern pattern;
    public string seed="Coast";
    [Range(32,2048)] public int resolution=256;
    public Color dark=new(.46f,.35f,.24f),light=new(.94f,.82f,.61f);
    [Range(1,64)] public int frequency=7;
    [Range(.1f,5)] public float contrast=1.4f;
    [Range(0,1)] public float intensity=.85f;

    public Texture2D Generate()
    {
        int n=resolution;
        if(n<32 || n>2048 || !Mathf.IsPowerOfTwo(n)) throw new ArgumentException("Use a power of two from 32 to 2048.");
        uint key=SeedProvider.Derive(SeedProvider.Parse(seed),"texture",layer:(int)pattern);
        var pixels=new Color32[n*n];
        for(int j=0;j<n;j++)
        for(int i=0;i<n;i++)
        {
            float u=(i+.5f)/n,v=(j+.5f)/n;
            pixels[j*n+i]=Color.Lerp(dark,light,Sample(key,u,v));
        }
        var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){name=pattern.ToString(),wrapMode=TextureWrapMode.Repeat};
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    public float Sample(uint key,float u,float v)
    {
        int f=Mathf.Clamp(frequency,1,64);
        float Noise(int scale)=>WorldNoise.Value(SeedProvider.Coordinate(key,scale,0),u*f*scale,v*f*scale,f*scale);
        float low=Noise(1),mid=Noise(3),fine=Noise(11);
        float signal=pattern switch {
            SurfacePattern.Sand=>.22f*low+.24f*mid+.54f*fine,
            SurfacePattern.Rock=>.54f*low+.28f*mid+.18f*fine-.45f*Mathf.Exp(-14*Mathf.Abs(low+.25f*mid)),
            _=>.58f*low+.18f*fine+.24f*Mathf.Sin(2*Mathf.PI*(v*f+.32f*low+.12f*mid))
        };
        return Mathf.Clamp01(.5f+.5f*signal*contrast*intensity);
    }
}
