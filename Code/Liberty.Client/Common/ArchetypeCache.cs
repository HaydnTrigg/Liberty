namespace Liberty.Client.Common;

public class ArchetypeCache
{
    public ArchetypeCache() => Reset();

    public void Reset()
    {
        for (int entryIndex = 0; entryIndex < MaxEntries; entryIndex++)
        {
            Materials[entryIndex] = null;
        }
        Count = 0;
    }

    public const int MaxEntries = 256;

    public readonly ModelLibraries?[] Materials = new ModelLibraries?[MaxEntries];
    public int Count;

    public static readonly ArchetypeCache Instance = new();

    public void Release()
    {
        for (int entryIndex = 0; entryIndex < Count; entryIndex++)
        {
            ModelLibraryRegister.Release(ref Materials[entryIndex]);
        }
        Reset();
    }
}
