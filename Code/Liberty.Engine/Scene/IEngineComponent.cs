using Liberty.Files.FileSystems;

namespace Liberty.Engine.Scene;

public interface ISceneComponent
{
    bool Initialize(SceneEngine engine);
}

public interface IEngineComponent : ISceneComponent
{
    bool CreateArchetype(int archetype, FileSystem files);

    void DestroyArchetype(int archetype);

    object? QueryArchetypeInterface(int archetype, string interfaceName);

    bool CreateInstance(int instance, int archetype);

    void DestroyInstance(int instance);

    void UpdateInstance(int instance, float dt);

    object? QueryInstanceInterface(int instance, string interfaceName);
}
