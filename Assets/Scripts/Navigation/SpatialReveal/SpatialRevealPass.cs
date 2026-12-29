using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>Sobrepõe a onda aos pixels de geometria opaca sem copiar a cor da câmera.</summary>
internal sealed class SpatialRevealPass : ScriptableRenderPass
{
    private sealed class PassData { internal Material Material; }
    private readonly Material material;

    internal SpatialRevealPass(Material effect)
    {
        material = effect;
        renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
    {
        var resources = frame.Get<UniversalResourceData>();
        if (!resources.cameraDepthTexture.IsValid()) return;
        using var builder = graph.AddRasterRenderPass<PassData>("Spatial reveal", out var data);
        data.Material = material;
        builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
        builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);
        builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
        {
            context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, 0, MeshTopology.Triangles, 3);
        });
    }
}
