using System;
using UnityEngine;
using Sample = MovementPreview.Sample;

/// <summary>One sampled graph. Physical results, display resolution and view are independent.</summary>
internal sealed class MovementLabGraph
{
    internal enum Kind { Speed, Jump, Turn }
    internal enum Handle { None, Speed, Acceleration, Drive, Brake, Stop, Peak, Launch, Thrust, Fall, Landing, Sustain, Cut, Turn, Retention }
    internal struct Control
    {
        internal Handle id;
        internal int index;
        internal string label;
    }

    internal readonly MovementLabDraft Draft = new MovementLabDraft();
    internal readonly Control[] Controls = new Control[7];
    internal int ControlCount;
    internal Kind Chart;
    internal float Duration = 4f, Release = 1f, TurnAt = 1f, Angle = 90f;
    internal bool RetentionView;
    internal int GraphResolution = 256, DragResolution = 64, GridDensity = 8, MaxSimulationSteps = 4096, PreviewRate = 30;
    internal float SimulationTimeStep = 0.01f, PreviewTimeStep = 0.02f;
    internal bool Approximate { get; private set; }
    internal bool Pending { get; private set; }
    internal string Notice { get; private set; }
    internal string Limit;
    internal int Count => Draft.Preview.Count;
    internal float Step { get; private set; }
    internal float MaxValue { get; private set; }
    internal float EndTime => (Count - 1) * Step;
    internal int Revision { get; private set; }
    internal Sample[] Samples = Array.Empty<Sample>();
    private float[] values = Array.Empty<float>();
    private double nextPreview;
    private int peak, firstFall, releaseIndex, turnStart;
    private float startAngle;
    private bool reversed, reverseAtStart;
    private MovementComponent M => Draft.Motion;
    private JumpComponent J => Draft.Jump;

    internal void Invalidate() => Pending = true;

    // Called from the editor update loop only. Mouse-up bypasses the preview throttle.
    internal bool Recalculate(double now, bool dragging)
    {
        if (!Pending || (dragging && now < nextPreview))
            return false;
        Pending = false;
        nextPreview = dragging ? now + 1.0 / PreviewRate : 0;
        Step = dragging && PreviewTimeStep > 0f ? Mathf.Max(SimulationTimeStep, PreviewTimeStep) : SimulationTimeStep;
        Approximate = Step != SimulationTimeStep;
        int capacity = MaxSimulationSteps + 1;
        if (Samples.Length < capacity)
        {
            Samples = new Sample[capacity];
            values = new float[capacity];
        }

        if (!M.KeepMomentumToDirectionChange || !M.EnableTurnSpeedLoss)
            RetentionView = false;
        bool jumping = Chart == Kind.Jump;
        var scenario = new MovementPreview.Scenario
        {
            duration = Duration, airControl = 1f, angle = Chart == Kind.Turn ? Angle : 0f,
            turnTime = TurnAt, stopTime = jumping ? 0f : Chart == Kind.Speed ? Release : Duration + 1f,
            jump = jumping, hold = jumping && J && J.EnableJumpCut ? 0f : Duration + 1f
        };
        Draft.Preview.Simulate(scenario, Step, Samples, MaxSimulationSteps, Chart != Kind.Turn);
        Notice = Draft.Preview.Warning;
        ControlCount = peak = firstFall = 0;
        MaxValue = 0f;
        Revision++;
        if (Count < 2)
            return true;

        releaseIndex = Mathf.Clamp(Mathf.CeilToInt(Release / Step - 0.00001f), 1, Count - 1);
        turnStart = Mathf.Clamp(Mathf.CeilToInt(TurnAt / Step - 0.00001f), 1, Count - 1);
        var initial = Samples[turnStart].voluntary;
        int firstAligned = 0;
        startAngle = turnStart + 1 < Count ? Vector3.Angle(initial, Samples[turnStart + 1].target) : 0f;
        reversed = turnStart + 1 < Count && Samples[turnStart + 1].reversing;
        float reference = reversed ? 180f : 90f;
        float retention = reference == 180f ? M.ReverseMomentumRetention : M.MomentumRetention;
        for (int i = 0; i < Count; i++)
        {
            var s = Samples[i];
            float value;
            if (jumping)
            {
                value = s.position.y;
                if (firstFall == 0 && s.velocity.y < 0f)
                    firstFall = i;
            }
            else if (Chart == Kind.Turn)
            {
                float angle = i <= turnStart ? 0f : Vector3.Angle(initial, s.voluntary);
                if (i > turnStart && firstAligned == 0 && s.remainingAngle == 0f &&
                    s.voluntary.sqrMagnitude > 0f && Vector3.Angle(s.voluntary, s.target) < 0.1f)
                    firstAligned = i;
                value = RetentionView ? (angle == 0f ? 100f : 100f * Mathf.Pow(retention, angle / reference)) : angle;
            }
            else
                value = new Vector2(s.velocity.x, s.velocity.z).magnitude;
            values[i] = value;
            if (value > MaxValue)
            {
                MaxValue = value;
                peak = i;
            }
        }
        if (Chart == Kind.Speed)
            SpeedControls();
        else if (jumping)
            JumpControls();
        else
            TurnControls(firstAligned);
        return true;
    }

    internal Vector2 Point(int index) => new Vector2(index * Step, values[index]);

    private void Add(Handle id, int index, string label)
    {
        if (index >= 0 && index < Count)
            Controls[ControlCount++] = new Control { id = id, index = index, label = label };
    }

    private bool HorizontalGravity => M.UseGravity && (Physics.gravity.x != 0f || Physics.gravity.z != 0f);

    private void SpeedControls()
    {
        if (releaseIndex >= Count - 1 || HorizontalGravity || M.Drag.z < 0f || M.SpeedMultiplier.z == 0f ||
            M.AccelerationMultiplier.z <= 0f || MaxValue <= 0f)
        {
            Notice ??= "Use velocidade e aceleração positivas, arrasto Z ≥ 0 e gravidade sem XZ para editar os pontos.";
            return;
        }

        int knee = 1;
        while (knee < releaseIndex && values[knee] < values[releaseIndex] - 0.00001f)
            knee++;
        bool plateau = knee + 1 < releaseIndex;
        if (plateau)
            Add(Handle.Acceleration, knee, "Arrancada ↔");
        if (releaseIndex > 1)
            Add(Handle.Speed, plateau ? (knee + releaseIndex) / 2 : releaseIndex, "Velocidade ↕");
        if (knee >= 2)
            Add(Handle.Drive, knee / 2, "Aceleração ↕");
        if (Count - 1 - releaseIndex >= 3 && M.DecelerationMultiplier.z > 0f)
            Add(Handle.Brake, (releaseIndex + Count - 1) / 2, "Freio ↕");
        if (!plateau)
            Notice ??= "Sem patamar. Arraste a aceleração para cima ou aumente o tempo até soltar.";
        if (values[Count - 1] <= 0.00001f && M.DecelerationMultiplier.z > 0f)
            Add(Handle.Stop, Count - 1, "Parada ↔");
    }

    private void JumpControls()
    {
        if (!J || peak == 0)
        {
            Notice = !J ? "Selecione uma entidade com JumpComponent ativo." :
                J.JumpMode == JumpMode.VelocityScale ? "VelocityScale parte do repouso. Multiplicar zero não gera impulso." :
                "Sem subida. Confira a força, o multiplicador e a gravidade.";
            return;
        }

        int cut = Mathf.Max(1, Mathf.CeilToInt((J.MinJumpDuration - 0.000001f) / Step));
        if (J.EnableJumpCut && cut <= peak)
            Add(Handle.Cut, cut, "Corte ↔");
        if (J.JumpMode == JumpMode.Sustained)
        {
            if (J.MaxJumpDuration <= EndTime && (!J.EnableJumpCut || J.MaxJumpDuration + Step < J.MinJumpDuration))
                Add(Handle.Sustain, Mathf.Max(1, Mathf.RoundToInt(J.MaxJumpDuration / Step)), "Motor ↔");
        }
        else if (firstFall > 0 && !J.EnableJumpCut && !J.EnableApexHang && J.JumpMultiplier > 0f && M.Drag.y >= 0f && Gravity > 0f)
            Add(Handle.Peak, peak, "Ápice ↕ ↔");
        else
            Notice ??= "Para inverter o ápice, desligue o corte e o Apex Hang e use gravidade descendente e arrasto Y ≥ 0.";

        // Vertical handles solve for the height at a fixed integration step.
        if (!J.EnableApexHang && !J.EnableJumpCut && M.Drag.y >= 0f && J.JumpMultiplier > 0f)
        {
            if (J.JumpMode == JumpMode.Sustained && J.TargetRiseSpeed == 0 && J.MaxRiseSpeed == 0 &&
                J.JumpDeceleration == 0 && J.MaxJumpDuration >= 3 * Step && peak >= 3)
                Add(Handle.Thrust, Mathf.Min(peak, Mathf.FloorToInt(J.MaxJumpDuration / Step)) / 2, "Aceleração ↕");
            else if ((J.JumpMode == JumpMode.Impulse || J.JumpMode == JumpMode.VelocityOverride) && peak >= 3)
                Add(Handle.Launch, peak / 2, "Impulso ↕");
        }
        if (firstFall > 0 && !J.EnableApexHang &&
            J.MaxFallSpeed == 0f && M.Drag.y >= 0f && Gravity > 0f &&
            (J.JumpMode != JumpMode.Sustained || J.MaxJumpDuration <= firstFall * Step))
        {
            if (Count - 1 - firstFall >= 3)
                Add(Handle.Fall, (firstFall + Count - 1) / 2, "Queda ↕");
            if (Samples[Count - 1].state == JumpState.Grounded)
                Add(Handle.Landing, Count - 1, "Pouso ↔");
        }
    }

    private void TurnControls(int aligned)
    {
        if (!M.KeepMomentumToDirectionChange || M.DirectionChangeSpeed <= 0f ||
            startAngle < 0.01f || turnStart + 1 >= Count || Samples[turnStart + 1].remainingAngle <= 0f)
        {
            Notice ??= "Ajuste o giro e a arrancada. É preciso uma transição angular de mais de um passo.";
            return;
        }
        if (aligned == 0)
        {
            Notice ??= "O giro não terminou. Aumente a duração ou a velocidade angular.";
            return;
        }
        if (M.Drag.x != M.Drag.z || HorizontalGravity || M.AccelerationMultiplier.x < 0f ||
            M.AccelerationMultiplier.z < 0f)
        {
            Notice = "A inversão angular exige arrasto X e Z iguais, aceleração não negativa e gravidade sem XZ.";
            return;
        }
        if (RetentionView)
            Add(Handle.Retention, aligned, "Retenção ↕");
        else
            Add(Handle.Turn, aligned, "Fim do giro ↔");
    }

    private float Gravity => M.UseGravity ? -Physics.gravity.y : 0f;

    // For v' = (v + a·dt)/(1 + d·dt), distance = v0·A + a·B.
    // No runtime integration is repeated by these inverse relations.
    private static double A(double d, double dt, int n) =>
        d < 0.000001 ? n * dt : (1d - Math.Pow(1d + d * dt, -n)) / d;

    private static double B(double d, double dt, int n) =>
        d < 0.000001 ? n * (n + 1d) * dt * dt / 2d : (n * dt - A(d, dt, n)) / d;

    private float Bound(float value, float min, float max)
    {
        float result = Mathf.Clamp(value, min, Mathf.Max(min, max));
        if (result != value)
            Limit = "Pedido limitado ao intervalo alcançável. O gráfico mostra o resultado simulado.";
        return result;
    }

    // The peak is the last positive velocity sample. Find its step from the closed form,
    // bounded by log2(MaxSimulationSteps), without rerunning the physics pipeline.
    private float LaunchForHeight(float height)
    {
        double d = M.Drag.y, dt = SimulationTimeStep, g = Gravity + J.JumpDeceleration;
        int lo = 1, hi = Mathf.Min(MaxSimulationSteps, Mathf.CeilToInt(Duration / SimulationTimeStep));
        while (lo < hi)
        {
            int n = (lo + hi) / 2;
            double a = A(d, dt, n);
            double upperSpeed = g * A(d, dt, n + 1) * Math.Pow(1d + d * dt, n + 1);
            if (upperSpeed * a - g * B(d, dt, n) < height)
                lo = n + 1;
            else
                hi = n;
        }
        return (float)((height + g * B(d, dt, lo)) / A(d, dt, lo));
    }

    // Keep the definitive anchors fixed even when preview dt changes.
    private float releasedAt, releasedSpeed, fallAt, cutLimit, turnAt, angleAtStart;
    private Sample fallStart;
    private int riseSteps, descentSteps, driveSteps, brakeSteps;

    internal void BeginDrag()
    {
        for (int i = 0; i < ControlCount; i++)
        {
            var control = Controls[i];
            if (control.id == Handle.Launch || control.id == Handle.Thrust)
                riseSteps = Mathf.Max(1, control.index);
            if (control.id == Handle.Fall)
                descentSteps = control.index - firstFall;
            if (control.id == Handle.Brake)
                brakeSteps = control.index - releaseIndex;
            if (control.id == Handle.Drive)
                driveSteps = control.index;
        }
        releasedAt = releaseIndex * Step;
        releasedSpeed = values[releaseIndex];
        fallAt = firstFall * Step;
        fallStart = Samples[firstFall];
        cutLimit = peak * Step;
        turnAt = turnStart * Step;
        angleAtStart = startAngle;
        reverseAtStart = reversed;
    }

    internal void Drag(Handle id, Vector2 point, bool horizontal)
    {
        Limit = null;
        float dt = SimulationTimeStep;
        bool vertical = id == Handle.Speed || id == Handle.Retention || id == Handle.Fall || id == Handle.Launch ||
            id == Handle.Thrust || id == Handle.Brake || id == Handle.Drive || id == Handle.Peak && !horizontal;
        float time = vertical ? dt : Bound(point.x, dt, Mathf.Min(Duration, dt * MaxSimulationSteps));
        float z = M.Drag.z;
        switch (id)
        {
            case Handle.Speed:
                float max = Draft.Field("maxAcceleration").floatValue * M.AccelerationMultiplier.z;
                float reached = (float)(max * A(z, dt, Mathf.CeilToInt(Release / dt - 0.00001f)));
                Draft.Set("maxSpeed", Bound(point.y, 0f, reached) * (1f + z * dt) / Mathf.Abs(M.SpeedMultiplier.z));
                break;
            case Handle.Drive:
            case Handle.Acceleration:
                int steps = vertical ? driveSteps : Mathf.RoundToInt(Bound(time, dt, Release) / dt);
                float plateau = M.MaxSpeed * Mathf.Abs(M.SpeedMultiplier.z) / (1f + dt * z);
                float target = vertical ? Bound(point.y, 0, plateau) : plateau;
                Draft.Set("maxAcceleration", target / (float)A(z, dt, steps) / M.AccelerationMultiplier.z);
                break;
            case Handle.Brake:
            case Handle.Stop:
                int n = vertical ? brakeSteps : Mathf.Max(1, Mathf.RoundToInt((time - releasedAt) / dt));
                if (!vertical && time <= releasedAt)
                    Limit = "A parada exige ao menos um passo após soltar.";
                var brake = Draft.Field("deceleration");
                Vector3 rates = brake.vector3Value;
                float coast = (float)(releasedSpeed * Math.Pow(1d + z * dt, -n));
                float desired = vertical ? Bound(point.y, 0, coast) : 0;
                rates.z = (coast - desired) / (float)A(z, dt, n) / M.DecelerationMultiplier.z;
                brake.vector3Value = rates;
                Draft.Edit(brake);
                break;
            case Handle.Launch:
                double a = A(M.Drag.y, dt, riseSteps);
                double b = B(M.Drag.y, dt, riseSteps);
                float g = Gravity + J.JumpDeceleration;
                float launch = (float)((point.y + g * b) / a);
                float minimum = (float)(g * a * Math.Pow(1d + M.Drag.y * dt, riseSteps));
                Draft.Set("jumpSpeed", Bound(launch, minimum, J.MaxRiseSpeed > 0 ? J.MaxRiseSpeed : float.MaxValue) / J.JumpMultiplier);
                break;
            case Handle.Thrust:
                float thrust = (float)(Bound(point.y, 0, float.MaxValue) / B(M.Drag.y, dt, riseSteps));
                Draft.Set("jumpAcceleration", (thrust + Gravity) / J.JumpMultiplier);
                break;
            case Handle.Fall:
                double baseline = fallStart.position.y + fallStart.velocity.y * A(M.Drag.y, dt, descentSteps);
                double descent = (baseline - Bound(point.y, 0, fallStart.position.y)) / B(M.Drag.y, dt, descentSteps);
                Draft.Set("fallAcceleration", Bound((float)descent - Gravity, 0, float.MaxValue));
                break;
            case Handle.Peak:
                if (!horizontal)
                {
                    float speed = LaunchForHeight(Bound(point.y, 0f, float.MaxValue));
                    Draft.Set("jumpSpeed", Bound(speed, 0f, J.MaxRiseSpeed > 0f ? J.MaxRiseSpeed : float.MaxValue) / J.JumpMultiplier);
                }
                else
                {
                    float impulse = J.JumpSpeed * J.JumpMultiplier;
                    if (J.MaxRiseSpeed > 0f)
                        impulse = Mathf.Min(impulse, J.MaxRiseSpeed);
                    double stepsToApex = Math.Round(time / dt) + 0.5d;
                    double divisor = M.Drag.y < 0.000001f ? stepsToApex * dt :
                        (Math.Pow(1d + M.Drag.y * dt, stepsToApex) - 1d) / M.Drag.y;
                    Draft.Set("jumpDeceleration", Bound((float)(impulse / divisor) - Gravity, 0f, float.MaxValue));
                }
                break;
            case Handle.Landing:
                time = Bound(time, fallAt + dt, Duration);
                int fallSteps = Mathf.Max(1, Mathf.RoundToInt((time - fallAt) / dt));
                var fall = fallStart;
                double force = (fall.position.y + fall.velocity.y * A(M.Drag.y, dt, fallSteps)) / B(M.Drag.y, dt, fallSteps);
                Draft.Set("fallAcceleration", Bound((float)force - Gravity, 0f, float.MaxValue));
                break;
            case Handle.Sustain:
                Draft.Set("maxJumpDuration", J.EnableJumpCut ? Bound(time, dt, J.MinJumpDuration) : time);
                break;
            case Handle.Cut:
                Draft.Set("minJumpDuration", Bound(time, dt, cutLimit));
                break;
            case Handle.Turn:
                float invAccel = M.DirectionChangeAcceleration > 0f ? 1f / M.DirectionChangeAcceleration : 0f;
                float invBrake = M.DirectionChangeDeceleration > 0f ? 1f / M.DirectionChangeDeceleration : 0f;
                float half = (invAccel + invBrake) * 0.5f;
                float fastest = 2f * Mathf.Sqrt(half * angleAtStart);
                float duration = Bound(time - turnAt, Mathf.Max(dt, fastest), Duration);
                Draft.Set("directionChangeSpeed", 2f * angleAtStart /
                    (duration + Mathf.Sqrt(Mathf.Max(0f, duration * duration - fastest * fastest))));
                break;
            case Handle.Retention:
                bool reverse = reverseAtStart;
                Draft.Set(reverse ? "reverseMomentumRetention" : "momentumRetention",
                    Mathf.Pow(Bound(point.y / 100f, 0f, 1f), (reverse ? 180f : 90f) / angleAtStart));
                break;
        }
        Invalidate();
    }
}
