using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Calcula uma única resultante por corpo. Rigidbody recebe forças e MovementComponent recebe acelerações.</summary>
[DisallowMultipleComponent]
public sealed class LiquidInteractionComponent : MonoBehaviour, ILiquidInteractable
{
    [SerializeField, Tooltip("Autorizar efeitos sem perder os contatos.")] private bool canInteract=true;
    [Header("Massa e deslocamento")]
    [SerializeField, Tooltip("Selecionar a massa própria.")] private bool selfMass=true;
    [SerializeField, Min(0.001f), Tooltip("Massa própria em kg.")] private float mass=80;
    [SerializeField, Min(0.001f), Tooltip("Massa externa total em kg.")] private float externalMass=80;
    [SerializeField, Min(0), Tooltip("Volume deslocado em m³ quando completamente submerso.")] private float volume=0.08f;
    [SerializeField, Tooltip("Centro de massa local em metros, sem escala.")] private Vector3 centerOfMass;
    [Header("Forças")]
    [Min(0),Tooltip("Liquid linear drag multiplier. Zero disables flow resistance.")] public float waterDrag=1;
    [Tooltip("Ajuste aditivo do empuxo em N.")] public float floatEffectValueModifier;
    [Min(0), Tooltip("Amortecimento angular adicional em 1/s.")] public float underwaterAngularDamping=2;
    [Tooltip("Limites, extremos, centros e forças.")] public bool showGizmos;

    private Rigidbody body;
    private MovementComponent movement;
    private CharacterController controller;
    private readonly List<Collider> colliders=new();
    private readonly List<LiquidGeometry> shapes=new();
    private static readonly Vector3[] unitSamples=BuildSamples();
    private static Vector3[] BuildSamples()
    {
        // Paired strata stagger vertical samples without a directional bias.
        const int steps=8;
        var points=new Vector3[steps*steps*steps];
        int index=0;
        for (int x=0;x<steps;x++)
        for (int z=0;z<steps;z++)
        for (int y=0;y<steps;y++)
        {
            float jitter=((x*3+z*4)%8-3.5f)/8f;
            points[index++]=new Vector3(x+0.5f,y+0.5f+jitter,z+0.5f)*(2f/steps)-Vector3.one;
        }
        return points;
    }
    private readonly List<Zone> zones=new();
    private readonly Dictionary<LiquidRegion,int> contacts=new();
    private LiquidRegion wakeRegion;
    private Vector3 wakePosition;
    private float wakeInfluence;
    private bool geometryDirty=true, physicsMassDataDirty=true, densityDirty=true;
    private float appliedMass, previousVolume;
    private Vector3 appliedCenter;
    private struct Zone
    {
        public LiquidRegion Region;
        public Liquid Liquid;
        public LiquidGeometry Shape;
        public LiquidSurface Surface;
        public bool Contains(Vector3 point)
        {
            if (ReferenceEquals(Surface,null)) return Shape.Contains(point);
            var p=Shape.Inverse*(point-Shape.Center);
            return Mathf.Abs(p.x)<=Shape.Half.x && Mathf.Abs(p.z)<=Shape.Half.z &&
                p.y>=-Shape.Half.y && p.y<=Shape.Half.y+Surface.Sample(point);
        }
        public float Density, Rate;
        public Vector3 Flow;
    }

    public bool CanInteract { get=>canInteract; set=>canInteract=value; }
    public bool InLiquid { get; private set; }
    public bool EffectsActive => isActiveAndEnabled && canInteract && CurrentRegion && CurrentRegion.isActiveAndEnabled &&
        CurrentRegion.Available && CurrentRegion.CanInteract && CurrentRegion.Owner.canInteract && CachedSubmersionFraction>0;
    public float EffectiveMass => ValidMass(selfMass ? mass : externalMass);
    public float Volume => Liquid.NonNegative(volume);
    public float ObjectDensity { get; private set; }
    public Vector3 CenterOfMass => body ? body.worldCenterOfMass : transform.position+transform.rotation*centerOfMass;
    public Vector3 Velocity => body ? body.linearVelocity : movement ? movement.Velocity : Vector3.zero;
    public Liquid CurrentLiquid => CurrentRegion && CurrentRegion.Owner ? CurrentRegion.Owner.liquid : null;
    public LiquidRegion CurrentRegion { get; private set; }
    public Liquid HighestDragLiquid { get; private set; }
    public Vector3 LowestPoint { get; private set; }
    public Vector3 HighestPoint { get; private set; }
    public float LowestY => LowestPoint.y;
    public float HighestY => HighestPoint.y;
    public float CachedSubmersionFraction { get; private set; }
    public float SubmergedVolume => Volume*CachedSubmersionFraction;
    public Vector3 FloatApplicationPoint { get; private set; }
    public Vector3 BuoyancyForce { get; private set; }
    public float FloatEffectValue => BuoyancyForce.magnitude;
    public Vector3 Resistance { get; private set; }
    public event Action EnteredLiquid;
    public event Action ExitedLiquid;
    public event Action UpdatedInLiquid;

    private static float ValidMass(float x) => float.IsFinite(x) ? Mathf.Max(0.001f,x) : 1;
    private void OnValidate()
    {
        mass=ValidMass(mass);
        externalMass=ValidMass(externalMass);
        volume=Volume;
        centerOfMass=Liquid.Finite(centerOfMass);
        underwaterAngularDamping=Liquid.NonNegative(underwaterAngularDamping);
        if (!float.IsFinite(floatEffectValueModifier)) floatEffectValueModifier=0;
    }

    /// <summary>Altera a reserva própria em kg.</summary>
    public void SetMass(float value) { mass=ValidMass(value); SyncMass(); }
    /// <summary>Informa a massa externa em kg sem editar a própria.</summary>
    public void SetExternalMass(float value) { externalMass=ValidMass(value); SyncMass(); }
    /// <summary>Seleciona a fonte de massa ativa.</summary>
    public void SetSelfMass(bool value) { selfMass=value; SyncMass(); }
    /// <summary>Define deslocamento em m³. Zero desliga o empuxo.</summary>
    public void SetVolume(float value) { volume=Liquid.NonNegative(value); SyncMass(); }
    /// <summary>Centro local em metros.</summary>
    public void SetCenterOfMass(Vector3 value) { centerOfMass=Liquid.Finite(value); SyncMass(); }
    /// <summary>Solicita nova coleta de colliders no próximo passo.</summary>
    public void InvalidateGeometry() => geometryDirty=true;

    private void SyncMass()
    {
        float m=EffectiveMass;
        physicsMassDataDirty |= m!=appliedMass || !centerOfMass.Equals(appliedCenter) || (body && body.mass!=m);
        densityDirty |= m!=appliedMass || previousVolume!=Volume;
        if (physicsMassDataDirty)
        {
            if (body)
            {
                body.mass=m;
                body.centerOfMass=centerOfMass;
                if (body.automaticInertiaTensor) body.ResetInertiaTensor();
            }
            appliedMass=m;
            appliedCenter=centerOfMass;
            physicsMassDataDirty=false;
        }
        if (densityDirty)
        {
            previousVolume=Volume;
            ObjectDensity=Volume>0 ? (float)Math.Min(float.MaxValue,(double)m/Volume) : float.MaxValue;
            densityDirty=false;
        }
    }

    private void Reset()
    {
        if (TryGetComponent<Rigidbody>(out var rb))
        {
            mass=rb.mass;
            centerOfMass=rb.centerOfMass;
        }
        else if (TryGetComponent<CharacterController>(out var cc)) centerOfMass=cc.center;
    }

    private void OnEnable()
    {
        body=GetComponent<Rigidbody>();
        movement=body ? null : GetComponent<MovementComponent>();
        controller=GetComponent<CharacterController>();
        physicsMassDataDirty=geometryDirty=true;
        SyncMass();
        if (movement) movement.BeforeIntegration+=Step;
    }
    private void OnDisable()
    {
        if (movement) movement.BeforeIntegration-=Step;
        ClearState();
    }
    private void OnTransformChildrenChanged() => InvalidateGeometry();
    private void FixedUpdate() { if (body) Step(Time.fixedDeltaTime); }
    private void Update()
    {
        if (!body && (!movement || !movement.CanMove) && InLiquid) ClearState();
    }

    /// <summary>Contabiliza um par collider/região na coleta deste passo.</summary>
    public void RegisterRegion(LiquidRegion region)
    {
        if (!region || !region.isActiveAndEnabled || !region.Available) return;
        contacts.TryGetValue(region,out int count);
        contacts[region]=count+1;
    }
    /// <summary>Retira um par sem remover os contatos dos demais colliders.</summary>
    public void RemoveRegion(LiquidRegion region)
    {
        if (!contacts.TryGetValue(region,out int count)) return;
        if (count>1) contacts[region]=count-1;
        else contacts.Remove(region);
    }
    /// <summary>Número de colliders físicos que ocupam esta região.</summary>
    public int ContactCount(LiquidRegion region) => contacts.TryGetValue(region,out int count) ? count : 0;

    private void ClearState()
    {
        contacts.Clear();
        zones.Clear();
        ResetForces();
        SetContact(false);
    }
    private void ResetForces()
    {
        HighestDragLiquid=null;
        CurrentRegion=null;
        CachedSubmersionFraction=0;
        BuoyancyForce=Resistance=Vector3.zero;
        FloatApplicationPoint=CenterOfMass;
    }
    private void SetContact(bool wet)
    {
        if (wet==InLiquid) return;
        InLiquid=wet;
        if (wet) EnteredLiquid?.Invoke();
        else ExitedLiquid?.Invoke();
    }

    private Transform displacementSource;

    /// <summary>Optional dedicated trigger shapes for displaced volume, independent of solid panels.</summary>
    public void SetDisplacementSource(Transform source)
    {
        displacementSource=source;
        InvalidateGeometry();
    }

    private void FindContacts()
    {
        if (geometryDirty)
        {
            (displacementSource?displacementSource:transform).GetComponentsInChildren(true,colliders);
            geometryDirty=false;
        }
        wakeRegion=null;
        wakeInfluence=0;
        shapes.Clear();
        LowestPoint=HighestPoint=transform.position;
        foreach (var c in colliders)
        {
            if (!c || !c.enabled || !c.gameObject.activeInHierarchy || (c.isTrigger && !displacementSource) ||
                (body ? c.attachedRigidbody!=body : c!=controller)) continue;
            var g=LiquidGeometry.Read(c);
            if (shapes.Count==0 || g.Low.y<LowestY) LowestPoint=g.Low;
            if (shapes.Count==0 || g.High.y>HighestY) HighestPoint=g.High;
            shapes.Add(g);
        }
        zones.Clear();
        contacts.Clear();
        if (shapes.Count==0) return;
        foreach (var region in LiquidRegion.Active)
        {
            if (!region || !region.Available || region.gameObject.scene!=gameObject.scene) continue;
            var sensor=region.RegionCollider;
            var bounds=sensor.bounds;
            var surface=region.DynamicSurface;
            var water=LiquidGeometry.Read(sensor);
            var zone=new Zone { Region=region,Shape=water,Surface=surface };
            if (surface) bounds.Encapsulate(bounds.max+Vector3.up*surface.Limit);
            bool wake=surface && surface.InteractionStrength>0 && canInteract && region.CanInteract &&
                region.Owner.canInteract && Volume>0;
            float reach=wake ? Liquid.NonNegative(surface.WakeDistance) : 0;
            bool occupied=false;
            for (int i=0;i<shapes.Count;i++)
            {
                var shape=shapes[i];
                // A faixa de esteira não amplia o volume físico nem registra contatos.
                if (wake && shape.Low.y<=bounds.max.y+reach &&
                    shape.High.y>=water.Bounds.max.y-surface.Limit-reach)
                {
                    var local=water.Inverse*(shape.Center-water.Center);
                    if (Mathf.Abs(local.x)<=water.Half.x && Mathf.Abs(local.z)<=water.Half.z)
                    {
                        float level=water.Bounds.max.y+surface.Sample(shape.Center);
                        float gap=Mathf.Max(0,Mathf.Max(shape.Low.y-level,level-shape.High.y));
                        float influence=gap==0 ? 1 : reach>0 ? Mathf.SmoothStep(1,0,gap/reach) : 0;
                        if (influence>wakeInfluence)
                        {
                            wakeInfluence=influence;
                            wakePosition=shape.Center;
                            wakePosition.y=level;
                            wakeRegion=region;
                        }
                    }
                }
                if (!bounds.Intersects(shape.Bounds)) continue;
                var c=shape.Source;
                bool touches;
                if (surface && shape.High.y>water.Bounds.max.y-surface.Limit)
                {
                    // O trigger não alcança as cristas. Testar o mesmo campo usado pelo empuxo.
                    touches=zone.Contains(shape.Low);
                    if (!touches)
                    {
                        foreach (var unit in unitSamples)
                        {
                            var point=shape.Center+shape.Rotation*Vector3.Scale(unit,shape.Half);
                            if ((!shape.Round || shape.Contains(point)) && zone.Contains(point))
                            { touches=true; break; }
                        }
                    }
                }
                else touches=Physics.ComputePenetration(sensor,sensor.transform.position,sensor.transform.rotation,
                    c,c.transform.position,c.transform.rotation,out _,out _);
                if (touches)
                {
                    occupied=true;
                    RegisterRegion(region);
                }
            }
            if (!occupied) continue;
            if (!region.CanInteract || !region.Owner.canInteract) continue;
            var liquid=region.Owner.liquid;
            var flow=region.FlowVelocity;
            double rate=Liquid.NonNegative(liquid.linearResistance)+
                (double)Liquid.NonNegative(liquid.quadraticResistance)*(Velocity-flow).magnitude;
            zone.Liquid=liquid;
            zone.Density=Liquid.NonNegative(liquid.density);
            zone.Flow=flow;
            zone.Rate=(float)Math.Min(rate,float.MaxValue);
            zones.Add(zone);
        }
    }

    private double total,wet,displaced,dragWeight;
    private Vector3 centroid,weightedCenter,weightedFlow;
    private float highestDensity,highestRate;

    private void Accumulate(Vector3 point,float weight,int known=-1)
    {
        int dense=-1,drag=-1;
        for (int j=0;j<zones.Count;j++)
        {
            if (known<0 && !zones[j].Contains(point)) continue;
            if (dense<0 || zones[j].Density>zones[dense].Density) dense=j;
            if (drag<0 || zones[j].Rate>zones[drag].Rate) drag=j;
        }
        if (dense<0) return;
        var a=zones[dense];
        var b=zones[drag];
        if (a.Density>highestDensity) { highestDensity=a.Density; CurrentRegion=a.Region; }
        if (b.Rate>highestRate) { highestRate=b.Rate; HighestDragLiquid=b.Liquid; }
        wet+=weight;
        centroid+=(point-centroid)*(float)(weight/wet);
        double buoy=(double)weight*a.Density;
        displaced+=buoy;
        if (buoy>0) weightedCenter+=(point-weightedCenter)*(float)(buoy/displaced);
        double dragMass=(double)weight*b.Rate;
        dragWeight+=dragMass;
        if (dragMass>0) weightedFlow+=(b.Flow-weightedFlow)*(float)(dragMass/dragWeight);
    }

    private void Measure()
    {
        total=wet=displaced=dragWeight=0;
        centroid=weightedCenter=weightedFlow=Vector3.zero;
        highestRate=highestDensity=-1;
        if (zones.Count==1 && shapes.Count==1)
        {
            var g=shapes[0];
            var water=zones[0].Shape;
            var b=water.Bounds;
            var surface=zones[0].Surface;
            if ((!surface || g.High.y<=b.max.y-surface.Limit) &&
                water.Rotation==Quaternion.identity && b.Contains(g.Bounds.min) && b.Contains(g.Bounds.max))
            {
                total=1;
                Accumulate(g.Center,1,0);
                return;
            }
            if (g.Round && g.Stem==0 && water.Rotation==Quaternion.identity &&
                b.min.x<=g.Bounds.min.x && b.max.x>=g.Bounds.max.x &&
                b.min.z<=g.Bounds.min.z && b.max.z>=g.Bounds.max.z)
            {
                total=1;
                if (surface) b.max+=Vector3.up*surface.DisplacementAt(g.Center);
                float fraction=g.SphereSlice(b,out var center);
                if (fraction>0) Accumulate(center,fraction,0);
                return;
            }
        }
        for (int i=0;i<shapes.Count;i++)
        {
            var g=shapes[i];
            float weight=g.Half.x*g.Half.y*g.Half.z;
            if (weight<=0) continue;
            foreach (var unit in unitSamples)
            {
                var point=g.Center+g.Rotation*Vector3.Scale(unit,g.Half);
                if (g.Round && !g.Contains(point)) continue;
                int k=0;
                while (k<i && !shapes[k].Contains(point)) k++;
                if (k<i) continue;
                total+=weight;
                Accumulate(point,weight);
            }
        }
    }

    // Um único acoplamento por corpo, mesmo em sensores sobrepostos.
    private void DisturbSurface(float dt)
    {
        if (!wakeRegion || !canInteract) return;
        var surface=wakeRegion.DynamicSurface;
        if (!surface) return;
        var pos=wakePosition;
        var relative=body ? body.GetPointVelocity(pos) : Velocity;
        if (ContactCount(wakeRegion)>0) relative-=wakeRegion.FlowVelocity;
        float gain=Liquid.NonNegative(surface.InteractionStrength)*dt*wakeInfluence;
        // Só o cruzamento desloca água verticalmente. A esteira horizontal alcança a vizinhança.
        float vertical=wakeInfluence==1 && EffectsActive && wakeRegion==CurrentRegion
            ? -relative.y*Mathf.Min(1,Mathf.Abs(relative.y)/3f) : 0;
        relative.y=0;
        if (relative.sqrMagnitude<.0001f) relative=Vector3.zero;
        if (vertical==0 && relative==Vector3.zero) return;
        surface.ApplyInteraction(pos,vertical*gain,relative*(.25f*gain));
    }

    /// <summary>Reacquire contacts immediately without applying a second physics step.</summary>
    public void RefreshAfterTransfer()
    {
        ClearState();
        if(isActiveAndEnabled) Step(0);
    }

    private void Step(float dt)
    {
        if (dt<0 || !isActiveAndEnabled) return;
        SyncMass();
        ResetForces();
        FindContacts();
        if (zones.Count>0)
        {
            Measure();
            if (wet>0)
            {
                CachedSubmersionFraction=Mathf.Clamp01((float)(wet/total));
                FloatApplicationPoint=displaced>0 ? weightedCenter : centroid;
            }
        }
        SetContact(contacts.Count>0);
        if (!isActiveAndEnabled) return;
        if(dt==0) return;
        DisturbSurface(dt);
        if (!InLiquid) return;
        if (EffectsActive)
        {
            var gravity=Physics.gravity;
            if (SubmergedVolume>0 && gravity.sqrMagnitude>0)
            {
                double magnitude=gravity.magnitude*Volume*(displaced/total)+
                    (float.IsFinite(floatEffectValueModifier) ? floatEffectValueModifier : 0);
                BuoyancyForce=-gravity.normalized*(float)Math.Max(0,magnitude);
                ApplyForceAtPoint(BuoyancyForce,FloatApplicationPoint);
            }
            double k=dragWeight/total*Liquid.NonNegative(waterDrag);
            Resistance=(weightedFlow-Velocity)*(float)(EffectiveMass*k/(1+k*dt));
            ApplyForceAtPoint(Resistance,CenterOfMass);
            if (body && !body.isKinematic)
            {
                float rate=Liquid.NonNegative(underwaterAngularDamping)*CachedSubmersionFraction;
                body.AddTorque(-body.angularVelocity*(rate/(1+rate*dt)),ForceMode.Acceleration);
            }
        }
        UpdatedInLiquid?.Invoke();
    }

    /// <summary>Encaminha newtons ao integrador dono da velocidade.</summary>
    public void ApplyForceAtPoint(Vector3 force,Vector3 point)
    {
        if (force==Vector3.zero || !float.IsFinite(force.sqrMagnitude)) return;
        if (body)
        {
            if (!body.isKinematic) body.AddForceAtPosition(force,point,ForceMode.Force);
        }
        else if (movement && movement.CanMove) movement.AddAcceleration(force/EffectiveMass);
    }

    private void OnDrawGizmos()
    {
        if (!showGizmos || !Application.isPlaying) return;
        Gizmos.color=Color.gray;
        foreach (var shape in shapes) Gizmos.DrawWireCube(shape.Bounds.center,shape.Bounds.size);
        Gizmos.color=Color.red; Gizmos.DrawSphere(LowestPoint,0.05f);
        Gizmos.color=Color.green; Gizmos.DrawSphere(HighestPoint,0.05f);
        Gizmos.color=Color.yellow; Gizmos.DrawSphere(CenterOfMass,0.08f);
        Gizmos.color=Color.cyan; Gizmos.DrawSphere(FloatApplicationPoint,0.07f);
        Gizmos.DrawRay(FloatApplicationPoint,BuoyancyForce/(EffectiveMass*10));
        Gizmos.color=Color.magenta; Gizmos.DrawRay(CenterOfMass,Resistance/(EffectiveMass*10));
#if UNITY_EDITOR
        UnityEditor.Handles.Label(HighestPoint,$"InLiquid {InLiquid} · {CurrentLiquid?.name} / {CurrentRegion?.name}\n"+
            $"{EffectiveMass:F1} kg · {ObjectDensity:G5} kg/m³ · {CachedSubmersionFraction:P0} · {SubmergedVolume:F3} m³\n"+
            $"Empuxo {BuoyancyForce:F1} N · Resistência {Resistance:F1} N");
#endif
    }
}
