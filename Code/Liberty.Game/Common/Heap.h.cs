
namespace Liberty.Game.Common;

public partial class Heap
{
    public Heap()
    {
        free_list = null;
    }

    public object? free_list;
}
