using Liberty.Engine.Meshes;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshWire(RenderPipeline pipeline, VMeshLibrary library) : IEngineComponent
{
    private const string DirectoryName = "VMeshWire";

    private static readonly ComponentSlot<VMeshWireframe> s_wireframes = new();

    public void CreateArchetype(EngineArchetype archetype, UtfEntry directory)
    {
        if (directory.Directory(DirectoryName) is not UtfEntry wireDirectory)
        {
            return;
        }
        if (VWireData.Read(wireDirectory) is not VWireData data)
        {
            Log.Error("VMeshWire.CreateArchetype: could not load the wire data; bad version?");
            return;
        }
        archetype.Set(s_wireframes, new VMeshWireframe(pipeline, library, data));
    }

    public void DestroyArchetype(EngineArchetype archetype) => archetype.Clear(s_wireframes);

    public VMeshWireframe? QueryInstance(EngineInstance? instance) => EngineInstance.Live(instance) is EngineInstance live && live.Archetype.TryGet(s_wireframes, out VMeshWireframe? wireframe) ? wireframe : null;
}
