using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class ModelCacheEntry
{
    public ModelCacheEntry(int archetype)
    {
        this.Archetype = archetype;
        ModelMaterials = null;
    }

    public bool Equal(int other)
    {
        return Archetype == other;
    }

    public int Archetype;

    public ModelLibraries? ModelMaterials;
}
