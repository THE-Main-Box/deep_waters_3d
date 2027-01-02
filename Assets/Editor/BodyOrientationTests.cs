using NUnit.Framework;
using UnityEngine;

public class BodyOrientationTests
{
    [Test] public void VisualAxesAndReturn()
    {
        var root=new GameObject("Controller");
        try
        {
            var body=root.AddComponent<SwimBodyOrientation>();
            var pivot=new GameObject("Visual").transform;
            pivot.SetParent(root.transform);
            Assert.True(body.ValidPivot(pivot));
            Assert.False(body.ValidPivot(root.transform));
            pivot.gameObject.AddComponent<Camera>();
            Assert.False(body.ValidPivot(pivot));
            var parent=Quaternion.Euler(0,72,0);
            var rest=Quaternion.Euler(0,10,0);
            var q=rest;
            foreach(var direction in new[]{Vector3.right,Vector3.down,Vector3.up,Vector3.one,Vector3.back})
            {
                q=body.Next(q,rest,parent,direction,1);
                Assert.Greater(Vector3.Dot(parent*q*Vector3.up,direction.normalized),.999f);
            }
            var idle=body.Next(q,rest,parent,Vector3.zero,.1f);
            Assert.LessOrEqual(Quaternion.Angle(q,idle),15.01f);
            Assert.Less(Quaternion.Angle(rest,body.Next(idle,rest,parent,Vector3.one*.01f,2)),.01f);
            Assert.AreEqual(Quaternion.identity,root.transform.rotation);
        }
        finally{Object.DestroyImmediate(root);}
    }
}
