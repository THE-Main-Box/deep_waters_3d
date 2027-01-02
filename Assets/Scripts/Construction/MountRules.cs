using UnityEngine;

[System.Serializable]
public class MountRules
{
    [HideInInspector] public string parent;
    [Tooltip("Local metres per axis. Zero disables snapping on that axis.")]
    public Vector3 grid;
    public bool customGrid, clampX, clampY, clampZ, lockX, lockY, lockZ;
    public Vector3 minimum=-Vector3.one, maximum=Vector3.one;
    [Min(0)] public float angleStep;
    public Vector3 mountingPoint;
    public float offset;
    public bool alignToSurface,lockToSurface;
    [HideInInspector] public Vector3 surfacePoint,surfaceNormal;
    [HideInInspector] public string support;
    public bool floors=true,walls=true,ceilings=true;
    public bool Accept(Vector3 normal)=>normal.y>.7f?floors:normal.y<-.7f?ceilings:walls;

    public Vector3 Resolve(Vector3 old,Vector3 point,float fallback)
    {
        for(int i=0;i<3;i++)
        {
            float step=customGrid?grid[i]:fallback;
            if(step>0) point[i]=Mathf.Round(point[i]/step)*step;
            if(i==0?clampX:i==1?clampY:clampZ)
                point[i]=Mathf.Clamp(point[i],minimum[i],Mathf.Max(minimum[i],maximum[i]));
            if(i==0?lockX:i==1?lockY:lockZ) point[i]=old[i];
        }
        return point;
    }
}
