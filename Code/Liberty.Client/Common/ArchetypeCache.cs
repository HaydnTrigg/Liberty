namespace Liberty.Client.Common;

public class ArchetypeCache
{
    public ArchetypeCache()
    {
        Reset();
    }

    public void Reset()
    {
        for (int entryIndex = 0; entryIndex < MaxEntries; entryIndex++)
        {
            Archetypes[entryIndex] = -1;
            Materials[entryIndex] = null;
        }
        Count = 0;
    }

    public const int MaxEntries = 256;

    public int[] Archetypes = new int[MaxEntries];
    public ModelLibraries?[] Materials = new ModelLibraries?[MaxEntries];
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
