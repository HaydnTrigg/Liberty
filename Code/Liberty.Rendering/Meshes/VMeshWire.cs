using System.Collections.Generic;
using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshWire(IEngineServices engine, RenderPipeline pipeline, VMeshLibrary library)
{
    private const string DirectoryName = "VMeshWire";

    private readonly Dictionary<nint, VMeshWireframe> _archetypes = [];

    public void CreateArchetype(nint archetype, UtfEntry directory)
    {
        if (MeshFile.Directory(directory, DirectoryName) is not UtfEntry wireDirectory)
        {
            return;
        }
        if (VWireData.Read(wireDirectory) is not VWireData data)
        {
            Log.Error("VMeshWire.CreateArchetype: could not load the wire data; bad version?");
            return;
        }
        _archetypes[archetype] = new VMeshWireframe(pipeline, library, data);
    }

    public void DestroyArchetype(nint archetype) => _archetypes.Remove(archetype);

    public VMeshWireframe? QueryArchetype(nint archetype) => _archetypes.GetValueOrDefault(archetype);

    public VMeshWireframe? QueryInstance(nint instance)
    {
        nint archetype = engine.GetArchetype(instance);
        return archetype == -1 ? null : QueryArchetype(archetype);
    }
}
