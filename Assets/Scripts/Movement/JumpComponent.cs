using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Parte da velocidade anterior descartada uma vez no lançamento.</summary>
public enum VerticalVelocityResetMode { None, NegativeOnly, PositiveOnly, All }
/// <summary>Operação aplicada ao autorizar o salto.</summary>
public enum JumpMode { Impulse, Sustained, VelocityOverride, VelocityScale }
/// <summary>Fase física, inclusive quando não houve salto.</summary>
public enum JumpState { Grounded, Rising, Apex, Falling }

/// <summary>Controla pedidos de salto e queda no eixo Y global antes da integração do MovementComponent.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MovementComponent))]
public class JumpComponent : MonoBehaviour
{
    [Header("Launch")]
    [FormerlySerializedAs("<JumpMode>k__BackingField")]
    [Tooltip("Escolhe a operação de partida. Sustained usa aceleração em vez de impulso. Padrão Impulse, 4 modos.")]
    [SerializeField] private JumpMode jumpMode = JumpMode.Impulse;
    [FormerlySerializedAs("<JumpSpeed>k__BackingField")]
    [Tooltip("m/s. Incremento em Impulse ou valor absoluto em VelocityOverride, antes do fator. Zero não adiciona impulso. Negativo aponta para baixo. Padrão 5, real finito.")]
    [SerializeField] private float jumpSpeed = 5f;
    [FormerlySerializedAs("<JumpAcceleration>k__BackingField")]
    [Tooltip("m/s². Só em Sustained, multiplicada pelo fator de salto. Zero desliga o motor. Negativo empurra para baixo. Padrão 20, real finito.")]
    [SerializeField] private float jumpAcceleration = 20f;
    [Tooltip("m/s. Alvo suave da aceleração sustentada positiva. Zero dispensa o alvo. Não freia excesso. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float targetRiseSpeed = 0f;
    [FormerlySerializedAs("<JumpDeceleration>k__BackingField")]
    [Tooltip("m/s². Freio na subida ativa. Zero desliga. ReleaseDeceleration positiva o substitui após soltar. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float jumpDeceleration = 0f;
    [FormerlySerializedAs("<TerminalVelocity>k__BackingField")]
    [Tooltip("m/s. Teto das contribuições ascendentes do salto. Zero desliga. Não corta excesso anterior. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float maxRiseSpeed = 0f;
    [FormerlySerializedAs("<JumpMultiplier>k__BackingField")]
    [Tooltip("Fator do modo. Zero anula seu termo. Negativo inverte o sentido. Combina com AirJumpMultiplier. Padrão 1, real finito.")]
    [SerializeField] private float jumpMultiplier = 1f;
    [FormerlySerializedAs("<VerticalVelocityMultiplier>k__BackingField")]
    [Tooltip("Fator da velocidade Y após reset, uma vez. Zero descarta a velocidade. Negativo inverte. Override ignora. Padrão 1, real finito.")]
    [SerializeField] private float verticalVelocityMultiplier = 1f;
    [FormerlySerializedAs("<VerticalVelocityResetMode>k__BackingField")]
    [Tooltip("Seleciona o sinal descartado antes do lançamento. None preserva ambos. Padrão NegativeOnly, 4 modos.")]
    [SerializeField] private VerticalVelocityResetMode verticalVelocityResetMode = VerticalVelocityResetMode.NegativeOnly;
    [FormerlySerializedAs("<RequireGrounded>k__BackingField")]
    [Tooltip("Exige apoio ou tolerância para usar o primeiro salto. Desligado permite iniciá-lo no ar. Padrão true, bool.")]
    [SerializeField] private bool requireGrounded = true;

    [Header("Timing and input")]
    [Tooltip("s. Protege contra liberação voluntária. Zero permite corte imediato. Não prolonga o motor nem vence colisões. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float minJumpDuration = 0f;
    [FormerlySerializedAs("<MaxJumpDuration>k__BackingField")]
    [Tooltip("s. Duração do motor Sustained. Zero desliga a aceleração. Não encerra a trajetória. Padrão 0.3, ≥ 0.")]
    [SerializeField, Min(0f)] private float maxJumpDuration = 0.3f;
    [Tooltip("s. Intervalo mínimo entre autorizações, inclusive no ar e após pouso. Zero desliga. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float jumpCooldown = 0f;
    [Tooltip("s. Janela terrestre após sair de uma borda sem saltar. Zero desliga. Padrão 0.12, ≥ 0.")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
    [Tooltip("s. Validade de um pedido recusado. Zero tenta apenas no próximo processamento. Padrão 0.12, ≥ 0.")]
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

    [Header("Release")]
    [Tooltip("Habilita corte instantâneo único ao soltar na subida após o mínimo. Padrão false, bool.")]
    [SerializeField] private bool enableJumpCut = false;
    [Tooltip("Fração de subida mantida no corte. Zero elimina a subida. Um preserva. Padrão 0.5, 0 a 1.")]
    [SerializeField, Range(0f, 1f)] private float jumpCutMultiplier = 0.5f;
    [Tooltip("m/s². Freio progressivo após soltar. Zero mantém o freio normal. Independe do corte. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float releaseDeceleration = 0f;

    [Header("Jump budget")]
    [Tooltip("Saltos totais por ciclo, incluindo o terrestre. Um impede saltos adicionais. Padrão 1, inteiro ≥ 1.")]
    [SerializeField, Min(1)] private int maxJumpCount = 1;
    [Tooltip("Fator extra só a partir do segundo salto. Zero anula o termo do modo. Negativo inverte. Padrão 1, real finito.")]
    [SerializeField] private float airJumpMultiplier = 1f;
    [Tooltip("Repete apenas em apoio válido enquanto mantido. Não gasta saltos aéreos. Padrão false, bool.")]
    [SerializeField] private bool autoJump = false;

    [Header("Descent")]
    [Tooltip("m/s². Aceleração adicional para baixo na queda. Zero desliga. Soma à gravidade local. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float fallAcceleration = 0f;
    [Tooltip("m/s. Limite local da queda normal e das contribuições negativas do salto. Zero desliga. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float maxFallSpeed = 0f;
    [Tooltip("Permite solicitar queda rápida durante a descida. Padrão false, bool.")]
    [SerializeField] private bool enableFastFall = false;
    [Tooltip("m/s². Aceleração extra somada a FallAcceleration na queda rápida. Zero não acrescenta força. Padrão 25, ≥ 0.")]
    [SerializeField, Min(0f)] private float fastFallAcceleration = 25f;
    [Tooltip("m/s. Substitui MaxFallSpeed na queda rápida. Zero remove o limite nessa fase. Padrão 0, ≥ 0.")]
    [SerializeField, Min(0f)] private float maxFastFallSpeed = 0f;

    [Header("Apex")]
    [Tooltip("Suaviza uma passagem pelo ápice de um salto com subida observada. Padrão false, bool.")]
    [SerializeField] private bool enableApexHang = false;
    [Tooltip("m/s. Faixa simétrica em torno de zero. Zero desliga a janela. Padrão 1, ≥ 0.")]
    [SerializeField, Min(0f)] private float apexThreshold = 1f;
    [Tooltip("Fração da gravidade vertical e do reforço de queda durante o ápice. Zero suspende essas forças. Um preserva. Padrão 0.5, 0 a 1.")]
    [SerializeField, Range(0f, 1f)] private float apexAccelerationModifier = 0.5f;
    [Tooltip("s. Tempo máximo por salto perto do ápice. Zero desliga. Padrão 0.1, ≥ 0.")]
    [SerializeField, Min(0f)] private float maxApexDuration = 0.1f;

    // Configuration API
    /// <summary>Configuração (4 modos, padrão Impulse). Escolhe a operação de partida. Sustained usa aceleração em vez de impulso.</summary>
    public JumpMode JumpMode { get => jumpMode; set => jumpMode = value; }
    /// <summary>Configuração (real finito, padrão 5). m/s. Incremento em Impulse ou valor absoluto em VelocityOverride, antes do fator. Zero não adiciona impulso. Negativo aponta para baixo.</summary>
    public float JumpSpeed { get => jumpSpeed; set => jumpSpeed = value; }
    /// <summary>Configuração (real finito, padrão 20). m/s². Só em Sustained, multiplicada pelo fator de salto. Zero desliga o motor. Negativo empurra para baixo.</summary>
    public float JumpAcceleration { get => jumpAcceleration; set => jumpAcceleration = value; }
    /// <summary>Configuração (≥ 0, padrão 0). m/s. Alvo suave da aceleração sustentada positiva. Zero dispensa o alvo. Não freia excesso.</summary>
    public float TargetRiseSpeed { get => targetRiseSpeed; set => targetRiseSpeed = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0). m/s². Freio na subida ativa. Zero desliga. ReleaseDeceleration positiva o substitui após soltar.</summary>
    public float JumpDeceleration { get => jumpDeceleration; set => jumpDeceleration = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0). m/s. Teto das contribuições ascendentes do salto. Zero desliga. Não corta excesso anterior.</summary>
    public float MaxRiseSpeed { get => maxRiseSpeed; set => maxRiseSpeed = Mathf.Max(0f, value); }
    /// <summary>Configuração (real finito, padrão 1). Fator do modo. Zero anula seu termo. Negativo inverte o sentido. Combina com AirJumpMultiplier.</summary>
    public float JumpMultiplier { get => jumpMultiplier; set => jumpMultiplier = value; }
    /// <summary>Configuração (real finito, padrão 1). Fator da velocidade Y após reset, uma vez. Zero descarta a velocidade. Negativo inverte. Override ignora.</summary>
    public float VerticalVelocityMultiplier { get => verticalVelocityMultiplier; set => verticalVelocityMultiplier = value; }
    /// <summary>Configuração (4 modos, padrão NegativeOnly). Seleciona o sinal descartado antes do lançamento. None preserva ambos.</summary>
    public VerticalVelocityResetMode VerticalVelocityResetMode { get => verticalVelocityResetMode; set => verticalVelocityResetMode = value; }
    /// <summary>Configuração (bool, padrão true). Exige apoio ou tolerância para usar o primeiro salto. Desligado permite iniciá-lo no ar.</summary>
    public bool RequireGrounded { get => requireGrounded; set => requireGrounded = value; }
    /// <summary>Configuração (≥ 0, padrão 0). s. Protege contra liberação voluntária. Zero permite corte imediato. Não prolonga o motor nem vence colisões.</summary>
    public float MinJumpDuration { get => minJumpDuration; set => minJumpDuration = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0.3). s. Duração do motor Sustained. Zero desliga a aceleração. Não encerra a trajetória.</summary>
    public float MaxJumpDuration { get => maxJumpDuration; set => maxJumpDuration = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0). s. Intervalo mínimo entre autorizações, inclusive no ar e após pouso. Zero desliga.</summary>
    public float JumpCooldown { get => jumpCooldown; set => jumpCooldown = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0.12). s. Janela terrestre após sair de uma borda sem saltar. Zero desliga.</summary>
    public float CoyoteTime { get => coyoteTime; set => coyoteTime = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0.12). s. Validade de um pedido recusado. Zero tenta apenas no próximo processamento.</summary>
    public float JumpBufferTime { get => jumpBufferTime; set => jumpBufferTime = Mathf.Max(0f, value); }
    /// <summary>Configuração (bool, padrão false). Habilita corte instantâneo único ao soltar na subida após o mínimo.</summary>
    public bool EnableJumpCut { get => enableJumpCut; set => enableJumpCut = value; }
    /// <summary>Configuração (0 a 1, padrão 0.5). Fração de subida mantida no corte. Zero elimina a subida. Um preserva.</summary>
    public float JumpCutMultiplier { get => jumpCutMultiplier; set => jumpCutMultiplier = Mathf.Clamp01(value); }
    /// <summary>Configuração (≥ 0, padrão 0). m/s². Freio progressivo após soltar. Zero mantém o freio normal. Independe do corte.</summary>
    public float ReleaseDeceleration { get => releaseDeceleration; set => releaseDeceleration = Mathf.Max(0f, value); }
    /// <summary>Configuração (inteiro ≥ 1, padrão 1). Saltos totais por ciclo, incluindo o terrestre. Um impede saltos adicionais.</summary>
    public int MaxJumpCount { get => maxJumpCount; set => maxJumpCount = Mathf.Max(1, value); }
    /// <summary>Configuração (real finito, padrão 1). Fator extra só a partir do segundo salto. Zero anula o termo do modo. Negativo inverte.</summary>
    public float AirJumpMultiplier { get => airJumpMultiplier; set => airJumpMultiplier = value; }
    /// <summary>Configuração (bool, padrão false). Repete apenas em apoio válido enquanto mantido. Não gasta saltos aéreos.</summary>
    public bool AutoJump { get => autoJump; set => autoJump = value; }
    /// <summary>Configuração (≥ 0, padrão 0). m/s². Aceleração adicional para baixo na queda. Zero desliga. Soma à gravidade local.</summary>
    public float FallAcceleration { get => fallAcceleration; set => fallAcceleration = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0). m/s. Limite local da queda normal e das contribuições negativas do salto. Zero desliga.</summary>
    public float MaxFallSpeed { get => maxFallSpeed; set => maxFallSpeed = Mathf.Max(0f, value); }
    /// <summary>Configuração (bool, padrão false). Permite solicitar queda rápida durante a descida.</summary>
    public bool EnableFastFall { get => enableFastFall; set => enableFastFall = value; }
    /// <summary>Configuração (≥ 0, padrão 25). m/s². Aceleração extra somada a FallAcceleration na queda rápida. Zero não acrescenta força.</summary>
    public float FastFallAcceleration { get => fastFallAcceleration; set => fastFallAcceleration = Mathf.Max(0f, value); }
    /// <summary>Configuração (≥ 0, padrão 0). m/s. Substitui MaxFallSpeed na queda rápida. Zero remove o limite nessa fase.</summary>
    public float MaxFastFallSpeed { get => maxFastFallSpeed; set => maxFastFallSpeed = Mathf.Max(0f, value); }
    /// <summary>Configuração (bool, padrão false). Suaviza uma passagem pelo ápice de um salto com subida observada.</summary>
    public bool EnableApexHang { get => enableApexHang; set => enableApexHang = value; }
    /// <summary>Configuração (≥ 0, padrão 1). m/s. Faixa simétrica em torno de zero. Zero desliga a janela.</summary>
    public float ApexThreshold { get => apexThreshold; set => apexThreshold = Mathf.Max(0f, value); }
    /// <summary>Configuração (0 a 1, padrão 0.5). Fração da gravidade vertical e do reforço de queda durante o ápice. Zero suspende essas forças. Um preserva.</summary>
    public float ApexAccelerationModifier { get => apexAccelerationModifier; set => apexAccelerationModifier = Mathf.Clamp01(value); }
    /// <summary>Configuração (≥ 0, padrão 0.1). s. Tempo máximo por salto perto do ápice. Zero desliga.</summary>
    public float MaxApexDuration { get => maxApexDuration; set => maxApexDuration = Mathf.Max(0f, value); }

    private MovementComponent movement;
    private bool requested;
    private bool lostFirstJump;
    private bool releasePending;
    private bool supported;
    private bool launched;
    private bool sustained;
    private bool released;
    private bool sawRise;
    private bool apexUsed;
    private bool fastFallRequested;
    private float launchFactor;

    // Effective values
    /// <summary>Fator adimensional fixado na autorização, incluindo bônus aéreo.</summary>
    public float EffectiveJumpMultiplier => IsJumping ? launchFactor : 0f;
    /// <summary>Limite descendente ativo em m/s. Zero indica ausência de limite.</summary>
    public float EffectiveMaxFallSpeed => IsFastFalling ? MaxFastFallSpeed : MaxFallSpeed;

    // Runtime queries
    /// <summary>Fase após a última resolução, com prioridade para apoio e ápice.</summary>
    public JumpState State => IsGrounded ? JumpState.Grounded : IsAtApex ? JumpState.Apex :
        VerticalVelocity > 0f ? JumpState.Rising : JumpState.Falling;
    /// <summary>Ciclo autorizado até pouso, teto, cancelamento ou substituição.</summary>
    public bool IsJumping { get; private set; }
    /// <summary>Apoio confirmado sem lançamento pendente ou saída ascendente.</summary>
    public bool IsGrounded => supported && !launched && VerticalVelocity <= 0f;
    /// <summary>Estado do comando, independente da existência de pedido.</summary>
    public bool IsJumpHeld { get; private set; }
    /// <summary>Fase de subida fora do ápice.</summary>
    public bool IsRising => State == JumpState.Rising;
    /// <summary>Fase aérea sem subida nem ápice.</summary>
    public bool IsFalling => State == JumpState.Falling;
    /// <summary>Janela de suavização ativa.</summary>
    public bool IsAtApex { get; private set; }
    /// <summary>Queda rápida efetivamente ativa.</summary>
    public bool IsFastFalling => EnableFastFall && fastFallRequested && IsFalling && VerticalVelocity < 0f;
    /// <summary>Velocidade Y efetiva em m/s, inclusive impulsos externos.</summary>
    public float VerticalVelocity => movement.Velocity.y;
    /// <summary>Segundos desde a autorização do salto ativo.</summary>
    public float JumpElapsedTime { get; private set; }
    /// <summary>Segundos restantes até outra autorização.</summary>
    public float JumpCooldownTimer { get; private set; }
    /// <summary>Segundos restantes de tolerância terrestre.</summary>
    public float CoyoteTimer { get; private set; }
    /// <summary>Segundos restantes de retenção do pedido.</summary>
    public float JumpBufferTimer { get; private set; }
    /// <summary>Segundos consumidos na janela de ápice.</summary>
    public float ApexTimer { get; private set; }
    /// <summary>Autorizações neste ciclo. Não conta uma oportunidade perdida.</summary>
    public int CurrentJumpCount { get; private set; }
    /// <summary>Oportunidade terrestre disponível no ar, antes de considerar cooldown.</summary>
    public bool CanCoyoteJump => !IsGrounded && CurrentJumpCount == 0 && CoyoteTime > 0f && CoyoteTimer > 0f;
    private bool LostGroundSlot => RequireGrounded && !IsGrounded && !CanCoyoteJump;
    private int UsedSlots => CurrentJumpCount + (lostFirstJump || (CurrentJumpCount == 0 && LostGroundSlot) ? 1 : 0);
    /// <summary>Vagas restantes após descontar a oportunidade terrestre expirada.</summary>
    public int RemainingJumpCount => Mathf.Max(0, MaxJumpCount - UsedSlots);
    /// <summary>Pedido aguardando uma oportunidade válida.</summary>
    public bool HasBufferedJump => JumpBufferTimer > 0f && JumpBufferTime > 0f;
    /// <summary>Autorização atual para um pedido explícito, mesmo sem comando mantido.</summary>
    public bool CanJump => isActiveAndEnabled && movement.CanMove && !launched &&
        JumpCooldownTimer <= 0f && RemainingJumpCount > 0;

    internal bool WillLaunch => (requested || HasBufferedJump || (AutoJump && IsJumpHeld && IsGrounded)) && CanJump;

#if UNITY_EDITOR
    /// <summary>Vincula os callbacks de salto à cópia em Edit Mode.</summary>
    public void InitializePreview()
    {
        if (!UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene))
            throw new System.InvalidOperationException("Preview scene required.");
        // Reusing a preview must not stack subscriptions or inherit a cooldown.
        if (movement != null)
            OnDisable();
        JumpCooldownTimer = 0f;
        Awake();
        OnEnable();
    }
#endif

    private void Awake()
    {
        movement = GetComponent<MovementComponent>();
    }

    private void OnEnable()
    {
        movement.BeforeIntegration += Contribute;
        movement.AfterMove += ResolveContact;
        if (movement.IsGrounded && VerticalVelocity <= 0f)
            Land();
    }

    private void OnDisable()
    {
        movement.BeforeIntegration -= Contribute;
        movement.AfterMove -= ResolveContact;
        CancelJump();
        supported = launched = false;
        CoyoteTimer = 0f;
        StopFastFall();
    }

    /// <summary>Enfileira uma borda de pressão. Marca o comando como mantido até ReleaseJump.</summary>
    public void RequestJump()
    {
        if (!isActiveAndEnabled || !movement.CanMove)
            return;

        requested = true;
        IsJumpHeld = true;
    }

    /// <summary>Atualiza o estado contínuo sem criar novos pedidos manuais.</summary>
    /// <param name="held">Falso equivale à liberação do comando.</param>
    public void SetJumpHeld(bool held)
    {
        if (!held && IsJumpHeld && IsJumping)
            releasePending = true;
        IsJumpHeld = held && isActiveAndEnabled;
    }

    /// <summary>Solicita corte após a duração mínima, preservando o pedido armazenado.</summary>
    public void ReleaseJump() => SetJumpHeld(false);

    /// <summary>Descarta pedidos e encerra o ciclo sem editar velocidade, recursos ou cooldown.</summary>
    public void CancelJump()
    {
        requested = IsJumpHeld = false;
        JumpBufferTimer = 0f;
        FinishJump();
    }

    /// <summary>Solicita queda rápida somente durante descida válida.</summary>
    public void RequestFastFall()
    {
        if (isActiveAndEnabled && EnableFastFall && IsFalling && VerticalVelocity < 0f)
            fastFallRequested = true;
    }

    /// <summary>Remove o reforço voluntário de queda sem reduzir velocidade.</summary>
    public void StopFastFall() => fastFallRequested = false;

    private void FinishJump()
    {
        IsJumping = sustained = IsAtApex = false;
        JumpElapsedTime = ApexTimer = 0f;
    }

    private void Land()
    {
        FinishJump();
        StopFastFall();
        supported = true;
        CurrentJumpCount = 0;
        lostFirstJump = false;
        CoyoteTimer = CoyoteTime;
    }

    private void StartJump()
    {
        int slot = UsedSlots;
        lostFirstJump = slot > CurrentJumpCount;
        CurrentJumpCount++;
        launchFactor = JumpMultiplier * (slot > 0 ? AirJumpMultiplier : 1f);
        CoyoteTimer = JumpBufferTimer = JumpElapsedTime = ApexTimer = 0f;
        JumpCooldownTimer = JumpCooldown;
        sustained = JumpMode == JumpMode.Sustained;
        releasePending = !IsJumpHeld;
        released = sawRise = apexUsed = IsAtApex = false;
        IsJumping = launched = true;
        supported = false;
        StopFastFall();

        float initial = VerticalVelocity;
        if (VerticalVelocityResetMode == VerticalVelocityResetMode.All ||
            (VerticalVelocityResetMode == VerticalVelocityResetMode.NegativeOnly && initial < 0f) ||
            (VerticalVelocityResetMode == VerticalVelocityResetMode.PositiveOnly && initial > 0f))
            initial = 0f;

        float desired = initial * VerticalVelocityMultiplier;
        switch (JumpMode)
        {
            case JumpMode.Impulse:
                desired += JumpSpeed * launchFactor;
                break;
            case JumpMode.VelocityOverride:
                desired = JumpSpeed * launchFactor;
                break;
            case JumpMode.VelocityScale:
                desired *= launchFactor;
                break;
        }

        movement.SetVerticalVelocity(LimitContribution(initial, desired));
    }

    private float LimitContribution(float current, float desired)
    {
        if (MaxRiseSpeed > 0f)
            desired = Mathf.Min(desired, Mathf.Max(current, MaxRiseSpeed));
        if (MaxFallSpeed > 0f)
            desired = Mathf.Max(desired, Mathf.Min(current, -MaxFallSpeed));
        return desired;
    }

    private void Contribute(float dt)
    {
        // A stationary, supported entity still needs the contact check after Move.
        if (IsGrounded && !IsJumping && !requested && JumpBufferTimer <= 0f &&
            JumpCooldownTimer <= 0f && !(AutoJump && IsJumpHeld))
        {
            movement.ConfigureVerticalStep(1f, 0f, MaxFallSpeed);
            return;
        }

        if (requested || JumpBufferTime == 0f)
            JumpBufferTimer = JumpBufferTime;

        if (WillLaunch)
            StartJump();
        requested = false;

        if (IsJumping)
            ApplyRise(dt);

        float scale = UpdateApex(dt);
        if (!EnableFastFall || VerticalVelocity >= 0f)
            StopFastFall();

        float fall = !IsGrounded && VerticalVelocity < 0f
            ? FallAcceleration + (IsFastFalling ? FastFallAcceleration : 0f) : 0f;
        movement.ConfigureVerticalStep(scale, fall, EffectiveMaxFallSpeed);

        JumpCooldownTimer = Tick(JumpCooldownTimer, dt);
        JumpBufferTimer = Tick(JumpBufferTimer, dt);
        CoyoteTimer = CoyoteTime > 0f ? Tick(CoyoteTimer, dt) : 0f;
        if (IsJumping)
            JumpElapsedTime += dt;
    }

    private static float Tick(float timer, float dt) => timer <= dt + 0.000001f ? 0f : timer - dt;

    private void ApplyRise(float dt)
    {
        // A released buffered tap still gets one launch step before a cut.
        if (!released && releasePending && !launched && JumpElapsedTime + 0.000001f >= MinJumpDuration)
        {
            released = true;
            if (EnableJumpCut && VerticalVelocity > 0f)
                movement.SetVerticalVelocity(VerticalVelocity * JumpCutMultiplier);
        }

        float current = VerticalVelocity;
        float acceleration = 0f;
        if (sustained && !released && JumpElapsedTime < MaxJumpDuration)
        {
            float duration = Mathf.Min(dt, MaxJumpDuration - JumpElapsedTime);
            if (releasePending && MinJumpDuration > JumpElapsedTime)
                duration = Mathf.Min(duration, MinJumpDuration - JumpElapsedTime);

            float desired = current + JumpAcceleration * launchFactor * duration;
            if (TargetRiseSpeed > 0f && desired > current)
                desired = Mathf.Min(desired, Mathf.Max(current, TargetRiseSpeed));
            acceleration = (LimitContribution(current, desired) - current) / dt;
        }

        float brake = released && ReleaseDeceleration > 0f ? ReleaseDeceleration : JumpDeceleration;
        if (current > 0f)
            acceleration -= Mathf.Min(brake, current / dt);

        movement.AddAcceleration(Vector3.up * acceleration);
    }

    private float UpdateApex(float dt)
    {
        bool eligible = IsJumping && sawRise && EnableApexHang && ApexThreshold > 0f &&
            Mathf.Abs(VerticalVelocity) <= ApexThreshold && ApexTimer < MaxApexDuration &&
            !(sustained && !released && JumpElapsedTime < MaxJumpDuration);
        if (!eligible)
        {
            IsAtApex = false;
            return 1f;
        }
        if (!IsAtApex && apexUsed)
            return 1f;

        IsAtApex = apexUsed = true;
        float duration = Mathf.Min(dt, MaxApexDuration - ApexTimer);
        ApexTimer += duration;
        return 1f + (ApexAccelerationModifier - 1f) * (duration / dt);
    }

    private void ResolveContact(CollisionFlags flags)
    {
        bool wasSupported = supported;
        supported = (flags & CollisionFlags.Below) != 0 && VerticalVelocity <= 0f;
        if ((flags & CollisionFlags.Above) != 0)
            FinishJump();

        if (supported)
        {
            if (wasSupported)
                CoyoteTimer = CoyoteTime;
            else
                Land();
        }
        else if (wasSupported && !launched && CurrentJumpCount == 0)
            CoyoteTimer = CoyoteTime;

        if (IsJumping)
        {
            if (sawRise && VerticalVelocity < -ApexThreshold)
                apexUsed = true;
            sawRise |= VerticalVelocity > 0f;
            if (ApexTimer >= MaxApexDuration || Mathf.Abs(VerticalVelocity) > ApexThreshold)
                IsAtApex = false;
        }
        launched = false;
    }
}
