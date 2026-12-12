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
    public int Escort;
    public string Name = "";
    public float[][] Weights = Arrays.Jagged<float>(21, 21);
}
