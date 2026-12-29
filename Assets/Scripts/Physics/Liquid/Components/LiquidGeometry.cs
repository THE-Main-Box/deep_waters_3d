using UnityEngine;

/// <summary>Caixa orientada ou cápsula (esfera se a haste tiver comprimento zero).</summary>
internal struct LiquidGeometry
{
    internal Collider Source;
    internal Vector3 Center, Half;
    internal Quaternion Rotation, Inverse;
    internal float Radius, Stem;
    internal bool Round;
    internal Vector3 Low, High;
    internal Bounds Bounds;

    internal static LiquidGeometry Read(Collider c)
    {
        var t=c.transform;
        var b=c.bounds;
        var s=t.lossyScale;
        s=new Vector3(Mathf.Abs(s.x),Mathf.Abs(s.y),Mathf.Abs(s.z));
        var g=new LiquidGeometry { Source=c, Center=b.center, Bounds=b, Rotation=t.rotation };
        if (c is BoxCollider box) g.Half=Vector3.Scale(box.size,s)*0.5f;
        else if (c is SphereCollider sphere)
        {
            g.Round=true;
            g.Radius=sphere.radius*Mathf.Max(s.x,Mathf.Max(s.y,s.z));
        }
        else if (c is CapsuleCollider || c is CharacterController)
        {
            var capsule=c as CapsuleCollider;
            var controller=c as CharacterController;
            int i=capsule ? capsule.direction : 1;
            float height=capsule ? capsule.height : controller.height;
            float radius=capsule ? capsule.radius : controller.radius;
            g.Round=true;
            g.Radius=radius*Mathf.Max(s[(i+1)%3],s[(i+2)%3]);
            g.Stem=Mathf.Max(0,height*s[i]*0.5f-g.Radius);
            if (i!=1) g.Rotation*=Quaternion.FromToRotation(Vector3.up,i==0 ? Vector3.right : Vector3.forward);
        }
        else { g.Rotation=Quaternion.identity; g.Half=b.extents; }
        g.Inverse=Quaternion.Inverse(g.Rotation);
        var up=g.Inverse*Vector3.up;
        Vector3 top;
        if (g.Round)
        {
            g.Half=new Vector3(g.Radius,g.Radius+g.Stem,g.Radius);
            top=Vector3.up*g.Radius+g.Rotation*Vector3.up*(g.Stem*Mathf.Sign(up.y));
        }
        else
        {
            for (int i=0;i<3;i++) up[i]=Mathf.Sign(up[i])*g.Half[i];
            top=g.Rotation*up;
        }
        g.Low=g.Center-top;
        g.High=g.Center+top;
        return g;
    }

    internal bool Contains(Vector3 point)
    {
        var p=Inverse*(point-Center);
        if (!Round) return Mathf.Abs(p.x)<=Half.x && Mathf.Abs(p.y)<=Half.y && Mathf.Abs(p.z)<=Half.z;
        p.y-=Mathf.Clamp(p.y,-Stem,Stem);
        return p.sqrMagnitude<=Radius*Radius;
    }

    // Integral of pi*(r²-y²) and its first moment between the bottom and top planes.
    internal float SphereSlice(Bounds water, out Vector3 centroid)
    {
        float r=Radius;
        float a=Mathf.Clamp(water.min.y-Center.y,-r,r), b=Mathf.Clamp(water.max.y-Center.y,-r,r);
        float v=(b-a)*(r*r-(b*b+a*b+a*a)/3f);
        float moment=(b*b-a*a)*(r*r*0.5f-(b*b+a*a)*0.25f);
        centroid=Center+Vector3.up*(v>0 ? moment/v : 0);
        return v>0 ? Mathf.Clamp01(0.75f*v/(r*r*r)) : 0;
    }
}
