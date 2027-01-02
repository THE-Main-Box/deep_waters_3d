using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

public class PlayerCameraEffectsTests
{
    [UnityTest] public IEnumerator RenderAndRestore()
    {
        yield return new EnterPlayMode();
        var go=new GameObject("Effect test");
        var camera=go.AddComponent<Camera>();
        camera.enabled=false;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=Color.gray;
        camera.cullingMask=1<<29;
        camera.allowMSAA=false;
        var fx=go.AddComponent<PlayerCameraEffects>();
        var data=camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing=false;
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.layer=29;
        cube.transform.position=new(.2f,0,3);
        cube.transform.rotation=Quaternion.Euler(0,0,24);
        var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor",Color.black);
        cube.GetComponent<Renderer>().sharedMaterial=mat;
        try
        {
            foreach(var width in new[]{128,197})
            {
                var image=new RenderTexture(width,96,24);
                camera.targetTexture=image;
                var read=new Texture2D(width,96,TextureFormat.RGBA32,false);
                Color32[] Render()
                {
                    var old=RenderTexture.active;
                    camera.Render();
                    RenderTexture.active=image;
                    read.ReadPixels(new Rect(0,0,width,96),0,0);
                    RenderTexture.active=old;
                    return read.GetPixels32();
                }
                try
                {
                    fx.RestoreDefaults();
                    var basis=Render();
                    fx.pixelEffect=true;
                    fx.pixelSize=8;
                    Assert.True(basis.SequenceEqual(Render()),"RT opt-out");
                    fx.includeRenderTexture=true;
                    var pixel=Render();
                    Assert.False(basis.SequenceEqual(pixel),"pixel");
                    fx.pixelEffect=false;
                    fx.filmGrain=true;
                    fx.intensity=1;
                    var grain=Render();
                    Assert.Greater(grain.Take(width*10).Select(c=>c.r).Distinct().Count(),2,"grain");
                    fx.pixelEffect=true;
                    Assert.False(pixel.SequenceEqual(Render()),"combined");
                    fx.effectsEnabled=false;
                    Assert.True(basis.SequenceEqual(Render()),"restore");
                    Assert.False(data.renderPostProcessing);
                }
                finally{camera.targetTexture=null;Object.Destroy(read);Object.Destroy(image);}
            }
        }
        finally{Object.Destroy(go);Object.Destroy(cube);Object.Destroy(mat);}
        yield return new ExitPlayMode();
    }
}
