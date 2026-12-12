using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class RigidMesh : DeformableMesh
{
    private readonly SceneEngine _engine;
    private int _archetype;

    internal RigidMesh(DeformableComponent component, SceneEngine engine, string name, int archetype, object? part) : base(component, name)
    {
        _engine = engine;
        _archetype = archetype;
        Part = part;
    }

    public object? Part { get; }

    protected override void Destroy()
    {
        (Part as IDisposable)?.Dispose();
        if (_archetype != SceneEngine.InvalidIndex)
        {
            _engine.ReleaseArchetype(_archetype);
            _archetype = SceneEngine.InvalidIndex;
        }
    }

    internal override void Render(IRenderCamera camera, DeformablePart part)
    {
        IDeformableGraphics? graphics = Component.Graphics;
        if (Part != null && graphics != null)
        {
            graphics.DrawRigidPart();
        }
    }
}
