using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public abstract class MeshPart
{
    public abstract Vector Centroid { get; }

    public abstract void GetBoundingBox(Span<float> box);

    public abstract void HookUp();

    internal virtual void Destroy()
    {
    }

    internal abstract void CreateInstance(EngineInstance instance);

    internal virtual void DestroyInstance(EngineInstance instance)
    {
    }

    internal virtual bool Select(EngineInstance instance) => true;

    internal virtual void HookUp(EngineInstance instance) => HookUp();

    internal virtual IMesh? InstanceMesh(EngineInstance instance) => this as IMesh;

    internal abstract void Render(RenderPipeline pipeline, IRenderCamera camera, EngineInstance instance, RenderOptions options, Transform? modifier, MaterialBase? material);

    private protected static DrawOptions SortedDraw(RenderOptions options) => new() { Sorted = true, NoVertexBuffer = options.NoVertexBuffer };
}
