using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Thorn;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering;

public static class PipelineExtensions
{
    public static void SetModelView(this RenderPipeline pipeline, in Transform transform) =>
        SetTransform(pipeline, RenderPipeline.TransformKind.ModelView, transform);

    public static void SetWorld(this RenderPipeline pipeline, in Transform transform) =>
        SetTransform(pipeline, RenderPipeline.TransformKind.World, transform);

    public static void SetView(this RenderPipeline pipeline, in Transform transform) =>
        SetTransform(pipeline, RenderPipeline.TransformKind.View, transform);

    public static void SetProjection(this RenderPipeline pipeline, in Matrix4 projection)
    {
        Span<float> values = new float[16];
        projection.CopyTo(values);
        pipeline.SetProjection(values);
    }

    public static void GetProjection(this RenderPipeline pipeline, out Matrix4 projection)
    {
        Span<float> values = new float[16];
        pipeline.GetProjection(values);
        projection = Matrix4.From(values);
    }

    public static GraphicsResult SetLight(this RenderPipeline pipeline, nuint key, in D3DLight light)
    {
        Light values = new()
        {
            Type = light.Type,
            Diffuse = new(light.Diffuse.R, light.Diffuse.G, light.Diffuse.B, light.Diffuse.A),
            Specular = new(light.Specular.R, light.Specular.G, light.Specular.B, light.Specular.A),
            Ambient = new(light.Ambient.R, light.Ambient.G, light.Ambient.B, light.Ambient.A),
            Position = new(light.Position.X, light.Position.Y, light.Position.Z),
            Direction = new(light.Direction.X, light.Direction.Y, light.Direction.Z),
            Range = light.Range,
            Falloff = light.Falloff,
            ConstantAttenuation = light.ConstantAttenuation,
            LinearAttenuation = light.LinearAttenuation,
            QuadraticAttenuation = light.QuadraticAttenuation,
            Theta = light.Theta,
            Phi = light.Phi,
        };
        return pipeline.SetLight(key, values);
    }

    public static void UpdateLight(this RenderPipeline pipeline, nuint key, in D3DLight light)
    {
        if (pipeline.IsLight(key) == GraphicsResult.Ok)
        {
            pipeline.SetLight(key, light);
        }
    }

    public static GraphicsResult AcquireVertices(this RenderPipeline pipeline, VertexBufferDescription vertices, int start, int count,
        out VertexAcquire acquired)
    {
        GraphicsResult result = pipeline.AcquireVertexBuffer(vertices.Format, (uint)count, out acquired);
        if (result == GraphicsResult.Ok)
        {
            CopyVertices(acquired, vertices, start, count);
            pipeline.ReleaseVertexBuffer(acquired.VertexBuffer);
        }
        return result;
    }

    public static Span<byte> CopyVertices(in VertexAcquire acquired, VertexBufferDescription vertices, int start, int count)
    {
        Span<byte> memory = acquired.Data.Span[..(count * acquired.VertexFormat.Size())];
        vertices.CopyTo(memory, acquired.VertexFormat, start, count);
        return memory;
    }

    public static GraphicsResult DrawIndexedVertices(this RenderPipeline pipeline, PrimitiveType type, uint buffer, uint baseVertex, uint vertexCount,
        ReadOnlySpan<ushort> indices) =>
        pipeline.DrawIndexedVertexBuffer(type, buffer, baseVertex, vertexCount, indices, (uint)indices.Length);

    private static void SetTransform(RenderPipeline pipeline, RenderPipeline.TransformKind kind, in Transform transform)
    {
        ref readonly Matrix3 orientation = ref transform.Orientation;
        ref readonly Vector translation = ref transform.Translation;
        ReadOnlySpan<float> values = [orientation.M00, orientation.M01, orientation.M02, orientation.M10, orientation.M11, orientation.M12, orientation.M20, orientation.M21, orientation.M22, translation.X, translation.Y, translation.Z];
        pipeline.SetTransform(kind, values);
    }
}
