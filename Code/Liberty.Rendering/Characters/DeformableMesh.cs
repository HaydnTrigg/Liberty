using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public struct DfmVertex
{
    public Vector Position;

    public Vector Normal;

    public float U;

    public float V;
}

public abstract class DeformableMesh
{
    private int references = 1;

    protected DeformableMesh(DeformableComponent component, string name)
    {
        Component = component;
        Name = name;
        Id = PartName.Of(name).Crc;
    }

    protected DeformableComponent Component { get; }

    public string Name { get; }

    public uint Id { get; }

    public virtual int NumIndices => 0;

    public virtual int NumVertices => 0;

    internal virtual bool FillIndices(DeformablePart part) => false;

    internal virtual bool FillVertices(SkeletonInstance skeleton, DeformablePart part, bool all) => false;

    internal virtual bool GetBoundingSphere(out float radius, out Vector center)
    {
        radius = 0;
        center = default;
        return false;
    }

    internal abstract void Render(IRenderCamera camera, DeformablePart part);

    internal void AddReference() => references++;

    internal void Release()
    {
        if (--references <= 0)
        {
            Component.RemoveMesh(Id);
            Destroy();
        }
    }

    protected virtual void Destroy()
    {
    }
}

public sealed class RigidMesh : DeformableMesh
{
    private readonly SceneEngine engine;
    private int archetype;

    internal RigidMesh(DeformableComponent component, SceneEngine engine, string name, int archetype, object? part) : base(component, name)
    {
        this.engine = engine;
        this.archetype = archetype;
        Part = part;
    }

    public object? Part { get; }

    protected override void Destroy()
    {
        (Part as IDisposable)?.Dispose();
        if (archetype != SceneEngine.InvalidIndex)
        {
            engine.ReleaseArchetype(archetype);
            archetype = SceneEngine.InvalidIndex;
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
