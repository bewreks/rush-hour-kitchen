using UnityEngine;

namespace RHK.Presentation
{
    /// <summary>Camera adapter for the source backdrop blur used by the UI host.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class KitchenModalBlur:MonoBehaviour
    {
        private Material material;
        private float pixelRadius=3;
        public void SetVisible(bool visible,float uiScale=1,float radius=3)
        {pixelRadius=radius*Mathf.Clamp(uiScale,.5f,2);enabled=visible;}
        private void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            if(material==null)
            {
                var shader=Resources.Load<Shader>("KitchenModalBlur");
                if(shader==null||!shader.isSupported){Graphics.Blit(source,destination);return;}
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            var descriptor=source.descriptor;descriptor.depthBufferBits=0;descriptor.msaaSamples=1;
            var temporary=RenderTexture.GetTemporary(descriptor);
            try
            {
                material.SetVector("_BlurStep",new Vector4(pixelRadius/source.width,0,0,0));
                Graphics.Blit(source,temporary,material);
                material.SetVector("_BlurStep",new Vector4(0,pixelRadius/source.height,0,0));
                Graphics.Blit(temporary,source,material);
                material.SetVector("_BlurStep",Vector4.zero);CameraViewportBlit.Draw(source,destination,material,0,GetComponent<Camera>());
            }
            finally{RenderTexture.ReleaseTemporary(temporary);}
        }
        private void OnDisable()
        {if(material!=null){Destroy(material);material=null;}}
    }
}
