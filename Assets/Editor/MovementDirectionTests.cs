using NUnit.Framework;
using UnityEngine;
using UnityEditor.SceneManagement;

public class MovementDirectionTests
{
    private GameObject entity;
    private MovementComponent motion;
    private MovementPreview.Scenario scenario;

    [SetUp]
    public void Setup()
    {
        entity = new GameObject("Test motion");
        motion = entity.AddComponent<MovementComponent>();
        motion.KeepMomentumToDirectionChange = true;
        scenario = new MovementPreview.Scenario
        {
            duration = 2f, frequency = 60, turnTime = 1f, angle = 90f, stopTime = 3f, airControl = 0.3f
        };
    }

    [TearDown]
    public void Cleanup() => Object.DestroyImmediate(entity);

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    public void QuarterTurnKeepsSpeed(int hz)
    {
        scenario.frequency = hz;
        var frames = MovementPreview.Run(motion, scenario);
        for (int i = hz; i <= 2 * hz; i++)
            Assert.AreEqual(5f, frames[i].velocity.magnitude, 0.001f);
        Assert.AreEqual(5f, frames[2 * hz].velocity.x, 0.001f);
        float elapsed = (float)(hz / 4) / hz;
        Assert.AreEqual(90f - 720f * elapsed * elapsed, frames[hz + hz / 4].remainingAngle, 0.002f);
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    public void ReverseOnlyChangesDirectionByDefault(int hz)
    {
        scenario.frequency = hz;
        scenario.angle = 180f;
        var frames = MovementPreview.Run(motion, scenario);
        Assert.IsTrue(frames[hz + 1].reversing);
        Assert.AreEqual(-5f, frames[hz + Mathf.CeilToInt(0.75f * hz)].velocity.z, 0.002f);
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    public void TurningDuringStartupAcceleratesLikeStraightMovement(int hz)
    {
        scenario.frequency = hz;
        scenario.turnTime = 0.1f;
        motion.MomentumRetention = 0.2f; // Inactive without explicit loss.
        motion.DirectionChangeSpeed = 60f;
        var curve = MovementPreview.Run(motion, scenario);
        scenario.angle = 0f;
        var straight = MovementPreview.Run(motion, scenario, true);
        for (int i = 0; i < curve.Length; i++)
            Assert.AreEqual(straight[i].velocity.magnitude, curve[i].velocity.magnitude, 0.001f);
        Assert.Greater(curve[hz].remainingAngle, 0f);
        Assert.AreEqual(5f, curve[hz].velocity.magnitude, 0.001f);
    }

    [Test]
    public void TurnUsesAccelerationOnRequestedAxis()
    {
        scenario.turnTime = 0.1f;
        motion.AccelerationMultiplier = new Vector3(0.5f, 1f, 1f);
        var frames = MovementPreview.Run(motion, scenario);
        Assert.AreEqual(1.2f, frames[6].velocity.magnitude, 0.001f);
        Assert.AreEqual(1.3f, frames[7].velocity.magnitude, 0.001f);
    }

    [Test]
    public void OptionalLossStillAllowsNormalAcceleration()
    {
        motion.EnableTurnSpeedLoss = true;
        motion.MomentumRetention = 0.1f;
        var curve = MovementPreview.Run(motion, scenario);
        var baseline = MovementPreview.Run(motion, scenario, true);
        Assert.Less(curve[75].velocity.magnitude, 5f);
        Assert.AreEqual(5f, curve[120].velocity.x, 0.001f);
        Assert.AreEqual(0.2f, baseline[61].velocity.x, 0.001f);
        Assert.AreEqual(5f - 10f / 60f, baseline[61].velocity.z, 0.001f);
    }

    [Test]
    public void JumpIsIdenticalAndAirTurnsSlower()
    {
        entity.AddComponent<JumpComponent>();
        scenario.jump = true;
        scenario.jumpTime = 0.9f;
        scenario.hold = 0.2f;
        var a = MovementPreview.Run(motion, scenario);
        var b = MovementPreview.Run(motion, scenario, true);
        Assert.Greater(a[75].position.y, 0f);
        Assert.Greater(a[75].remainingAngle, 45f);
        for (int i = 0; i < a.Length; i++)
            Assert.AreEqual(b[i].velocity.y, a[i].velocity.y);
        Assert.AreEqual(Vector3.zero, motion.Velocity);
        Assert.AreEqual(Vector3.zero, entity.transform.position);
    }

    [Test]
    public void ReleaseBrakesAndDragPersists()
    {
        scenario.stopTime = 1.25f;
        motion.Drag = Vector3.one;
        var frames = MovementPreview.Run(motion, scenario);
        Assert.AreEqual(5f / (1f + 1f / 60f), frames[74].velocity.magnitude, 0.001f);
        Assert.Less(frames[76].velocity.magnitude, frames[74].velocity.magnitude);
        Assert.AreEqual(Vector3.zero, frames[120].velocity);
    }

    [Test]
    public void ImpulsesDoNotBecomeTurnable()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(entity, scene);
            motion.InitializePreview();
            motion.UseGravity = false;
            motion.AirDirectionChangeMultiplier = 1f;
            motion.SetHorizontalTargetVelocity(Vector3.forward * 5f);
            motion.PreviewStep(Vector3.zero, 1f);
            motion.ApplyImpulse(new Vector3(0f, 4f, 7f));
            motion.SetHorizontalTargetVelocity(Vector3.right * 5f);
            motion.PreviewStep(Vector3.zero, 0.5f);
            Assert.Less((motion.Velocity - new Vector3(5f, 4f, 7f)).magnitude, 0.001f);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            entity = null;
        }
    }

    [Test]
    public void RestAndZeroIntentHaveNoTurn()
    {
        scenario.stopTime = 0f;
        motion.MinimumMomentumSpeed = 0f;
        foreach (var frame in MovementPreview.Run(motion, scenario))
        {
            Assert.AreEqual(Vector3.zero, frame.velocity);
            Assert.AreEqual(0f, frame.angularSpeed);
        }
    }

    [Test]
    public void ReverseUsesEffectiveTargetAndPerAxisDrag()
    {
        motion.SpeedMultiplier = new Vector3(-1f, 1f, 1f);
        motion.Drag = new Vector3(0.2f, 0f, 0f);
        var frames = MovementPreview.Run(motion, scenario);
        Assert.AreEqual(5f, frames[60].voluntary.z, 0.001f);
        Assert.Less(frames[90].velocity.x, 0f);
        Assert.Less(frames[90].velocity.magnitude, 5f);
        Assert.Less(frames[90].target.x, 0f);
    }

    [Test]
    public void EditsCanBeUndoneAndPreviewDoesNotMutateScene()
    {
        int group = UnityEditor.Undo.GetCurrentGroup();
        UnityEditor.Undo.IncrementCurrentGroup();
        using var data = new UnityEditor.SerializedObject(motion);
        data.FindProperty("momentumRetention").floatValue = 0.65f;
        data.ApplyModifiedProperties();
        int roots = entity.scene.rootCount;
        int previews = EditorSceneManager.previewSceneCount;
        MovementPreview.Run(motion, scenario);
        Assert.AreEqual(roots, entity.scene.rootCount);
        Assert.AreEqual(previews, EditorSceneManager.previewSceneCount);
        Assert.AreEqual(0.65f, motion.MomentumRetention);
        UnityEditor.Undo.RevertAllDownToGroup(group + 1);
        Assert.AreEqual(1f, motion.MomentumRetention);
    }

    [TestCase(0f)]
    [TestCase(2f)]
    public void WallRemovesTurnableSpeed(float lateral)
    {
        var wall = new GameObject("Test wall");
        try
        {
            entity.transform.position = new Vector3(200f, 300f, 200f);
            wall.transform.position = entity.transform.position + Vector3.forward * 1.4f;
            wall.AddComponent<BoxCollider>().size = new Vector3(6f, 5f, 1f);
            Physics.SyncTransforms();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var type = typeof(MovementComponent);
            type.GetMethod("Awake", flags).Invoke(motion, null);
            motion.UseGravity = false;
            motion.SetHorizontalTargetVelocity(new Vector3(lateral, 0f, 4f));
            type.GetMethod("IntegrateContributions", flags).Invoke(motion, new object[] { 0.5f });
            type.GetMethod("MoveAndResolveCollisions", flags).Invoke(motion, null);
            Assert.IsTrue((entity.GetComponent<CharacterController>().collisionFlags & CollisionFlags.Sides) != 0);
            Assert.AreEqual(0f, motion.VoluntaryVelocity.z, 0.002f);
            Assert.AreEqual(lateral, motion.VoluntaryVelocity.x, 0.002f);
            motion.SetHorizontalTargetVelocity(Vector3.right * 5f);
            type.GetMethod("IntegrateContributions", flags).Invoke(motion, new object[] { 0.01f });
            Assert.LessOrEqual(motion.Velocity.magnitude, lateral + 0.123f);
        }
        finally
        {
            Object.DestroyImmediate(wall);
        }
    }

    [Test]
    public void ReusingPreviewResetsMovementJumpAndCooldown()
    {
        var jump = entity.AddComponent<JumpComponent>();
        jump.JumpCooldown = 10f;
        jump.JumpMode = JumpMode.Sustained;
        scenario.jump = true;
        scenario.jumpTime = 0.1f;
        scenario.hold = 0.25f;
        var expected = MovementPreview.Run(motion, scenario);
        int count = EditorSceneManager.previewSceneCount;
        using (var preview = new MovementPreview())
        {
            var frames = preview.Calculate(motion, scenario, true, null);
            for (int pass = 0; pass < 3; pass++)
            {
                Assert.AreSame(frames, preview.Calculate(motion, scenario, false, frames));
                Assert.AreEqual(count + 1, EditorSceneManager.previewSceneCount);
                for (int i = 0; i < frames.Length; i++)
                {
                    Assert.AreEqual(expected[i].velocity, frames[i].velocity);
                    Assert.AreEqual(expected[i].state, frames[i].state);
                }
            }
        }
        Assert.AreEqual(count, EditorSceneManager.previewSceneCount);
    }

    [Test]
    public void GenericEntityWorksWithAndWithoutJump()
    {
        using var preview = new MovementPreview();
        scenario.jump = true;
        scenario.hold = 0.2f;
        var frames = preview.Calculate(motion, scenario, false, null);
        Assert.Greater(frames[15].position.z, 0f);
        Assert.AreEqual(0f, frames[15].position.y);
        var jump = entity.AddComponent<JumpComponent>();
        preview.Calculate(motion, scenario, false, frames);
        Assert.Greater(frames[15].position.y, 0f);
        jump.enabled = false;
        preview.Calculate(motion, scenario, false, frames);
        Assert.AreEqual(0f, frames[15].position.y);
        Assert.AreEqual(Vector3.zero, entity.transform.position);
    }

    [TestCase(0f)]
    [TestCase(-4f)]
    [TestCase(5f)]
    public void HorizontalStopClearsTurnEvenInMidair(float vertical)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(entity, scene);
            motion.InitializePreview();
            motion.UseGravity = false;
            motion.SetHorizontalTargetVelocity(Vector3.forward * 5f);
            motion.PreviewStep(Vector3.zero, 0.5f);
            motion.SetHorizontalTargetVelocity(Vector3.back * 5f);
            motion.PreviewStep(Vector3.zero, 0.1f);
            Assert.IsTrue(motion.IsReversing);
            Assert.Greater(motion.CurrentDirectionChangeSpeed, 0f);

            motion.SetVerticalVelocity(vertical);
            motion.ApplyImpulse(new Vector3(-motion.Velocity.x, 0f, -motion.Velocity.z));
            Assert.AreEqual(Vector3.zero, motion.VoluntaryVelocity);
            Assert.AreEqual(vertical, motion.Velocity.y);
            Assert.AreEqual(0f, motion.CurrentDirectionChangeSpeed);
            Assert.AreEqual(0f, motion.DirectionChangeAngle);
            Assert.IsFalse(motion.IsReversing);
            Assert.IsFalse(motion.IsChangingDirection);

            motion.SetHorizontalTargetVelocity(Vector3.left * 5f);
            motion.PreviewStep(Vector3.up, 0.01f);
            Assert.AreEqual(-0.12f, motion.Velocity.x, 0.0001f);
            Assert.AreEqual(0f, motion.Velocity.z);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            entity = null;
        }
    }

    [Test]
    public void ReleasingMidTurnBrakesBeforeRest()
    {
        scenario.stopTime = 1.1f;
        var frames = MovementPreview.Run(motion, scenario);
        Assert.Greater(frames[67].voluntary.magnitude, 0f);
        Assert.AreEqual(Vector3.zero, frames[120].voluntary);
        Assert.AreEqual(0f, frames[120].remainingAngle);
        Assert.AreEqual(0f, frames[120].angularSpeed);
        Assert.IsFalse(frames[120].reversing);
    }
}
