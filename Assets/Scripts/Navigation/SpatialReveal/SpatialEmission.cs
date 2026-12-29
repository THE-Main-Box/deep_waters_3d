using UnityEngine;

/// <summary>Captura da pose e dos parâmetros de um ping 3D. Coordenadas mundiais, metros e segundos.</summary>
public readonly struct SpatialEmission
{
    public readonly int Id, Resolution;
    public readonly float Range, EmissionAngle, StartTime;
    public readonly bool DirectionalPing;
    public readonly Vector3 Origin, Direction, PlaneNormal, Right;
    public readonly Quaternion Orientation;
    public readonly SpatialRevealData Reveal;

    /// <summary>Constrói a base ortonormal mundial. A abertura é total em graus. A fase varia a amostragem.</summary>
    public SpatialEmission(int id, Vector3 origin, Quaternion orientation, Vector3 localDirection,
        float range, int resolution, bool directional,
        float angle, float startTime, SpatialRevealData reveal, float phase = 0)
    {
        Id = id;
        Origin = origin;
        Orientation = orientation;
        Range = float.IsFinite(range) ? Mathf.Max(0.01f, range) : 30;
        Resolution = Mathf.Clamp(resolution, 1, 65536);
        StartTime = startTime;
        DirectionalPing = directional;
        EmissionAngle = directional ? Mathf.Clamp(float.IsFinite(angle) ? angle : 60, 0.1f, 360) : 360;
        reveal.Validate();
        Reveal = reveal;

        var axis = Unit(localDirection, Vector3.forward);
        var normal = Unit(Vector3.ProjectOnPlane(Vector3.up, axis), Perpendicular(axis));
        Direction = orientation * axis;
        var spin = Quaternion.AngleAxis(phase * 360, axis);
        PlaneNormal = orientation * (spin * normal);
        Right = Vector3.Cross(PlaneNormal, Direction).normalized;
    }

    /// <summary>Fim comum da passagem da borda traseira pelo alcance máximo.</summary>
    public float TravelTime => Id == 0 ? 0 : (Range + Reveal.WaveThickness) / Reveal.PropagationSpeed;

    /// <summary>Frente em metros, incluindo a saída da borda traseira.</summary>
    public float FrontAt(float now) => Mathf.Max(0,now-StartTime)*Reveal.PropagationSpeed;

    /// <summary>Envelope compartilhado da onda, do anel e da esfera.</summary>
    public float OpacityAt(float now) => PingTiming.Envelope(now-StartTime,TravelTime,
        Reveal.PingFadeInDuration,Reveal.PingFadeOutDuration);

    /// <summary>Raio do ping para um instante de jogo, mesmo sem a onda do mundo.</summary>
    public float RadiusAt(float now) => Mathf.Min(FrontAt(now),Range);

    private static Vector3 Unit(Vector3 v, Vector3 fallback) =>
        float.IsFinite(v.sqrMagnitude) && v.sqrMagnitude > 1e-8f ? v.normalized : fallback;

    private static Vector3 Perpendicular(Vector3 n) =>
        Vector3.ProjectOnPlane(Mathf.Abs(n.z) < 0.95f ? Vector3.forward : Vector3.right, n).normalized;
}

/// <summary>Amostragem de setores e anéis de área aproximadamente igual. Reutiliza a distribuição local.</summary>
public sealed class AngularSamples
{
    private Vector3[] local;
    private float angle;
    private SpatialEmission emission;

    /// <summary>Índice inicial de cada anel, seguido pelo total.</summary>
    internal int[] Starts { get; private set; }

    /// <summary>Atualiza a base de emissão sem recalcular a distribuição quando a forma se repete.</summary>
    public void Prepare(SpatialEmission shot)
    {
        emission = shot;
        int count = shot.Resolution;
        if (local != null && local.Length == count && angle == shot.EmissionAngle) return;
        if (local == null || local.Length != count) local = new Vector3[count];
        angle = shot.EmissionAngle;
        float half = angle * Mathf.Deg2Rad * 0.5f;
        // Allocate each latitude band a fraction of N proportional to its solid angle.
        double cap = 1 - System.Math.Cos(half);
        int rings = Mathf.Max(1, Mathf.RoundToInt(half * Mathf.Sqrt((float)(count / (2 * System.Math.PI * cap)))));
        if (Starts == null || Starts.Length != rings + 1) Starts = new int[rings + 1];
        for (int r = 0; r < rings; r++)
        {
            int first = Starts[r];
            int end = r + 1 == rings ? count :
                (int)System.Math.Round(count * (1 - System.Math.Cos(half * (r + 1d) / rings)) / cap);
            Starts[r + 1] = end;
            float z = (float)(1 - cap * (first + end) / (2d * count));
            float radius = Mathf.Sqrt(Mathf.Max(0, 1 - z * z));
            for (int i = first; i < end; i++)
            {
                float azimuth = 2 * Mathf.PI * (i - first) / (end - first);
                local[i] = new Vector3(radius * Mathf.Cos(azimuth), radius * Mathf.Sin(azimuth), z);
            }
        }
        // O centro do primeiro anel deixava um vazio no eixo, mesmo variando a fase.
        // Preservar a convenção de um único raio omnidirecional em +X.
        if (count == 1 || rings > 1)
            local[0] = count == 1 && angle == 360 ? Vector3.right : Vector3.forward;
    }

    /// <summary>Direção mundial da amostra indexada, sem depender da pose atual do emissor.</summary>
    public Vector3 Direction(int index)
    {
        Vector3 v = local[index];
        Vector3 direction = emission.Right * v.x + emission.PlaneNormal * v.y + emission.Direction * v.z;
        return direction;
    }
}
