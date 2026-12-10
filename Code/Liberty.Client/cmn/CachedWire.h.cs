
namespace Liberty.Client;

public partial class CachedWire
{
    protected virtual void Destruct()
    {
        Clear();
    }

    public void Delete() => Destruct();

    private CachedWire.Part[]? parts;
    private int num_parts;
    private int num_indices;
    private int num_vertices;
    private ushort[]? indices;
}
