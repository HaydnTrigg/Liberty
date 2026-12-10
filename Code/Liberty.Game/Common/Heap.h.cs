
namespace Liberty.Game.Common;

public partial class Heap
{
    public Heap(uint block_size, int max)
    {
        size = block_size;
        free_list = null;
        max_free = max;
        free_count = 0;
    }

    public uint size;
    public object? free_list;
    public int max_free;
    public int free_count;
}
