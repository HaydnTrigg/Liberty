using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class AsteroidRendering
{
    public static global::Liberty.Files.FileSystems.GeneralResult QueryArchetype<T>(int index, out T? result) where T : class
    {
        result = RenderHost.Renderer.QueryArchetype(index, typeof(T)) as T;
        return result != null ? global::Liberty.Files.FileSystems.GeneralResult.Ok : global::Liberty.Files.FileSystems.GeneralResult.Generic;
    }

    internal static global::Liberty.Graphics.GraphicsResult FillVertexBuffer(global::Liberty.Graphics.VertexBufferDescription? vertices,
        ref global::Liberty.Graphics.VertexAcquire buffer)
    {
        global::Liberty.Graphics.GraphicsResult result = RenderHost.Pipeline.AcquireVertexBuffer(vertices.Format, (uint)vertices.VertexCount, out buffer);
        if (result >= global::Liberty.Graphics.GraphicsResult.Ok)
        {
            vertices.Copy(buffer.Locked<byte>(vertices.VertexCount * global::Liberty.Graphics.VertexFormatExtensions.Size(buffer.VertexFormat)), buffer.VertexFormat, 0,
                vertices.VertexCount);
            RenderHost.Pipeline.ReleaseVertexBuffer(buffer.VertexBuffer);
        }
        return result;
    }

    internal static void SetWorldTransform(in Transform view, in Transform world)
    {
        uint viewSpaceLights = 1;
        if (RenderHost.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint value) ==
            global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewSpaceLights = value;
        }
        if (viewSpaceLights != 0)
        {
            Transform modelView = view * world;
            global::Liberty.Rendering.PipelineExtensions.SetModelView(RenderHost.Pipeline, modelView);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetWorld(RenderHost.Pipeline, world);
            global::Liberty.Rendering.PipelineExtensions.SetView(RenderHost.Pipeline, view);
        }
    }

    internal static void SetLitStates(bool translucent)
    {
        if (translucent)
        {
            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.LitTranslucent);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 5);
        }
        else
        {
            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.LitOpaque);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaReference, 127);
        }
    }
}
