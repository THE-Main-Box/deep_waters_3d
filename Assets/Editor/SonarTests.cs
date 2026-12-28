using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public class SonarTests
{
    private GameObject entity;
    private SonarComponent sonar;

    // Unity 6 blocks SendMessage on ordinary behaviours outside Play Mode.
    private static void Invoke(Component component, string method) =>
        component.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic).Invoke(component, null);

    [SetUp]
    public void Setup()
    {
        entity = new GameObject("Sonar test");
        entity.transform.position = new Vector3(1220, 333, 740);
        sonar = entity.AddComponent<SonarComponent>();
    }

    [TearDown]
    public void Cleanup() => Object.DestroyImmediate(entity);

    private GameObject Wall(float x)
    {
        var obj = new GameObject("Surface");
        obj.transform.position = entity.transform.position + Vector3.right * x;
        obj.AddComponent<BoxCollider>().size = new Vector3(0.2f, 10, 10);
        return obj;
    }

    [Test]
    public void FirstValidImpactIgnoresSelfTriggersAndLayers()
    {
        var own = Wall(1);
        own.transform.SetParent(entity.transform, true);
        var trigger = Wall(2);
        var ignored = Wall(3);
        var target = Wall(4);
        var behind = Wall(5);
        try
        {
            ignored.layer = 2;
            trigger.GetComponent<Collider>().isTrigger = true;
            sonar.Data.DetectionMask = 1;
            sonar.Data.Resolution = 1; // +X
            Physics.SyncTransforms();
            Assert.True(sonar.Ping());
            Assert.False(sonar.Ping());
            Invoke(sonar, "Update");
            Assert.AreEqual(1, sonar.StoredPoints);
            foreach (var p in sonar.Grid.Points)
            {
                Assert.AreEqual(target.GetComponent<Collider>().GetEntityId(), p.SourceId);
                Assert.AreEqual(3.9f, (p.Position - sonar.PingOrigin).x, 0.001f);
            }
            sonar.ClearMemory();
            Assert.AreEqual(0, sonar.StoredPoints);
        }
        finally
        {
            Object.DestroyImmediate(trigger);
            Object.DestroyImmediate(ignored);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(behind);
        }
    }

    [Test]
    public void SphericalPingKeepsPoseAndBudget()
    {
        var start = entity.transform.position;
        var surfaces = new GameObject("Room");
        try
        {
            surfaces.transform.position = start;
            foreach (var axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
                foreach (int sign in new[] { -1, 1 })
                {
                    var face = surfaces.AddComponent<BoxCollider>();
                    face.center = axis * (5 * sign);
                    face.size = Vector3.one * 11 - axis * 10.9f;
                }
            Physics.SyncTransforms();
            sonar.Data.AutoPing = true;
            Invoke(sonar, "Update");
            Assert.AreEqual(64, sonar.RaysProcessed);
            entity.transform.position += Vector3.right * 50;
            entity.transform.rotation = Quaternion.Euler(0, 90, 0);
            for (int frame = 2; frame <= 8; frame++)
            {
                Invoke(sonar, "Update");
                Assert.AreEqual(frame * 64, sonar.RaysProcessed);
            }
            Assert.False(sonar.IsPinging);
            Assert.AreEqual(1, sonar.PingProgress);
            Assert.AreEqual(512, sonar.StoredPoints);
            Vector3 sum = default;
            foreach (var point in sonar.Grid.Points)
            {
                var delta = point.Position - start;
                Assert.Less(delta.magnitude, 9);
                sum += delta.normalized;
            }
            Assert.Less(sum.magnitude, 1);
            Assert.True(sonar.Ping());
            sonar.CancelPing();
            Assert.False(sonar.IsPinging);
        }
        finally { Object.DestroyImmediate(surfaces); }
    }

    [Test]
    public void ClassificationAndMemory()
    {
        var box = entity.AddComponent<BoxCollider>();
        entity.AddComponent<Rigidbody>().isKinematic = true;
        Assert.AreEqual(SonarCategory.MovableObject, sonar.Classifier.Classify(box));
        sonar.Classifier.Rules = new[]
        {
            new SonarClassifier.Rule { Tag = "MissingTagSonarTest", Layers = 1, Category = SonarCategory.Terrain },
            new SonarClassifier.Rule { Tag = "Untagged", Category = SonarCategory.Entity }
        };
        Assert.AreEqual(SonarCategory.Entity, sonar.Classifier.Classify(box));
        sonar.Classifier.Rules[1].Tag = "";
        Assert.AreEqual(SonarCategory.Terrain, sonar.Classifier.Classify(box));
        var grid = sonar.Grid;
        var data = sonar.Data;
        data.MaxPoints = 2;
        void Put(float x, float time, SonarCategory category) => grid.Store(new SonarPoint
            { Position = Vector3.right * x, DetectionTime = time, Category = category }, data);
        Put(-0.1f, 0, SonarCategory.Terrain);
        Put(0, 1, SonarCategory.Terrain);
        Put(0.2f, 2, SonarCategory.Entity);
        Assert.AreEqual(2, grid.Count);
        Put(1, 3, SonarCategory.StaticObject);
        grid.Update(data, 4);
        Assert.AreEqual(1, grid.Count);
        data.RefreshExistingPoints = false;
        Put(1, 20, SonarCategory.Unknown);
        grid.Update(data, 33);
        Assert.Zero(grid.Count);
    }

    [Test]
    public void ProjectionPaletteAndHudShareOneGrid()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("GPU indisponível");
        var display = entity.AddComponent<SonarRenderer>();
        var hud = entity.AddComponent<SonarHUD>();
        Invoke(display, "OnEnable");
        Invoke(hud, "OnEnable");
        var previous = RenderTexture.active;
        var read = new Texture2D(1, 1);
        try
        {
            display.Visual.ShowGrid = display.Visual.FadeOverTime = false;
            display.Visual.PointSize = 10;
            sonar.Grid.Store(new SonarPoint { Position = entity.transform.position + Vector3.forward * 15,
                Category = SonarCategory.Entity, Intensity = 1 }, sonar.Data);
            Color Pixel(bool expanded, int y)
            {
                RenderTexture.active = display.Render(128, expanded, false, new Vector2(30, 0));
                read.ReadPixels(new Rect(64, y, 1, 1), 0, 0);
                return read.GetPixel(0, 0);
            }
            Assert.Greater(Pixel(false, 96).r, 0.8f);
            display.Visual.ColorPalette.Entity = Color.green;
            Assert.Greater(Pixel(false, 96).g, 0.8f);
            // At 30° pitch a point 0.5 ranges ahead projects at y ≈ 75 in perspective.
            display.Visual.ShowGrid = true;
            Assert.Less(Pixel(true, 64).g, 0.1f);
            Assert.Greater(Pixel(true, 75).g, 0.8f);
            display.Visual.PointSize = 3;
            Assert.Less(Pixel(true, 80).g, 0.4f);
            RenderTexture.active = previous;
            Invoke(hud, "LateUpdate");
            hud.ToggleExpanded();
            hud.RenderResolution = 512;
            Invoke(hud, "LateUpdate");
            Assert.AreEqual(512, display.Render(512, true, false, hud.ViewAngles).width);
            Assert.AreEqual(1, sonar.StoredPoints);
            Assert.Zero(sonar.RaysProcessed);
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(read);
            Invoke(hud, "OnDisable");
            Invoke(display, "OnDisable");
        }
    }
}
