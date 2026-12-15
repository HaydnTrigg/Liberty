namespace Liberty.Game.Common.Ai;

public class StateGraphList
{
    public void Clear()
    {
        Graphs = [];
        Count = 0;
    }

    public void Allocate(int count)
    {
        Count = count;
        Graphs = Arrays.New<BehaviorStateGraph>(count);
    }

    public int Count = 0;
    public BehaviorStateGraph[] Graphs = [];

    internal static StateGraphList s_loaded = new();
}
