namespace Liberty.Client.Common;

public class ArchetypeCache
{
    public ArchetypeCache()
    {
        Reset();
    }

    public void Reset()
    {
        for (int entryIndex = 0; entryIndex < 256; entryIndex++)
        {
            Archetypes[entryIndex] = -1;
            Materials[entryIndex] = null;
        }
        Count = 0;
    }

    public int[] Archetypes = new int[256];
    public ModelLibraries?[] Materials = new ModelLibraries?[256];
    public int Count;

    public static ArchetypeCache Instance = new();

    public void Release()
    {
        for (int entryIndex = 0; entryIndex < Count; entryIndex++)
        {
            ModelLibraryRegister.Release(ref Materials[entryIndex]);
            EngineHost.Engine.ReleaseArchetype(Archetypes[entryIndex]);
        }
        Reset();
    }
}
