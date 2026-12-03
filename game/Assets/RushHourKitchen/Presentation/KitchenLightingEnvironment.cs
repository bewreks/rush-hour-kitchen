using UnityEngine;
using UnityEngine.Rendering;

namespace RHK.Presentation
{
    /// <summary>Scene-owned flat ambient probe, independent of asynchronous skybox/GI baking.</summary>
    [ExecuteAlways,DefaultExecutionOrder(-2000)]
    public sealed class KitchenLightingEnvironment:MonoBehaviour
    {
        private SphericalHarmonicsL2 previous,applied;
        private bool ownsProbe;
        private void OnEnable()
        {
            previous=RenderSettings.ambientProbe;applied=ApplyFlatAmbientProbe();ownsProbe=true;
        }
        public static SphericalHarmonicsL2 ApplyFlatAmbientProbe()
        {
            var probe=new SphericalHarmonicsL2();
            // SH radiance is linear; ShaderLab converts the evaluated result for Gamma output.
            probe.AddAmbientLight(RenderSettings.ambientLight.linear);
            RenderSettings.ambientProbe=probe;return probe;
        }
        private void OnDisable()
        {
            if(ownsProbe&&RenderSettings.ambientProbe.Equals(applied))RenderSettings.ambientProbe=previous;
            ownsProbe=false;
        }
    }
}
