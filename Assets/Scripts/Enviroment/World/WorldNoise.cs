using System;
using UnityEngine;

internal static class WorldNoise
{
    // An integer lattice period wraps both sides of a repeating texture.
    public static float Value(uint seed,double x,double z,int period=0)
    {
        int i=(int)Math.Floor(x),j=(int)Math.Floor(z);
        float u=Mathf.SmoothStep(0,1,(float)(x-i)),v=Mathf.SmoothStep(0,1,(float)(z-j));
        float At(int a,int b)
        {
            if(period>0){a=(a%period+period)%period;b=(b%period+period)%period;}
            return (SeedProvider.Coordinate(seed,a,b)>>8)*(2f/16777215f)-1;
        }
        return Mathf.Lerp(Mathf.Lerp(At(i,j),At(i+1,j),u),
            Mathf.Lerp(At(i,j+1),At(i+1,j+1),u),v);
    }
}
