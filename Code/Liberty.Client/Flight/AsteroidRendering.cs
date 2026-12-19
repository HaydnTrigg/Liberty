using System;
using Liberty.Client.Common;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Flight;

public static class AsteroidRendering
{
    internal static bool PrepareVertexBuffer(ref PipelineVertexBuffer buffer, FieldVertex[]? vertices, int count)
    {
        if (buffer == PipelineVertexBuffer.None && vertices != null)
        {
            buffer = RenderHost.Pipeline.CreateVertexBuffer<FieldVertex>(FieldVertex.Format, MemoryExtensions.AsSpan(vertices, 0, count));
        }
        return buffer != PipelineVertexBuffer.None;
    }

    internal static void Release(ref PipelineVertexBuffer buffer)
    {
        buffer.Dispose();
        buffer = PipelineVertexBuffer.None;
    }

    internal static void SetLitStates(bool translucent)
    {
        if (translucent)
        {
            MaterialStates.Lit(ref RenderHost.Pipeline.States, true);
            RenderHost.Pipeline.States.AlphaReference = 5;
        }
        else
        {
            MaterialStates.Lit(ref RenderHost.Pipeline.States, false);
            RenderHost.Pipeline.States.AlphaReference = 127;
        }
    }
}
