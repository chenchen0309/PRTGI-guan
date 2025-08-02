using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PRTPass : ScriptableRenderPass
{
    public static Action<ScriptableRenderContext, Camera> ExecuteAction;

    public PRTPass()
    {
        this.renderPassEvent = RenderPassEvent.AfterRenderingShadows;
    }
    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        
        ExecuteAction?.Invoke(context, renderingData.cameraData.camera);
    }
}
