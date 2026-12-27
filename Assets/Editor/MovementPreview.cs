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
        public float jumpTime, hold, secondJumpTime;
        public bool jump, secondJump, fastFall;
        public int frequency;
    }

    internal struct Sample
    {
        public float time, angularSpeed, remainingAngle;
        public Vector3 position, velocity, voluntary, target;
        public JumpState state;
        public bool reversing;
    }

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
        bool hasJump = source.TryGetComponent(out JumpComponent original) && original.enabled;
        if (!motion || hasJump != (jump != null))
        {
            Dispose();
            scene = EditorSceneManager.NewPreviewScene();
            var entity = new GameObject("Movement preview") { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(entity, scene);
            motion = entity.AddComponent<MovementComponent>();
            if (hasJump)
                jump = entity.AddComponent<JumpComponent>();
        }

        EditorUtility.CopySerializedManagedFieldsOnly(source, motion);
        if (conventional)
            motion.KeepMomentumToDirectionChange = false;
        motion.InitializePreview();
        if (hasJump)
        {
            EditorUtility.CopySerializedManagedFieldsOnly(original, jump);
            jump.InitializePreview();
        }

        int hz = scenario.frequency;
        int count = Mathf.CeilToInt(scenario.duration * hz) + 1;
        if (samples == null || samples.Length != count)
            samples = new Sample[count];
        samples[0].state = JumpState.Grounded;
        Vector3 direction = Quaternion.AngleAxis(scenario.angle, Vector3.up) * Vector3.forward;
        int launch = Mathf.RoundToInt(scenario.jumpTime * hz);
        int second = Mathf.RoundToInt(scenario.secondJumpTime * hz);
        int release = -1;
        for (int i = 0; i < samples.Length - 1; i++)
        {
            float t = (float)i / hz;
            bool pressed = jump != null && scenario.jump &&
                (i == launch || (scenario.secondJump && i == second));
            if (jump != null)
            {
                if (pressed)
                {
                    jump.RequestJump();
                    release = i + Mathf.RoundToInt(scenario.hold * hz);
                }
                if (i == release)
                    jump.ReleaseJump();
                if (scenario.fastFall && i >= release)
                    jump.RequestFastFall();
            }

            Vector3 input = t >= scenario.stopTime ? Vector3.zero :
                t >= scenario.turnTime ? direction : Vector3.forward;
            bool airborne = !motion.IsGrounded || (pressed && jump.CanJump);
            motion.SetHorizontalTargetVelocity(input * motion.MaxSpeed, airborne ? scenario.airControl : 1f);
            Vector3 position = motion.PreviewStep(samples[i].position, 1f / hz);
            samples[i + 1] = new Sample
            {
                time = (float)(i + 1) / hz,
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
        }
        return samples;
    }
}
