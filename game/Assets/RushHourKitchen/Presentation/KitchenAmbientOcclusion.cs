using UnityEngine;
namespace RHK.Presentation
{
    /// <summary>Camera-owned, half-resolution contact shading for the orthographic kitchen.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class KitchenAmbientOcclusion:MonoBehaviour
    {
        private Camera view;private Material material;
        public float Strength=1.5f;
        private void OnEnable(){view=GetComponent<Camera>();view.depthTextureMode|=DepthTextureMode.DepthNormals;}
        // The engine-owned depth target is requested for this camera lifetime; material/temporary RTs belong to this effect.
        private void OnPreCull(){view.depthTextureMode|=DepthTextureMode.DepthNormals;}
        private void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            if(material==null){var shader=Resources.Load<Shader>("KitchenAmbientOcclusion");if(shader==null||!shader.isSupported){Graphics.Blit(source,destination);return;}material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};}
            // LDR+MSAA may supply a full target while depth normals remain viewport-sized.
            // HDR/intermediate targets can instead provide two already-cropped textures.
            var depth=Shader.GetGlobalTexture("_CameraDepthNormalsTexture");
            var rect=depth!=null&&(depth.width!=source.width||depth.height!=source.height)?view.rect:new Rect(0,0,1,1);
            material.SetVector("_ViewRect",new Vector4(rect.x,rect.y,rect.width,rect.height));material.SetVector("_ViewSize",new Vector4(view.orthographicSize*2*view.aspect,view.orthographicSize*2,view.farClipPlane,0));material.SetFloat("_Strength",Strength);
            var descriptor=source.descriptor;descriptor.width=Mathf.Max(1,source.width/2);descriptor.height=Mathf.Max(1,source.height/2);descriptor.depthBufferBits=0;descriptor.msaaSamples=1;
            var ao=RenderTexture.GetTemporary(descriptor);ao.filterMode=FilterMode.Bilinear;
            try{Graphics.Blit(source,ao,material,0);material.SetTexture("_AO",ao);material.SetVector("_AOTexel",new Vector4(1f/ao.width,1f/ao.height,0,0));CameraViewportBlit.Draw(source,destination,material,1,view);}
            finally{RenderTexture.ReleaseTemporary(ao);}
        }
        private void OnDisable(){if(material!=null){Destroy(material);material=null;}}
    }
    internal static class CameraViewportBlit
    {
        public static void Draw(RenderTexture source,RenderTexture destination,Material material,int pass,Camera camera)
        {
            var target=destination!=null?destination:camera.targetTexture;
            if(target!=null&&target.width==source.width&&target.height==source.height){Graphics.Blit(source,destination,material,pass);return;}
            var previous=RenderTexture.active;var rect=camera.rect;float width=target!=null?target.width:Screen.width,height=target!=null?target.height:Screen.height;
            Graphics.SetRenderTarget(target);GL.PushMatrix();
            try
            {
                GL.LoadOrtho();GL.Viewport(new Rect(rect.x*width,rect.y*height,rect.width*width,rect.height*height));material.SetTexture("_MainTex",source);material.SetPass(pass);
                GL.Begin(GL.QUADS);GL.TexCoord2(0,0);GL.Vertex3(0,0,.1f);GL.TexCoord2(1,0);GL.Vertex3(1,0,.1f);GL.TexCoord2(1,1);GL.Vertex3(1,1,.1f);GL.TexCoord2(0,1);GL.Vertex3(0,1,.1f);GL.End();
            }
            finally{GL.PopMatrix();RenderTexture.active=previous;}
        }
    }
}
