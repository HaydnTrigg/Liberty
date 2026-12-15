using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class RigidMesh : DeformableMesh
{
    private readonly SceneEngine _engine;
    private int _archetype;

    internal RigidMesh(DeformableComponent component, SceneEngine engine, string name, int archetype) : base(component, name)
    {
        _engine = engine;
        _archetype = archetype;
    }

    protected override void Destroy()
    {
        if (_archetype != SceneEngine.InvalidIndex)
        {
            _engine.ReleaseArchetype(_archetype);
            _archetype = SceneEngine.InvalidIndex;
        }
    }

    internal override void Render(IRenderCamera camera, DeformablePart part) => Component.Graphics?.DrawRigidPart();
}
