using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public abstract class DeformableMesh
{
    private int _references = 1;

    protected DeformableMesh(DeformableComponent component, string name)
    {
        Component = component;
        Name = name;
        Id = PartName.FromName(name).Crc;
    }

    protected DeformableComponent Component { get; }

    public string Name { get; }

    public uint Id { get; }

    public virtual int IndexCount => 0;

    public virtual int VertexCount => 0;

    internal virtual bool FillIndices(DeformablePart part) => false;

    internal virtual bool FillVertices(SkeletonInstance skeleton, DeformablePart part, bool all) => false;

    internal virtual bool GetBoundingSphere(out float radius, out Vector center)
    {
        radius = 0;
        center = default;
        return false;
    }

    internal abstract void Render(IRenderCamera camera, DeformablePart part);

    internal void AddReference() => _references++;

    internal void Release()
    {
        if (--_references <= 0)
        {
            Component.RemoveMesh(Id);
            Destroy();
        }
    }

    protected virtual void Destroy()
    {
    }
}
