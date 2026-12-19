using Liberty.Files.Utf;

namespace Liberty.Engine.Scene;

public interface IEngineComponent
{
    void CreateArchetype(EngineArchetype archetype, UtfEntry root)
    {
    }

    void DestroyArchetype(EngineArchetype archetype)
    {
    }

    void CreateInstance(EngineInstance instance)
    {
    }

    void DestroyInstance(EngineInstance instance)
    {
    }

    void UpdateInstance(EngineInstance instance, float seconds)
    {
    }
}
