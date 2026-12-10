
namespace Liberty.Client;

public partial class ModelCacheEntry
{
    public ModelCacheEntry(int archetype)
    {
        this.archetype = archetype;
        model_materials = null;
        materials = null;
    }

    public bool Equal(int other)
    {
        return archetype == other;
    }

    public int archetype;
    public MaterialLibEntry? model_materials;
    public MaterialLibEntry? materials;
}

public partial class ModelCache
{
    public void add(int archetype)
    {
        foreach (var entry in entries)
        {
            if (entry.Equal(archetype))
                return;
        }
        entries.push_back(new ModelCacheEntry(archetype));
    }

    public StdVector<ModelCacheEntry> entries = new();
}

public static partial class Globals
{
    public static ModelCache modelCache = new();
}
