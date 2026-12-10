
namespace Liberty.Client;

public partial class ArchetypeCache
{
    public ArchetypeCache()
    {
        reset();
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void reset()
    {
        for (int i = 0; i < 256; i++)
        {
            archetype[i] = -1;
            materials[i] = null;
        }
        count = 0;
    }

    public int[] archetype = new int[256];
    public MaterialLibEntry?[] materials = new MaterialLibEntry?[256];
    public int count;
}

public static partial class Globals
{
    public static ArchetypeCache archetypeCache = new();
}
