using Liberty.Files.FileSystems;

namespace Liberty.Engine.Scene;

public interface ISceneComponent
{
    bool Initialize(SceneEngine engine);
}

public interface IEngineComponent : ISceneComponent
{
    void CreateArchetype(int archetype, FileSystem files);

    void DestroyArchetype(int archetype);

    object? QueryArchetypeInterface(int archetype, string interfaceName);

    void CreateInstance(int instance, int archetype);

    void DestroyInstance(int instance);

    void UpdateInstance(int instance, float dt);
}
