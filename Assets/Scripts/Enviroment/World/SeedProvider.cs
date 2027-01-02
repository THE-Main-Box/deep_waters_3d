using System.Globalization;

/// <summary>Stable UTF-16 hashing and coordinate mixing. No shared random state.</summary>
public static class SeedProvider
{
    public static uint Parse(string text)
    {
        if(long.TryParse(text,NumberStyles.Integer,CultureInfo.InvariantCulture,out long number))
            return Mix(unchecked((uint)number),unchecked((uint)(number>>32)));
        uint value=2166136261;
        foreach(char c in text??string.Empty) value=unchecked((value^c)*16777619);
        return value;
    }

    public static uint Derive(uint seed,string system,int x=0,int z=0,int layer=0)
        =>Coordinate(Mix(Mix(seed,Parse(system)),unchecked((uint)layer)),x,z);

    public static uint Coordinate(uint seed,int x,int z)
        =>Mix(Mix(seed,unchecked((uint)x)),unchecked((uint)z));

    static uint Mix(uint a,uint b)
    {
        unchecked
        {
            uint v=a*0x9e3779b1u+b+0x85ebca6bu;
            v=(v^(v>>16))*0x7feb352du;
            v=(v^(v>>15))*0x846ca68bu;
            return v^(v>>16);
        }
    }
}
