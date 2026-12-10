using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Thorn;
using Liberty.Graphics;

namespace Liberty.Rendering;

public static class PipelineExtensions
{
    public static GraphicsResult SetModelView(this RenderPipeline pipeline, in Transform transform) =>
        SetTransform(pipeline, RenderPipeline.TransformKind.ModelView, transform);

    public static GraphicsResult SetWorld(this RenderPipeline pipeline, in Transform transform) =>
        SetTransform(pipeline, RenderPipeline.TransformKind.World, transform);

    public static GraphicsResult SetView(this RenderPipeline pipeline, in Transform transform) =>
        SetTransform(pipeline, RenderPipeline.TransformKind.View, transform);

    public static GraphicsResult SetProjection(this RenderPipeline pipeline, in Matrix4 projection)
    {
        Span<float> values = stackalloc float[16];
        projection.CopyTo(values);
        return pipeline.SetProjection(values);
    }

    public static GraphicsResult GetProjection(this RenderPipeline pipeline, out Matrix4 projection)
    {
        Span<float> values = stackalloc float[16];
        GraphicsResult result = pipeline.GetProjection(values);
        projection = Matrix4.From(values);
        return result;
    }

    public static GraphicsResult SetLight(this RenderPipeline pipeline, nuint key, in D3DLight light)
    {
        Light values = new()
        {
            Type = (LightType)light.Type,
            Diffuse = new(light.Diffuse.R, light.Diffuse.G, light.Diffuse.B, light.Diffuse.A),
            Specular = new(light.Specular.R, light.Specular.G, light.Specular.B, light.Specular.A),
            Ambient = new(light.Ambient.R, light.Ambient.G, light.Ambient.B, light.Ambient.A),
            Position = new(light.Position.X, light.Position.Y, light.Position.Z),
            Direction = new(light.Direction.X, light.Direction.Y, light.Direction.Z),
            Range = light.Range,
            Falloff = light.Falloff,
            Attenuation0 = light.Attenuation0,
            Attenuation1 = light.Attenuation1,
            Attenuation2 = light.Attenuation2,
            Theta = light.Theta,
            Phi = light.Phi,
        };
        return pipeline.SetLight(key, values);
    }

    public static GraphicsResult UpdateLight(this RenderPipeline pipeline, nuint key, in D3DLight light) =>
        pipeline.GetLight(key, out _) != GraphicsResult.Ok ? GraphicsResult.Failed : pipeline.SetLight(key, light);

    private static GraphicsResult SetTransform(RenderPipeline pipeline, RenderPipeline.TransformKind kind, in Transform transform)
    {
        ref readonly Matrix3 m = ref transform.Orientation;
        ref readonly Vector p = ref transform.Translation;
        ReadOnlySpan<float> values = [m.M00, m.M01, m.M02, m.M10, m.M11, m.M12, m.M20, m.M21, m.M22, p.X, p.Y, p.Z];
        return pipeline.SetTransform(kind, values);
    }
}
