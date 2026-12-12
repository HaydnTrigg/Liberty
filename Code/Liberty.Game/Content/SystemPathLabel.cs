namespace Liberty.Game.Content;

public class SystemPathLabel
{
    public SystemPathLabel()
    {
        Zone = 0;
        Usage = PathUsage.None;
    }

    public class Ends
    {
        public Vector Start;
        public Vector End;
    }

    public uint Zone;
    public IdString Label = new();
    public VectorSet<uint> Indices = new();
    public SystemPathLabel.Ends AxisEnds = new();
    public PathUsage Usage;
}
