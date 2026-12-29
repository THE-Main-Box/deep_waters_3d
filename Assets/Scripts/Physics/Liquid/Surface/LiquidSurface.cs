using System;
using UnityEngine;

/// <summary>Condição nos limites do grid. Fixed prende a borda e Reflecting espelha a altura adjacente.</summary>
public enum LiquidBoundaryMode { Fixed, Reflecting }

/// <summary>Campo de alturas em metros sobre a face XZ de uma região. Avança antes das forças dos corpos.</summary>
[DefaultExecutionOrder(-150), DisallowMultipleComponent, RequireComponent(typeof(LiquidRegion))]
public sealed class LiquidSurface : MonoBehaviour
{
    [Header("Grid físico")]
    [Tooltip("Simular o nível local. Desativar restaura a superfície de repouso.")] public bool EnableDynamicSurface=true;
    [Range(3,255), Tooltip("Pontos no eixo X local, incluindo as bordas.")] public int ResolutionX=65;
    [Range(3,255), Tooltip("Pontos no eixo Z local, incluindo as bordas.")] public int ResolutionZ=65;
    [Min(0), Tooltip("Velocidade de propagação ao quadrado, em m²/s².")] public float Propagation=9;
    [Min(0), Tooltip("Deslocamento vertical máximo em metros, limitado pela profundidade da região.")] public float MaxDisplacement=.45f;
    [Range(1,120), Tooltip("Passos de simulação por segundo, antes das subdivisões de estabilidade.")] public int SimulationRate=50;
    [Tooltip("Extremidades presas ou refletoras.")] public LiquidBoundaryMode BoundaryMode;
    [Min(0), Tooltip("Limiar de repouso para altura (m) e velocidade (m/s). Zero desativa.")] public float SleepThreshold=.0005f;
    [Header("Interação")]
    [Min(0), Tooltip("Ganho da perturbação causada pela velocidade dos corpos, em 1/s.")] public float InteractionStrength=3;
    [Min(.01f), Tooltip("Raio da perturbação em metros.")] public float InteractionRadius=1.1f;

    [Min(0), Tooltip("Distância vertical em metros acima ou abaixo da superfície para gerar esteira. Zero exige contato com a linha d’água.")]
    public float WakeDistance=.6f;

    private LiquidRegion region;
    private float[] heights, velocities;
    private float dx,dz,accumulator;
    private Vector3 center;
    private Quaternion inverse;
    private bool ready;
    private int rate;
    private LiquidBoundaryMode boundary;
    internal int Width { get; private set; }
    internal int Rows { get; private set; }
    internal float[] Heights => heights;
    internal int Revision { get; private set; }
    internal float Limit { get; private set; }
    internal bool Active => ready && EnableDynamicSurface && region.HasSurface && region.isActiveAndEnabled && region.RegionCollider.enabled;
    public bool IsSleeping { get; private set; }
    /// <summary>Coeficiente de retorno em 1/s² compartilhado pelo tipo de líquido.</summary>
    public float Stiffness => region && region.Owner && region.Owner.liquid ? Liquid.NonNegative(region.Owner.liquid.surfaceTension) : 0;
    /// <summary>Amortecimento em 1/s compartilhado pelo tipo de líquido.</summary>
    public float Damping => region && region.Owner && region.Owner.liquid ? Liquid.NonNegative(region.Owner.liquid.waveDamping) : 0;

    private void OnValidate()
    {
        ResolutionX=Mathf.Clamp(ResolutionX,3,255);
        ResolutionZ=Mathf.Clamp(ResolutionZ,3,255);
        SimulationRate=Mathf.Clamp(SimulationRate,1,120);
        Propagation=Liquid.NonNegative(Propagation);
        MaxDisplacement=Liquid.NonNegative(MaxDisplacement);
        InteractionStrength=Liquid.NonNegative(InteractionStrength);
        WakeDistance=Liquid.NonNegative(WakeDistance);
        InteractionRadius=Mathf.Max(.01f,Liquid.NonNegative(InteractionRadius));
        SleepThreshold=Liquid.NonNegative(SleepThreshold);
    }

    private void OnEnable()
    {
        region=GetComponent<LiquidRegion>();
        region.Surface=this;
        Prepare();
    }

    private void Start() => Prepare();

    private void OnDisable()
    {
        if (region && region.Surface==this) region.Surface=null;
        ready=false;
    }

    private bool Prepare()
    {
        if (!EnableDynamicSurface || !region.HasSurface || !region.isActiveAndEnabled ||
            !region.Owner || !region.Owner.liquid || !region.RegionCollider.enabled)
            return ready=false;
        var box=region.RegionCollider;
        var size=Vector3.Scale(box.size,transform.lossyScale);
        int x=Mathf.Clamp(ResolutionX,3,255), z=Mathf.Clamp(ResolutionZ,3,255);
        dx=Mathf.Abs(size.x)/(x-1);
        dz=Mathf.Abs(size.z)/(z-1);
        if (dx<.0001f || dz<.0001f || !float.IsFinite(size.sqrMagnitude)) return ready=false;
        center=box.bounds.center;
        inverse=Quaternion.Inverse(transform.rotation);
        float limit=Mathf.Min(Mathf.Abs(size.y),Liquid.NonNegative(MaxDisplacement));
        if (limit<=0) return ready=false;
        if (x!=Width || z!=Rows)
        {
            Width=x; Rows=z;
            heights=new float[x*z];
            velocities=new float[x*z];
            ready=false;
        }
        if (!ready || boundary!=BoundaryMode)
        {
            boundary=BoundaryMode;
            Rest();
            accumulator=0;
        }
        else if (Limit>limit)
        {
            for(int i=0;i<heights.Length;i++)
                if (Mathf.Abs(heights[i])>=limit)
                {
                    heights[i]=Mathf.Sign(heights[i])*limit;
                    velocities[i]=0;
                }
            Revision++;
        }
        Limit=limit;
        return ready=true;
    }

    private void Rest()
    {
        Array.Clear(heights,0,heights.Length);
        Array.Clear(velocities,0,velocities.Length);
        Revision++;
        IsSleeping=true;
    }

    private void FixedUpdate()
    {
        if (!Prepare()) return;
        int frequency=Mathf.Clamp(SimulationRate,1,120);
        if (rate!=frequency) { accumulator=0; rate=frequency; }
        if (IsSleeping) { accumulator=0; return; }
        float step=1f/rate;
        accumulator=Mathf.Min(accumulator+Time.fixedDeltaTime,step*8);
        // A Unity pode quantizar 20 ms como 0,01999999 s. Não atrasar o primeiro impulso.
        while (accumulator>=step*(1f-1e-5f) && !IsSleeping)
        {
            Advance(step);
            accumulator=Mathf.Max(0,accumulator-step);
        }
    }

    // A frequência mais alta da malha determina o passo estável. Reduzir a rigidez
    // efetiva em configurações extremas evita uma fila ilimitada de subpassos.
    private void Advance(float step)
    {
        double propagation=Liquid.NonNegative(Propagation);
        double x=propagation/(dx*dx), z=propagation/(dz*dz), spring=Stiffness;
        double omega=Math.Sqrt(spring+4*(x+z));
        int steps=(int)Math.Min(16,Math.Max(1,Math.Ceiling(step*omega/1.5)));
        float dt=step/steps;
        double scale=Math.Min(1,2.25/Math.Max(1e-20,omega*omega*dt*dt));
        float kx=(float)(scale*x), kz=(float)(scale*z), k=(float)(scale*spring);
        float decay=1/(1+Damping*dt);
        bool fixedEdges=BoundaryMode==LiquidBoundaryMode.Fixed;
        int w=Width,h=Rows;
        float peak=0;
        for (int sub=0;sub<steps;sub++)
        {
            for (int j=0;j<h;j++)
            for (int i=0;i<w;i++)
            {
                int p=j*w+i;
                if (fixedEdges && (i==0 || i==w-1 || j==0 || j==h-1))
                {
                    velocities[p]=0;
                    continue;
                }
                float a=heights[p];
                float ax=heights[i==0?p:p-1]+heights[i==w-1?p:p+1]-2*a;
                float az=heights[j==0?p:p-w]+heights[j==h-1?p:p+w]-2*a;
                velocities[p]=(velocities[p]+dt*(kx*ax+kz*az-k*a))*decay;
            }
            peak=0;
            for (int p=0;p<heights.Length;p++)
            {
                float v=velocities[p], y=heights[p]+dt*v;
                if (!float.IsFinite(y)) { Rest(); return; }
                if (Mathf.Abs(y)>=Limit) { y=Mathf.Sign(y)*Limit; velocities[p]=0; }
                heights[p]=y;
                peak=Mathf.Max(peak,Mathf.Max(Mathf.Abs(y),Mathf.Abs(v)));
            }
        }
        Revision++;
        if (peak==0 || peak<Liquid.NonNegative(SleepThreshold)) Rest();
    }

    private Vector2 Grid(Vector3 world)
    {
        var p=inverse*(world-center);
        return new Vector2(p.x/dx+(Width-1)*.5f,p.z/dz+(Rows-1)*.5f);
    }

    /// <summary>Deslocamento em metros interpolado em XZ. Fora do sensor retorna zero.</summary>
    public float DisplacementAt(Vector3 world) => Active ? Sample(world) : 0;

    // Contatos já validaram a região antes de percorrer as amostras.
    internal float Sample(Vector3 world)
    {
        var q=Grid(world);
        if (!(q.x>=0 && q.y>=0 && q.x<=Width-1 && q.y<=Rows-1)) return 0;
        int x=Math.Min((int)q.x,Width-2), z=Math.Min((int)q.y,Rows-2), p=z*Width+x;
        return Mathf.Lerp(Mathf.Lerp(heights[p],heights[p+1],q.x-x),
            Mathf.Lerp(heights[p+Width],heights[p+Width+1],q.x-x),q.y-z);
    }

    /// <summary>Adiciona velocidade vertical em m/s com queda suave no raio de interação.</summary>
    public void AddImpulse(Vector3 world,float velocity)
    {
        if (velocity!=0) ApplyInteraction(world,velocity,Vector3.zero);
    }

    // Um lote por corpo. O impulso central e a esteira compartilham os mesmos pontos.
    internal void ApplyInteraction(Vector3 world,float vertical,Vector3 wake)
    {
        if (!Active || !float.IsFinite(vertical) || !float.IsFinite(wake.sqrMagnitude)) return;
        var q=Grid(world);
        if (!float.IsFinite(q.sqrMagnitude)) return;
        var local=inverse*wake;
        float spacing=Mathf.Max(dx,dz);
        float radius=Mathf.Max(spacing*(wake.sqrMagnitude>0 ? 1.5f : .75f),Liquid.NonNegative(InteractionRadius));
        int edge=BoundaryMode==LiquidBoundaryMode.Fixed ? 1 : 0;
        int x0=Mathf.CeilToInt(Mathf.Max(edge,q.x-radius/dx)), x1=Mathf.FloorToInt(Mathf.Min(Width-1-edge,q.x+radius/dx));
        int z0=Mathf.CeilToInt(Mathf.Max(edge,q.y-radius/dz)), z1=Mathf.FloorToInt(Mathf.Min(Rows-1-edge,q.y+radius/dz));
        float sx=dx/radius,sz=dz/radius;
        float maxSpeed=Limit*120;
        bool touched=false;
        for (int z=z0;z<=z1;z++)
        {
            float v=(z-q.y)*sz;
            float rowWeight=1-v*v;
            for (int x=x0;x<=x1;x++)
            {
                float u=(x-q.x)*sx;
                float f=rowWeight-u*u;
                if (f<=0) continue;
                // O termo ímpar cria crista à frente e vale atrás. Pico de u(1-u²)² em 1/√5.
                float impulse=(vertical+3.494f*(u*local.x+v*local.z))*f*f;
                if (impulse==0) continue;
                int p=z*Width+x;
                velocities[p]=Mathf.Clamp(velocities[p]+impulse,-maxSpeed,maxSpeed);
                touched=true;
            }
        }
        if (touched) IsSleeping=false;
    }
}
