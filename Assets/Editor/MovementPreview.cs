using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Amostra o pipeline em Edit Mode sem clonar scripts de entrada ou alterar o alvo.</summary>
internal sealed class MovementPreview : System.IDisposable
{
    internal struct Scenario
    {
        public float duration, turnTime, angle, stopTime, airControl;
        public float jumpTime, hold;
        public bool jump;
        public int frequency;
    }

    internal struct Sample
    {
        public float time, angularSpeed, remainingAngle;
        public Vector3 position, velocity, voluntary, target;
        public JumpState state;
        public bool reversing;
    }

    internal MovementComponent Motion => motion;
    internal JumpComponent Jump => jump;
    internal int Count { get; private set; }
    internal int Runs { get; private set; }
    internal string Warning { get; private set; }
    private Scene scene;
    private MovementComponent motion;
    private JumpComponent jump;

    // One-shot entry point for callers that do not own a window.
    internal static Sample[] Run(MovementComponent source, Scenario scenario, bool conventional = false)
    {
        using var preview = new MovementPreview();
        return preview.Calculate(source, scenario, conventional, null);
    }

    public void Dispose()
    {
        if (scene.IsValid())
            EditorSceneManager.ClosePreviewScene(scene);
        scene = default;
        motion = null;
        jump = null;
    }

    internal Sample[] Calculate(MovementComponent source, Scenario scenario, bool conventional, Sample[] samples)
    {
        Load(source);
        if (conventional)
            motion.KeepMomentumToDirectionChange = false;
        int count = Mathf.CeilToInt(scenario.duration * scenario.frequency) + 1;
        if (samples == null || samples.Length != count)
            samples = new Sample[count];
        Simulate(scenario, 1f / scenario.frequency, samples, count - 1, false);
        return samples;
    }

    // The editor only reads from the real entity on selection and Revert.
    internal void Load(MovementComponent source)
    {
        bool hasJump = source.TryGetComponent(out JumpComponent original) && original.enabled;
        if (!motion || hasJump != (jump != null))
        {
            Dispose();
            scene = EditorSceneManager.NewPreviewScene();
            var entity = new GameObject("Movement preview") { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(entity, scene);
            motion = entity.AddComponent<MovementComponent>();
            if (hasJump)
                jump = entity.AddComponent<JumpComponent>();
        }

        EditorUtility.CopySerializedManagedFieldsOnly(source, motion);
        if (hasJump)
            EditorUtility.CopySerializedManagedFieldsOnly(original, jump);
    }

    /// <summary>Replays the temporary configuration using the actual runtime integration.</summary>
    internal void Simulate(Scenario scenario, float dt, Sample[] samples, int maxSteps, bool stopAtRest = true)
    {
        Runs++;
        Warning = null;
        motion.InitializePreview();
        if (jump != null)
            jump.InitializePreview();

        int limit = Mathf.Min(maxSteps, samples.Length - 1);
        int steps = Mathf.Min(limit, Mathf.CeilToInt(scenario.duration / dt));
        Count = 1;
        samples[0] = new Sample { state = JumpState.Grounded };
        Vector3 direction = Quaternion.AngleAxis(scenario.angle, Vector3.up) * Vector3.forward;
        int stop = Mathf.CeilToInt(scenario.stopTime / dt - 0.00001f);
        int turn = Mathf.CeilToInt(scenario.turnTime / dt - 0.00001f);
        int launch = Mathf.RoundToInt(scenario.jumpTime / dt);
        int release = launch + Mathf.RoundToInt(scenario.hold / dt);
        for (int i = 0; i < steps; i++)
        {
            bool pressed = jump != null && scenario.jump && i == launch;
            if (pressed)
                jump.RequestJump();
            if (jump != null && scenario.jump && i == release)
                jump.ReleaseJump();

            Vector3 input = i >= stop ? Vector3.zero :
                i >= turn ? direction : Vector3.forward;
            bool airborne = !motion.IsGrounded || (pressed && jump.CanJump);
            motion.SetHorizontalTargetVelocity(input * motion.MaxSpeed, airborne ? scenario.airControl : 1f);
            Vector3 position = motion.PreviewStep(samples[i].position, dt);
            if (!float.IsFinite(position.sqrMagnitude) || !float.IsFinite(motion.Velocity.sqrMagnitude))
            {
                Warning = "Simulação interrompida por valores não finitos. Confira resistência e multiplicadores.";
                return;
            }
            Count++;
            samples[i + 1] = new Sample
            {
                time = (i + 1) * dt,
                position = position,
                velocity = motion.Velocity,
                voluntary = motion.VoluntaryVelocity,
                target = motion.EffectiveTargetVelocity,
                remainingAngle = motion.DirectionChangeAngle,
                angularSpeed = motion.CurrentDirectionChangeSpeed,
                reversing = motion.IsReversing,
                state = jump != null ? jump.State : motion.IsGrounded ? JumpState.Grounded :
                    motion.Velocity.y > 0f ? JumpState.Rising : JumpState.Falling
            };
            if (stopAtRest && i >= launch && motion.IsGrounded &&
                (scenario.jump || (i >= stop && motion.Velocity.sqrMagnitude < 1e-10f)))
                return;
        }
        if (stopAtRest || steps * dt + 0.00001f < scenario.duration)
            Warning = steps == limit ? "Limite de passos atingido." : "Fim do intervalo sem pouso ou parada.";
    }
}
