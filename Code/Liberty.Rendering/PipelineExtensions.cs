using System;
using System.Numerics;
using Liberty.Engine.Mathematics;
using Vector = Liberty.Engine.Mathematics.Vector;
using Liberty.Engine.Thorn;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering;

public static class PipelineExtensions
{
    public static void SetModelView(this RenderPipeline pipeline, in Transform transform) => pipeline.SetModelView(MatrixOf(transform));

    public static void SetWorld(this RenderPipeline pipeline, in Transform transform) => pipeline.SetWorld(MatrixOf(transform));

    public static void SetView(this RenderPipeline pipeline, in Transform transform) => pipeline.SetView(MatrixOf(transform));

    public static void SetObjectTransform(this RenderPipeline pipeline, in Transform worldToView, in Transform objectToWorld, bool setView, Transform? modifier = null)
    {
        if (pipeline.ViewSpaceLights)
        {
            pipeline.SetModelView(worldToView * (modifier is Transform adjust ? adjust * objectToWorld : objectToWorld));
            return;
        }
        pipeline.SetWorld(objectToWorld);
        if (setView)
        {
            pipeline.SetView(worldToView);
        }
    }

    public static Vector4 Project(this RenderPipeline pipeline, Vector point)
    {
        Matrix4x4 projection = pipeline.Projection;
        return new Vector4(point.X * projection.M11 + point.Y * projection.M21 + point.Z * projection.M31 + projection.M41,
            point.X * projection.M12 + point.Y * projection.M22 + point.Z * projection.M32 + projection.M42,
            point.X * projection.M13 + point.Y * projection.M23 + point.Z * projection.M33 + projection.M43,
            point.X * projection.M14 + point.Y * projection.M24 + point.Z * projection.M34 + projection.M44);
    }

    public static Light PipelineValues(in D3DLight light) => new()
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

    private static byte[] s_scratch = [];

    public static Span<byte> ScratchVertices(VertexFormat format, int count)
    {
        int length = count * format.Size();
        if (s_scratch.Length < length)
        {
            s_scratch = new byte[length];
        }
        Span<byte> scratch = s_scratch.AsSpan(0, length);
        scratch.Clear();
        return scratch;
    }

    public static Span<byte> PackVertices(VertexBufferDescription vertices, int start, int count)
    {
        Span<byte> packed = ScratchVertices(vertices.Format, count);
        vertices.CopyTo(packed, vertices.Format, start, count);
        return packed;
    }

    private static Matrix4x4 MatrixOf(in Transform transform)
    {
        ref readonly Matrix3 orientation = ref transform.Orientation;
        ref readonly Vector translation = ref transform.Translation;
        return new Matrix4x4(orientation.M00, orientation.M10, orientation.M20, 0, orientation.M01, orientation.M11, orientation.M21, 0,
            orientation.M02, orientation.M12, orientation.M22, 0, translation.X, translation.Y, translation.Z, 1);
    }
}
