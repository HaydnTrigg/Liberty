using Liberty.Engine.Scene;
using Liberty.Files.FileSystems;
using Liberty.Files.Utf;
using Liberty.Rendering.Interop;
using Liberty.Rendering.Materials.Appearance;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering;

public sealed class RenderManagerComponent(RenderManager renderer) : IEngineComponent
{
    public RenderManager Renderer => renderer;

    public bool Initialize(SceneEngine engine) => true;

    public bool CreateArchetype(int archetype, FileSystem files) =>
        files is UtfFileSystem utf && renderer.CreateArchetype(archetype, utf.Archive, utf.CurrentEntry);

    public void DestroyArchetype(int archetype) => renderer.DestroyArchetype(archetype);

    public object? QueryArchetypeInterface(int archetype, string interfaceName) =>
        MeshEntryPoints.InterfaceOf(interfaceName) is int iface and not 0
            ? MeshEntryPoints.AnswerObject(renderer.QueryArchetype(archetype, typeof(object)), iface) : null;

    public bool CreateInstance(int instance, int archetype) => renderer.CreateInstance(instance, archetype);

    public void DestroyInstance(int instance) => renderer.DestroyInstance(instance);

    public void UpdateInstance(int instance, float dt) => renderer.UpdateInstance(instance, dt);

    public object? QueryInstanceInterface(int instance, string interfaceName) =>
        MeshEntryPoints.InterfaceOf(interfaceName) is int iface and not 0
            ? MeshEntryPoints.AnswerObject(renderer.QueryInstance(instance, typeof(object)), iface) : null;
}

public sealed class VMeshWireComponent(VMeshWire wires) : IEngineComponent
{
    public VMeshWire Wires => wires;

    public bool Initialize(SceneEngine engine) => true;

    public bool CreateArchetype(int archetype, FileSystem files) =>
        files is UtfFileSystem utf && wires.CreateArchetype(archetype, utf.Archive, utf.CurrentEntry);

    public void DestroyArchetype(int archetype) => wires.DestroyArchetype(archetype);

    public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

    public bool CreateInstance(int instance, int archetype) => false;

    public void DestroyInstance(int instance)
    {
    }

    public void UpdateInstance(int instance, float dt)
    {
    }

    public object? QueryInstanceInterface(int instance, string interfaceName) =>
        interfaceName == "IVMeshWire" ? wires.QueryInstance(instance) : null;
}

public sealed class FLAppearanceComponent(FLAppearance appearance) : IEngineComponent
{
    public FLAppearance Appearance => appearance;

    public bool Initialize(SceneEngine engine) => true;

    public bool CreateArchetype(int archetype, FileSystem files) => false;

    public void DestroyArchetype(int archetype)
    {
    }

    public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

    public bool CreateInstance(int instance, int archetype) => false;

    public void DestroyInstance(int instance) => appearance.Restore(instance);

    public void UpdateInstance(int instance, float dt)
    {
    }

    public object? QueryInstanceInterface(int instance, string interfaceName) => null;
}
