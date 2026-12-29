using NUnit.Framework;
using UnityEngine;
using System.Reflection;

public class LiquidPhysicsTests
{
    private Liquid water;
    private LiquidComponent pool;
    private LiquidRegion region;
    private LiquidInteractionComponent item;
    private Rigidbody body;
    private int entries, exits;

    private static void Call(object target,string method,params object[] args) =>
        target.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(target,args);

    private void Step()
    {
        Physics.SyncTransforms();
        Call(item,"Step",0.02f);
    }

    private LiquidRegion Zone(LiquidComponent owner)
    {
        var r=new GameObject("Sensor").AddComponent<LiquidRegion>();
        r.transform.SetParent(owner.transform,false);
        r.RegionCollider.size=Vector3.one*10;
        Call(r,"OnEnable");
        return r;
    }

    [SetUp]
    public void Setup()
    {
        water=ScriptableObject.CreateInstance<Liquid>();
        pool=new GameObject("Pool").AddComponent<LiquidComponent>();
        pool.liquid=water;
        pool.transform.position=new Vector3(154,200,-500);
        region=Zone(pool);
        var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.transform.position=pool.transform.position;
        body=g.AddComponent<Rigidbody>();
        item=g.AddComponent<LiquidInteractionComponent>();
        Call(item,"OnEnable");
        item.SetMass(1000);
        item.SetVolume(1);
        entries=exits=0;
        item.EnteredLiquid+=()=>entries++;
        item.ExitedLiquid+=()=>exits++;
    }

    [TearDown]
    public void Cleanup()
    {
        foreach(var r in pool.GetComponentsInChildren<LiquidRegion>()) Call(r,"OnDisable");
        Object.DestroyImmediate(item.gameObject);
        Object.DestroyImmediate(pool.gameObject);
        Object.DestroyImmediate(water);
    }

    [Test]
    public void MassVolumeAndHalfSphere()
    {
        item.transform.position+=Vector3.up*5;
        Step();
        Assert.AreEqual(0.5f,item.CachedSubmersionFraction,0.001f);
        Assert.AreEqual(0.1875f,item.transform.position.y-item.FloatApplicationPoint.y,0.001f);
        Assert.AreEqual(500*Physics.gravity.magnitude,item.FloatEffectValue,0.1f);
        item.SetExternalMass(400);
        item.SetSelfMass(false);
        item.SetCenterOfMass(Vector3.right*0.1f);
        Assert.AreEqual(400,body.mass);
        Assert.AreEqual(0.1f,body.centerOfMass.x,0.001f);
        item.SetSelfMass(true);
        Assert.AreEqual(1000,body.mass);
        item.SetVolume(2);
        Assert.AreEqual(500,item.ObjectDensity);
        item.floatEffectValueModifier=-1e6f;
        Step();
        Assert.Zero(item.FloatEffectValue);
        item.SetVolume(0);
        item.floatEffectValueModifier=100;
        Step();
        Assert.Zero(item.FloatEffectValue);
        Assert.IsTrue(float.IsFinite(item.ObjectDensity));
    }

    [Test]
    public void CompoundAndOverlappingSensorsCountOnce()
    {
        var second=Zone(pool);
        var extra=item.gameObject.AddComponent<BoxCollider>();
        item.InvalidateGeometry();
        Step();
        Assert.AreEqual(2,item.ContactCount(region));
        Assert.AreEqual(1,entries);
        Assert.AreEqual(1000*Physics.gravity.magnitude,item.FloatEffectValue,0.1f);
        extra.enabled=false;
        region.RegionCollider.enabled=false;
        Step();
        Assert.AreEqual(1,item.ContactCount(second));
        Assert.AreEqual(0,exits);
        item.CanInteract=false;
        Step();
        Assert.IsTrue(item.InLiquid);
        Assert.Zero(item.FloatEffectValue);
        second.enabled=false;
        Call(second,"OnDisable");
        Step();
        Step();
        Assert.AreEqual(1,exits);
        Assert.IsFalse(item.InLiquid);
    }

    [TestCase(2f,0f)]
    [TestCase(0f,0.5f)]
    [TestCase(100000f,1000f)]
    public void ResistanceCannotReverseRelativeVelocity(float linear,float quadratic)
    {
        region.HasSurface=false;
        region.FlowVelocity=Vector3.one;
        water.linearResistance=linear;
        water.quadraticResistance=quadratic;
        body.linearVelocity=new Vector3(5,1,1);
        Step();
        float after=4+item.Resistance.x*0.02f/item.EffectiveMass;
        Assert.AreEqual(4/(1+(linear+4*quadratic)*0.02f),after,0.00001f);
        Assert.GreaterOrEqual(after,0);
        Assert.IsTrue(float.IsNaN(region.SurfaceHeight));
    }

    [Test]
    public void NestedRegionsAndDistinctDensityAndDrag()
    {
        var other=ScriptableObject.CreateInstance<Liquid>();
        try
        {
            var owner=new GameObject("Nested").AddComponent<LiquidComponent>();
            owner.transform.SetParent(pool.transform,false);
            owner.liquid=other;
            other.density=800;
            other.linearResistance=0;
            other.quadraticResistance=10;
            var nested=Zone(owner);
            nested.FlowVelocity=Vector3.right;
            pool.RefreshRegions();
            Assert.AreEqual(1,pool.Regions.Count);
            Assert.AreSame(owner,nested.Owner);
            Step();
            Assert.AreSame(water,item.CurrentLiquid);
            Assert.AreSame(other,item.HighestDragLiquid);
            Assert.AreEqual(1000*Physics.gravity.magnitude,item.FloatEffectValue,0.1f);
            owner.RemoveRegion(nested);
            Step();
            Assert.AreSame(water,item.HighestDragLiquid);
            item.transform.position+=Vector3.up*20;
            Step();
            Assert.AreEqual(1,exits);
        }
        finally { Object.DestroyImmediate(other); }
    }

    private LiquidSurface AddSurface()
    {
        Physics.SyncTransforms();
        var surface=region.gameObject.AddComponent<LiquidSurface>();
        surface.ResolutionX=41;
        surface.ResolutionZ=21;
        surface.InteractionRadius=.2f;
        Call(surface,"OnEnable");
        return surface;
    }

    [Test]
    public void DynamicWaveTravelsSymmetricallyAndSleeps()
    {
        var surface=AddSurface();
        Vector3 origin=region.Bounds.center;
        surface.AddImpulse(origin,2);
        for (int i=0;i<5;i++) Call(surface,"FixedUpdate");
        float right=surface.DisplacementAt(origin+Vector3.right*.5f);
        Assert.Greater(right,0);
        Assert.AreEqual(right,surface.DisplacementAt(origin-Vector3.right*.5f),1e-5);
        Assert.Zero(surface.DisplacementAt(origin+Vector3.forward*5));
        water.waveDamping=3;
        surface.SleepThreshold=.005f;
        for (int i=0;i<1000 && !surface.IsSleeping;i++) Call(surface,"FixedUpdate");
        Assert.IsTrue(surface.IsSleeping);
        Assert.Zero(surface.DisplacementAt(origin));
    }

    [Test]
    public void MovingBodyDisturbsWaterAndCrestLiftsBodyAboveTrigger()
    {
        var surface=AddSurface();
        var level=pool.transform.position+Vector3.up*5;
        item.transform.position=level;
        body.linearVelocity=Vector3.up*2;
        Step();
        Assert.IsFalse(surface.IsSleeping);
        Call(surface,"FixedUpdate");
        Assert.Less(region.SurfaceHeightAt(level),level.y);
        body.linearVelocity=Vector3.zero;
        float initial=item.FloatEffectValue;
        Step();
        Assert.Less(item.FloatEffectValue,initial);
        surface.AddImpulse(level,12);
        Call(surface,"FixedUpdate");
        item.transform.position=level+Vector3.up*.55f;
        Step();
        Assert.Greater(item.FloatEffectValue,0);
        Assert.IsTrue(item.InLiquid);
        surface.EnableDynamicSurface=false;
        Step();
        Assert.IsFalse(item.InLiquid);
        Assert.Zero(item.FloatEffectValue);
    }

    [Test]
    public void RotatedGridUsesMetresAndBilinearInterpolation()
    {
        region.transform.rotation=Quaternion.Euler(0,90,0);
        var surface=AddSurface();
        var wave=region.Bounds.center+Vector3.right;
        surface.AddImpulse(wave,4);
        Call(surface,"FixedUpdate");
        float crest=surface.DisplacementAt(wave);
        Assert.Greater(crest,0);
        Assert.AreEqual(crest*.5f,surface.DisplacementAt(wave+Vector3.right*.25f),.0001f);
        Assert.Zero(surface.DisplacementAt(wave+Vector3.right*.5f));
        Assert.Zero(surface.DisplacementAt(region.Bounds.center));
    }

    [Test]
    public void ExtremeRatesRemainBoundedAndResizeClearsState()
    {
        var surface=AddSurface();
        var origin=region.Bounds.center;
        surface.Propagation=float.MaxValue;
        surface.MaxDisplacement=.08f;
        surface.BoundaryMode=LiquidBoundaryMode.Reflecting;
        Call(surface,"FixedUpdate");
        surface.AddImpulse(origin,float.MaxValue);
        Assert.IsFalse(surface.IsSleeping);
        for(int i=0;i<30;i++)
        {
            Call(surface,"FixedUpdate");
            float y=surface.DisplacementAt(origin);
            Assert.IsTrue(float.IsFinite(y));
            Assert.LessOrEqual(Mathf.Abs(y),.08f);
        }
        surface.ResolutionZ=12;
        Call(surface,"FixedUpdate");
        Assert.IsTrue(surface.IsSleeping);
        Assert.Zero(surface.DisplacementAt(origin));
        region.HasSurface=false;
        Assert.IsNull(region.DynamicSurface);
    }

    [TestCase(.7f,true,false)]
    [TestCase(-.7f,true,true)]
    [TestCase(1.3f,false,false)]
    [TestCase(-1.3f,false,true)]
    public void WakeRespectsSurfaceDistanceAndPhysicalContact(float offset,bool wake,bool wet)
    {
        var surface=AddSurface();
        surface.WakeDistance=.6f;
        item.transform.position=pool.transform.position+Vector3.up*(5+offset);
        body.linearVelocity=Vector3.right*3;
        Step();
        Assert.AreEqual(wet,item.InLiquid);
        Assert.AreEqual(wet?1:0,entries);
        if (!wet)
        {
            Assert.Zero(item.FloatEffectValue);
            Assert.AreEqual(Vector3.zero,item.Resistance);
        }
        Call(surface,"FixedUpdate");
        Assert.AreEqual(!wake,surface.IsSleeping);
        if (wake)
        {
            Assert.Greater(surface.DisplacementAt(item.transform.position+Vector3.right*.25f),0);
            Assert.Less(surface.DisplacementAt(item.transform.position-Vector3.right*.25f),0);
        }
    }

    [Test]
    public void NoDryWakeWhenStillOrDisabled()
    {
        var surface=AddSurface();
        item.transform.position=pool.transform.position+Vector3.up*5.7f;
        Step();
        Assert.IsTrue(surface.IsSleeping);
        surface.WakeDistance=0;
        body.linearVelocity=Vector3.right*3;
        Step();
        Assert.IsTrue(surface.IsSleeping);
        surface.WakeDistance=1;
        item.CanInteract=false;
        Step();
        Assert.IsTrue(surface.IsSleeping);
    }
}
