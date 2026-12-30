using System.Collections.Generic;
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
    /// <summary>Consultas principais realizadas, inclusive as que não atingiram nada.</summary>
    public int RaysProcessed { get; private set; }
    /// <summary>Consultas não processadas, inclusive ao cancelar.</summary>
    public int RaysRemaining => CurrentPing.Resolution - RaysProcessed + echoBudget - TerrainEchoProcessed;
    /// <summary>Posições de amostragem adicionais processadas neste ping.</summary>
    public int TerrainEchoProcessed { get; private set; }
    /// <summary>Impactos de terreno confirmados durante o detalhamento, antes da união por célula.</summary>
    public int TerrainEchoHits { get; private set; }
    /// <summary>Fração de direções já processadas.</summary>
    public float PingProgress => CurrentPing.Resolution == 0 ? 0 : (float)(RaysProcessed + TerrainEchoProcessed) / (CurrentPing.Resolution + echoBudget);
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

    /// <summary>Modo de detecção capturado pelo último ping aceito.</summary>
    public bool StopOnHit { get; private set; }
    /// <summary>Direções que detectaram pelo menos um impacto depois da primeira barreira.</summary>
    public int PenetratingRays { get; private set; }
    private readonly RaycastHit[] hits = new RaycastHit[64];
    private readonly AngularSamples samples = new();
    private Transform excluded;
    private PhysicsScene world;
    private SpatialRevealComponent reveal;
    private int mask, blockers, budget;
    private Vector3 diagnosticPosition;

    private float nextPing;

    private struct TerrainSeed
    {
        public Vector3 Point, Tangent, Bitangent;
        public float Radius;
    }
    private readonly List<TerrainSeed> seeds = new();
    private readonly HashSet<Vector3Int> patches = new();
    private readonly Dictionary<TerrainCollider, SpatialSurface> tiles = new();
    private bool wideTerrain;
    private float terrainYaw, terrainHalfAngle, terrainRadius;
    private int echoBudget, rayStride, echoStride, echoCapacity;
    private float footprint, activeRadius;
    private float echoRadius, patchSize, coneCos;
    private Vector3 echoCenter;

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
        rayStride = SpreadStride(CurrentPing.Resolution);
        LastCollider = null;
        LastClassificationReason = null;
        world = gameObject.scene.GetPhysicsScene();
        StopOnHit = config.StopOnHit;
        mask = config.DetectionMask;
        blockers = config.BlockingMask;
        budget = Mathf.Clamp(config.RaysPerFrame, 1, 65536);
        seeds.Clear();
        tiles.Clear();
        wideTerrain = config.WideTerrainEcho && !StopOnHit;
        patches.Clear();
        TerrainEchoProcessed = TerrainEchoHits = 0;
        echoBudget = config.TerrainEcho ? Mathf.Clamp(config.TerrainEchoBudget, 1, 16384) : 0;
        if (echoBudget > 0)
        {
            echoRadius = Mathf.Min(CurrentPing.Range, float.IsFinite(config.TerrainEchoRadius)
                ? Mathf.Max(.01f, config.TerrainEchoRadius) : 3);
            echoCapacity = 0;
            patchSize = config.AdaptiveTerrainEcho ? Data.CellSize : Mathf.Max(Data.CellSize, echoRadius * .5f);
            coneCos = Mathf.Cos(CurrentPing.EmissionAngle * .5f * Mathf.Deg2Rad);
            // Raio do disco equivalente ao ângulo sólido de uma amostra a um metro.
            footprint = config.AdaptiveTerrainEcho ? Mathf.Sqrt(2 * (1 - coneCos) / CurrentPing.Resolution) : 0;
        }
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

        RaysProcessed = SaturatedRays = DetectedPoints = PenetratingRays = 0;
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

    // Um passo coprimo percorre cada setor exatamente uma vez, saltando entre anéis.
    // Manter o índice espacial original é necessário para o mapa de bloqueio do shader.
    private static int SpreadStride(int count)
    {
        int stride = Mathf.Max(1, Mathf.RoundToInt(count * .381966f));
        while (stride > 1)
        {
            int a = count, b = stride;
            while (b != 0) { int r = a % b; a = b; b = r; }
            if (a == 1) break;
            stride--;
        }
        return stride;
    }

    private int Sector(int order) => order * rayStride % CurrentPing.Resolution;

    private void Update()
    {
        float now = Time.time;
        Data.Validate();
        Grid.Update(Data, now);
        if (!IsPinging && Data.AutoPing && now >= nextPing) Ping();
        if (!IsPinging) return;

        int remaining = budget;
        while (RaysProcessed < CurrentPing.Resolution && remaining > 0)
        {
            int sector = Sector(RaysProcessed);
            Sample(sector, samples.Direction(sector), now);
            RaysProcessed++;
            remaining--;
            if (RaysProcessed == CurrentPing.Resolution && echoBudget > 0)
            {
                // Limitar a densidade pelo tamanho das células e pular a fase sem terreno.
                if (tiles.Count == 0) echoBudget = Mathf.Min(echoBudget, echoCapacity);
                echoStride = SpreadStride(echoBudget);
            }
        }
        while (TerrainEchoProcessed < echoBudget && remaining > 0)
        {
            RefineTerrain(TerrainEchoProcessed++ * echoStride % echoBudget, now);
            remaining--;
        }
        IsPinging = RaysRemaining != 0;
    }

    private void AddTerrainSeed(RaycastHit hit, SpatialSurface surface)
    {
        if (wideTerrain && hit.collider is TerrainCollider tile)
        {
            if (tiles.Count == 0)
            {
                // Projeção do cone em XZ. Se inclui um polo, cobrir todos os azimutes.
                var axis = CurrentPing.Direction;
                terrainYaw = Mathf.Atan2(axis.z, axis.x);
                terrainHalfAngle = Mathf.PI;
                terrainRadius = CurrentPing.Range;
                float horizontal = new Vector2(axis.x,axis.z).magnitude;
                if (coneCos > Mathf.Abs(axis.y))
                    terrainHalfAngle = Mathf.Asin(Mathf.Clamp01(Mathf.Sqrt(1-coneCos*coneCos)/horizontal));
                if (coneCos > horizontal)
                {
                    float slope = Mathf.Acos(horizontal) - CurrentPing.EmissionAngle*Mathf.Deg2Rad*.5f;
                    float height = Mathf.Max(Mathf.Abs(tile.bounds.max.y-PingOrigin.y),Mathf.Abs(tile.bounds.min.y-PingOrigin.y));
                    terrainRadius = Mathf.Min(terrainRadius,height / Mathf.Max(1e-6f,Mathf.Tan(slope)));
                }
            }
            tiles.TryAdd(tile, surface);
            return;
        }
        if (seeds.Count >= 16384 || !patches.Add(Vector3Int.FloorToInt(hit.point / patchSize))) return;
        float radius = footprint > 0
            ? Mathf.Min(echoRadius, Mathf.Max(2 * Data.CellSize, hit.distance * footprint))
            : echoRadius;
        float cells = Mathf.Min(128, radius / Data.CellSize);
        echoCapacity += Mathf.CeilToInt(Mathf.PI * cells * cells);
        var normal = hit.normal;
        var tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right).normalized;
        seeds.Add(new TerrainSeed { Radius = radius, Point = hit.point, Tangent = tangent, Bitangent = Vector3.Cross(normal, tangent) });
    }

    private void RefineTerrain(int index, float now)
    {
        if (tiles.Count > 0)
        {
            // Amostrar por área horizontal, inclusive longe dos impactos rasantes do emissor.
            float angleXZ = terrainYaw + terrainHalfAngle * (2*Mathf.Repeat(index*.381966f,1)-1);
            float r = terrainRadius * Mathf.Sqrt((index + .5f) / echoBudget);
            var point = PingOrigin + new Vector3(Mathf.Cos(angleXZ)*r, 0, Mathf.Sin(angleXZ)*r);
            foreach (var pair in tiles)
            {
                var tile = pair.Key;
                if (!tile || !tile.enabled || !tile.gameObject.activeInHierarchy || tile.isTrigger ||
                    (mask & (1 << tile.gameObject.layer)) == 0) continue;
                var bounds = tile.bounds;
                if (point.x < bounds.min.x || point.x > bounds.max.x ||
                    point.z < bounds.min.z || point.z > bounds.max.z) continue;
                point.y = bounds.max.y + 1;
                if (!tile.Raycast(new Ray(point,Vector3.down),out var hit,bounds.size.y + 2)) return;
                var surface = pair.Value;
                if (surface && surface.isActiveAndEnabled && !surface.Detectable) return;
                echoCenter = PingOrigin;
                activeRadius = CurrentPing.Range;
                var delta = hit.point - PingOrigin;
                hit.distance = delta.magnitude;
                if (CurrentPing.DirectionalPing && Vector3.Dot(delta,CurrentPing.Direction) < coneCos * hit.distance) return;
                StoreEcho(hit,surface,now,true);
                return;
            }
            return;
        }
        // Distribuir o orçamento por toda a área atingida, inclusive quando há mais áreas que raios.
        int n = seeds.Count;
        int slot = n > echoBudget ? index * n / echoBudget : index % n;
        var seed = seeds[slot];
        int round = index / n;
        int rounds = n > echoBudget ? 1 : 1 + (echoBudget - 1 - slot) / n;
        // Começar na metade da espiral para não concentrar o primeiro lote no centro.
        round = (round + rounds / 2) % rounds;
        activeRadius = seed.Radius;
        float radius = activeRadius * Mathf.Sqrt((round + .5f) / rounds);
        float angle = (round + slot * .618034f) * 2.39996323f;
        echoCenter = seed.Point;
        var target = seed.Point + radius * (Mathf.Cos(angle) * seed.Tangent + Mathf.Sin(angle) * seed.Bitangent);
        var ray = (target - PingOrigin).normalized;
        if (ray == Vector3.zero || (CurrentPing.DirectionalPing && Vector3.Dot(ray, CurrentPing.Direction) < coneCos)) return;
        Sample(-1, ray, now);
    }

    private void Sample(int index, Vector3 ray, float now)
    {
        bool detail = index < 0;
        int count = world.Raycast(PingOrigin, ray, hits, CurrentPing.Range, mask | blockers, QueryTriggerInteraction.Ignore);
        // NonAlloc não garante a ordem. Buffer cheio fica sem autorização de revelação.
        if (count == hits.Length) { SaturatedRays++; return; }
        int best = -1, barrier = -1, front = -1;
        float farthest = 0;
        SpatialSurface bestSurface = null;
        SonarCategory category = SonarCategory.Unknown;
        bool frontVisible = true, barrierVisible = true;
        for (int i = 0; i < count; i++)
        {
            var collider = hits[i].collider;
            var t = collider.transform;
            if (excluded && (t.IsChildOf(excluded) || t.IsChildOf(transform))) continue;
            int layer = 1 << collider.gameObject.layer;
            var surface = collider.GetComponentInParent<SpatialSurface>();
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
            if (!detectable) continue;
            // A mesma consulta já devolve os impactos ao longo de toda a direção.
            farthest = Mathf.Max(farthest, hits[i].distance);
            var echo = StopOnHit ? SonarCategory.Unknown : StoreEcho(hits[i], surface, now, detail);
            if (best < 0 || hits[i].distance < hits[best].distance)
            {
                best = i;
                bestSurface = surface;
                category = echo;
            }
        }

        float limit = barrier < 0 ? CurrentPing.Range : hits[barrier].distance;
        if (!detail && !StopOnHit && farthest > limit) PenetratingRays++;
        bool visibleEcho = best >= 0 && hits[best].distance <= limit;
        if (StopOnHit && visibleEcho) category = StoreEcho(hits[best], bestSurface, now, detail);
        if (detail || !IsRevealing) return;
        Vector4 plane = default;
        if (barrier >= 0)
        {
            var normal = hits[barrier].normal;
            plane = new Vector4(normal.x, normal.y, normal.z, Vector3.Dot(normal, ray) * limit);
        }
        reveal.Submit(index, front < 0 ? -1 : hits[front].distance, limit,
            frontVisible, barrierVisible, plane,
            visibleEcho ? (int)category : -1,
            front == best, barrier == best);
    }

    private SonarCategory StoreEcho(RaycastHit hit, SpatialSurface surface, float now, bool detail)
    {
        var collider = hit.collider;
        var category = Classifier.Classify(collider, surface, out var reason);
        if (detail)
        {
            if (category != SonarCategory.Terrain || (hit.point - echoCenter).sqrMagnitude > activeRadius * activeRadius)
                return category;
            TerrainEchoHits++;
        }
        else if (echoBudget > 0 && category == SonarCategory.Terrain) AddTerrainSeed(hit, surface);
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
        return category;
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
                int index = Sector(i);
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
