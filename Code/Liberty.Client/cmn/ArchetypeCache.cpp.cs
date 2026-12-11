
namespace Liberty.Client;
using static Liberty.Client.ArchetypeCache_cpp;

public partial class ArchetypeCache
{
    public void release()
    {
        for (int i = 0; i < count; i++)
        {
            MaterialLib_Release(ref materials[i]);
            EngineHost.Engine.ReleaseArchetype(archetype[i]);
        }
        reset();
    }
}

internal static partial class ArchetypeCache_cpp
{
}
