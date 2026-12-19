using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;

namespace Liberty.Server;

internal sealed class ServerRenderManager : IEngineComponent
{
    private readonly MeshBoundsComponent _bounds = new();

    public void CreateArchetype(EngineArchetype archetype, UtfEntry root) => _bounds.CreateArchetype(archetype, root);

    public void DestroyArchetype(EngineArchetype archetype) => _bounds.DestroyArchetype(archetype);

    public void CreateInstance(EngineInstance instance) => _bounds.CreateInstance(instance);
}
