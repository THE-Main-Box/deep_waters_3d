using UnityEngine;

/// <summary>Integra acelerações em espaço global e resolve o deslocamento pelo CharacterController.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class MovementComponent : MonoBehaviour
{
    [Tooltip("Velocidade máxima (m/s) antes dos multiplicadores. Aumente para correr mais rápido.")]
    [SerializeField, Min(0f)] private float maxSpeed = 5f;
    [Tooltip("Ganho de velocidade em m/s², inclusive nas curvas. Com 10 m/s², atingir 5 m/s leva 0,5 s sem resistência.")]
    [SerializeField, Min(0f)] private float maxAcceleration = 12f;

    [Tooltip("Frenagem por eixo global (m/s²) ao soltar ou reduzir o comando. Zero permite deslizar.")]
    [SerializeField] private Vector3 deceleration = new Vector3(10f, 0f, 10f);

    [Header("Modificadores por eixo global")]
    [Tooltip("Escala o alvo em X, Y e Z. 1 mantém, 0 zera e −1 inverte a direção.")]
    [SerializeField, InspectorName("Speed Multiplier")] private Vector3 speedMultiplierAxes = Vector3.one;
    [Tooltip("Escala a aceleração linear. 2 dobra a resposta, 0 desliga e valores negativos invertem a correção.")]
    [SerializeField, InspectorName("Acceleration Multiplier")] private Vector3 accelerationMultiplierAxes = Vector3.one;
    [Tooltip("Escala a frenagem. 1 mantém, 0 desliga e valores negativos afastam a velocidade do alvo.")]
    [SerializeField, InspectorName("Deceleration Multiplier")] private Vector3 decelerationMultiplierAxes = Vector3.one;
    [Tooltip("Resistência contínua (1/s), inclusive em saltos e impulsos. Zero desliga. Negativos amplificam a velocidade.")]
    [SerializeField, InspectorName("Drag")] private Vector3 dragAxes = Vector3.zero;
    [Tooltip("Aplica a gravidade global nesta entidade. Desligar preserva os impulsos e as demais acelerações.")]
    [SerializeField] private bool useGravity = true;

    [Header("Mudança de direção")]
    [Tooltip("Gira o movimento voluntário em XZ enquanto você acelera. Desligado usa a resposta clássica.")]
    [SerializeField] private bool keepMomentumToDirectionChange = false;
    [Tooltip("Limite de giro (°/s). Aumente para virar mais rápido. Zero usa a resposta clássica.")]
    [SerializeField, Min(0f)] private float directionChangeSpeed = 360f;
    [Tooltip("Rapidez com que começa a virar (°/s²). Zero remove a rampa inicial. Não controla o ganho de velocidade linear.")]
    [SerializeField, Min(0f)] private float directionChangeAcceleration = 1440f;
    [Tooltip("Suaviza o fim do giro (°/s²). Zero para o giro ao alinhar. Para frear ao soltar o comando, ajuste Deceleration.")]
    [SerializeField, Min(0f)] private float directionChangeDeceleration = 1440f;
    [Tooltip("A partir deste ângulo (°), a curva é uma inversão. Com perda ativa, usa a retenção de inversão.")]
    [SerializeField, Range(0f, 180f)] private float reverseDirectionThreshold = 150f;
    [Tooltip("Multiplica o giro no ar. 1 iguala o chão. Zero suspende a rotação. Air Control regula a aceleração linear.")]
    [SerializeField, Min(0f)] private float airDirectionChangeMultiplier = 0.4f;
    [Tooltip("Abaixo deste valor (m/s), usa o controle clássico. Aumente se a direção oscilar ao sair do repouso.")]
    [SerializeField, Min(0f)] private float minimumMomentumSpeed = 0.1f;

    [Header("Perda de velocidade opcional")]
    [Tooltip("Desligada, a curva só muda a direção. Ligue para dissipar parte da velocidade já adquirida enquanto vira.")]
    [SerializeField] private bool enableTurnSpeedLoss;
    [Tooltip("Só com perda ativa. Por 90° de curva, 1 mantém a velocidade e 0,8 retém 80% antes da reposição pelo motor.")]
    [SerializeField, Range(0f, 1f)] private float momentumRetention = 1f;
    [Tooltip("Só com perda ativa. Por 180° de inversão, 1 preserva tudo e 0,25 retém 25% antes da reposição pelo motor.")]
    [SerializeField, Range(0f, 1f)] private float reverseMomentumRetention = 0.25f;

    // Numerical zero in world XZ. MinimumMomentumSpeed is a steering setting,
    // not a threshold for cutting the player's physical speed.
    private const float RestSpeed = 0.00001f;
    private Vector3 voluntary;
    private Vector3 turnTarget;
    private float turnSign;

    private CharacterController controller;
    private Vector3 pendingAcceleration;
    private bool resolvingMovement;
    private bool resolvedSide;
    private float gravityScaleY = 1f;
    private float extraFall;
    private float fallLimit;

    private bool horizontalOnly;
    private float controlScale = 1f;

    /// <summary>Gira o movimento voluntário em XZ enquanto você acelera. Desligado usa a resposta clássica. Padrão false.</summary>
    public bool KeepMomentumToDirectionChange { get => keepMomentumToDirectionChange; set => keepMomentumToDirectionChange = value; }
    /// <summary>Aplica as retenções por arco à velocidade anterior. Desligada por padrão.</summary>
    public bool EnableTurnSpeedLoss { get => enableTurnSpeedLoss; set => enableTurnSpeedLoss = value; }
    /// <summary>Só com perda ativa. Por 90° de curva, 1 mantém a velocidade e 0,8 retém 80% antes da reposição pelo motor. Padrão 1.</summary>
    public float MomentumRetention { get => momentumRetention; set => momentumRetention = Mathf.Clamp01(value); }
    /// <summary>Limite de giro (°/s). Aumente para virar mais rápido. Zero usa a resposta clássica. Padrão 360.</summary>
    public float DirectionChangeSpeed { get => directionChangeSpeed; set => directionChangeSpeed = Mathf.Max(0f, value); }
    /// <summary>Rapidez com que começa a virar (°/s²). Zero remove a rampa inicial. Não controla o ganho de velocidade linear. Padrão 1440.</summary>
    public float DirectionChangeAcceleration { get => directionChangeAcceleration; set => directionChangeAcceleration = Mathf.Max(0f, value); }
    /// <summary>Suaviza o fim do giro (°/s²). Zero para o giro ao alinhar. Para frear ao soltar o comando, ajuste Deceleration. Padrão 1440.</summary>
    public float DirectionChangeDeceleration { get => directionChangeDeceleration; set => directionChangeDeceleration = Mathf.Max(0f, value); }
    /// <summary>A partir deste ângulo (°), a curva é uma inversão. Com perda ativa, usa a retenção de inversão. Padrão 150.</summary>
    public float ReverseDirectionThreshold { get => reverseDirectionThreshold; set => reverseDirectionThreshold = Mathf.Clamp(value, 0f, 180f); }
    /// <summary>Só com perda ativa. Por 180° de inversão, 1 preserva tudo e 0,25 retém 25% antes da reposição pelo motor. Padrão 0.25.</summary>
    public float ReverseMomentumRetention { get => reverseMomentumRetention; set => reverseMomentumRetention = Mathf.Clamp01(value); }
    /// <summary>Multiplica o giro no ar. 1 iguala o chão. Zero suspende a rotação. Air Control regula a aceleração linear. Padrão 0.4.</summary>
    public float AirDirectionChangeMultiplier { get => airDirectionChangeMultiplier; set => airDirectionChangeMultiplier = Mathf.Max(0f, value); }
    /// <summary>Abaixo deste valor (m/s), usa o controle clássico. Aumente se a direção oscilar ao sair do repouso. Padrão 0.1.</summary>
    public float MinimumMomentumSpeed { get => minimumMomentumSpeed; set => minimumMomentumSpeed = Mathf.Max(0f, value); }

    /// <summary>Parcela XZ atribuída ao controle, em m/s, após resistência e contatos.</summary>
    public Vector3 VoluntaryVelocity => voluntary;
    /// <summary>Alvo global em m/s com os multiplicadores de eixo.</summary>
    public Vector3 EffectiveTargetVelocity => Vector3.Scale(Vector3.Scale(TargetVelocity,SpeedMultiplier),
        new Vector3(horizontalTargetScale,1f,horizontalTargetScale));
    private float horizontalTargetScale=1f;
    /// <summary>Velocidade angular atual sem sinal, em graus/s.</summary>
    public float CurrentDirectionChangeSpeed { get; private set; }
    /// <summary>Ângulo restante da curva em graus.</summary>
    public float DirectionChangeAngle { get; private set; }
    /// <summary>Existe uma curva em andamento.</summary>
    public bool IsChangingDirection => DirectionChangeAngle > 0f;
    /// <summary>A curva atual começou no intervalo de inversão.</summary>
    public bool IsReversing { get; private set; }

    /// <summary>Fatores do alvo por eixo.</summary>
    public Vector3 SpeedMultiplier { get => speedMultiplierAxes; set => speedMultiplierAxes = value; }
    /// <summary>Fatores da aceleração voluntária.</summary>
    public Vector3 AccelerationMultiplier { get => accelerationMultiplierAxes; set => accelerationMultiplierAxes = value; }
    /// <summary>Fatores de frenagem.</summary>
    public Vector3 DecelerationMultiplier { get => decelerationMultiplierAxes; set => decelerationMultiplierAxes = value; }
    /// <summary>Resistência por eixo em 1/s.</summary>
    public Vector3 Drag { get => dragAxes; set => dragAxes = value; }
    /// <summary>Usa a gravidade global.</summary>
    public bool UseGravity { get => useGravity; set => useGravity = value; }

    /// <summary>Limite voluntário base em m/s.</summary>
    public float MaxSpeed => maxSpeed;
    /// <summary>Velocidade física em m/s.</summary>
    public Vector3 Velocity { get; private set; }
    /// <summary>Aceleração líquida pré-colisão em m/s².</summary>
    public Vector3 Acceleration { get; private set; }
    /// <summary>Freio base em m/s².</summary>
    public Vector3 Deceleration => deceleration;
    /// <summary>Alvo voluntário base em m/s.</summary>
    public Vector3 TargetVelocity { get; private set; }
    /// <summary>Existe alvo voluntário.</summary>
    public bool HasTargetVelocity { get; private set; }
    /// <summary>Deslocamento solicitado em metros.</summary>
    public Vector3 Displacement { get; private set; }

    /// <summary>Apoio na última resolução.</summary>
    public bool IsGrounded
    {
        get
        {
#if UNITY_EDITOR
            if (preview)
                return previewGrounded;
#endif
            return controller != null && controller.isGrounded;
        }
    }

#if UNITY_EDITOR
    private bool preview;
    private bool previewGrounded;

    /// <summary>Inicializa exclusivamente a cópia transitória em uma cena de prévia.</summary>
    public void InitializePreview()
    {
        if (!UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene))
            throw new System.InvalidOperationException("Preview scene required.");
        Awake();
        // Rewind the editor copy without rebuilding its scene or controller.
        ClearTargetVelocity();
        Velocity = Acceleration = Displacement = voluntary = pendingAcceleration = Vector3.zero;
        preview = previewGrounded = true;
    }

    /// <summary>Executa o integrador real com apoio sintético em Y zero, sem mover a cena.</summary>
    /// <param name="position">Posição simulada em metros.</param>
    /// <param name="dt">Passo em segundos.</param>
    /// <returns>Posição após resolução do piso.</returns>
    public Vector3 PreviewStep(Vector3 position, float dt)
    {
        if (!preview || dt <= 0f)
            throw new System.InvalidOperationException("Invalid preview step.");
        IntegrateContributions(dt);
        position += Displacement;
        previewGrounded = position.y <= 0f && Velocity.y <= 0f;
        if (previewGrounded)
        {
            position.y = 0f;
            SetVerticalVelocity(0f);
        }
        AfterMove?.Invoke(previewGrounded ? CollisionFlags.Below : CollisionFlags.None);
        return position;
    }
#endif
    /// <summary>Integração habilitada.</summary>
    public bool CanMove => isActiveAndEnabled && controller != null && controller.enabled;

    internal event System.Action<float> BeforeIntegration;
    internal event System.Action<CollisionFlags> AfterMove;

    /// <summary>Define Y preservando X e Z.</summary>
    /// <param name="velocity">Velocidade Y em m/s.</param>
    public void SetVerticalVelocity(float velocity)
    {
        Velocity = new Vector3(Velocity.x, velocity, Velocity.z);
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void OnValidate()
    {
        deceleration = Vector3.Max(Vector3.zero, deceleration);
    }

    /// <summary>Acumula uma contribuição para o próximo passo.</summary>
    /// <param name="acceleration">Aceleração global em m/s².</param>
    public void AddAcceleration(Vector3 acceleration)
    {
        pendingAcceleration += acceleration;
    }

    /// <summary>Acrescenta velocidade imediatamente.</summary>
    /// <param name="deltaVelocity">Variação em m/s.</param>
    public void ApplyImpulse(Vector3 deltaVelocity)
    {
        Velocity += deltaVelocity;
        RestrictVoluntary(Velocity);
    }

    float swimDrive,swimBrake;
    internal void SetSwimTarget(Vector3 target,float horizontalScale,float drive,float brake)
    {
        SetTargetVelocity(target,horizontalScale);
        TargetVelocity=target;
        swimDrive=drive;
        swimBrake=brake;
    }

    /// <summary>Define um alvo persistente.</summary>
    /// <param name="velocity">Alvo em m/s.</param>
    /// <param name="horizontalScale">Fator XZ deste comando, aplicado após o limite base.</param>
    public void SetTargetVelocity(Vector3 velocity,float horizontalScale=1f)
    {
        swimDrive=swimBrake=0;
        horizontalTargetScale=float.IsFinite(horizontalScale)?Mathf.Max(0,horizontalScale):1f;
        TargetVelocity = Vector3.ClampMagnitude(velocity, maxSpeed);
        HasTargetVelocity = true;
        horizontalOnly = false;
        controlScale = 1f;
    }

    /// <summary>Controla apenas X e Z.</summary>
    /// <param name="velocity">Alvo em m/s.</param>
    /// <param name="control">Fator de aceleração e frenagem.</param>
    /// <param name="horizontalScale">Fator XZ deste comando.</param>
    public void SetHorizontalTargetVelocity(Vector3 velocity, float control = 1f,float horizontalScale=1f)
    {
        velocity.y = 0f;
        SetTargetVelocity(velocity,horizontalScale);
        horizontalOnly = true;
        controlScale = control;
    }

    /// <summary>Remove o alvo sem frear.</summary>
    public void ClearTargetVelocity()
    {
        EndTurn();
        swimDrive=swimBrake=0;
        horizontalTargetScale=1f;
        HasTargetVelocity = false;
        TargetVelocity = Vector3.zero;
    }

    // Per-step settings only. External acceleration and impulses keep their own budget.
    internal void ConfigureVerticalStep(float gravityScale, float downwardAcceleration, float maxFallSpeed)
    {
        gravityScaleY = gravityScale;
        extraFall = downwardAcceleration;
        fallLimit = maxFallSpeed;
    }

    private float GetVerticalAcceleration(float gravityY, float dt)
    {
        float acceleration = (gravityY - extraFall) * gravityScaleY;
        if (fallLimit <= 0f || acceleration >= 0f)
            return acceleration;

        float remaining = Mathf.Max(0f, Velocity.y + fallLimit);
        return Mathf.Max(acceleration, -remaining / dt);
    }

    /// <summary>Change frame without performing another controller move.</summary>
    public void TransferVelocity(Quaternion rotation,Vector3 velocity)
    {
        Velocity=velocity;
        voluntary=rotation*voluntary;
        RestrictVoluntary(velocity);
        if(HasTargetVelocity) TargetVelocity=rotation*TargetVelocity;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f || !controller.enabled)
        {
            pendingAcceleration = Vector3.zero;
            Acceleration = Vector3.zero;
            Displacement = Vector3.zero;
            return;
        }

        IntegrateContributions(deltaTime);
        MoveAndResolveCollisions();
    }

    private void IntegrateContributions(float deltaTime)
    {
        ConfigureVerticalStep(1f, 0f, 0f);
        BeforeIntegration?.Invoke(deltaTime);

        // Consume this batch before Move so collision callbacks can queue the next one.
        Vector3 externalAcceleration = pendingAcceleration;
        pendingAcceleration = Vector3.zero;
        Vector3 gravity = UseGravity ? Physics.gravity : Vector3.zero;
        gravity.y = GetVerticalAcceleration(gravity.y, deltaTime);
        externalAcceleration += gravity;

        Integrate(externalAcceleration, deltaTime);
    }

    private void Integrate(Vector3 externalAcceleration, float deltaTime)
    {
        Vector3 deltaVelocity = HasTargetVelocity ? GetControlDelta(deltaTime) : Vector3.zero;
        Vector3 nextVelocity = Velocity + deltaVelocity + externalAcceleration * deltaTime;
        voluntary += new Vector3(deltaVelocity.x, 0f, deltaVelocity.z);

        for (int axis = 0; axis < 3; axis++)
        {
            float resistance = dragAxes[axis] * deltaTime;
            if (resistance == 0f)
                continue;
            // Implicit damping. Mirror its fractional loss into gain for negative drag.
            float factor = 1f / (1f + Mathf.Abs(resistance));
            float damping = resistance < 0f ? 2f - factor : factor;
            nextVelocity[axis] *= damping;
            voluntary[axis] *= damping;
        }

        Acceleration = (nextVelocity - Velocity) / deltaTime;
        Velocity = nextVelocity;
        RestrictVoluntary(nextVelocity);
        Displacement = Velocity * deltaTime;
    }

    private Vector3 GetControlDelta(float deltaTime)
    {
        if (TargetVelocity.Equals(Vector3.zero) && Velocity.x == 0f && Velocity.z == 0f &&
            (horizontalOnly || Velocity.y == 0f))
            return Vector3.zero;

        Vector3 target = EffectiveTargetVelocity;
        if (KeepMomentumToDirectionChange && TryRedirect(target, deltaTime, out Vector3 correction))
            return correction;

        EndTurn();
        return GetLinearDelta(Velocity, target, deltaTime);
    }

    private Vector3 GetLinearDelta(Vector3 velocity, Vector3 target, float deltaTime)
    {
        float controlTime = deltaTime * controlScale;
        Vector3 driveLimit = AccelerationMultiplier * ((swimDrive>0?swimDrive:maxAcceleration) * controlTime);
        Vector3 brakeLimit = Vector3.Scale(swimBrake>0?Vector3.one*swimBrake:deceleration, DecelerationMultiplier) * controlTime;

        Vector3 drive = Vector3.zero;
        Vector3 brake = Vector3.zero;
        for (int axis = 0; axis < 3; axis++)
        {
            if (horizontalOnly && axis == 1)
                continue;

            float current = velocity[axis];
            float desired = target[axis];
            float error = desired - current;
            if (desired == 0f || (current * desired > 0f && Mathf.Abs(current) > Mathf.Abs(desired)))
            {
                float limit = Mathf.Abs(brakeLimit[axis]);
                brake[axis] = Mathf.Clamp(error, -limit, limit) * Mathf.Sign(brakeLimit[axis]);
            }
            else
            {
                drive[axis] = error;
            }
        }

        // Share the base acceleration along the requested direction, then scale each axis.
        float magnitude = drive.magnitude;
        Vector3 step = magnitude > 0f ? Vector3.Scale(drive / magnitude, driveLimit) : Vector3.zero;
        for (int axis = 0; axis < 3; axis++)
        {
            float distance = Mathf.Abs(drive[axis]);
            step[axis] = Mathf.Clamp(step[axis], -distance, distance);
        }
        return brake + step;
    }

    // Only the surviving, signed part of a control correction may be steered later.
    private void RestrictVoluntary(Vector3 total)
    {
        if (total.x * total.x + total.z * total.z <= RestSpeed * RestSpeed)
        {
            voluntary = Vector3.zero;
            EndTurn();
            return;
        }

        voluntary.x = Mathf.Clamp(voluntary.x, Mathf.Min(0f, total.x), Mathf.Max(0f, total.x));
        voluntary.z = Mathf.Clamp(voluntary.z, Mathf.Min(0f, total.z), Mathf.Max(0f, total.z));
    }

    private void EndTurn()
    {
        turnTarget = Vector3.zero;
        CurrentDirectionChangeSpeed = DirectionChangeAngle = turnSign = 0f;
        IsReversing = false;
    }

    private bool TryRedirect(Vector3 target, float dt, out Vector3 delta)
    {
        delta = Vector3.zero;
        Vector3 planarTarget = new Vector3(target.x, 0f, target.z);
        float speed = voluntary.magnitude;
        float wanted = planarTarget.magnitude;
        if (speed < MinimumMomentumSpeed || speed <= RestSpeed || wanted <= RestSpeed ||
            DirectionChangeSpeed <= 0f || controlScale < 0f)
            return false;

        Vector3 heading = voluntary / speed;
        Vector3 goal = planarTarget / wanted;
        float cross = Vector3.Cross(heading, goal).y;
        float angle = Mathf.Atan2(Mathf.Abs(cross), Vector3.Dot(heading, goal)) * Mathf.Rad2Deg;
        if (angle <= 0.001f)
            return false;

        float sign = Mathf.Abs(cross) < 0.000001f && angle > 90f
            ? (turnSign == 0f ? 1f : turnSign) : Mathf.Sign(cross);
        if (!IsChangingDirection || (goal - turnTarget).sqrMagnitude > 0.000001f)
        {
            IsReversing = angle >= ReverseDirectionThreshold;
            turnTarget = goal;
        }
        if (sign != turnSign)
            CurrentDirectionChangeSpeed = 0f;
        turnSign = sign;

        float authority = IsGrounded && Velocity.y <= 0f ? 1f : AirDirectionChangeMultiplier;
        float sweep = AdvanceTurn(angle, dt, authority);
        // Only optional dissipation acts on previously acquired speed.
        if (EnableTurnSpeedLoss && sweep > 0f)
        {
            float retention = IsReversing ? ReverseMomentumRetention : MomentumRetention;
            speed *= Mathf.Pow(retention, sweep / (IsReversing ? 180f : 90f));
        }

        // Ask the normal controller for the same linear step as a straight run
        // toward this target. Steering changes only the heading of that result.
        Vector3 aligned = goal * speed;
        aligned.y = Velocity.y;
        Vector3 linear = GetLinearDelta(aligned, target, dt);
        float nextSpeed = speed + Vector3.Dot(linear, goal);

        DirectionChangeAngle = Mathf.Max(0f, angle - sweep);
        Vector3 direction = DirectionChangeAngle <= 0.001f
            ? goal : Quaternion.AngleAxis(sign * sweep, Vector3.up) * heading;
        delta = direction * nextSpeed - voluntary;
        delta.y = linear.y;
        if (DirectionChangeAngle <= 0.001f || nextSpeed <= 0f)
            EndTurn();
        return true;
    }

    // Integrate a triangular or trapezoidal angular speed profile, including partial phases.
    private float AdvanceTurn(float angle, float dt, float scale)
    {
        float limit = DirectionChangeSpeed * scale;
        if (limit <= 0f)
        {
            CurrentDirectionChangeSpeed = 0f;
            return 0f;
        }

        float up = DirectionChangeAcceleration * scale;
        float down = DirectionChangeDeceleration * scale;
        float speed = Mathf.Min(CurrentDirectionChangeSpeed, limit);
        float peak = limit;
        if (down > 0f)
        {
            float reachable = up > 0f
                ? (2f * angle * up + speed * speed) * down / (up + down)
                : 2f * angle * down;
            peak = Mathf.Min(limit, Mathf.Sqrt(reachable));
        }

        float ramp = up > 0f ? Mathf.Max(0f, peak - speed) / up : 0f;
        float t = Mathf.Min(dt, ramp);
        float next = up > 0f ? speed + up * t : Mathf.Max(speed, peak);
        float sweep = (speed + next) * 0.5f * t;
        float remaining = dt - t;
        if (remaining > 0f && next > 0f)
        {
            float brakingDistance = down > 0f ? next * next / (2f * down) : 0f;
            float cruise = Mathf.Clamp((angle - sweep - brakingDistance) / next, 0f, remaining);
            sweep += cruise * next;
            float end = down > 0f ? Mathf.Min(remaining - cruise, next / down) : 0f;
            sweep += end * (next - 0.5f * down * end);
            next -= down * end;
        }
        CurrentDirectionChangeSpeed = Mathf.Max(0f, next);
        return Mathf.Min(angle, sweep);
    }

    private void MoveAndResolveCollisions()
    {
        bool checkSide = KeepMomentumToDirectionChange && (Displacement.x != 0f || Displacement.z != 0f);
        Vector3 origin = checkSide ? transform.position : Vector3.zero;
        resolvedSide = false;
        resolvingMovement = true;
        CollisionFlags flags = controller.Move(Displacement);
        resolvingMovement = false;

        // Edit Mode can report Sides without dispatching OnControllerColliderHit.
        // Only the rejected horizontal displacement supplies a fallback normal.
        if (checkSide && !resolvedSide && (flags & CollisionFlags.Sides) != 0)
        {
            Vector3 blocked = Displacement - (transform.position - origin);
            blocked.y = 0f;
            if (blocked.sqrMagnitude > 0.00000001f)
                ResolveNormal(-blocked.normalized);
        }

        if ((Velocity.y < 0f && (flags & CollisionFlags.Below) != 0) ||
            (Velocity.y > 0f && (flags & CollisionFlags.Above) != 0))
        {
            SetVerticalVelocity(0f);
        }

        AfterMove?.Invoke(flags);
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!resolvingMovement)
            return;

        // Let the controller handle walkable slopes and vertical contacts.
        Vector3 normal = hit.normal;
        if (normal.y > 0.001f && normal.y >= Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad))
            return;

        if (normal.y >= -0.001f)
            normal.y = 0f;

        ResolveNormal(normal);
    }

    private void ResolveNormal(Vector3 normal)
    {
        if (Vector3.Dot(Velocity, normal) < 0f)
        {
            resolvedSide |= normal.x != 0f || normal.z != 0f;
            Velocity = Vector3.ProjectOnPlane(Velocity, normal);
            voluntary = Vector3.ProjectOnPlane(voluntary, normal);
            voluntary.y = 0f;
            RestrictVoluntary(Velocity);
            EndTurn();
        }
    }

    private void OnDisable()
    {
        pendingAcceleration = Vector3.zero;
        EndTurn();
    }
}
