using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class SpatialRevealTests
{
    private GameObject actor;
    private SonarComponent sonar;
    private SpatialRevealComponent reveal;

    [SetUp]
    public void Setup()
    {
        actor = new GameObject("Spatial tests");
        actor.transform.position = new Vector3(812, 333, 452);
        sonar = actor.AddComponent<SonarComponent>();
        reveal = actor.AddComponent<SpatialRevealComponent>();
    }

    [TearDown]
    public void Cleanup()
    {
        reveal.StopReveal();
        Object.DestroyImmediate(actor);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ModesRemainInsideCapturedRegion(bool directed)
    {
        var origin = new GameObject("Sensor").transform;
        origin.SetParent(actor.transform, false);
        origin.localRotation = Quaternion.Euler(12, 80, 5);
        var data = new SonarData
        {
            PingOrigin = origin, LocalOriginOffset = Vector3.forward * 3,
            Range = 1500, Resolution = 307, RaysPerFrame = 23, DirectionalPing = directed,
            EmissionAngle = 60
        };
        Assert.True(sonar.Ping(data));
        var shot = sonar.CurrentPing;
        Assert.AreEqual(origin.position + origin.forward * 3, shot.Origin);
        Assert.Less(Vector3.Angle(shot.Direction, origin.forward), 0.1f);
        origin.Rotate(0, 90, 0);
        actor.transform.position += Vector3.up * 10;
        Assert.AreEqual(1500, sonar.CurrentPing.Range);
        Assert.AreEqual(307, sonar.RaysRemaining);
        Assert.AreEqual(512, sonar.Data.Resolution);
        float minDot = 1;
        for (int i = 0; i < shot.Resolution; i++)
        {
            var v = sonar.RayDirection(i);
            Assert.AreEqual(1, v.magnitude, 0.0001);
            minDot = Mathf.Min(minDot, Vector3.Dot(v, shot.Direction));
        }
        Assert.That(minDot, directed ? Is.InRange(0.865f, 0.90f) : Is.InRange(-1.001f, -0.95f));
        Assert.AreEqual(shot.Origin, sonar.PingOrigin);
    }

    [Test]
    public void BlockersAreIndependentOfTheDetectionMask()
    {
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var behind = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            wall.transform.position = actor.transform.position + Vector3.forward * 2;
            wall.layer = 2;
            behind.transform.position = actor.transform.position + Vector3.forward * 4;
            Physics.SyncTransforms();
            sonar.Data.DetectionMask = 1;
            sonar.Data.Resolution = 1;
            sonar.Data.LocalDirection = Vector3.zero;
            Assert.True(sonar.PingDirectional());
            Assert.False(sonar.Data.DirectionalPing);
            Assert.Zero(reveal.BlockingDistance(0));
            Step();
            Assert.Zero(sonar.StoredPoints);
            Assert.AreEqual(1.5f, reveal.BlockingDistance(0), 0.01);
            var surface = wall.AddComponent<SpatialSurface>();
            surface.BlocksReveal = false;
            sonar.PingDirectional();
            Step();
            Assert.AreEqual(1, sonar.StoredPoints);
            Assert.AreEqual(3.5f, reveal.BlockingDistance(0), 0.01);
            sonar.Data.DetectionMask = ~0;
            sonar.PingDirectional();
            Step();
            foreach (var point in sonar.Grid.Points)
                Assert.AreEqual(1.5f, (point.Position - actor.transform.position).z, 0.01);
            Assert.AreEqual(3.5f, reveal.BlockingDistance(0), 0.01);
            surface.Detectable = false;
            surface.BlocksReveal = true;
            sonar.PingDirectional();
            Step();
            Assert.Zero(sonar.StoredPoints);
        }
        finally { Object.DestroyImmediate(wall); Object.DestroyImmediate(behind); }
    }

    private void Step() => typeof(SonarComponent).GetMethod("Update",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(sonar, null);

    [Test]
    public void UrpWaveOnBlackGeometry()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Requer dispositivo gráfico");
        var camera = actor.AddComponent<Camera>();
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 1 << 29;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        reveal.TargetCamera = camera;
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.layer = 29;
        box.transform.position = actor.transform.position + Vector3.forward * 3.5f;
        var dark = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        dark.SetColor("_BaseColor", Color.black);
        box.GetComponent<Renderer>().sharedMaterial = dark;
        var image = new RenderTexture(128,128,24,RenderTextureFormat.ARGB32);
        var pixel = new Texture2D(1,1);
        var before = RenderTexture.active;
        camera.targetTexture = image;
        var config = SpatialRevealData.Default;
        config.PropagationSpeed = 1;
        config.WaveThickness = 1;
        config.PingPalette.PingColor=Color.blue;
        var samples = new AngularSamples();
        Color Read()
        {
            camera.Render();
            RenderTexture.active = image;
            pixel.ReadPixels(new Rect(64,64,1,1),0,0);
            RenderTexture.active = before;
            return pixel.GetPixel(0,0);
        }
        void Begin(float elapsed, Vector3 direction)
        {
            var pulse = new SpatialEmission(1, actor.transform.position, Quaternion.identity, direction,
                12, 1, true, 60, Time.time - elapsed, config);
            Assert.True(reveal.Begin(pulse, samples));
        }
        try
        {
            Begin(3.2f,Vector3.forward);
            Assert.Less(Read().b,0.05f,"pendente");
            reveal.Submit(0,3,3,true,true);
            var full=Read();
            Assert.Greater(full.b,0.6f);
            Assert.Less(full.r,0.05f);
            config.RevealPalette.Terrain = Color.green;
            reveal.Submit(0,3,3,true,true,category:(int)SonarCategory.Terrain);
            Assert.Greater(Read().g,0.6f);
            reveal.Submit(0,3,3,true,true);
            // Uma frente azul deve preservar o canal vermelho da superfície.
            dark.SetColor("_BaseColor",Color.red);
            var lit=Read();
            Assert.Greater(lit.r,0.8f);
            Assert.Greater(lit.b,0.6f);
            dark.SetColor("_BaseColor",Color.black);
            config.PingIntensity=0.25f;
            Begin(3.2f,Vector3.forward);
            reveal.Submit(0,3,3,true,true);
            Assert.Less(Read().b,full.b-0.15f);
            config.PingIntensity=1.4f;
            config.PingPalette.PingOpacity=0.1f;
            Assert.Less(Read().b,0.3f);
            config.PingPalette.PingOpacity=1;
            foreach(float time in new[]{2f,4.2f,6.5f})
            {
                Begin(time,Vector3.forward);
                reveal.Submit(0,3,3,true,true);
                Assert.Less(Read().b,0.05f,"sem rastro antes ou depois da frente");
            }
            box.transform.position=actor.transform.position+Vector3.forward*12.4f;
            Begin(12.2f,Vector3.forward);
            reveal.Submit(0,11.9f,12,true,true);
            Assert.Greater(Read().b,0.4f,"a cauda ainda cruza o limite");
            Begin(13.1f,Vector3.forward);
            reveal.Submit(0,11.9f,12,true,true);
            Assert.Less(Read().b,0.05f,"a onda saiu do alcance");
            box.transform.position=actor.transform.position+Vector3.forward*3.5f;
            Begin(3.2f,Vector3.right);
            reveal.Submit(0,3,3,true,true);
            Assert.Less(Read().b,0.05f,"fora do cone");
            Begin(3.2f,Vector3.forward);
            reveal.Submit(0,1,1,true,true);
            Assert.Less(Read().b,0.05f,"atrás de barreira");
        }
        finally
        {
            RenderTexture.active = before;
            camera.targetTexture = null;
            Object.DestroyImmediate(box);
            Object.DestroyImmediate(dark);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(pixel);
        }
    }

    [Test]
    public void AimIsIndependentOfPosition()
    {
        var aim = new GameObject("Look").transform;
        aim.SetParent(actor.transform,false);
        aim.localRotation = Quaternion.Euler(-90,0,0);
        var data = sonar.Data;
        data.Reveal.ShowPingVisual = false;
        data.DirectionReference = aim;
        data.LocalOriginOffset = Vector3.forward;
        data.DirectionMode = DirectionMode.OriginForward;
        Assert.True(sonar.PingDirectional());
        aim.rotation = Quaternion.identity;
        Assert.AreEqual(actor.transform.position+Vector3.forward,sonar.PingOrigin);
        Assert.Greater(sonar.CurrentPing.Direction.y,0.999f);
        sonar.CancelPing();
        data.DirectionMode = DirectionMode.LocalEulerAngles;
        data.LocalEulerAngles = new Vector3(90,0,0);
        sonar.PingDirectional();
        Assert.Less(sonar.CurrentPing.Direction.y,-0.999f);
        sonar.CancelPing();
        data.DirectionMode = DirectionMode.WorldDirection;
        data.WorldDirection = Vector3.back;
        sonar.PingDirectional();
        Assert.AreEqual(Vector3.back,sonar.CurrentPing.Direction);
        sonar.CancelPing();
        data.DirectionMode = DirectionMode.TargetTransform;
        data.TargetTransform = aim;
        aim.position=sonar.PingOrigin+Vector3.up;
        sonar.PingDirectional();
        Assert.AreEqual(Vector3.up,sonar.CurrentPing.Direction);
    }

    [Test]
    public void TerrainRulesIncludeChildMeshAndExplicitOverride()
    {
        var terrainData=new TerrainData();
        var ground=Terrain.CreateTerrainGameObject(terrainData);
        try
        {
            Assert.AreEqual(SonarCategory.Terrain,sonar.Classifier.Classify(ground.GetComponent<TerrainCollider>()));
            var section=new GameObject("Section");
            var mesh=section.AddComponent<MeshCollider>();
            Assert.AreEqual(SonarCategory.Unknown,sonar.Classifier.Classify(mesh));
            section.transform.SetParent(ground.transform);
            Assert.AreEqual(SonarCategory.Terrain,sonar.Classifier.Classify(mesh));
            var rule=ground.AddComponent<SpatialSurface>();
            rule.OverrideCategory=true;
            rule.CategoryOverride=SonarCategory.StaticObject;
            Assert.AreEqual(SonarCategory.StaticObject,sonar.Classifier.Classify(mesh));
        }
        finally { Object.DestroyImmediate(ground); Object.DestroyImmediate(terrainData); }
    }
}
