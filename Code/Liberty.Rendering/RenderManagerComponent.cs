using Liberty.Engine.Scene;
using Liberty.Files.FileSystems;
using Liberty.Files.Utf;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering;

public sealed class RenderManagerComponent(RenderManager renderer) : IEngineComponent
{
    public RenderManager Renderer => renderer;

    public bool Initialize(SceneEngine engine) => true;

    public void CreateArchetype(int archetype, FileSystem files)
    {
        if (files is UtfFileSystem utf)
        {
            renderer.CreateArchetype(archetype, utf.CurrentEntry);
        }
    }

    public void DestroyArchetype(int archetype) => renderer.DestroyArchetype(archetype);

    public object? QueryArchetypeInterface(int archetype, string interfaceName) =>
        MeshEntryPoints.InterfaceOf(interfaceName) is int iface and not 0
            ? MeshEntryPoints.AnswerObject(renderer.QueryArchetype(archetype, typeof(object)), iface) : null;

    public void CreateInstance(int instance, int archetype) => renderer.CreateInstance(instance, archetype);

    public void DestroyInstance(int instance) => renderer.DestroyInstance(instance);

    public void UpdateInstance(int instance, float seconds) => renderer.UpdateInstance(instance, seconds);
}
