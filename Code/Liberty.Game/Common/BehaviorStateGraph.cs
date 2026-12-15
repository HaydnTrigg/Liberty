using Liberty.Game.Common.Ai;
using Liberty.Game.Server;

namespace Liberty.Game.Common;

public class BehaviorStateGraph
{
    public BehaviorStateGraph()
    {
        foreach (float[] row in Weights)
        {
            global::System.Array.Clear(row);
        }
        Id = -1;
    }

    public int Id;
    public StateGraphs.GraphType Kind;
    public string Name = "";
    public float[][] Weights = Arrays.Jagged<float>(BehaviorTypes.Count, BehaviorTypes.Count);
}
