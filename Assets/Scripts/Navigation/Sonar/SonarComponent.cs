using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Emite consultas distribuídas por frame e envia os mesmos impactos à memória e à revelação.</summary>
[DisallowMultipleComponent]
public sealed class SonarComponent : MonoBehaviour
{
    [Tooltip("Configuração da próxima emissão e da memória.")] public SonarData Data = new();
    [Tooltip("Categorias por tag, camada e componente.")] public SonarClassifier Classifier = new();
    [Tooltip("Raiz dos colliders próprios. Vazia usa o corpo pai ou este objeto.")] public Transform SelfRoot;
    [Header("Gizmos ao selecionar")]
    [Tooltip("Desenha alcance, origem, ecos, formato e limites amostrados.")]
    public bool ShowRange, ShowOrigin, ShowPoints, ShowShape, ShowBlocking;

    /// <summary>Mapa esparso em coordenadas globais.</summary>
    public SonarGrid Grid { get; } = new();
    /// <summary>Captura do último ping aceito. Id zero indica ausência de emissão.</summary>
    public SpatialEmission CurrentPing { get; private set; }
    /// <summary>Alcance da última leitura ou da configuração inicial.</summary>
    public float DisplayRange => CurrentPing.Id == 0 ? Data.Range : CurrentPing.Range;
    /// <summary>Posição mundial capturada, independente da posição atual.</summary>
    public Vector3 PingOrigin => CurrentPing.Origin;
    /// <summary>Interrompe as duas animações, inclusive após o fim da coleta.</summary>
    public bool PingCancelled { get; private set; }
    /// <summary>Há consultas pendentes nesta emissão.</summary>
    public bool IsPinging { get; private set; }
    /// <summary>Consultas realizadas, inclusive as que não atingiram nada.</summary>
    public int RaysProcessed { get; private set; }
    /// <summary>Consultas não processadas, inclusive ao cancelar.</summary>
    public int RaysRemaining => CurrentPing.Resolution - RaysProcessed;
    /// <summary>Fração de direções já processadas.</summary>
    public float PingProgress => CurrentPing.Resolution == 0 ? 0 : (float)RaysProcessed / CurrentPing.Resolution;
    /// <summary>Impactos detectáveis do ping antes de agrupar por célula.</summary>
    public int DetectedPoints { get; private set; }
    /// <summary>Quantidade de células ocupadas.</summary>
    public int StoredPoints => Grid.Count;
    /// <summary>Consultas ambíguas por excesso de colliders sobrepostos.</summary>
    public int SaturatedRays { get; private set; }
    /// <summary>O efeito continua mesmo após o término da aquisição.</summary>
    public bool PulseActive => !PingCancelled && Time.time - CurrentPing.StartTime < CurrentPing.TravelTime;
    public bool IsRevealing => reveal && reveal.IsRevealing;
    /// <summary>Raio visual atual em metros.</summary>
    public float WaveRadius => PulseActive ? CurrentPing.RadiusAt(Time.time) : 0;
    /// <summary>Direção de um raio da captura atual.</summary>
    public Vector3 RayDirection(int index) => samples.Direction(index);

    [Tooltip("Expõe o último critério de classificação e o collider.")] public bool ShowClassificationDebug;
    /// <summary>Primeira regra que classificou a última detecção direta com diagnóstico ligado.</summary>
    public string LastClassificationReason { get; private set; }
    /// <summary>Collider da classificação em diagnóstico.</summary>
    public Collider LastCollider { get; private set; }
    /// <summary>Resultado da última classificação diagnosticada.</summary>
    public SonarCategory LastCategory { get; private set; }

    private readonly SpatialSurface[] surfaces = new SpatialSurface[64];
    private readonly RaycastHit[] hits = new RaycastHit[64];
    private readonly AngularSamples samples = new();
    private Transform excluded;
    private PhysicsScene world;
    private SpatialRevealComponent reveal;
    private int mask, blockers, budget;
    private Vector3 diagnosticPosition;

    private float nextPing;

    private void OnValidate() => Data.Validate();
    private void OnDisable() => CancelPing();

    /// <summary>Inicia uma emissão usando a configuração permanente.</summary>
    public bool Ping() => Begin(Data, Data.DirectionalPing);
    /// <summary>Usa o cone uma única vez.</summary>
    public bool PingDirectional() => Begin(Data, true);
    /// <summary>Usa parâmetros temporários de emissão. A memória e a cadência continuam pertencendo ao emissor.</summary>
    public bool Ping(SonarData temporary) => temporary != null && Begin(temporary, temporary.DirectionalPing);

    private SpatialEmission Capture(SonarData config, bool directional)
    {
        Transform origin = config.PingOrigin ? config.PingOrigin : transform;
        var position = origin.position + origin.rotation * config.LocalOriginOffset;
        var rotation = config.DirectionReference ? config.DirectionReference.rotation : origin.rotation;
        var axis = Vector3.forward;
        switch (config.DirectionMode)
        {
            case DirectionMode.LocalDirection: axis = config.LocalDirection; break;
            case DirectionMode.LocalEulerAngles:
                if (float.IsFinite(config.LocalEulerAngles.sqrMagnitude))
                    rotation *= Quaternion.Euler(config.LocalEulerAngles);
                break;
            case DirectionMode.WorldDirection: axis = Quaternion.Inverse(rotation) * config.WorldDirection; break;
            case DirectionMode.TargetTransform:
                if (config.TargetTransform) axis = Quaternion.Inverse(rotation) * (config.TargetTransform.position - position);
                break;
        }
        int sequence = CurrentPing.Id;
        float phase = config.RotateSamplesPerPing ? Mathf.Repeat((sequence % 10000) * 0.381966f + 0.5f, 1) - 0.5f : 0;
        return new SpatialEmission(sequence + 1, position,
            rotation, axis, config.Range, config.Resolution,
            directional, config.EmissionAngle, Time.time, config.Reveal, phase);
    }

    private bool Begin(SonarData config, bool directional)
    {
        if (IsPinging || !isActiveAndEnabled) return false;
        Data.Validate();
        CurrentPing = Capture(config, directional);
        samples.Prepare(CurrentPing);
        LastCollider = null;
        LastClassificationReason = null;
        world = gameObject.scene.GetPhysicsScene();
        mask = config.DetectionMask;
        blockers = config.BlockingMask;
        budget = Mathf.Clamp(config.RaysPerFrame, 1, 65536);
        excluded = null;
        if (config.IgnoreSelf)
        {
            excluded = SelfRoot;
            if (!excluded)
            {
                var body = GetComponentInParent<Rigidbody>();
                var controller = GetComponentInParent<CharacterController>();
                excluded = body ? body.transform : controller ? controller.transform : transform;
            }
        }

        if (config.ClearMemoryOnPing) ClearMemory();
        if (CurrentPing.Reveal.ShowPingVisual)
        {
            if (!reveal && !TryGetComponent(out reveal) && Application.isPlaying)
                reveal = gameObject.AddComponent<SpatialRevealComponent>();
            if (reveal) reveal.Begin(CurrentPing, samples);
        }
        else if (reveal) reveal.StopReveal();

        RaysProcessed = SaturatedRays = DetectedPoints = 0;
        nextPing = Time.time + Data.PingInterval;
        PingCancelled = false;
        IsPinging = true;
        return true;
    }

    /// <summary>Interrompe o ping e a onda sem remover o mapa.</summary>
    public void CancelPing()
    {
        IsPinging = false;
        PingCancelled = true;
        if (reveal) reveal.StopReveal();
    }

    /// <summary>Limpa só a grade, sem interferir na onda ou na emissão.</summary>
    public void ClearMemory() => Grid.Clear();

    private void Update()
    {
        float now = Time.time;
        Data.Validate();
        Grid.Update(Data, now);
        if (!IsPinging && Data.AutoPing && now >= nextPing) Ping();
        if (!IsPinging) return;

        int end = Mathf.Min(CurrentPing.Resolution, RaysProcessed + budget);
        while (RaysProcessed < end)
        {
            Sample(RaysProcessed, now);
            RaysProcessed++;
        }
        IsPinging = RaysRemaining != 0;
    }

    private void Sample(int index, float now)
    {
        Vector3 ray = samples.Direction(index);
        int count = world.Raycast(PingOrigin, ray, hits, CurrentPing.Range, mask | blockers, QueryTriggerInteraction.Ignore);
        // NonAlloc não garante a ordem. Buffer cheio fica sem autorização de revelação.
        if (count == hits.Length) { SaturatedRays++; return; }
        int best = -1, barrier = -1, front = -1;
        bool frontVisible = true, barrierVisible = true;
        for (int i = 0; i < count; i++)
        {
            var collider = hits[i].collider;
            var t = collider.transform;
            if (excluded && (t.IsChildOf(excluded) || t.IsChildOf(transform))) continue;
            int layer = 1 << collider.gameObject.layer;
            var surface = surfaces[i] = collider.GetComponentInParent<SpatialSurface>();
            bool custom = surface && surface.isActiveAndEnabled;
            bool detectable = (mask & layer) != 0 && (!custom || surface.Detectable);
            bool solid = (blockers & layer) != 0 && (!custom || surface.BlocksReveal);
            bool visible = !custom || surface.ReceivesReveal;
            if ((detectable || solid || !visible) && (front < 0 || hits[i].distance < hits[front].distance))
            {
                front = i;
                frontVisible = visible;
            }
            if (solid && (barrier < 0 || hits[i].distance < hits[barrier].distance))
            {
                barrier = i;
                barrierVisible = visible;
            }
            if (detectable && (best < 0 || hits[i].distance < hits[best].distance)) best = i;
        }

        float limit = barrier < 0 ? CurrentPing.Range : hits[barrier].distance;
        SonarCategory category = SonarCategory.Unknown;
        if (best >= 0 && hits[best].distance <= limit)
        {
            var hit = hits[best];
            var collider = hit.collider;
            category = Classifier.Classify(collider, surfaces[best], out var reason);
            if (ShowClassificationDebug)
            {
                LastClassificationReason = reason;
                diagnosticPosition = hit.point;
                LastCollider = collider;
                LastCategory = category;
            }
            DetectedPoints++;
            Grid.Store(new SonarPoint
            {
                Position = hit.point, Normal = hit.normal, Category = category, DetectionTime = now,
                RevealDelay = Mathf.Max(0, hit.distance / CurrentPing.Reveal.PropagationSpeed - (now - CurrentPing.StartTime)),
                Intensity = 1f,
                SourceId = collider.GetEntityId()
            }, Data);
        }
        if (!IsRevealing) return;
        Vector4 plane = default;
        if (barrier >= 0)
        {
            var normal = hits[barrier].normal;
            plane = new Vector4(normal.x, normal.y, normal.z, Vector3.Dot(normal, ray) * limit);
        }
        reveal.Submit(index, front < 0 ? -1 : hits[front].distance, limit,
            frontVisible, barrierVisible, plane,
            best >= 0 && hits[best].distance <= limit ? (int)category : -1,
            front == best, barrier == best);
    }

    private void OnDrawGizmosSelected()
    {
        var shot = CurrentPing.Id == 0 ? Capture(Data, Data.DirectionalPing) : CurrentPing;
        Gizmos.color = Color.cyan;
        if (ShowRange) Gizmos.DrawWireSphere(shot.Origin, shot.Range);
        if (ShowOrigin) Gizmos.DrawWireSphere(shot.Origin, 0.15f);
        if (ShowShape)
        {
            Gizmos.DrawRay(shot.Origin, shot.Direction * shot.Range);
            if (!shot.DirectionalPing) Gizmos.DrawWireSphere(shot.Origin, shot.Range);
            else
            {
                Vector3 previous = default;
                for (int i = 0; i <= 48; i++)
                {
                    var dir = Quaternion.AngleAxis(i * 7.5f, shot.Direction) *
                        Quaternion.AngleAxis(shot.EmissionAngle / 2, shot.PlaneNormal) * shot.Direction;
                    Vector3 end = shot.Origin + dir * shot.Range;
                    if (i > 0) Gizmos.DrawLine(previous, end);
                    if (i % 12 == 0) Gizmos.DrawLine(shot.Origin, end);
                    previous = end;
                }
            }
        }
        Gizmos.color = Color.yellow;
        if (ShowBlocking && IsRevealing)
            for (int i = 0; i < RaysProcessed; i += Mathf.Max(1, CurrentPing.Resolution / 128))
            {
                int index = i;
                Gizmos.DrawRay(shot.Origin, samples.Direction(index) * reveal.BlockingDistance(index));
            }
#if UNITY_EDITOR
        if (ShowClassificationDebug && LastCollider)
            UnityEditor.Handles.Label(diagnosticPosition,$"{LastCollider.name} · {LastCategory} ({LastClassificationReason})");
#endif
        if (ShowPoints)
            foreach (var p in Grid.Points) Gizmos.DrawSphere(p.Position, 0.05f);
    }
}
