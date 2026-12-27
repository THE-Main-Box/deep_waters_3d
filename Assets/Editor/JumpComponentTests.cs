using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>Exercita o pipeline real com passos e contatos controlados, sem carregar cenas.</summary>
public class JumpComponentTests
{
    private GameObject entity;
    private MovementComponent movement;
    private JumpComponent jump;

    private static void Invoke(object target, string method, params object[] args)
    {
        target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(target, args);
    }

    [SetUp]
    public void CreateEntity()
    {
        entity = new GameObject("Jump test");
        movement = entity.AddComponent<MovementComponent>();
        jump = entity.AddComponent<JumpComponent>();
        // Edit Mode does not dispatch runtime lifecycle callbacks.
        Invoke(movement, "Awake");
        Invoke(jump, "Awake");
        Invoke(jump, "OnEnable");
        movement.UseGravity = false;
        Contact(CollisionFlags.Below);
    }

    [TearDown]
    public void DestroyEntity() => Object.DestroyImmediate(entity);

    private void Contact(CollisionFlags flags) => Invoke(jump, "ResolveContact", flags);

    private void Step(float dt = 0.02f, CollisionFlags flags = CollisionFlags.None)
    {
        Invoke(movement, "IntegrateContributions", dt);
        if ((flags.HasFlag(CollisionFlags.Below) && jump.VerticalVelocity < 0f) ||
            (flags.HasFlag(CollisionFlags.Above) && jump.VerticalVelocity > 0f))
            movement.SetVerticalVelocity(0f);
        Contact(flags);
    }

    private void Launch()
    {
        jump.RequestJump();
        Step();
    }

    [TestCase(-4f, 5f)]
    [TestCase(3f, 8f)]
    public void NegativeOnlyPreservesHorizontal(float initial, float expected)
    {
        movement.ApplyImpulse(new Vector3(-2f, initial, 3f));
        jump.RequestJump();
        Step(0.02f, CollisionFlags.Below);
        Assert.AreEqual(new Vector3(-2f, expected, 3f), movement.Velocity);
        Assert.AreEqual(1, jump.CurrentJumpCount);
        Assert.IsFalse(jump.CanJump);
        Assert.IsFalse(jump.CanCoyoteJump);
    }

    [TestCase(0.08f, true)]
    [TestCase(0.13f, false)]
    public void WalkOff(float elapsed, bool allowed)
    {
        Step();
        Step(elapsed);
        Assert.AreEqual(allowed, jump.CanCoyoteJump);
        Launch();
        Assert.AreEqual(allowed, jump.IsJumping);
        Assert.IsFalse(jump.CanCoyoteJump);
    }

    [Test]
    public void ExpiredGroundSlotIsNotAnExtraAirJump()
    {
        jump.MaxJumpCount = 2;
        jump.AirJumpMultiplier = 0.5f;
        Step();
        Step(0.2f);
        Assert.AreEqual(1, jump.RemainingJumpCount);
        Launch();
        Assert.AreEqual(2.5f, jump.VerticalVelocity);
        Assert.AreEqual(0, jump.RemainingJumpCount);
        Assert.AreEqual(1, jump.CurrentJumpCount);
    }

    [TestCase(0.04f, true)]
    [TestCase(0.2f, false)]
    public void ReleasedBufferSurvivesLandingOnlyWithinWindow(float wait, bool executes)
    {
        Launch();
        movement.SetVerticalVelocity(-1f);
        jump.RequestJump();
        jump.ReleaseJump();
        Step(wait, CollisionFlags.Below);
        Step();
        Assert.AreEqual(executes, jump.IsJumping);
        Assert.IsFalse(jump.HasBufferedJump);
        movement.SetVerticalVelocity(0f);
        Step(0.02f, CollisionFlags.Below);
        Step();
        Assert.IsFalse(jump.IsJumping);
    }

    [Test]
    public void CutWaitsForMinimumAndRunsOnce()
    {
        jump.EnableJumpCut = true;
        jump.MinJumpDuration = 0.1f;
        Launch();
        jump.ReleaseJump();
        Step(0.08f);
        Assert.AreEqual(5f, jump.VerticalVelocity);
        Step();
        Step();
        Assert.AreEqual(2.5f, jump.VerticalVelocity);
        movement.SetVerticalVelocity(-2f);
        Step();
        Assert.AreEqual(-2f, jump.VerticalVelocity);
    }

    [TestCase(0.01f, 30)]
    [TestCase(0.1f, 3)]
    public void SustainedUsesFractionalLastStep(float dt, int steps)
    {
        jump.JumpMode = JumpMode.Sustained;
        jump.MaxJumpDuration = 0.15f;
        jump.RequestJump();
        for (int i = 0; i < steps; ++i)
            Step(dt);
        Assert.AreEqual(3f, jump.VerticalVelocity, 0.0001f);
        Assert.IsTrue(jump.IsJumping);
    }

    [Test]
    public void CeilingOverridesMinimum()
    {
        jump.JumpMode = JumpMode.Sustained;
        jump.MinJumpDuration = 1f;
        jump.RequestJump();
        Step(0.02f, CollisionFlags.Above);
        Step();
        Assert.IsFalse(jump.IsJumping);
        Assert.AreEqual(0f, jump.VerticalVelocity);
    }

    [TestCase(2f, 7f)]
    [TestCase(-2f, 5f)]
    public void CooldownDefersAdditionalJump(float speed, float expected)
    {
        jump.MaxJumpCount = 2;
        jump.JumpCooldown = 0.06f;
        Launch();
        movement.SetVerticalVelocity(speed);
        jump.RequestJump();
        Step(0.04f);
        Assert.IsTrue(jump.HasBufferedJump);
        Step();
        Assert.AreEqual(expected, jump.VerticalVelocity);
        Assert.AreEqual(2, jump.CurrentJumpCount);
    }

    [Test]
    public void AutoJumpDoesNotSpendAirSlots()
    {
        jump.MaxJumpCount = 3;
        jump.AutoJump = true;
        Launch();
        Step();
        Assert.AreEqual(1, jump.CurrentJumpCount);
        movement.SetVerticalVelocity(-1f);
        Step(0.02f, CollisionFlags.Below);
        Step();
        Assert.AreEqual(5f, jump.VerticalVelocity);
        jump.AutoJump = false;
        movement.SetVerticalVelocity(-1f);
        Step(0.02f, CollisionFlags.Below);
        Step();
        Assert.IsFalse(jump.IsJumping);
    }

    [Test]
    public void FastFallOnlyAddsToDescentAndPreservesExternalExcess()
    {
        jump.EnableFastFall = true;
        jump.MaxFastFallSpeed = 3f;
        Launch();
        jump.RequestFastFall();
        Assert.IsFalse(jump.IsFastFalling);
        movement.SetVerticalVelocity(-1f);
        jump.RequestFastFall();
        Step(0.1f);
        Assert.AreEqual(-3f, jump.VerticalVelocity);
        movement.ApplyImpulse(Vector3.down * 5f);
        Step();
        Assert.AreEqual(-8f, jump.VerticalVelocity);
        Step(0.02f, CollisionFlags.Below);
        Assert.IsFalse(jump.IsFastFalling);
    }

    [Test]
    public void ApexScalesLocalGravityOnlyOnce()
    {
        jump.EnableApexHang = true;
        jump.MaxApexDuration = 0.04f;
        jump.ApexAccelerationModifier = 0f;
        Launch();
        movement.UseGravity = true;
        movement.SetVerticalVelocity(0.1f);
        Step();
        Assert.IsTrue(jump.IsAtApex);
        Assert.AreEqual(0.1f, jump.VerticalVelocity);
        Step();
        Step();
        Assert.IsFalse(jump.IsAtApex);
        Assert.AreEqual(0.1f + Physics.gravity.y * 0.02f, jump.VerticalVelocity, 0.0001f);
    }

    [Test]
    public void IndependentAxesAndCancel()
    {
        movement.SpeedMultiplier = new Vector3(-1f, 1f, 1f);
        movement.Drag = new Vector3(0f, 10f, 0f);
        movement.SetHorizontalTargetVelocity(Vector3.right * 5f);
        jump.RequestJump();
        Step(0.1f);
        Assert.AreEqual(-1.2f, movement.Velocity.x, 0.0001f);
        Assert.AreEqual(2.5f, jump.VerticalVelocity);
        jump.CancelJump();
        Assert.IsFalse(jump.IsJumping);
        Assert.AreEqual(2.5f, jump.VerticalVelocity);
    }

    [TestCase(JumpMode.Impulse, 12f)]
    [TestCase(JumpMode.VelocityOverride, 10f)]
    [TestCase(JumpMode.VelocityScale, 4f)]
    [TestCase(JumpMode.Sustained, 2.8f)]
    public void ModeAppliesEachFactorOnce(JumpMode mode, float expected)
    {
        jump.JumpMode = mode;
        jump.JumpMultiplier = 2f;
        jump.VerticalVelocityMultiplier = 0.5f;
        movement.SetVerticalVelocity(4f);
        Launch();
        Assert.AreEqual(expected, jump.VerticalVelocity, 0.0001f);
    }

    [Test]
    public void ReleaseBrakeReplacesNormalBrake()
    {
        jump.JumpDeceleration = 1f;
        jump.ReleaseDeceleration = 5f;
        Launch();
        jump.ReleaseJump();
        Step(0.1f);
        Assert.AreEqual(4.48f, jump.VerticalVelocity, 0.0001f);
    }

    [Test]
    public void DisableClearsRequestsWithoutRefund()
    {
        Launch();
        jump.RequestJump();
        Step();
        Invoke(jump, "OnDisable");
        Invoke(jump, "OnEnable");
        Assert.IsFalse(jump.HasBufferedJump);
        Assert.IsFalse(jump.IsJumpHeld);
        Assert.IsFalse(jump.CanJump);
    }

    [Test]
    public void ActualControllerStopsAtCeilingAndLands()
    {
        var floor = new GameObject("Test floor");
        var ceiling = new GameObject("Test ceiling");
        try
        {
            Vector3 origin = new Vector3(300f, 300f, 300f);
            entity.transform.position = origin;
            floor.transform.position = origin + Vector3.down * 1.6f;
            ceiling.transform.position = origin + Vector3.up * 2.3f;
            floor.AddComponent<BoxCollider>().size = new Vector3(5f, 1f, 5f);
            ceiling.AddComponent<BoxCollider>().size = new Vector3(5f, 1f, 5f);
            Physics.SyncTransforms();

            void Move()
            {
                Invoke(movement, "IntegrateContributions", 0.1f);
                Invoke(movement, "MoveAndResolveCollisions");
            }

            movement.SetVerticalVelocity(-4f);
            Move();
            Assert.IsTrue(movement.IsGrounded);
            jump.MinJumpDuration = 1f;
            jump.RequestJump();
            Move();
            Assert.IsTrue(jump.IsJumping);
            Move();
            Assert.IsFalse(jump.IsJumping);
            Assert.AreEqual(0f, jump.VerticalVelocity);
            movement.SetVerticalVelocity(-10f);
            Move();
            Assert.IsTrue(jump.IsGrounded);
            Assert.AreEqual(1, jump.RemainingJumpCount);
        }
        finally
        {
            Object.DestroyImmediate(floor);
            Object.DestroyImmediate(ceiling);
        }
    }

    [Test]
    public void ZeroWindowsDoNotQueueOrGrantGroundJumps()
    {
        jump.CoyoteTime = jump.JumpBufferTime = 0f;
        Step();
        Assert.IsFalse(jump.CanJump);
        jump.RequestJump();
        Step(0.02f, CollisionFlags.Below);
        Step(0.02f, CollisionFlags.Below);
        Assert.IsFalse(jump.IsJumping);
        Assert.IsFalse(jump.HasBufferedJump);
        Launch();
        Assert.IsTrue(jump.IsJumping);
    }

    [Test]
    public void FallLimitOnlyAffectsLocalForces()
    {
        movement.UseGravity = true;
        jump.FallAcceleration = 30f;
        jump.MaxFallSpeed = 4f;
        jump.EnableApexHang = true;
        Step();
        movement.SetVerticalVelocity(-3.9f);
        movement.AddAcceleration(Vector3.down * 10f);
        Step(0.1f);
        Assert.AreEqual(-5f, jump.VerticalVelocity, 0.0001f);
        Assert.IsFalse(jump.IsAtApex);
        Assert.IsFalse(jump.IsJumping);
    }

    [Test]
    public void SustainedReleaseStopsTheMotor()
    {
        jump.JumpMode = JumpMode.Sustained;
        jump.TargetRiseSpeed = 1.5f;
        jump.RequestJump();
        Step(0.1f);
        Assert.AreEqual(1.5f, jump.VerticalVelocity);
        jump.ReleaseJump();
        jump.TargetRiseSpeed = 10f;
        Step();
        Assert.AreEqual(1.5f, jump.VerticalVelocity);
    }

    [TestCase("jumpAcceleration", "<JumpAcceleration>k__BackingField")]
    [TestCase("maxRiseSpeed", "<TerminalVelocity>k__BackingField")]
    public void PreservesSceneMigrationAliases(string field, string oldName)
    {
        var info = typeof(JumpComponent).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
        var alias = info.GetCustomAttribute<UnityEngine.Serialization.FormerlySerializedAsAttribute>();
        Assert.AreEqual(oldName, alias.oldName);
    }
}
