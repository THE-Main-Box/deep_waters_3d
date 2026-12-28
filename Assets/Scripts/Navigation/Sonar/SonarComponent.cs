using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Emissor independente. Envia uma amostra esférica em vários frames e mantém ecos globais.</summary>
[DisallowMultipleComponent]
public sealed class SonarComponent : MonoBehaviour
{
    [Tooltip("Configuração da próxima emissão e da memória.")] public SonarData Data = new();
    [Tooltip("Categorias por tag, camada e componente.")] public SonarClassifier Classifier = new();
    [Tooltip("Raiz dos colliders próprios. Vazia usa o corpo pai ou este objeto.")] public Transform SelfRoot;
    [Header("Gizmos ao selecionar")]
    [Tooltip("Desenha alcance, origem e ecos na Scene quando selecionado.")]
    public bool ShowRange, ShowOrigin, ShowPoints;

    /// <summary>Mapa esparso compartilhado pelas visualizações.</summary>
    public SonarGrid Grid { get; } = new();
    /// <summary>Há direções pendentes do ping atual.</summary>
    public bool IsPinging { get; private set; }
    /// <summary>Consultas realizadas no último ping, inclusive falhas de detecção.</summary>
    public int RaysProcessed { get; private set; }
    /// <summary>Fração de direções já processadas, de zero a um.</summary>
    public float PingProgress => directions == null ? 0f : (float)RaysProcessed / directions.Length;
    /// <summary>Origem mundial capturada ao emitir.</summary>
    public Vector3 PingOrigin { get; private set; }
    /// <summary>Quantidade de ecos na memória.</summary>
    public int StoredPoints => Grid.Count;
    /// <summary>Consultas descartadas por excesso de colliders sobrepostos.</summary>
    public int SaturatedRays { get; private set; }

    private readonly RaycastHit[] hits = new RaycastHit[64];
    private Vector3[] directions;
    private Quaternion rotation;
    private Transform excluded;
    private PhysicsScene world;
    private int mask, sequence;
    private float range, nextPing;

    private void OnValidate() => Data.Validate();
    private void OnDisable() => CancelPing();

    /// <summary>Inicia uma emissão se estiver livre e ativo. Retorna false se não puder iniciar.</summary>
    public bool Ping()
    {
        if (IsPinging || !isActiveAndEnabled) return false;
        Data.Validate();
        if (directions == null || directions.Length != Data.Resolution)
        {
            directions = new Vector3[Data.Resolution];
            const float goldenAngle = 2.39996323f;
            for (int i = 0; i < directions.Length; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / directions.Length;
                float radius = Mathf.Sqrt(1f - y * y);
                float phi = goldenAngle * i;
                directions[i] = new Vector3(radius * Mathf.Cos(phi), y, radius * Mathf.Sin(phi));
            }
        }

        world = gameObject.scene.GetPhysicsScene();
        PingOrigin = transform.position;
        rotation = transform.rotation;
        if (Data.RotateSamplesPerPing)
            rotation *= Quaternion.Euler(sequence * 47f, sequence * 137.50776f, 0f);
        sequence = (sequence + 1) % 3600;
        mask = Data.DetectionMask;
        range = Data.Range;
        excluded = null;
        if (Data.IgnoreSelf)
        {
            excluded = SelfRoot;
            if (!excluded)
            {
                var body = GetComponentInParent<Rigidbody>();
                var controller = GetComponentInParent<CharacterController>();
                excluded = body ? body.transform : controller ? controller.transform : transform;
            }
        }
        if (Data.ClearMemoryOnPing) ClearMemory();
        RaysProcessed = SaturatedRays = 0;
        nextPing = Time.time + Data.PingInterval;
        IsPinging = true;
        return true;
    }

    /// <summary>Interrompe o ping preservando ecos e progresso parcial. AutoPing respeita o intervalo.</summary>
    public void CancelPing() => IsPinging = false;
    /// <summary>Esvazia o mapa. Uma emissão em curso pode preenchê-lo novamente.</summary>
    public void ClearMemory() => Grid.Clear();

    private void Update()
    {
        float now = Time.time;
        Data.Validate();
        Grid.Update(Data, now);
        if (!IsPinging && Data.AutoPing && now >= nextPing) Ping();
        if (!IsPinging) return;

        int end = Mathf.Min(directions.Length, RaysProcessed + Data.RaysPerFrame);
        while (RaysProcessed < end)
            Sample(rotation * directions[RaysProcessed++], now);
        IsPinging = RaysProcessed < directions.Length;
    }

    private void Sample(Vector3 direction, float now)
    {
        int count = world.Raycast(PingOrigin, direction, hits, range, mask, QueryTriggerInteraction.Ignore);
        // NonAlloc does not guarantee ordering or the nearest hit when the buffer fills.
        if (count == hits.Length)
        {
            SaturatedRays++;
            return;
        }
        int best = -1;
        for (int i = 0; i < count; i++)
        {
            if (best >= 0 && hits[i].distance >= hits[best].distance) continue;
            var t = hits[i].collider.transform;
            if (excluded && (t.IsChildOf(excluded) || t.IsChildOf(transform))) continue;
            best = i;
        }
        if (best < 0) return;

        var hit = hits[best];
        var collider = hit.collider;
        Grid.Store(new SonarPoint
        {
            Position = hit.point, Normal = hit.normal, Category = Classifier.Classify(collider),
            DetectionTime = now, Intensity = 1f - 0.5f * Mathf.Clamp01(hit.distance / range),
            SourceId = collider.GetEntityId()
        }, Data);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        if (ShowRange) Gizmos.DrawWireSphere(transform.position, Data.Range);
        if (ShowOrigin && directions != null) Gizmos.DrawWireSphere(PingOrigin, 0.2f);
        if (ShowPoints)
            foreach (var p in Grid.Points) Gizmos.DrawSphere(p.Position, 0.05f);
    }
}
