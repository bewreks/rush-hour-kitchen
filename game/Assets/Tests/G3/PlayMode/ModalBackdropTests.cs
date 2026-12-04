using System.Collections;
using NUnit.Framework;
using RHK.Presentation;
using UnityEngine;
using UnityEngine.TestTools;

namespace RHK.Tests.G3
{
    public sealed class ModalBackdropTests
    {
        [UnityTest] public IEnumerator CameraBackdropBlursEdgesAndRestoresTheOriginalViewport()
        {
            var owner=new GameObject("Modal blur GPU fixture");
            var cameraObject=new GameObject("Fixture camera");cameraObject.transform.SetParent(owner.transform);
            var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=1;camera.aspect=1;
            camera.transform.position=new Vector3(0,0,-10);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.white;camera.cullingMask=1<<31;
            var effect=cameraObject.AddComponent<KitchenModalBlur>();effect.SetVisible(false);
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.transform.SetParent(owner.transform);quad.layer=31;
            quad.transform.position=new Vector3(-.5f,0,0);quad.transform.localScale=new Vector3(1,2,1);
            var material=new Material(Resources.Load<Shader>("KitchenOverlay")){color=Color.black};quad.GetComponent<Renderer>().sharedMaterial=material;
            var target=new RenderTexture(64,64,24);target.Create();camera.targetTexture=target;
            var pixels=new Texture2D(64,64,TextureFormat.RGBA32,false);
            float Contrast()
            {
                camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;
                try{pixels.ReadPixels(new Rect(0,0,64,64),0,0);pixels.Apply();return pixels.GetPixel(32,32).r-pixels.GetPixel(31,32).r;}
                finally{RenderTexture.active=previous;}
            }
            try
            {
                Assert.That(Resources.Load<Shader>("KitchenModalBlur").isSupported,Is.True);
                float sharp=Contrast();Assert.That(sharp,Is.GreaterThan(.9f));
                effect.SetVisible(true);float blurred=Contrast();Assert.That(blurred,Is.LessThan(sharp*.6f));
                effect.SetVisible(false);Assert.That(Contrast(),Is.EqualTo(sharp).Within(.01f));
                camera.rect=new Rect(.1f,.2f,.6f,.5f);var viewport=camera.rect;effect.SetVisible(true);camera.Render();
                Assert.That(camera.rect,Is.EqualTo(viewport));Assert.That(camera.targetTexture,Is.SameAs(target));
            }
            finally
            {
                effect.SetVisible(false);camera.targetTexture=null;target.Release();
                Object.Destroy(owner);Object.Destroy(material);Object.Destroy(target);Object.Destroy(pixels);
            }
            yield return null;
        }
    }
}
