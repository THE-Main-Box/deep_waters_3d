using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public class LiquidSurfaceRenderTests
{
    [UnityTest]
    public IEnumerator RenderSharedWater()
    {
        yield return new EnterPlayMode();
        var go=new GameObject("Surface test");
        go.SetActive(false);
        go.layer=28;
        go.transform.position=Vector3.down*36;
        var region=go.AddComponent<LiquidRegion>();
        var liquid=go.AddComponent<LiquidComponent>();
        region.RegionCollider.size=new Vector3(384,72,384);
        region.RegionCollider.isTrigger=true;
        region.HasSurface=true;
        var renderer=go.AddComponent<LiquidRenderer>();
        renderer.resolution=160;
        var camera=new GameObject("Surface observer").AddComponent<Camera>();
        camera.enabled=false;
        camera.cullingMask=1<<28;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.23f,.43f,.67f);
        camera.transform.SetPositionAndRotation(new Vector3(0,4,0),Quaternion.Euler(32,0,0));
        var image=new RenderTexture(480,270,24);
        var capture=new Texture2D(480,270,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        camera.targetTexture=image;
        var optics=camera.gameObject.AddComponent<LiquidCamera>();
        try
        {
            foreach(var path in new[]{"Assets/Blueprints/Sandbox/Settings/Lagoon Water.asset","Assets/Blueprints/Liquids/Water.asset"})
            {
                go.SetActive(false);
                liquid.liquid=AssetDatabase.LoadAssetAtPath<Liquid>(path);
                Assert.True(liquid.liquid);
                go.SetActive(true);
                Physics.SyncTransforms();
                camera.Render();
                Assert.Greater(optics.VisibleRegionCount,0);
                RenderTexture.active=image;
                capture.ReadPixels(new Rect(0,0,480,270),0,0);
                RenderTexture.active=previous;
                var pixels=capture.GetPixels32();
                Assert.False(pixels.Any(c=>c.r>245 && c.b>245 && c.g<10),"Shader error");
                Assert.Greater(pixels.Select(c=>c.g).Distinct().Count(),3);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.temporaryCachePath,liquid.liquid.name+".png"),capture.EncodeToPNG());
                Debug.Log("Surface capture "+Application.temporaryCachePath+"/"+liquid.liquid.name+".png");
            }
        }
        finally
        {
            RenderTexture.active=previous;
            camera.targetTexture=null;
            Object.Destroy(image);
            Object.Destroy(capture);
            Object.Destroy(camera.gameObject);
            Object.Destroy(go);
        }
        yield return new ExitPlayMode();
    }
}
