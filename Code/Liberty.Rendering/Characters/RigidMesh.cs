using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Platform;

namespace Liberty.Rendering.Characters;

public sealed class RigidMesh : DeformableMesh
{
    private readonly ArchetypeLease _archetype;

    internal RigidMesh(DeformableComponent component, string name, ArchetypeLease archetype) : base(component, name)
    {
        _archetype = archetype;
    }

    protected override void Destroy() => _archetype.Dispose();

    internal override void Render(IRenderCamera camera, DeformablePart part) =>
        Log.Once(LogSeverity.Warning, "Deformable.RigidPart", "Deformable: a rigid part (a VMesh of a deformable) is not drawn");
}
