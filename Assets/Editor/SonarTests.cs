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
            sonar.Data.DetectionMask = sonar.Data.BlockingMask = 1;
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

    [TestCase(true, 1)]
    [TestCase(false, 2)]
    public void StopOnHitIsCapturedAndRespectsRangeAndFilters(bool stop, int expected)
    {
        var first = Wall(2);
        var hidden = Wall(3);
        var second = Wall(4);
        var beyond = Wall(6);
        try
        {
            hidden.AddComponent<SpatialSurface>().Detectable = false;
            sonar.Data.Range = 5;
            sonar.Data.Resolution = 1;
            sonar.Data.StopOnHit = stop;
            Physics.SyncTransforms();
            Assert.True(sonar.Ping());
            sonar.Data.StopOnHit = !stop;
            Invoke(sonar, "Update");
            Assert.AreEqual(1, sonar.RaysProcessed);
            Assert.AreEqual(expected, sonar.DetectedPoints);
            Assert.AreEqual(expected, sonar.StoredPoints);
            foreach (var p in sonar.Grid.Points)
            {
                float x = p.Position.x - sonar.PingOrigin.x;
                Assert.True(Mathf.Abs(x - 1.9f) < .001f || (!stop && Mathf.Abs(x - 3.9f) < .001f));
            }
        }
        finally
        {
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(hidden);
            Object.DestroyImmediate(second);
            Object.DestroyImmediate(beyond);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PenetratingPingFindsSmallTargetOnAxisBehindWall(bool directional)
    {
        var wall = Wall(0);
        var target = Wall(0);
        try
        {
            wall.transform.position = entity.transform.position + Vector3.forward * 5;
            wall.GetComponent<BoxCollider>().size = new Vector3(10, 10, .2f);
            target.transform.position = entity.transform.position + Vector3.forward * 25;
            var collider = target.GetComponent<BoxCollider>();
            collider.size = Vector3.one;
            Physics.SyncTransforms();
            sonar.Data.Resolution = 2652;
            sonar.Data.RaysPerFrame = 94;
            sonar.Data.Range = 56.9f;
            sonar.Data.DirectionalPing = directional;
            for (int ping = 0; ping < 3; ping++)
            {
                sonar.Data.StopOnHit = ping == 1;
                Assert.True(sonar.Ping());
                while (sonar.IsPinging) Invoke(sonar, "Update");
                bool found = false;
                foreach (var p in sonar.Grid.Points)
                    if (p.SourceId.Equals(collider.GetEntityId())) found = true;
                Assert.AreEqual(!sonar.Data.StopOnHit, found, $"ping {ping}");
                Assert.AreEqual(!sonar.Data.StopOnHit, sonar.PenetratingRays > 0);
                Assert.AreEqual(2652, sonar.RaysProcessed);
            }
        }
        finally
        {
            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(target);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TerrainEchoRefinesRealTerrainWithinBudget(bool enabled)
    {
        var data = new TerrainData { heightmapResolution = 33, size = new Vector3(16, 2, 16) };
        var terrain = Terrain.CreateTerrainGameObject(data);
        try
        {
            terrain.transform.position = entity.transform.position - new Vector3(8, 5, 8);
            Physics.SyncTransforms();
            sonar.Data.Resolution = 1;
            sonar.Data.RaysPerFrame = 4;
            sonar.Data.LocalDirection = Vector3.down;
            sonar.Data.TerrainEcho = enabled;
            sonar.Data.TerrainEchoRadius = 2;
            sonar.Data.TerrainEchoBudget = 32;
            Assert.True(sonar.PingDirectional());
            sonar.Data.TerrainEcho = !enabled;
            Invoke(sonar, "Update");
            Assert.AreEqual(enabled ? 3 : 0, sonar.TerrainEchoProcessed);
            for (int frame = 0; frame < 8 && sonar.IsPinging; frame++)
            {
                int before = sonar.TerrainEchoProcessed;
                Invoke(sonar, "Update");
                Assert.LessOrEqual(sonar.TerrainEchoProcessed - before, 4);
            }
            Assert.False(sonar.IsPinging);
            Assert.AreEqual(1, sonar.PingProgress);
            Assert.AreEqual(1, sonar.RaysProcessed);
            Assert.AreEqual(enabled ? 32 : 0, sonar.TerrainEchoHits);
            Assert.AreEqual(enabled ? 33 : 1, sonar.StoredPoints);
            foreach (var point in sonar.Grid.Points)
            {
                Assert.AreEqual(SonarCategory.Terrain, point.Category);
                Assert.LessOrEqual((point.Position - sonar.PingOrigin - Vector3.down * 5).magnitude, 2.001f);
            }
        }
        finally
        {
            Object.DestroyImmediate(terrain);
            Object.DestroyImmediate(data);
        }
    }

    [Test]
    public void WideEchoCoversDistantTerrainInAllQuadrants()
    {
        var data = new TerrainData { heightmapResolution = 33, size = new Vector3(64, 2, 64) };
        var terrain = Terrain.CreateTerrainGameObject(data);
        try
        {
            terrain.transform.position = entity.transform.position - new Vector3(32, 2, 32);
            Physics.SyncTransforms();
            sonar.Data.Resolution = 64;
            sonar.Data.Range = 25;
            sonar.Data.TerrainEcho = true;
            sonar.Data.TerrainEchoBudget = 256;
            sonar.Data.StopOnHit = false;
            Assert.True(sonar.Ping());
            for (int i=0;i<5;i++) Invoke(sonar,"Update");
            Assert.False(sonar.IsPinging);
            int quadrants=0;
            foreach (var p in sonar.Grid.Points)
            {
                var delta=p.Position-sonar.PingOrigin;
                Assert.LessOrEqual(delta.magnitude,25.001f);
                if (delta.magnitude>20)
                    quadrants |= 1 << ((delta.x>0?1:0)+(delta.z>0?2:0));
            }
            Assert.AreEqual(15,quadrants);
            Assert.Greater(sonar.TerrainEchoHits,240);
        }
        finally { Object.DestroyImmediate(terrain); Object.DestroyImmediate(data); }
    }

    [TestCase(0)]
    [TestCase(20)]
    [TestCase(90)]
    public void WideEchoFillsOnlyTheDirectionalCone(float pitch)
    {
        var data=new TerrainData { heightmapResolution=33,size=new Vector3(64,2,64) };
        var terrain=Terrain.CreateTerrainGameObject(data);
        try
        {
            terrain.transform.position=entity.transform.position-new Vector3(32,2,32);
            Physics.SyncTransforms();
            sonar.Data.Resolution=128;
            sonar.Data.Range=25;
            sonar.Data.StopOnHit=false;
            sonar.Data.TerrainEcho=true;
            sonar.Data.TerrainEchoBudget=512;
            sonar.Data.LocalDirection=Quaternion.Euler(pitch,35,0)*Vector3.forward;
            Assert.True(sonar.PingDirectional());
            for(int i=0;i<10;i++) Invoke(sonar,"Update");
            Assert.False(sonar.IsPinging);
            Assert.Greater(sonar.TerrainEchoHits,100);
            float farthest=0;
            foreach(var p in sonar.Grid.Points)
            {
                var delta=p.Position-sonar.PingOrigin;
                Assert.LessOrEqual(Vector3.Angle(delta,sonar.CurrentPing.Direction),30.01f);
                Assert.LessOrEqual(delta.magnitude,25.001f);
                farthest=Mathf.Max(farthest,delta.magnitude);
            }
            if (pitch<30) Assert.Greater(farthest,23);
        }
        finally { Object.DestroyImmediate(terrain); Object.DestroyImmediate(data); }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TerrainEchoHonorsWallAndAvoidsRecursiveScans(bool stop)
    {
        var wall = Wall(2);
        var terrain = Wall(5);
        try
        {
            var surface = terrain.AddComponent<SpatialSurface>();
            surface.OverrideCategory = true;
            surface.CategoryOverride = SonarCategory.Terrain;
            Physics.SyncTransforms();
            sonar.Data.StopOnHit = stop;
            sonar.Data.Resolution = 1;
            sonar.Data.TerrainEcho = true;
            sonar.Data.TerrainEchoBudget = 12;
            Assert.True(sonar.Ping());
            Invoke(sonar, "Update");
            Assert.False(sonar.IsPinging);
            Assert.AreEqual(stop ? 0 : 12, sonar.TerrainEchoHits);
            Assert.AreEqual(stop ? 1 : 14, sonar.DetectedPoints);
            Assert.AreEqual(0, sonar.RaysRemaining);
        }
        finally
        {
            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(terrain);
        }
    }

    [Test]
    public void LowerResolutionSpreadsTerrainEchoAcrossAWiderPatch()
    {
        var terrain = Wall(0);
        try
        {
            terrain.transform.position = entity.transform.position + Vector3.forward * 10;
            terrain.GetComponent<BoxCollider>().size = new Vector3(12, 12, .2f);
            var surface = terrain.AddComponent<SpatialSurface>();
            surface.OverrideCategory = true;
            surface.CategoryOverride = SonarCategory.Terrain;
            Physics.SyncTransforms();
            sonar.Data.RotateSamplesPerPing = false;
            sonar.Data.TerrainEcho = true;
            sonar.Data.TerrainEchoBudget = 64;
            sonar.Data.RaysPerFrame = 4096;
            // Focar a comparação no raio da amostra axial, isolando seus ecos.
            float Radius(int resolution)
            {
                sonar.Data.Resolution = resolution;
                sonar.Data.TerrainEcho = false;
                Assert.True(sonar.Ping());
                Invoke(sonar, "Update");
                var original = new System.Collections.Generic.HashSet<Vector3>();
                foreach (var p in sonar.Grid.Points) original.Add(p.Position);
                sonar.Data.TerrainEcho = true;
                sonar.Data.RaysPerFrame = resolution + 1;
                Assert.True(sonar.Ping());
                Invoke(sonar, "Update");
                Assert.AreEqual(1, sonar.TerrainEchoHits);
                float radius = 0;
                foreach (var p in sonar.Grid.Points)
                    if (!original.Contains(p.Position))
                        radius = Vector3.ProjectOnPlane(p.Position - entity.transform.position, Vector3.forward).magnitude;
                sonar.CancelPing();
                sonar.Data.RaysPerFrame = 4096;
                return radius;
            }
            float sparse = Radius(64), dense = Radius(1024);
            Assert.Greater(sparse, dense);
            Assert.Greater(dense, 0);
            Assert.LessOrEqual(sparse, sonar.Data.TerrainEchoRadius);
        }
        finally { Object.DestroyImmediate(terrain); }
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
            var octants = 0;
            foreach (var point in sonar.Grid.Points)
            {
                var p = point.Position - start;
                octants |= 1 << ((p.x > 0 ? 1 : 0) + (p.y > 0 ? 2 : 0) + (p.z > 0 ? 4 : 0));
            }
            Assert.AreEqual(255, octants, "O primeiro lote deve atingir os oito octantes.");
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

    [TestCase(false)]
    [TestCase(true)]
    public void AltitudeAndDistanceCuesRespondWithoutNewRays(bool expanded)
    {
        if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) Assert.Ignore("Requer GPU");
        var display=entity.AddComponent<SonarRenderer>();
        Invoke(display,"OnEnable");
        var previous=RenderTexture.active;
        var read=new Texture2D(128,128);
        try
        {
            display.Visual.ShowGrid=false;
            display.Visual.PointSize=16;
            display.SetCategoryColor(SonarCategory.Terrain,Color.red);
            sonar.Grid.Store(new SonarPoint { Position=entity.transform.position+Vector3.right*18+Vector3.up*10,
                Category=SonarCategory.Terrain,Intensity=1,DetectionTime=Time.time },sonar.Data);
            int Count(out float green)
            {
                RenderTexture.active=display.Render(128,expanded,false,Vector2.zero);
                read.ReadPixels(new Rect(0,0,128,128),0,0);
                green=0;
                int count=0;
                for(int x=80;x<128;x++) for(int y=0;y<128;y++)
                {
                    var c=read.GetPixel(x,y);
                    if(c.r<.85f) continue;
                    count++;
                    green=Mathf.Max(green,c.g);
                }
                return count;
            }
            int modified=Count(out float bright);
            display.Visual.AltitudeContrast=display.Visual.DistanceSizeFalloff=0;
            int original=Count(out float plain);
            Assert.Greater(bright,plain+.1f);
            Assert.Greater(original,modified);
            Assert.Zero(sonar.RaysProcessed);
        }
        finally
        {
            RenderTexture.active=previous;
            Object.DestroyImmediate(read);
            Invoke(display,"OnDisable");
        }
    }

    [Test]
    public void SpatialFitKeepsDistantTerrainVisibleAfterMoving()
    {
        if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) Assert.Ignore("Requer GPU");
        var display=entity.AddComponent<SonarRenderer>();
        Invoke(display,"OnEnable");
        var previous=RenderTexture.active;
        var read=new Texture2D(128,128);
        try
        {
            display.Visual.PointSize=8;
            display.SetCategoryColor(SonarCategory.Terrain,Color.red);
            sonar.Grid.Store(new SonarPoint { Position=entity.transform.position+Vector3.right*29,
                Category=SonarCategory.Terrain, Intensity=1, DetectionTime=Time.time },sonar.Data);
            entity.transform.position-=Vector3.right*10;
            bool Visible(bool fit)
            {
                display.Visual.FitSpatialMap=fit;
                RenderTexture.active=display.Render(128,true,false,Vector2.zero,1.1f,40);
                read.ReadPixels(new Rect(0,0,128,128),0,0);
                for(int x=80;x<128;x++) if(read.GetPixel(x,64).r>.85f) return true;
                return false;
            }
            Assert.False(Visible(false));
            Assert.True(Visible(true));
            Assert.AreEqual(1,sonar.StoredPoints);
        }
        finally
        {
            RenderTexture.active=previous;
            Object.DestroyImmediate(read);
            Invoke(display,"OnDisable");
        }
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
            display.SetCategoryColor(SonarCategory.Entity, Color.green);
            Assert.Greater(Pixel(false, 96).g, 0.8f);
            int version=sonar.Grid.Version;
            display.SetCategoryIntensity(SonarCategory.Entity,0.15f);
            Assert.Less(Pixel(false,96).g,0.55f);
            display.SetCategoryIntensity(SonarCategory.Entity,1);
            display.SetCategoryOpacity(SonarCategory.Entity,0.1f);
            Assert.Less(Pixel(false,96).g,0.55f);
            display.SetCategoryOpacity(SonarCategory.Entity,1);
            display.Visual.FadeByHorizontalDistance=true;
            Assert.Less(Pixel(false,96).g,0.85f);
            display.Visual.FadeByHorizontalDistance=false;
            display.Visual.FadeByAltitude=true;
            entity.transform.position+=Vector3.up*10;
            Assert.Less(Pixel(false,96).g,0.9f);
            entity.transform.position-=Vector3.up*10;
            display.Visual.FadeByAltitude=false;
            Assert.AreEqual(version,sonar.Grid.Version);
            Assert.Zero(sonar.RaysProcessed);
            // At 30° pitch a point 0.5 ranges ahead projects at y ≈ 75 in perspective.
            display.Visual.ShowGrid = true;
            Assert.Greater(Pixel(true, 64).g, 0.9f);
            Assert.Greater(Pixel(false, 64).r, 0.9f);
            Assert.Greater(Pixel(true, 75).g, 0.8f);
            display.Visual.PointSize = 3;
            Assert.Less(Pixel(true, 80).g, 0.4f);
            display.Visual.VoxelSize = 2;
            foreach (var mode in new[] { SonarRenderMode.Voxels, SonarRenderMode.Hybrid })
            {
                display.Visual.RenderMode = mode;
                Assert.Greater(Pixel(false, 96).g, 0.8f);
            }
            sonar.ClearMemory();
            display.SetCategoryColor(SonarCategory.Player, Color.red);
            Assert.Greater(Pixel(true, 64).r, 0.9f);
            Assert.Less(Pixel(true, 64).g, 0.1f);
            RenderTexture.active = previous;
            Invoke(hud, "LateUpdate");
            hud.ToggleExpanded();
            hud.RenderResolution = 512;
            Invoke(hud, "LateUpdate");
            Assert.AreEqual(512, display.Render(512, true, false, hud.ViewAngles).width);
            Assert.Zero(sonar.StoredPoints);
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

    [Test]
    public void MeasurementsAggregateByColliderAndUseObserverHeight()
    {
        if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) Assert.Ignore("Requer GPU");
        var source=Wall(3);
        var display=entity.AddComponent<SonarRenderer>();
        var hud=entity.AddComponent<SonarHUD>();
        Invoke(display,"OnEnable");
        Invoke(hud,"OnEnable");
        try
        {
            var v=display.Visual;
            v.ShowDistance=v.ShowRelativeAltitude=true;
            v.AboveIndicator="A";
            v.BelowIndicator="B";
            var id=source.GetComponent<Collider>().GetEntityId();
            void Add(float x,float y) => sonar.Grid.Store(new SonarPoint
            {
                Position=entity.transform.position+new Vector3(x,y,0),
                SourceId=id, Category=SonarCategory.Entity, Intensity=1
            },sonar.Data);
            string Read()
            {
                hud.ViewMode=MapViewMode.Radar;
                Invoke(hud,"LateUpdate");
                var markers=(UnityEngine.UI.Text[])typeof(SonarHUD).GetField("markers",
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(hud);
                Assert.IsNull(markers[1]);
                return markers[0].text;
            }
            Add(3,4);
            Add(8,1);
            Assert.AreEqual("A+4m XZ 3m",Read());
            v.DistanceDisplayMode=DistanceDisplayMode.Spatial;
            Assert.AreEqual("A+4m 3D 5m",Read());
            entity.transform.position+=Vector3.up*8;
            Assert.AreEqual("B-4m 3D 5m",Read());
        }
        finally
        {
            Invoke(hud,"OnDisable");
            Invoke(display,"OnDisable");
            Object.DestroyImmediate(source);
        }
    }

    [Test]
    public void LegacyColorsAndInstanceOverrides()
    {
        const string json = @"{""ColorPalette"":{""Terrain"":{""r"":0.43,""g"":0.37,""b"":0.65,""a"":0.4},
            ""Player"":{""r"":0.12,""g"":0.23,""b"":0.34,""a"":0.56}}}";
        var data=JsonUtility.FromJson<SonarRenderData>(json);
        Assert.AreEqual(new Color(0.43f,0.37f,0.65f,0.4f),data.Categories.Terrain.Color);
        Assert.AreEqual(new Color(0.12f,0.23f,0.34f,0.56f),data.Categories.Player.Color);
        Assert.AreEqual(1,data.Categories.Player.Intensity);
        var display=entity.AddComponent<SonarRenderer>();
        var other=new GameObject("Independent sonar");
        try
        {
            var second=other.AddComponent<SonarRenderer>();
            display.Visual=second.Visual=data;
            foreach(SonarCategory category in System.Enum.GetValues(typeof(SonarCategory)))
            {
                var original=second.GetCategoryVisualData(category);
                display.SetCategoryVisualData(category,new SonarCategoryVisualData(new Color(1,0,0,0.4f),0.5f,2));
                Assert.AreEqual(original,second.GetCategoryVisualData(category));
                Assert.AreEqual(new Color(2,0,0,0.2f),display.GetCategoryVisualData(category).EffectiveColor);
                display.ResetCategoryVisualData(category);
                Assert.AreEqual(original,display.GetCategoryVisualData(category));
            }
            var copy=JsonUtility.FromJson<SonarRenderData>(JsonUtility.ToJson(data));
            Assert.AreEqual(data.Categories.Terrain,copy.Categories.Terrain);
        }
        finally { Object.DestroyImmediate(other); }
    }

    [Test]
    public void FadesRespectDuration()
    {
        Assert.AreEqual(0.15625f,PingTiming.Envelope(0.25f,2,1,1),0.0001f);
        Assert.AreEqual(0.15625f,PingTiming.Envelope(1.75f,2,1,1),0.0001f);
        Assert.AreEqual(1,PingTiming.Envelope(0,1,0,0));
        Assert.AreEqual(0,PingTiming.Envelope(1,1,0,0));
        Assert.AreEqual(0,PingTiming.Envelope(0,0,0,0));
        Assert.AreEqual(0,PingTiming.Envelope(0,float.NaN,0,0));
        Assert.AreEqual(0.5f,PingTiming.Envelope(0.25f,2,1,3),0.001f);
        Assert.AreEqual(0.5f,PingTiming.Envelope(1.25f,2,1,3),0.001f);
        Assert.AreEqual(1,PingTiming.Envelope(0,2,-1,float.NaN));
    }

    [Test]
    public void HiddenWaveAndRingStillDetectAndRenderPoints()
    {
        if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) Assert.Ignore("Requer GPU");
        var target=Wall(5);
        var display=entity.AddComponent<SonarRenderer>();
        Invoke(display,"OnEnable");
        var previous=RenderTexture.active;
        var pixel=new Texture2D(1,1);
        Color Read(int x,int y)
        {
            RenderTexture.active=display.Render(128,false,false,Vector2.zero);
            pixel.ReadPixels(new Rect(x,y,1,1),0,0);
            return pixel.GetPixel(0,0);
        }
        try
        {
            display.Visual.ShowGrid=display.Visual.ShowRangeRings=display.Visual.ShowPingRing=false;
            sonar.Data.Reveal.ShowPingVisual=false;
            sonar.Data.Resolution=1;
            Physics.SyncTransforms();
            Assert.True(sonar.Ping());
            Invoke(sonar,"Update");
            Assert.False(sonar.IsRevealing);
            Assert.AreEqual(1,sonar.StoredPoints);
            Assert.Less(Read(74,64).r,0.3f);
            var echo=System.Linq.Enumerable.Single(sonar.Grid.Points);
            Assert.AreEqual(4.9f/24f,echo.VisibleFrom-sonar.CurrentPing.StartTime,0.001f);
            echo.DetectionTime-=0.25f;
            sonar.Grid.Store(echo,sonar.Data);
            Assert.Greater(Read(74,64).r,0.7f);
            Assert.Less(Read(64,96).g,0.3f);
            var shot=new SpatialEmission(1,entity.transform.position,Quaternion.identity,Vector3.forward,
                30,1,false,360,Time.time-0.625f,sonar.Data.Reveal);
            typeof(SonarComponent).GetProperty("CurrentPing").SetValue(sonar,shot);
            display.Visual.ShowPingRing=true;
            display.Visual.RingThickness=5;
            display.Visual.RingColor=Color.green;
            Assert.Greater(Read(64,96).g,0.7f);
            display.Visual.RingIntensity=0.1f;
            Assert.Less(Read(64,96).g,0.5f);
            display.Visual.RingIntensity=1;
            display.Visual.RingOpacity=0.05f;
            Assert.Less(Read(64,96).g,0.5f);
            display.Visual.RingOpacity=1;
            display.Visual.ExpandedView=MapViewMode.Spatial;
            // Esta leitura usa o pixel da borda da esfera na distância orbital manual de 1,45.
            display.Visual.FitSpatialMap=false;
            display.Visual.ShowPingSphere=true;
            display.Visual.SphereOpacity=1;
            RenderTexture.active=display.Render(128,true,false,Vector2.zero);
            pixel.ReadPixels(new Rect(93,64,1,1),0,0);
            Assert.Greater(pixel.GetPixel(0,0).g,0.25f);
            var ended=new SpatialEmission(2,entity.transform.position,Quaternion.identity,Vector3.forward,
                30,1,false,360,Time.time-shot.TravelTime-0.01f,sonar.Data.Reveal);
            typeof(SonarComponent).GetProperty("CurrentPing").SetValue(sonar,ended);
            Assert.False(sonar.PulseActive);
            Assert.Less(Read(64,96).g,0.3f);
            Assert.Greater(Read(74,64).r,0.7f);
            Assert.AreEqual(1,sonar.StoredPoints);
            Assert.AreEqual(1,sonar.RaysProcessed);

            typeof(SonarComponent).GetProperty("CurrentPing").SetValue(sonar,shot);
            var eased=sonar.Data.Reveal;
            eased.PingFadeInDuration=1.25f;
            eased.PingFadeOutDuration=0;
            var entering=new SpatialEmission(3,entity.transform.position,Quaternion.identity,Vector3.forward,
                30,1,false,360,Time.time-0.625f,eased);
            typeof(SonarComponent).GetProperty("CurrentPing").SetValue(sonar,entering);
            float half=Read(64,96).g;
            Assert.That(half,Is.InRange(0.4f,0.85f));
            display.Visual.ShowPingRing=false;
            Assert.Less(Read(64,96).g,0.3f);
            display.Visual.FadeOverTime=true;
            display.Visual.PointFadeInDuration=0.5f;
            display.Visual.PointFadeOutDuration=0.5f;
            sonar.Data.DynamicPointLifetime=2;
            void Put(float age) => sonar.Grid.Store(new SonarPoint {
                Position=entity.transform.position+Vector3.forward*15, Intensity=1,
                Category=SonarCategory.Entity, DetectionTime=Time.time-age
            },sonar.Data);
            Put(0);
            Assert.Less(Read(64,96).r,0.25f);
            Put(1);
            Assert.Greater(Read(64,96).r,0.9f);
            Put(1.98f);
            Assert.Less(Read(64,96).r,0.4f);
            display.Visual.PointFadeOutDuration=0;
            Assert.Greater(Read(64,96).r,0.9f);
        }
        finally
        {
            RenderTexture.active=previous;
            Object.DestroyImmediate(pixel);
            Object.DestroyImmediate(target);
            Invoke(display,"OnDisable");
        }
    }
}
