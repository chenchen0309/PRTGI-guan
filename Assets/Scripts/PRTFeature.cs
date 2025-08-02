using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PRTFeature : ScriptableRendererFeature
{
    private PRTPass _gPRTPass;
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_gPRTPass != null && renderer is ForwardRenderer)
        { 
            
            renderer.EnqueuePass(_gPRTPass);      
        }
    }
    public override void Create()
    {
        _gPRTPass = new PRTPass();
        
    }
}
