namespace Liberty.Game.Common;

public class Heap
{
    public Heap()
    {
        FreeList = null;
    }

    public object? FreeList;

    public void Shrink()
    {
        FreeList = null;
    }
}
