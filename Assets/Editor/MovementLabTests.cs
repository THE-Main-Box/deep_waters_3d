using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Handle = MovementLabGraph.Handle;
using Kind = MovementLabGraph.Kind;

public class MovementLabTests
{
    private GameObject entity;
    private MovementLabGraph graph;
    private MovementComponent source;

    [SetUp]
    public void Setup()
    {
        entity = new GameObject("Lab test");
        source = entity.AddComponent<MovementComponent>();
        entity.AddComponent<JumpComponent>();
        graph = new MovementLabGraph();
        graph.Draft.Load(source);
        Refresh();
    }

    [TearDown]
    public void Cleanup()
    {
        graph.Draft.Dispose();
        Object.DestroyImmediate(entity);
    }

    private void Refresh()
    {
        graph.Invalidate();
        Assert.IsTrue(graph.Recalculate(0, false));
    }

    private Vector2 Point(Handle id)
    {
        for (int i = 0; i < graph.ControlCount; i++)
            if (graph.Controls[i].id == id)
                return graph.Point(graph.Controls[i].index);
        Assert.Fail(id + " unavailable " + graph.Notice);
        return default;
    }

    private void Drag(Handle id, float x, float y, bool horizontal = true)
    {
        Point(id);
        graph.BeginDrag();
        graph.Drag(id, new Vector2(x, y), horizontal);
        Assert.IsTrue(graph.Recalculate(1, false));
    }

    [Test]
    public void DraftAndUndoCoverBothComponents()
    {
        Drag(Handle.Speed, 0.7f, 7f);
        Assert.AreEqual(5f, source.MaxSpeed);
        Assert.AreEqual(7f, graph.Draft.Field("maxSpeed").floatValue);
        graph.Draft.Set("jumpSpeed", 8f);
        graph.Draft.Apply();
        Assert.AreEqual(7f, source.MaxSpeed);
        Assert.AreEqual(8f, entity.GetComponent<JumpComponent>().JumpSpeed);
        Undo.PerformUndo();
        Assert.AreEqual(5f, source.MaxSpeed);
        Assert.AreEqual(5f, entity.GetComponent<JumpComponent>().JumpSpeed);
        Undo.PerformRedo();
        Assert.AreEqual(7f, source.MaxSpeed);
        graph.Draft.Set("maxSpeed", 4f);
        graph.Draft.Load(source);
        Assert.AreEqual(7f, graph.Draft.Motion.MaxSpeed);
        Assert.IsFalse(graph.Draft.Modified);
    }

    [Test]
    public void IdleVisualChangesAndThrottleSkipSimulation()
    {
        graph.GridDensity++;
        graph.GraphResolution = 128;
        Assert.IsFalse(graph.Recalculate(1, false));
        Assert.AreEqual(1, graph.Draft.Preview.Runs);
        graph.BeginDrag();
        graph.Drag(Handle.Acceleration, new Vector2(0.6f, 5f), true);
        Assert.IsTrue(graph.Recalculate(1, true));
        Assert.IsTrue(graph.Approximate);
        graph.Invalidate();
        Assert.IsFalse(graph.Recalculate(1.01, true));
        Assert.IsTrue(graph.Recalculate(1.01, false));
        Assert.IsFalse(graph.Approximate);
        Assert.AreEqual(0.6f, Point(Handle.Acceleration).x, 0.011f);
        Assert.IsFalse(graph.Recalculate(2, false));
        Assert.AreEqual(3, graph.Draft.Preview.Runs);
    }

    [TestCase(0f)]
    [TestCase(0.5f)]
    public void InverseControlsFollowIntegratedCurve(float drag)
    {
        source.Drag = Vector3.one * drag;
        graph.Draft.Load(source);
        Refresh();
        Drag(Handle.Stop, 2, 0);
        Assert.AreEqual(2, graph.EndTime, 0.021f);
        graph.Chart = Kind.Jump;
        Refresh();
        Drag(Handle.Peak, 0.5f, 2f, false);
        Assert.AreEqual(2f, graph.MaxValue, 0.002f);
        Drag(Handle.Peak, 0.4f, 2f);
        Assert.AreEqual(0.4f, Point(Handle.Peak).x, 0.011f);
        float time = graph.EndTime - 0.1f;
        Drag(Handle.Landing, time, 0);
        Assert.AreEqual(time, graph.EndTime, 0.011f);
    }

    [Test]
    public void JumpHandlesFollowModeAndNumericEdits()
    {
        var jump = entity.GetComponent<JumpComponent>();
        graph.Chart = Kind.Jump;
        graph.Draft.Set("jumpSpeed", 7f);
        Refresh();
        Assert.Greater(graph.MaxValue, 2f);
        Assert.AreEqual(5f, jump.JumpSpeed);
        jump.EnableJumpCut = true;
        graph.Draft.Load(source);
        Refresh();
        Drag(Handle.Cut, 0.15f, 0);
        Assert.AreEqual(0.15f, Point(Handle.Cut).x, 0.011f);
        jump.EnableJumpCut = false;
        jump.JumpMode = JumpMode.Sustained;
        graph.Draft.Load(source);
        Refresh();
        Drag(Handle.Sustain, 0.45f, 0);
        Assert.AreEqual(0.45f, Point(Handle.Sustain).x, 0.011f);
        jump.JumpMode = JumpMode.VelocityScale;
        graph.Draft.Load(source);
        Refresh();
        Assert.AreEqual(0, graph.ControlCount);
        Assert.IsNotNull(graph.Notice);
    }

    [Test]
    public void VerticalEditsUseTheSelectedSampleAndLeaveSourceUntouched()
    {
        Assert.IsTrue(graph.Draft.Field("maxAcceleration").editable);
        int sample = Mathf.RoundToInt(Point(Handle.Drive).x / graph.Step);
        Drag(Handle.Drive, 0, 3, false);
        Assert.AreEqual(3f, graph.Point(sample).y, 0.01f);
        sample = Mathf.RoundToInt(Point(Handle.Brake).x / graph.Step);
        Drag(Handle.Brake, 0, 1, false);
        Assert.AreEqual(1f, graph.Point(sample).y, 0.01f);
        graph.Chart = Kind.Jump;
        Refresh();
        void Lower(Handle id)
        {
            var before = Point(id);
            Drag(id, before.x, before.y * 0.9f, false);
            int step = Mathf.RoundToInt(before.x / graph.Step);
            Assert.AreEqual(before.y * 0.9f, graph.Point(step).y, 0.002f, id.ToString());
        }
        Lower(Handle.Launch);
        Lower(Handle.Fall);
        Assert.Greater(graph.Draft.Jump.FallAcceleration, 0f);
        Assert.AreEqual(0f, entity.GetComponent<JumpComponent>().FallAcceleration);
        entity.GetComponent<JumpComponent>().JumpMode = JumpMode.Sustained;
        graph.Draft.Load(source);
        Refresh();
        Lower(Handle.Thrust);
    }

    [Test]
    public void DirectionAndRetentionUseDifferentAxes()
    {
        graph.Chart = Kind.Turn;
        source.KeepMomentumToDirectionChange = true;
        source.EnableTurnSpeedLoss = true;
        graph.Draft.Load(source);
        Refresh();
        Drag(Handle.Turn, 2, 90);
        Assert.AreEqual(2f, Point(Handle.Turn).x, 0.02f);
        graph.RetentionView = true;
        Refresh();
        Drag(Handle.Retention, 2, 75, false);
        Assert.AreEqual(75f, Point(Handle.Retention).y, 0.1f);
        graph.MaxSimulationSteps = 32;
        Refresh();
        Assert.AreEqual(33, graph.Count);
        Assert.IsNotNull(graph.Notice);
    }
}
