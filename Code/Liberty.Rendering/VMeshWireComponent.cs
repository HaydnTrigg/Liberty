using Liberty.Engine.Scene;
using Liberty.Files.FileSystems;
using Liberty.Files.Utf;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering;

public sealed class VMeshWireComponent(VMeshWire wires) : IEngineComponent
{
    public VMeshWire Wires => wires;

    public bool Initialize(SceneEngine engine) => true;

    public void CreateArchetype(int archetype, FileSystem files)
    {
        if (files is UtfFileSystem utf)
        {
            wires.CreateArchetype(archetype, utf.CurrentEntry);
        }
    }

    public void DestroyArchetype(int archetype) => wires.DestroyArchetype(archetype);

    public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

    public void CreateInstance(int instance, int archetype)
    {
    }

    public void DestroyInstance(int instance)
    {
    }

    public void UpdateInstance(int instance, float seconds)
    {
    }
}
