using Liberty.Engine.Scene;
using Liberty.Files.FileSystems;
using Liberty.Rendering.Materials.Appearance;

namespace Liberty.Rendering;

public sealed class AppearanceComponent(AppearanceRenderer appearance) : IEngineComponent
{
    public AppearanceRenderer Appearance => appearance;

    public bool Initialize(SceneEngine engine) => true;

    public void CreateArchetype(int archetype, FileSystem files)
    {
    }

    public void DestroyArchetype(int archetype)
    {
    }

    public object? QueryArchetypeInterface(int archetype, string interfaceName) => null;

    public void CreateInstance(int instance, int archetype)
    {
    }

    public void DestroyInstance(int instance) => appearance.Restore(instance);

    public void UpdateInstance(int instance, float seconds)
    {
    }
}
